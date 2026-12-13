using Base.Ui;

namespace Kata.Words;

// stopgap until base has a speech part (C-14, CODE-07): a small script that speaks a text with the browser's speech synthesis in a given language, and says so quietly when the device has no such voice.
// The base chief is told (PLAN.md, "What base or JulOS lacks"); when the base has the part, this folder goes and the pages switch to it.

/// <summary>
/// The speaker button of a word: a round quiet button that speaks the Indonesian text with the voice of the device (<c>speechSynthesis</c>, language <c>id-ID</c>). It is written hidden and shown by the script
/// only where the browser can speak, so without script (PAGE-01) a row has no button that does nothing. Write the <see cref="SpeakHint"/> once on the page: it says what the person needs when there is no Indonesian voice.
/// </summary>
public static class SpeakButton
{
    private static readonly Attr DataSpeak = Attr.Data("speak"), DataLang = Attr.Data("lang");

    public static void Write(ref Html h, string text)
    {
        h.Use("p/Speak.js"); h.Use("p/Speak.css");
        h.Open(Tag.Button); h.Class("btn"u8); h.Class("sm"u8); h.Class("quiet"u8); h.Class("icon-only"u8); h.Class("speak"u8);
        h.Set(Attr.Type, "button"); h.Set(Attr.Hidden, "hidden"); h.Set(DataSpeak, text); h.Set(DataLang, "id-ID");
        h.AttrT(Attr.AriaLabel, "speak.label"); h.AttrT(Attr.Title, "speak.label");
        h.Open(Tag.Svg); h.Class("icon"u8); h.Set(Attr.Viewbox, "0 0 24 24"); h.Set(Attr.Fill, "currentColor"); h.Set(Attr.AriaHidden, "true"); h.Set(Attr.Focusable, "false");
        h.Open(Tag.Path); h.Set(Attr.D, "M3 9v6h4l5 4V5L7 9H3zm13.5 3a4.5 4.5 0 0 0-2.5-4.03v8.05A4.47 4.47 0 0 0 16.5 12zM14 3.23v2.06c2.89.86 5 3.54 5 6.71s-2.11 5.85-5 6.71v2.06c4.01-.91 7-4.49 7-8.77s-2.99-7.86-7-8.77z");
        h.Close(Tag.Path);
        h.Close(Tag.Svg);
        h.Close(Tag.Button);
    }
}

/// <summary>The quiet line that the script shows when a speaker button is pressed on a device without an Indonesian voice. Hidden until then; a live region, so a screen reader reads it.</summary>
public sealed class SpeakHint : IComponent
{
    public void Write(ref Html h)
    {
        h.Open(Tag.P); h.Class("speak-hint"u8); h.Class("muted"u8); h.Set(Attr.Hidden, "hidden"); h.Set(Attr.Role, "status"); h.Set(Attr.Data("speak-hint"), "");
        h.T("speak.no_voice");
        h.Close(Tag.P);
    }
}
