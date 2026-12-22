using System.ComponentModel;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.SettleUp;

namespace FinanceTracker.Ai.Tools.SettleUp;

/// <summary>
/// Tools for what's owed between the user and the people in their household, from payments they split with them.
/// </summary>
/// <param name="settleUpService">Reads what's owed, the same as the Settle up page.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class SettleUpTools(ISettleUpService settleUpService, PageLinks pageLinks)
{
    /// <summary>
    /// The most recent entries given for each person.
    /// </summary>
    public const int MostEntries = 10;

    /// <summary>
    /// What's owed between the user and each person in their household.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>Each person's balance and what happened lately.</returns>
    [AiTool("get_settle_up")]
    [Description("Lists what's owed between the user and each person in their household, from the parts of " +
        "payments the user split with them, less what's been paid back. A positive theyOweYou means that person " +
        "owes the user, negative means the user owes them. Joint account spending isn't counted. Use it for " +
        "questions like who owes whom in the household, or how much the user owes their partner.")]
    public async Task<SettleUpSummary> GetSettleUpAsync(CancellationToken cancellationToken = default)
    {
        List<SettleUpPerson> people =
            await settleUpService.GetPeopleAsync(cancellationToken).ToListAsync(cancellationToken);

        List<SettleUpPersonFound> found = people
            .Select(static x => new SettleUpPersonFound(x.Name, x.Balance, x.IsLinked, x.Offers.Count,
                x.Entries.Take(MostEntries).Select(static y => Entry(y)).ToList()))
            .ToList();

        return new SettleUpSummary(found, pageLinks.For(ToolLinks.SettleUp)) { Note = Note(people) };
    }

    /// <summary>
    /// An entry as the tool gives it.
    /// </summary>
    /// <param name="entry">The entry.</param>
    private static SettleUpEntryFound Entry(SettleUpEntry entry)
    {
        string what = entry.Kind switch
        {
            SettleUpEntryKind.YouShared => "you shared a payment, they owe their part",
            SettleUpEntryKind.TheyShared => "they shared a payment, you owe your part",
            SettleUpEntryKind.TheyPaid => "they paid you",
            _ => "you paid them"
        };

        return new SettleUpEntryFound(what, entry.Amount, entry.On, entry.Description, entry.Note);
    }

    /// <summary>
    /// Says when there's no one to settle up with.
    /// </summary>
    /// <param name="people">Everyone the user settles up with.</param>
    private static string? Note(List<SettleUpPerson> people)
    {
        if (people.Count == 0)
        {
            return "The user has no one to settle up with in FinTrack. Say they can add people on the Household " +
                   "page, then split a payment on the Transactions page and give part of it to one of them.";
        }

        return null;
    }
}
