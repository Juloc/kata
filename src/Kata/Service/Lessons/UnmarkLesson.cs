using Base.Core;
using Base.Service;

namespace Kata.Lessons;

/// <summary>Takes back the mark of a finished lesson, by the id of the mark. The id of somebody else's mark is "not found" (DATA-03), as is a mark that was taken back already.</summary>
[Tool]
public sealed class UnmarkLesson : Service<Guid, None>
{
    public override ServiceInfo Info => new(Op.Write, "learn.write");

    protected override async ValueTask<Result<None>> Run(Call<Guid> c) =>
        await c.Tx.ExecAsync("delete from lesson_done where id = $1 and user_id = $2", c.Ct, c.In, c.UserId) == 1 ? new None() : Error.NotFound();
}
