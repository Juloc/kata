using Base.Core;
using Base.Service;
using Base.Ui;
using Base.Web;
using Base.Web.Pages;
using Base.Web.Settings;
using Kata.Learning;
using System.Globalization;

namespace Kata.Home;

/// <summary>
/// The settings of Kata: the base's areas (look, account, devices, installation) and the person's own switch for the AI (<see cref="AiCard"/>, which posts to the base's address and leads back here).
/// The learner card (new words per day, goal, voice) is shown to whoever may learn (<c>learn.write</c>). Any signed-in person may change their own settings, whatever the role.
/// </summary>
[Page("/settings", Permissions.Session, MaxBody = 4096)]
public sealed class SettingsPage(ReadAiState readAi, ReadLearnerSettings readLearner, SaveLearnerSettings saveLearner) : Page
{
    private AiState _ai = new(false, false, 0, 0);
    private LearnerSettings _learner = new();
    private bool _mayLearn;

    public override async ValueTask Load(PageContext c)
    {
        var ai = await c.Run(readAi, default);
        if (!ai.Ok) { c.Fail(ai.Error!); return; }
        _ai = ai.Value;
        _mayLearn = c.Allows("learn.write");
        if (!_mayLearn) return;
        var learner = await c.Run(readLearner, default);
        if (!learner.Ok) { c.Fail(learner.Error!); return; }
        _learner = learner.Value;
    }

    public override async ValueTask<PageResult> Post(PageContext c, FormData form)
    {
        // an unreadable number becomes one the rules refuse, so its field is named with the others (FORM-02)
        var perDay = int.TryParse(form.Get("new_per_day").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var a) ? a : 0;
        var goal = int.TryParse(form.Get("goal_minutes").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var b) ? b : 0;
        var rate = double.TryParse(form.Get("voice_rate").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var r) ? r : double.NaN;
        var saved = await c.Run(saveLearner, new LearnerSettings(perDay, goal, form.Get("voice") == "1", rate));
        return saved.Ok ? PageResult.Redirect("/settings", "settings.saved") : PageResult.From(saved.Error!);
    }

    public override void Define(PageBody page)
    {
        page.Title("settings.title").Layout("narrow stack");
        // a phone has no side menu: the areas (the look, the account, the AI, the installation) are a list first (decision 422)
        page.Add(new SettingsAreas());
        page.Add(new AiCard(Form, _ai, "/settings"));
        if (_mayLearn) page.Add(LearnerCard());
    }

    private Card LearnerCard() => new("learner.title",
        new Muted("learner.intro"),
        new Form("/settings",
            new FormControl("new_per_day", "learner.new_per_day", Form, ControlKind.Number, start: _learner.NewPerDay.ToString(CultureInfo.InvariantCulture)).Hint("learner.new_per_day_hint").Range("1", "30").Hints(inputmode: "numeric"),
            new FormControl("goal_minutes", "learner.goal", Form, ControlKind.Number, start: _learner.GoalMinutes.ToString(CultureInfo.InvariantCulture)).Hint("learner.goal_hint").Range("1", "60").Hints(inputmode: "numeric"),
            new FormSwitch("voice", "learner.voice", Form, _learner.Voice, "learner.voice_hint"),
            new FormControl("voice_rate", "learner.voice_rate", Form, ControlKind.Text, start: _learner.VoiceRate.ToString("0.##", CultureInfo.InvariantCulture)).Hint("learner.voice_rate_hint").Hints(inputmode: "decimal"),
            new El(Tag.Div, new Button("common.save") { IconName = Ic.Check }).Class("form-actions")) { Id = "learner" });
}
