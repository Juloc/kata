using Base.Ui;

namespace Kata.Home;

/// <summary>The places that come with the next steps of building (PLAN.md, slices 3 and 4): each says so with the base's empty state. They read nothing.</summary>
internal static class Coming
{
    public static void Fill(PageBody page, string titleKey, string icon)
    {
        page.Title(titleKey);
        page.Add(new EmptyState(icon, titleKey, "coming.text"));
    }
}

/// <summary>Lernen: the session comes with the learning step.</summary>
[Page("/learn", "words.read")]
public sealed class LearnPage : Page
{
    public override ValueTask Load(PageContext c) => ValueTask.CompletedTask;
    public override void Define(PageBody page) => Coming.Fill(page, "nav.learn", Ic.Book);
}

/// <summary>Fortschritt: the statistics come after the learning step.</summary>
[Page("/progress", "words.read")]
public sealed class ProgressPage : Page
{
    public override ValueTask Load(PageContext c) => ValueTask.CompletedTask;
    public override void Define(PageBody page) => Coming.Fill(page, "nav.progress", Ic.Activity);
}
