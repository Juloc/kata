using System.Globalization;
using Base.Ui;
using Kata.Learning;
using Kata.Logic.Learning;
using Kata.Words;

namespace Kata.Learn;

/// <summary>The speaker of a word and the quiet line for a device without the voice; nothing when the person switched the voice off in the settings.</summary>
internal sealed class Speaker(string text, bool on) : IComponent
{
    public void Write(ref Html h)
    {
        if (!on) return;
        SpeakButton.Write(ref h, text);
        new SpeakHint().Write(ref h);
    }
}

/// <summary>
/// Lernen: one card per request (PLAN.md, main screen 2). GET shows the next card (or the done card); the form posts the answer (<c>step=check</c>), the answer of the page shows right or wrong and, for a right answer,
/// the three ratings; the rating posts (<c>step=rate</c>) and leads back to GET /learn (post, redirect, get), so a reload never rates twice. Choices are buttons of one form, typing is one field. The script
/// (<c>LearnPage.js</c>) only adds the keys and the time; without it the page works as plain forms. A wrong answer is already written as Again by the service, so it only says "Weiter" (a link).
/// </summary>
// Budget (PERF-02): a visit is 4 trips, the card (3) and today's numbers (1), because the progress line needs today's count.
[Budget(Trips = 4)]
[Page("/learn", "learn.write", MaxBody = 4096)]
public sealed class LearnPage(NextCard next, ReadToday today, CheckAnswer check, RateCard rate, ReadLearnerSettings readSettings) : Page
{
    private const int MaxText = 300;

    private enum Stage { Question, Result, Done }

    private Stage _stage = Stage.Done;
    private Guid _wordId, _eventId;
    private string _prompt = "", _given = "";
    private bool _isNew, _voice = true;
    private IReadOnlyList<string> _options = [];
    private int _n, _total = 1, _ms;
    private CheckResult? _result;
    private TimeSpan _hard, _good, _easy, _again;

    public override async ValueTask Load(PageContext c)
    {
        var card = await c.Run(next, default);
        if (!card.Ok) { c.Fail(card.Error!); return; }
        if (card.Value.Done || card.Value.Card is not { } k) { _stage = Stage.Done; return; }
        var numbers = await c.Run(today, default);
        if (!numbers.Ok) { c.Fail(numbers.Error!); return; }
        _stage = Stage.Question;
        _wordId = k.WordId; _eventId = k.ClientEventId; _prompt = k.Prompt; _isNew = k.IsNew;
        _options = k.Mode == ResponseMode.MultipleChoice ? k.Options : [];
        _n = numbers.Value.DoneToday; _total = _n + Math.Max(1, card.Value.Left);
    }

    private static int Int(string text, int min, int max) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? Math.Clamp(v, min, max) : min;

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        Guid.TryParse(form.Get("word_id"), out _wordId);
        Guid.TryParse(form.Get("client_event_id"), out _eventId);
        _given = form.Get("given");
        _ms = Int(form.Get("ms"), 0, CheckAnswerInput.MaxMs);
        // what the page needs to show the card again: it is only shown, the services decide everything
        _prompt = Clip(form.Get("prompt")); _isNew = form.Get("new") == "1";
        _total = Int(form.Get("total"), 1, 10_000); _n = Math.Min(Int(form.Get("n"), 0, 10_000), _total);

        if (form.Get("step") == "rate")
        {
            var rating = form.Get("rating") switch { "hard" => Rating.Hard, "good" => Rating.Good, "easy" => Rating.Easy, _ => Rating.Again };
            var rated = await c.Run(rate, new RateCardInput(_wordId, _eventId, _given, rating, _ms));
            return rated.Ok ? PageResult.Redirect("/learn") : PageResult.Again(rated.Error!);
        }

        var result = await c.Run(check, new CheckAnswerInput(_wordId, _given, _eventId, _ms));
        if (!result.Ok) return PageResult.Again(result.Error!);
        var settings = await c.Run(readSettings, default);
        _voice = !settings.Ok || settings.Value.Voice;
        var now = DateTimeOffset.UtcNow;
        _result = result.Value;
        _hard = _result.HardDue - now; _good = _result.GoodDue - now; _easy = _result.EasyDue - now; _again = (_result.AgainDue ?? now) - now;
        _stage = Stage.Result;
        return PageResult.Render();
    }

    private static string Clip(string text) => text.Length <= MaxText ? text : text[..MaxText];

    private IComponent[] Carry(string step, bool withGiven) =>
    [
        new HiddenField("step", step),
        new HiddenField("word_id", _wordId.ToString("D")),
        new HiddenField("client_event_id", _eventId.ToString("D")),
        new HiddenField("ms", _ms.ToString(CultureInfo.InvariantCulture)),
        new HiddenField("prompt", _prompt),
        new HiddenField("new", _isNew ? "1" : "0"),
        new HiddenField("n", _n.ToString(CultureInfo.InvariantCulture)),
        new HiddenField("total", _total.ToString(CultureInfo.InvariantCulture)),
        .. withGiven ? [new HiddenField("given", _given)] : Array.Empty<IComponent>(),
    ];

    private IComponent Head() => new El(Tag.Div,
        new El(Tag.Div, new Badge(_isNew ? "learn.new" : "learn.review", _isNew ? "accent" : "")).Class("learn-meta"),
        new El(Tag.P, new Text(_prompt)).Class("learn-word"),
        new Muted("learn.ask"));

    private IComponent RateButton(string value, string key, TimeSpan span, bool main)
    {
        var (k, n) = IntervalText.Of(span);
        var button = new El(Tag.Button, new T(key), new El(Tag.Span, new Say(k, ("n", n.ToString(CultureInfo.InvariantCulture)))).Class("learn-in"))
            .Class("btn").Set(Attr.Type, "submit").Set(Attr.NameOf, "rating").Set(Attr.Value, value);
        if (main) button.Class("go").Flag(Attr.Autofocus);      // Good has the focus, so Enter rates it, with or without script
        return button;
    }

    public override void Define(PageBody page)
    {
        page.Title("learn.title").Layout("narrow stack");
        if (_stage == Stage.Done)
        {
            page.Add(new Card(null, new EmptyState(Ic.CheckCircle, "learn.done_title", "learn.done_text", "/", "learn.back", Ic.Left)));
            return;
        }
        page.Add(new Meter(Math.Min(_n, _total), _total) { TextKey = "learn.progress" });
        if (_stage == Stage.Question) DefineQuestion(page); else DefineResult(page);
    }

    private void DefineQuestion(PageBody page)
    {
        var fields = new List<IComponent>(Carry("check", false));
        if (_options.Count > 0)
        {
            var choices = new IComponent[_options.Count];
            for (var i = 0; i < choices.Length; i++)
                choices[i] = new El(Tag.Button, new Text(_options[i])).Class("btn").Class("learn-choice").Set(Attr.Type, "submit").Set(Attr.NameOf, "given").Set(Attr.Value, _options[i]);
            fields.Add(new El(Tag.Div, choices).Class("learn-choices"));
            fields.Add(new El(Tag.P, new T("learn.keys_choose")).Class("muted").Flag(Attr.Hidden).Set(Attr.Data("learn-keys"), ""));
        }
        else
        {
            fields.Add(new FormControl("given", "learn.given", Form, maxLength: CheckAnswerInput.MaxGiven).LabelHidden("learn.given").Raw().Hints("off").Autofocus());
            fields.Add(new Button("learn.check") { IconName = Ic.Check });
        }
        page.Add(new Card(null, Head(), new Form("/learn", [.. fields]) { Id = "learn-q" }));
    }

    private void DefineResult(PageBody page)
    {
        var r = _result!;
        var answer = new El(Tag.Div, new Text(r.PrimaryAnswer), new Speaker(r.PrimaryAnswer, _voice)).Class("learn-answer");
        var parts = new List<IComponent> { Head(), new Notice(r.Correct ? "ok" : "danger", new T(r.Correct ? "learn.right" : "learn.wrong")) };
        if (!r.Correct && _given.Length > 0) parts.Add(new Muted(new Say("learn.you_said", ("given", _given))));
        parts.Add(new Muted("learn.answer_is"));
        parts.Add(answer);
        if (r.TypoHint is { Length: > 0 } hint && !r.Correct) parts.Add(new Muted(new Say("learn.typo", ("hint", hint))));
        if (r.Correct)
        {
            parts.Add(new Muted("learn.how"));
            parts.Add(new Form("/learn",
                [.. Carry("rate", true), new El(Tag.Div, RateButton("hard", "learn.hard", _hard, false), RateButton("good", "learn.good", _good, true), RateButton("easy", "learn.easy", _easy, false)).Class("learn-rate"),
                    new El(Tag.P, new T("learn.keys_rate")).Class("muted").Flag(Attr.Hidden).Set(Attr.Data("learn-keys"), "")]) { Id = "learn-r" });
        }
        else
        {
            var (k, n) = IntervalText.Of(_again);
            parts.Add(new El(Tag.P, new T("learn.again_due"), new Text(" "), new Say(k, ("n", n.ToString(CultureInfo.InvariantCulture)))).Class("muted"));
            parts.Add(new El(Tag.P, new LinkButton("/learn", "learn.next", ButtonKind.Primary) { IconName = Ic.Right }));
        }
        page.Add(new Card(null, [.. parts]));
    }
}
