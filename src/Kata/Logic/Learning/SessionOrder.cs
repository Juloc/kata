// Stopgap: learning module, to be handed to base when piano needs it.
namespace Kata.Logic.Learning;

/// <summary>A card as the session sees it. IsProblem comes from the problem-word rules (leech from 6 lapses, see <see cref="SessionOrder.LeechLapses"/>).</summary>
public sealed record SessionCard(string Id, CardState State, bool IsProblem = false);

/// <summary>The order of a session: overdue first, then due today, then problem words, then new words up to the limit.</summary>
public static class SessionOrder
{
    public const int DefaultNewLimit = 10;
    public const int LeechLapses = 6;

    public static IReadOnlyList<SessionCard> Plan(IEnumerable<SessionCard> cards, DateTimeOffset now, int newLimit = DefaultNewLimit, int? maxCards = null)
    {
        var all = cards.ToArray();
        var result = new List<SessionCard>();
        var seen = new HashSet<string>();

        void Add(IEnumerable<SessionCard> source)
        {
            foreach (var card in source)
                if (seen.Add(card.Id)) result.Add(card);
        }

        // more than one day overdue
        Add(all.Where(c => !c.State.IsNew && c.State.Due < now.AddDays(-1)).OrderBy(c => c.State.Due).ThenBy(c => c.Id, StringComparer.Ordinal));
        // due today
        Add(all.Where(c => !c.State.IsNew && c.State.Due <= now).OrderBy(c => c.State.Due).ThenBy(c => c.Id, StringComparer.Ordinal));
        // problem words, worst first
        Add(all.Where(c => !c.State.IsNew && c.IsProblem).OrderByDescending(c => c.State.Lapses).ThenByDescending(c => c.State.Difficulty).ThenBy(c => c.Id, StringComparer.Ordinal));
        // new words, in the given order, up to the limit
        Add(all.Where(c => c.State.IsNew).Take(Math.Max(0, newLimit)));

        return maxCards is { } max ? result.Take(Math.Max(0, max)).ToList() : result;
    }
}
