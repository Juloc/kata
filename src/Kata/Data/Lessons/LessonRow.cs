using System.Text.Json.Serialization;

namespace Kata.Lessons;

/// <summary>A lesson for a tile: its address name, the key of its title (for a page only, not in JSON), its minutes and whether this person has finished it. <paramref name="DoneId"/> is the id of that mark (what <c>unmark_lesson</c> takes).</summary>
public sealed record LessonRow(string Slug, [property: JsonIgnore] string TitleKey, int Minutes, bool Done, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] Guid DoneId = default);

/// <summary>What marking answers: <paramref name="Id"/> is the mark that was made, none when the lesson was marked already.</summary>
public sealed record LessonMark([property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] Guid Id = default);

/// <summary>The lesson to mark as done. It names no person: the service takes the caller (DATA-03), so nobody can mark for another.</summary>
public sealed record MarkLesson(string Slug);
