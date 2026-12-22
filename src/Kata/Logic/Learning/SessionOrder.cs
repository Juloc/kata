// Stopgap: learning module, to be handed to base when piano needs it.
using Base.Core;

namespace Kata.Logic.Learning;

/// <summary>A card as the session sees it. IsProblem comes from the problem-word rules (leech from 6 lapses, see <see cref="SessionOrder.LeechLapses"/>).</summary>
public sealed record SessionCard(string Id, CardState State, bool IsProblem = false);

/// <summary>The order of a session: cards that are due now (the oldest due time first), then problem words not seen today, then new words up to the limit.</summary>
public static class SessionOrder
{
    public const int DefaultNewLimit = 10;
    public const int LeechLapses = 6;

    public static IReadOnlyList<SessionCard> Plan(IEnumerable<SessionCard> cards, DateTimeOffset now, DateTimeOffset dayStart, int newLimit = DefaultNewLimit, int? maxCards = null)
    {
        var all = cards.ToArray();
        var result = new List<SessionCard>();
        var seen = new HashSet<string>();

        void Add(IEnumerable<SessionCard> source)
        {
            foreach (var card in source)
                if (seen.Add(card.Id)) result.Add(card);
        }

        // due now: the due time has passed (not "by the end of the day"), the one waiting longest first
        Add(all.Where(c => !c.State.IsNew && c.State.Due <= now).OrderBy(c => c.State.Due).ThenBy(c => c.Id, StringComparer.Ordinal));
        // problem words, worst first; one that was reviewed today has had its turn and stays out until tomorrow (else it would come back for ever)
        Add(all.Where(c => !c.State.IsNew && c.IsProblem && (c.State.LastReviewed is null || c.State.LastReviewed < dayStart)).OrderByDescending(c => c.State.Lapses).ThenByDescending(c => c.State.Difficulty).ThenBy(c => c.Id, StringComparer.Ordinal));
        // new words, in the given order, up to the limit
        Add(all.Where(c => c.State.IsNew).Take(Math.Max(0, newLimit)));

        return maxCards is { } max ? result.Take(Math.Max(0, max)).ToList() : result;
    }
}
