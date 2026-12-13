using Base.Core;
using Base.Service;
using Kata.Logic.Learning;

namespace Kata.Learning;

/// <summary>
/// Writes the review of a right answer with the rating of the person (Hard, Good or Easy) and the new state of the card, in one transaction. The answer is checked again here: one that is not right counts as
/// Again whatever was sent. The same <c>ClientEventId</c> again writes nothing and returns the stored rating and answer (its due time is the card's now); for another word it is a Conflict, <see cref="ReviewWrite.EventOfOtherWord"/>. A word that is not due and not a new word within today's limit is a Conflict, <see cref="ReviewWrite.NotDue"/>.
/// </summary>
[NoTool("a session of learning is run by the pages of the app")]
public sealed class RateCard(Zones zones, TimeProvider clock) : Service<RateCardInput, ReviewOutcome>
{
    public override ServiceInfo Info => new(Op.Write, "learn.write");

    protected override Error? Validate(RateCardInput input) => input.Check();

    protected override async ValueTask<Result<ReviewOutcome>> Run(Call<RateCardInput> c)
    {
        var word = (await c.Tx.QueryAsync(LearnSql.OneWord, LearnSql.Word, c.Ct, c.In.WordId)).FirstOrDefault();
        if (word is null) return Error.NotFound();
        var now = clock.GetUtcNow();
        var correct = AnswerCheck.Check(c.In.Given, word.Accepted).Accepted;
        return await ReviewWrite.Write(c.Tx, c.UserId, word, c.In.ClientEventId, correct ? c.In.Rating : Rating.Again, c.In.Given, correct, c.In.Ms, now, LearnDay.Start(now, zones.For(c.Caller)), c.Ct);
    }
}
