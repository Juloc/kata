using Base.Core;
using Base.Service;
using Kata.Logic.Lessons;

namespace Kata.Lessons;

/// <summary>The three lessons in their order, each with whether the caller has finished it (for the tiles on Heute and the lesson page).</summary>
[Tool]
public sealed class ListLessons : Service<None, IReadOnlyList<LessonRow>>
{
    public override ServiceInfo Info => new(Op.Read, "words.read");

    protected override async ValueTask<Result<IReadOnlyList<LessonRow>>> Run(Call<None> c)
    {
        var done = (await c.Sql.QueryAsync("select slug, id from lesson_done where user_id = $1", r => (Slug: r.GetString(0), Id: r.GetGuid(1)), c.Ct, c.UserId)).ToDictionary(x => x.Slug, x => x.Id);
        return LessonLibrary.Lessons.Select(l => new LessonRow(l.Slug, l.TitleKey, l.Minutes, done.ContainsKey(l.Slug), done.GetValueOrDefault(l.Slug))).ToArray();
    }
}
