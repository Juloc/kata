// Stopgap: learning module, to be handed to base when piano needs it.
using Kata.Learning;

namespace Kata.Logic.Learning;

/// <summary>An exercise for one word: what is shown (German) and what counts (the Indonesian answers), with the mode chosen from the card's memory.</summary>
public sealed record Exercise(Guid WordId, ExerciseTask Task)
{
    public ResponseMode Mode => Task.Mode;
}

/// <summary>Makes the exercise of a card. Pure: the random source is passed in.</summary>
public static class ExerciseMaker
{
    /// <summary>A card with fewer than 2 reps or a stability under 3 days is chosen from four; a stronger card is typed.</summary>
    public static bool IsChoice(CardState s) => s.Reps < 2 || s.Stability < 3;

    /// <summary>
    /// The exercise of the word. A choice has the right answer and three distractors, from the same topic first, then the same part of speech, then any, and never an answer that counts for the word.
    /// The result goes through <see cref="ExerciseSafety.Validate"/>; a choice that is not safe (or has too few distractors) becomes a typed exercise. Null when even the typed exercise
    /// is not safe (the answer stands in the prompt, as with a word that is the same in both languages): the caller leaves that card out.
    /// </summary>
    public static Exercise? For(WordWithAnswers w, CardState s, IReadOnlyList<WordWithAnswers> pool, Random rnd)
    {
        if (IsChoice(s) && Distractors(w, pool, rnd) is { Count: 3 } distractors)
        {
            var options = distractors.Append(w.Primary).OrderBy(_ => rnd.Next()).Select(t => new ExerciseOption(t)).ToArray();
            var choice = Build(w, ResponseMode.MultipleChoice, options);
            if (ExerciseSafety.Validate(choice).IsSafe) return new Exercise(w.Id, choice);
        }
        var typed = Build(w, ResponseMode.Typed, []);
        return ExerciseSafety.Validate(typed).IsSafe ? new Exercise(w.Id, typed) : null;
    }

    private static ExerciseTask Build(WordWithAnswers w, ResponseMode mode, IReadOnlyList<ExerciseOption> options) =>
        new(ExerciseKind.WordTranslation, mode, "de", "id", w.German, w.Primary, w.Accepted, options);

    /// <summary>Three texts that are wrong for this word, or fewer when the pool has not enough.</summary>
    public static IReadOnlyList<string> Distractors(WordWithAnswers w, IReadOnlyList<WordWithAnswers> pool, Random rnd)
    {
        var accepted = w.Accepted.Append(w.Primary).Select(ExerciseSafety.Normalize).ToHashSet(StringComparer.Ordinal);
        var usable = pool.Where(p => p.Id != w.Id && !string.IsNullOrWhiteSpace(p.Primary)
            && !accepted.Contains(ExerciseSafety.Normalize(p.Primary))
            && !p.Accepted.Any(a => accepted.Contains(ExerciseSafety.Normalize(a)))).ToList();
        var ordered = usable.Where(p => w.Topic is not null && p.Topic == w.Topic).OrderBy(_ => rnd.Next())
            .Concat(usable.Where(p => !(w.Topic is not null && p.Topic == w.Topic) && p.PartOfSpeech == w.PartOfSpeech).OrderBy(_ => rnd.Next()))
            .Concat(usable.Where(p => !(w.Topic is not null && p.Topic == w.Topic) && p.PartOfSpeech != w.PartOfSpeech).OrderBy(_ => rnd.Next()));
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in ordered)
        {
            if (seen.Add(ExerciseSafety.Normalize(p.Primary))) result.Add(p.Primary);
            if (result.Count == 3) break;
        }
        return result;
    }
}
