using Base.Core;
using Base.Service;
using Kata.Logic.Learning;

namespace Kata.Learning;

/// <summary>
/// Takes back one answer of the person (the id of the review): the card of the word is as it was before it, and the review is gone, so today's numbers are as before too. Only the newest answer of a word can be taken back
/// (<see cref="ReviewWrite.NotNewest"/>); after that the one before it is the newest. The id of somebody else's review is "not found" (DATA-03).
/// </summary>
[Tool]
public sealed class UndoReview : Service<Guid, None>
{
    public override ServiceInfo Info => new(Op.Write, "learn.write");

    protected override async ValueTask<Result<None>> Run(Call<Guid> c) =>
        await ReviewWrite.Undo(c.Tx, c.UserId, c.In, c.Ct) is { } refused ? refused : new None();
}
