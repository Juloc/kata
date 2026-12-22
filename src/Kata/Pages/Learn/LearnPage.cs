using System.Globalization;
using Base.Core;
using Base.Ui;
using Kata.Learning;
using Kata.Logic.Learning;
using Kata.Words;

namespace Kata.Learn;

/// <summary>The speaker of a word (base SpeakButton, with its own quiet no-voice line); nothing when the person switched the voice off in the settings.</summary>
internal sealed class Speaker(string text, bool on) : IComponent
{
    public void Write(ref Html h)
    {
        if (!on) return;
        new SpeakButton(text, "id-ID") { Rate = 0.9 }.Write(ref h);
    }
}

/// <summary>
/// Lernen: one card per request (PLAN.md, main screen 2). GET shows the next card (or the done card); the form posts the answer (<c>step=check</c>), the answer of the page shows right or wrong and, for a right answer,
/// the three ratings; the rating posts (<c>step=rate</c>) and leads back to GET /learn (post, redirect, get), so a reload never rates twice. Choices are buttons of one form, typing is one field. The script
/// (<c>LearnPage.js</c>) only adds the keys and the time; without it the page works as plain forms. The card and the ratings are base's <see cref="Base.Ui.LearnCard"/> and <see cref="RateButtons"/>; the page
/// takes their centred column (<c>learn</c>) for all it shows. The back of the card is built only after the answer, so the answer is not in the page before. A wrong answer is already written as Again by the service, so it only says "Weiter" (a link).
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

    private (string Name, string Value)[] Carry(string step) =>
    [
        ("step", step),
        ("word_id", _wordId.ToString("D")),
        ("client_event_id", _eventId.ToString("D")),
        ("ms", _ms.ToString(CultureInfo.InvariantCulture)),
        ("prompt", _prompt),
        ("new", _isNew ? "1" : "0"),
        ("n", _n.ToString(CultureInfo.InvariantCulture)),
        ("total", _total.ToString(CultureInfo.InvariantCulture)),
    ];

    private IComponent Front() => new El(Tag.Div,
        new El(Tag.Div, new Badge(_isNew ? "learn.new" : "learn.review", _isNew ? "accent" : "")).Class("cluster"),
        new El(Tag.Div, new Text(_prompt))).Class("stack s");

    private static IComponent KeysHint(string key) => new El(Tag.P, new T(key)).Class("muted center").Flag(Attr.Hidden).Set(Attr.Data("learn-keys"), "");

    public override void Define(PageBody page)
    {
        page.Title("learn.title").Layout("learn stack");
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
        var fields = new List<IComponent>(Carry("check").Select(f => new HiddenField(f.Name, f.Value)));
        if (_options.Count > 0)
        {
            var choices = new IComponent[_options.Count];
            for (var i = 0; i < choices.Length; i++)
                choices[i] = new El(Tag.Button, new Text(_options[i])).Class("btn").Set(Attr.Data("choice"), "").Set(Attr.Type, "submit").Set(Attr.NameOf, "given").Set(Attr.Value, _options[i]);
            fields.Add(new Muted("learn.ask"));
            fields.Add(new El(Tag.Div, choices).Class("stack s"));
            fields.Add(KeysHint("learn.keys_choose"));
        }
        else
        {
            fields.Add(new FormControl("given", "learn.ask", Form, maxLength: CheckAnswerInput.MaxGiven).Raw().Hints("off").Autofocus());
            fields.Add(new Button("learn.check") { IconName = Ic.Check });
        }
        page.Add(new Base.Ui.LearnCard(Front()));
        page.Add(new Form("/learn", [.. fields]) { Id = "learn-q" });
    }

    private void DefineResult(PageBody page)
    {
        var r = _result!;
        var back = new List<IComponent> { new Notice(r.Correct ? NoticeKind.Ok : NoticeKind.Danger, new T(r.Correct ? "learn.right" : "learn.wrong")) };
        if (!r.Correct && _given.Length > 0) back.Add(new Muted(new Say("learn.you_said", ("given", _given))));
        back.Add(new Muted("learn.answer_is"));
        back.Add(new El(Tag.Div, new El(Tag.B, new Text(r.PrimaryAnswer)), new Speaker(r.PrimaryAnswer, _voice)).Class("line"));
        if (r.TypoHint is { Length: > 0 } hint && !r.Correct) back.Add(new Muted(new Say("learn.typo", ("hint", hint))));
        RateButtons? buttons = null;
        if (r.Correct)
        {
            back.Add(new Muted("learn.how"));
            // the given answer travels with the rating: the service checks it again
            buttons = new RateButtons("/learn", new RateChoice(Rating.Hard, _hard), new RateChoice(Rating.Good, _good), new RateChoice(Rating.Easy, _easy))
            {
                Id = "learn-r",
                Fields = [.. Carry("rate"), ("given", _given)],
            };
        }
        else
        {
            var (k, n) = IntervalText.Of(_again);
            back.Add(new El(Tag.P, new T("learn.again_due"), new Text(" "), new Say(k, ("n", n.ToString(CultureInfo.InvariantCulture)))).Class("muted"));
            back.Add(new El(Tag.P, new LinkButton("/learn", "learn.next", ButtonKind.Primary) { IconName = Ic.Right }));
        }
        page.Add(new Base.Ui.LearnCard(Front()) { Back = new El(Tag.Div, [.. back]).Class("stack s"), Revealed = true, Rate = buttons });
        if (buttons is not null) page.Add(KeysHint("learn.keys_rate"));
    }
}
