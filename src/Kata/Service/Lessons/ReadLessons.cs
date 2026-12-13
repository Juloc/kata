using Base.Core;
using Base.Service;
using Kata.Logic.Lessons;

namespace Kata.Lessons;

/// <summary>The three lessons in their order, each with whether the caller has finished it (for the tiles on Heute and the lesson page).</summary>
[NoTool("the tiles of the lessons are shown on a page of the app")]
public sealed class ReadLessons : Service<None, IReadOnlyList<LessonRow>>
{
    public override ServiceInfo Info => new(Op.Read, "words.read");

    protected override async ValueTask<Result<IReadOnlyList<LessonRow>>> Run(Call<None> c)
    {
        var done = (await c.Sql.QueryAsync("select slug from lesson_done where user_id = $1", r => r.GetString(0), c.Ct, c.UserId)).ToHashSet();
        return LessonLibrary.Lessons.Select(l => new LessonRow(l.Slug, l.TitleKey, l.Minutes, done.Contains(l.Slug))).ToArray();
    }
}
