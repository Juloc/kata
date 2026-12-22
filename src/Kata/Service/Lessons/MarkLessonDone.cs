using Base.Core;
using Base.Service;
using Kata.Logic.Lessons;

namespace Kata.Lessons;

/// <summary>
/// Marks a lesson as done for the caller, and only the caller. Marking again changes nothing (one row per person and lesson) and answers without an id, so the undo can never take away a mark that was there before.
/// Permission: learn.write (the right to learn, held by the member role).
/// </summary>
[Tool]
public sealed class MarkLessonDone : Service<MarkLesson, LessonMark>
{
    public override ServiceInfo Info => new(Op.Write, "learn.write") { Undo = typeof(UnmarkLesson) };

    protected override Error? Validate(MarkLesson input) => LessonLibrary.Find(input.Slug) is null ? Error.Invalid("lesson_unknown", "No such lesson.") : null;

    protected override async ValueTask<Result<LessonMark>> Run(Call<MarkLesson> c)
    {
        var made = await c.Tx.QueryAsync("insert into lesson_done (user_id, slug) values ($1, $2) on conflict (user_id, slug) do nothing returning id", r => r.GetGuid(0), c.Ct, c.UserId, c.In.Slug);
        return new LessonMark(made.Count == 1 ? made[0] : default);
    }
}
