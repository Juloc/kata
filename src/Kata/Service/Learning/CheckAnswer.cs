using Base.Core;
using Base.Service;
using Kata.Logic.Learning;

namespace Kata.Learning;

/// <summary>
/// Checks the answer of the person to the card of a word. A wrong answer is rated Again at once (the review is written; the same <c>ClientEventId</c> again changes nothing; a word that is not due and not a new word within today's limit is a Conflict, <see cref="ReviewWrite.NotDue"/>; for another word it is a Conflict, <see cref="ReviewWrite.EventOfOtherWord"/>); a right answer writes nothing yet,
/// the person rates it with <see cref="RateCard"/>. The answer is shown here for the first time, after the person has answered. A written review is named in the answer, for <see cref="UndoReview"/>.
/// </summary>
[Tool(Main = true)]
public sealed class CheckAnswer(Zones zones, TimeProvider clock) : Service<CheckAnswerInput, CheckResult>
{
    public override ServiceInfo Info => new(Op.Write, "learn.write") { Undo = typeof(UndoReview) };

    protected override Error? Validate(CheckAnswerInput input) => input.Check();

    protected override async ValueTask<Result<CheckResult>> Run(Call<CheckAnswerInput> c)
    {
        var word = (await c.Tx.QueryAsync(LearnSql.OneWord, LearnSql.Word, c.Ct, c.In.WordId)).FirstOrDefault();
        if (word is null) return Error.NotFound();
        var now = clock.GetUtcNow();
        var card = await ReviewWrite.LoadCard(c.Tx, c.UserId, word.Id, c.Ct);
        var state = ReviewWrite.StateOf(card, now);
        var check = AnswerCheck.Check(c.In.Given, word.Accepted);
        DateTimeOffset? againDue = null;
        Guid review = default;
        if (!check.Accepted)
        {
            var written = await ReviewWrite.Write(c.Tx, c.UserId, word, c.In.ClientEventId, Rating.Again, c.In.Given, false, c.In.Ms, now, LearnDay.Start(now, zones.For(c.Caller)), c.Ct);
            if (!written.Ok) return written.Error!;
            againDue = written.Value.Due;
            review = written.Value.Id;
        }
        return new CheckResult(check.Accepted, check.TypoHint, word.Primary,
            Fsrs.Review(state, Rating.Hard, now).Due, Fsrs.Review(state, Rating.Good, now).Due, Fsrs.Review(state, Rating.Easy, now).Due, !check.Accepted, againDue) { Id = review };
    }
}
