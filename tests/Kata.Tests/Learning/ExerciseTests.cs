using Kata.Learning;
using Base.Core;
using Kata.Logic.Learning;

namespace Kata.Tests.Learning;

public class ExerciseTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 8, 0, 0, TimeSpan.Zero);

    private static WordWithAnswers W(string id, string indo, string de, string topic = "essen", string pos = "noun", params string[] alt) =>
        new(Guid.Parse(id), indo, de, topic, pos, indo, [indo, .. alt]);

    private static readonly WordWithAnswers Target = W("00000000-0000-0000-0000-000000000001", "makan", "essen", "essen", "verb", "makanan");

    private static readonly WordWithAnswers[] Pool =
    [
        Target,
        W("00000000-0000-0000-0000-000000000002", "minum", "trinken", "essen", "verb"),
        W("00000000-0000-0000-0000-000000000003", "masak", "kochen", "essen", "verb"),
        W("00000000-0000-0000-0000-000000000004", "nasi", "Reis", "essen", "noun"),
        W("00000000-0000-0000-0000-000000000005", "rumah", "Haus", "zuhause", "noun"),
        W("00000000-0000-0000-0000-000000000006", "makanan", "Nahrung", "essen", "noun"),   // an accepted answer of the target: never a distractor
    ];

    private static CardState Card(int reps, double stability) => new(stability, 5, Now, 0, reps);

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(1, 10, true)]
    [InlineData(5, 2.9, true)]
    [InlineData(2, 3, false)]
    [InlineData(8, 20, false)]
    public void Weak_and_new_cards_are_chosen_and_strong_cards_are_typed(int reps, double stability, bool choice)
    {
        var e = ExerciseMaker.For(Target, Card(reps, stability), Pool, new Random(1))!;
        Assert.Equal(choice ? ResponseMode.MultipleChoice : ResponseMode.Typed, e.Mode);
        Assert.Equal(choice ? 4 : 0, e.Task.Options.Count);
    }

    [Fact]
    public void A_choice_has_the_answer_and_never_an_accepted_answer_as_distractor()
    {
        for (var seed = 0; seed < 50; seed++)
        {
            var e = ExerciseMaker.For(Target, Card(0, 0), Pool, new Random(seed))!;
            var wrong = e.Task.Options.Select(o => o.Text).Where(t => t != "makan").ToArray();
            Assert.Equal(3, wrong.Length);
            Assert.Contains(e.Task.Options, o => o.Text == "makan");
            Assert.DoesNotContain(wrong, t => Target.Accepted.Contains(t));
            Assert.Equal(3, wrong.Distinct().Count());
        }
    }

    [Fact]
    public void Distractors_come_from_the_same_topic_first()
    {
        var pool = new[] { Target, Pool[1], Pool[2], Pool[3], Pool[4] };
        for (var seed = 0; seed < 20; seed++)
            Assert.DoesNotContain("rumah", ExerciseMaker.Distractors(Target, pool, new Random(seed)));
    }

    [Fact]
    public void Too_few_distractors_make_it_typed()
    {
        var e = ExerciseMaker.For(Target, Card(0, 0), [Target, Pool[1]], new Random(1))!;
        Assert.Equal(ResponseMode.Typed, e.Mode);
    }

    [Fact]
    public void A_word_whose_answer_is_in_its_prompt_has_no_exercise()
    {
        var same = new WordWithAnswers(Guid.NewGuid(), "radio", "radio", "essen", "noun", "radio", ["radio"]);
        Assert.Null(ExerciseMaker.For(same, Card(9, 30), Pool, new Random(1)));
    }

    [Fact]
    public void A_word_that_is_the_same_in_both_languages_cannot_be_asked()
    {
        Assert.False(ExerciseMaker.IsUsable(new WordWithAnswers(Guid.NewGuid(), "hotel", "Hotel", null, "noun", "hotel", ["hotel"])));
        Assert.True(ExerciseMaker.IsUsable(Target));
    }

    [Fact]
    public void A_pool_word_with_the_same_german_is_never_a_distractor()
    {
        var morgen = W("00000000-0000-0000-0000-000000000011", "pagi", "morgen", "zeit", "adverb");
        var pool = new[]
        {
            morgen,
            W("00000000-0000-0000-0000-000000000012", "besok", "Morgen", "zeit", "adverb"),     // the same German in another case
            W("00000000-0000-0000-0000-000000000013", "malam", "Nacht", "zeit", "adverb"),
            W("00000000-0000-0000-0000-000000000014", "siang", "Mittag", "zeit", "adverb"),
            W("00000000-0000-0000-0000-000000000015", "sore", "Abend", "zeit", "adverb"),
        };
        for (var seed = 0; seed < 30; seed++)
        {
            var d = ExerciseMaker.Distractors(morgen, pool, new Random(seed));
            Assert.DoesNotContain("besok", d);
            Assert.Equal(3, d.Count);
        }
    }

    [Fact]
    public void Distractors_come_from_the_same_part_of_speech_before_any_other()
    {
        var verbs = new[] { Target, Pool[1], Pool[2] };      // minum, masak: same topic
        var other = new[]
        {
            W("00000000-0000-0000-0000-000000000021", "lari", "rennen", "bewegung", "verb"),
            W("00000000-0000-0000-0000-000000000022", "meja", "Tisch", "moebel", "noun"),
        };
        var pool = verbs.Concat(other).ToArray();
        for (var seed = 0; seed < 20; seed++)
            Assert.Equal(["lari", "masak", "minum"], ExerciseMaker.Distractors(Target, pool, new Random(seed)).Order().ToArray());      // topic first, then the part of speech; the noun never
    }
}
