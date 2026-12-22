using System.Text.Json.Serialization;

namespace Kata.Lessons;

/// <summary>A lesson for a tile: its address name, the key of its title (for a page only, not in JSON), its minutes and whether this person has finished it.</summary>
public sealed record LessonRow(string Slug, [property: JsonIgnore] string TitleKey, int Minutes, bool Done);

/// <summary>The lesson to mark as done. It names no person: the service takes the caller (DATA-03), so nobody can mark for another.</summary>
public sealed record MarkLesson(string Slug);
