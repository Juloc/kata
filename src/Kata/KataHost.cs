using Base.Accounts;
using Base.Data;
using Base.Core;
using Base.Service;
using Base.Ui;
using Base.Web;
using Base.Web.Settings;

namespace Kata;

/// <summary>
/// Kata's own part of an app on 1.0: its definition (id, name, roles with their permissions, migrations) and the four calls of the base. Everything else (the data sources,
/// the accounts, the door, the guard, the headers, the texts and files) is the base's.
/// </summary>
public static class KataHost
{
    public const string AppIdValue = "kata";

    public static MigrationSet Migrations => MigrationSet.FromAssembly(typeof(KataHost).Assembly, "kata");

    /// <summary>The app's definition. The roles and their permissions are the one table of SEC-03; the role "admin" holds every permission and names none.</summary>
    public static BaseAppOptions Options => new(AppIdValue, "Kata", typeof(KataHost).Assembly)
    {
        Migrations = [Migrations],
        Description = new Localized("Learn Indonesian from German, a few minutes a day.", "Indonesisch aus dem Deutschen lernen, ein paar Minuten am Tag."),
        Icon = "book",
        // the widget "Heute dran" for the desk and a phone's home (SHELL-04): a part of the app at /widgets/today (Pages/Home/TodayWidget.cs)
        Widgets = [new("today", new Localized("Due today", "Heute dran"), [WidgetSize.Small, WidgetSize.Wide], Kata.Home.TodayWidget.Address, "words.read")],
        // the menu: the four places of Kata, and the settings at the foot (and in the person menu)
        Places =
        [
            new("/", "nav.today", "calendar", "words.read"),
            new("/learn", "nav.learn", "book", "words.read"),
            new("/words", "nav.words", "list", "words.read"),
            new("/progress", "nav.progress", "activity", "words.read"),
            new("/settings", "settings.title", "sliders", Permissions.Session, Foot: true),
        ],
        Roles =
        [
            new(Roles.Admin, new Localized("Administrator", "Administration")),
            new("member", new Localized("Member", "Mitglied"), ["words.read", "learn.write"]),
            new("viewer", new Localized("Viewer", "Leser"), ["words.read"]),
        ],
    };

    /// <summary>
    /// Makes the app. The connection string comes from the setting BASE_DB. <paramref name="configure"/> lets a test change the host (for example the test server); <paramref name="options"/> lets it
    /// change the app's definition (a place of the menu that only some roles may open).
    /// </summary>
    public static WebApplication Build(string[] args, Action<WebApplicationBuilder>? configure = null, Func<BaseAppOptions, BaseAppOptions>? options = null)
    {
        var builder = WebApplication.CreateSlimBuilder(args);
        configure?.Invoke(builder);
        var definition = options is null ? Options : options(Options);
        builder.AddBase(definition);
        var app = builder.Build();
        app.UseBase();
        app.MapBase();
        return app;
    }

    /// <summary>Brings the schema up to date, writes the setup code to the log while there is no account, then starts.</summary>
    public static async Task StartAsync(WebApplication app)
    {
        await app.StartBaseAsync();
        // the starter words come in after the migrations (idempotent: a second start changes nothing)
        await Kata.Words.StarterImportAtStart.RunAsync(app.Services.GetRequiredService<Npgsql.NpgsqlDataSource>());
        await app.StartAsync();
    }
}

public static class KataProgram
{
    public static async Task Main(string[] args)
    {
        var app = KataHost.Build(args);
        await KataHost.StartAsync(app);
        await app.WaitForShutdownAsync();
    }
}
