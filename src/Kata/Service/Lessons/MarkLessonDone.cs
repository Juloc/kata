using Base.Core;
using Base.Service;
using Kata.Logic.Lessons;

namespace Kata.Lessons;

/// <summary>Marks a lesson as done for the caller, and only the caller. Marking again changes nothing (one row per person and lesson). Permission: the one of reading the words, as every person who learns holds it.</summary>
[NoTool("a lesson is finished by walking its last step on the page")]
public sealed class MarkLessonDone : Service<MarkLesson, None>
{
    public override ServiceInfo Info => new(Op.Write, "words.read");

    protected override Error? Validate(MarkLesson input) => LessonLibrary.Find(input.Slug) is null ? Error.Invalid("lesson_unknown", "No such lesson.") : null;

    protected override async ValueTask<Result<None>> Run(Call<MarkLesson> c)
    {
        await c.Tx.ExecAsync("insert into lesson_done (user_id, slug) values ($1, $2) on conflict (user_id, slug) do nothing", c.Ct, c.UserId, c.In.Slug);
        return new None();
    }
}
