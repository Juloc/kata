using Base.Core;
using Base.Ui;
using Kata.Logic.Learning;
using Kata.Logic.Lessons;
using Kata.Words;

namespace Kata.Lessons;

/// <summary>The speaker of a word, as a part for the frame of the page.</summary>
internal sealed class Speaker(string text) : IComponent
{
    public void Write(ref Html h) => SpeakButton.Write(ref h, text);
}

/// <summary>
/// A short guided lesson, one step per request (docs/PLAN-SLICES.md, part 5). The state is the step number in the form (a post with the session's token, SEC-04), so it works without script; the speaker is the only part that needs script.
/// A step to see goes on with "Next"; a question (hear, choose, type) is answered, then the result line stands under it with "Next". The last "Next" writes the lesson as done and shows the done card.
/// What a person sends is never believed: a step number outside the lesson shows the first step and marks nothing, a choice must be one of the four, a typed answer goes through <see cref="AnswerCheck"/>.
/// </summary>
[Page("/lessons/{slug}", "words.read", MaxBody = 4096)]
public sealed class LessonPage(MarkLessonDone mark) : Page
{
    private Lesson _lesson = null!;
    private int _index;
    private bool _showResult, _done, _right;
    private string _given = "", _hint = "";

    public override ValueTask Load(PageContext c)
    {
        if (LessonLibrary.Find(c.Route("slug")) is { } lesson) _lesson = lesson;
        else c.Fail(Error.NotFound());
        return ValueTask.CompletedTask;
    }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        if (LessonLibrary.Find(c.Route("slug")) is not { } lesson) return PageResult.Fail(Error.NotFound());
        _lesson = lesson;
        // "step" is posted by the buttons that answer a step, "next" by the button that leaves it (both are the step the form belongs to; a number outside the lesson is refused)
        var leaving = form.Get("next").Length > 0;
        // a choice button posts "step:place" (the number of the step and the place of the choice among the four), a check button only the step
        var posted = (leaving ? form.Get("next") : form.Get("step")).Split(':');
        // a number outside the lesson is no step: the lesson shows its first step again and nothing is marked (the last step can only be left from the last step)
        if (!int.TryParse(posted[0], out var step) || step < 0 || step >= lesson.Steps.Count) return PageResult.Render();
        _index = step;
        var current = lesson.Steps[_index];
        if (current.IsQuestion && !leaving)
        {
            _showResult = true;
            _given = form.Get("answer");
            if (current.Kind != LessonStep.Type && posted.Length == 2 && int.TryParse(posted[1], out var place) && place >= 0 && place < current.Options(_lesson.Slug).Count) _given = current.Options(_lesson.Slug)[place];
            if (current.Kind == LessonStep.Type)
            {
                var result = AnswerCheck.Check(_given, [current.Id!]);
                _right = result.Accepted;
                _hint = result.TypoHint ?? "";
            }
            else _right = current.Options(_lesson.Slug).Contains(_given) && _given == current.De;
            return PageResult.Render();
        }
        if (_index + 1 < lesson.Steps.Count) { _index++; return PageResult.Render(); }
        // only a person who may learn (learn.write) marks the lesson; any other sees the done card and nothing is written
        if (c.Allows("learn.write"))
        {
            var marked = await c.Run(mark, new MarkLesson(lesson.Slug));
            if (!marked.Ok) return PageResult.Again(marked.Error!);
        }
        _done = true;
        return PageResult.Render();
    }

    public override void Define(PageBody page)
    {
        page.Title(_lesson.TitleKey).Layout("narrow stack");
        if (_done)
        {
            page.Add(new Card(null, new EmptyState(Ic.CheckCircle, "lesson.done.title", "lesson.done.text", "/", "lesson.done.back", Ic.Right)));
            return;
        }
        var step = _lesson.Steps[_index];
        page.Add(new El(Tag.P, new Say("lesson.step_of", ("n", (_index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)), ("total", _lesson.Steps.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)))).Class("muted").Set(Attr.Role, "status"));
        var action = "/lessons/" + _lesson.Slug;
        var n = _index.ToString(System.Globalization.CultureInfo.InvariantCulture);
        // leaving a step: a form of one button that posts the step's number (the base's PostButton)
        var leave = new PostButton(action, "lesson.next") { Kind = ButtonKind.Primary, Mini = false, IconName = Ic.Right, Fields = [("next", n)] };
        if (step.Kind == LessonStep.See)
        {
            var items = new List<IComponent> { new El(Tag.P, new T(step.NoteKey!)) };
            foreach (var w in step.Words!) items.Add(new El(Tag.Div, new El(Tag.Strong, new Text(w.Id)), new El(Tag.Span, new Text(w.De)).Class("muted"), new Speaker(w.Id)).Class("lesson-word"));
            items.Add(leave);
            page.Add(new Card(null, [.. items]));
            page.Add(new SpeakHint());
            return;
        }
        var body = new List<IComponent> { new El(Tag.P, new T("lesson.q." + step.Kind)).Class("lesson-question") };
        if (step.Kind == LessonStep.Hear)
        {
            body.Add(new Speaker(step.Id!));
            // without script the speaker is hidden: the word is then written, so the step still works (as a reading step)
            body.Add(new El(Tag.Noscript, new El(Tag.P, new El(Tag.Strong, new Text(step.Id!))).Class("lesson-prompt")));
        }
        else body.Add(new El(Tag.P, new El(Tag.Strong, new Text(step.Kind == LessonStep.Choose ? step.Id! : step.De!))).Class("lesson-prompt"));
        if (!_showResult)
        {
            if (step.Kind == LessonStep.Type)
                body.Add(new Form(action, new FormControl("answer", "lesson.answer", Form, ControlKind.Text, 60).Autofocus().Hints("off"), new Button("lesson.check") { IconName = Ic.Check, Name = "step", Value = n }) { Id = "lesson-step-" + n });
            else
                body.Add(new Form(action, new El(Tag.Div, step.Options(_lesson.Slug).Select((o, k) => (IComponent)new Button("lesson.option", ButtonKind.Tonal) { Words = [("text", o)], Name = "step", Value = n + ":" + k }).ToArray()).Class("lesson-choices")) { Id = "lesson-step-" + n });
        }
        else
        {
            body.Add(_right
                ? new Notice("ok", new T("lesson.right"))
                : new Notice(_hint.Length > 0 ? "warn" : "danger", new Say(_hint.Length > 0 ? "lesson.almost" : "lesson.wrong", ("answer", step.Kind == LessonStep.Type ? step.Id! : step.De!))));
            body.Add(new El(Tag.Div, new El(Tag.Strong, new Text(step.Id!)), new El(Tag.Span, new Text(step.De!)).Class("muted"), new Speaker(step.Id!)).Class("lesson-word"));
            body.Add(leave);
        }
        page.Add(new Card(null, [.. body]));
        page.Add(new SpeakHint());
    }
}
