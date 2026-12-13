using System.Reflection;
using System.Text.Json;

namespace Kata.Logic.Lessons;

/// <summary>The lessons of the app: the JSON files of <c>content/lessons/</c>, embedded in the app like the starter words, read once. A file that does not parse stops the first use with its name.</summary>
public static class LessonLibrary
{
    private const string Prefix = "content/lessons/";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Lazy<IReadOnlyList<Lesson>> All = new(Load);

    /// <summary>The lessons in the order of their files' names; the order a person sees comes from <see cref="Order"/>.</summary>
    public static IReadOnlyList<Lesson> Lessons => All.Value;

    /// <summary>The order of the tiles: the sound first, then the numbers, then the greetings.</summary>
    public static readonly string[] Order = ["aussprache", "zahlen", "begruessung"];

    public static Lesson? Find(string? slug) => Lessons.FirstOrDefault(l => l.Slug == slug);

    public static Lesson Parse(string json, string name)
    {
        try { return JsonSerializer.Deserialize<Lesson>(json, Json) ?? throw new InvalidDataException("empty"); }
        catch (Exception e) when (e is JsonException or InvalidDataException) { throw new InvalidDataException($"The lesson file {name} is wrong: {e.Message}", e); }
    }

    private static IReadOnlyList<Lesson> Load()
    {
        var assembly = typeof(LessonLibrary).Assembly;
        var lessons = new List<Lesson>();
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            lessons.Add(Parse(reader.ReadToEnd(), name));
        }
        return [.. lessons.OrderBy(l => Array.IndexOf(Order, l.Slug) is var i and >= 0 ? i : int.MaxValue)];
    }
}
