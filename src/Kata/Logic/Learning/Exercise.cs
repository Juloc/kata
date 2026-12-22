// Stopgap: learning module, to be handed to base when piano needs it.
using Base.Core;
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

    /// <summary>The mark of a word for one person: <c>new</c> (never answered), <c>problem</c> (a leech, <see cref="SessionOrder.LeechLapses"/>), <c>learning</c> (still chosen from four, <see cref="IsChoice"/>), else <c>strong</c>.</summary>
    public static string StrengthOf(int reps, double stability, int lapses) =>
        reps == 0 ? "new" : lapses >= SessionOrder.LeechLapses ? "problem" : IsChoice(new CardState(stability, 5, default, lapses, reps)) ? "learning" : "strong";

    /// <summary>
    /// The exercise of the word. A choice has the right answer and three distractors, from the same topic first, then the same part of speech, then any, and never an answer that counts for the word or a word with the same German.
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

    /// <summary>
    /// Whether the word can be asked at all: its typed exercise is safe. A word that is the same in both languages (hotel, bus) is not: the answer stands in the prompt.
    /// Such a word never gets a place in a session, and a pool word of the same kind is no use as a distractor either.
    /// </summary>
    public static bool IsUsable(WordWithAnswers w) => ExerciseSafety.Validate(Build(w, ResponseMode.Typed, [])).IsSafe;

    private static ExerciseTask Build(WordWithAnswers w, ResponseMode mode, IReadOnlyList<ExerciseOption> options) =>
        new(ExerciseKind.WordTranslation, mode, "de", "id", w.German, w.Primary, w.Accepted, options);

    /// <summary>Three texts that are wrong for this word, or fewer when the pool has not enough.</summary>
    public static IReadOnlyList<string> Distractors(WordWithAnswers w, IReadOnlyList<WordWithAnswers> pool, Random rnd)
    {
        var accepted = w.Accepted.Append(w.Primary).Select(ExerciseSafety.Normalize).ToHashSet(StringComparer.Ordinal);
        // a pool word with the same German as this word (morgen: pagi and besok) is a right answer too
        var german = ExerciseSafety.Normalize(w.German);
        var usable = pool.Where(p => p.Id != w.Id && !string.IsNullOrWhiteSpace(p.Primary)
            && ExerciseSafety.Normalize(p.German) != german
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
