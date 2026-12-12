using Base.Core;
using Base.Service;
using Base.Ui;
using Base.Web;
using Base.Web.Pages;
using Base.Web.Settings;

namespace Kata.Home;

/// <summary>
/// The settings of Kata: the base's areas (look, account, devices, installation) and the person's own switch for the AI (<see cref="AiCard"/>, which posts to the base's address and leads back here).
/// Kata has no setting of its own yet (new words per day and the daily goal come with the learning step). Any signed-in person may change their own settings, whatever the role.
/// </summary>
[Page("/settings", Permissions.Session, MaxBody = 4096)]
public sealed class SettingsPage(ReadAiState readAi) : Page
{
    private AiState _ai = new(false, false, 0, 0);

    public override async ValueTask Load(PageContext c)
    {
        var ai = await c.Run(readAi, default);
        if (!ai.Ok) { c.Fail(ai.Error!); return; }
        _ai = ai.Value;
    }

    public override void Define(PageBody page)
    {
        page.Title("settings.title").Layout("narrow stack");
        // a phone has no side menu: the areas (the look, the account, the AI, the installation) are a list first (decision 422)
        page.Add(new SettingsAreas());
        page.Add(new AiCard(Form, _ai, "/settings"));
    }
}
