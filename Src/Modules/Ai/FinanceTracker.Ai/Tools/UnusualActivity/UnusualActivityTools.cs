using System.ComponentModel;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Infrastructure.Common.Accounts;
using FinanceTracker.Infrastructure.Common.UnusualActivity;

namespace FinanceTracker.Ai.Tools.UnusualActivity;

/// <summary>
/// Tools for payments worth a second look, found the same way as the unusual activity notifications.
/// </summary>
/// <param name="unusualActivityReader">Finds the payments.</param>
/// <param name="accountReader">Reads the accounts, for their names.</param>
/// <param name="filterCheck">Checks the accounts and banks asked for.</param>
/// <param name="timeProvider">The clock, whose time zone the days are in.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class UnusualActivityTools(IUnusualActivityReader unusualActivityReader, IAccountReader accountReader,
    IFilterCheck filterCheck, TimeProvider timeProvider, PageLinks pageLinks)
{
    /// <summary>
    /// The most days looked at in one call.
    /// </summary>
    private const int MostDays = 366;

    /// <summary>
    /// How many days it looks back when no first day is given.
    /// </summary>
    private const int DefaultDays = 90;

    /// <summary>
    /// Payments worth a second look over a period.
    /// </summary>
    /// <param name="from">The first day.</param>
    /// <param name="to">The last day.</param>
    /// <param name="accountIds">Only these accounts.</param>
    /// <param name="banks">Only accounts with these banks.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <returns>The payments, or a <see cref="ToolRefusal"/> for too many days, dates the wrong way round, or an
    /// account or bank the user doesn't have.</returns>
    [AiTool("get_unusual_activity")]
    [Description("Finds payments worth a second look over up to 366 days, newest first: a payment that may have " +
        "been charged twice (PossibleDuplicate), the bank charging a fee or interest (BankCharge), and a bill the " +
        "user ended charging again (EndedBillCharged). The same checks as FinTrack's notifications. Use it for " +
        "questions like whether anything odd has been charged, or what the bank has charged in fees.")]
    public async Task<object> GetUnusualActivityAsync(
        [Description("The first day, as yyyy-MM-dd. Leave out for 90 days before the last.")] DateOnly? from = null,
        [Description("The last day, as yyyy-MM-dd. Leave out for today.")] DateOnly? to = null,
        [Description(ToolText.AccountIds)] List<Guid>? accountIds = null,
        [Description(ToolText.Banks)] List<string>? banks = null,
        CancellationToken cancellationToken = default)
    {
        DateOnly last = to ?? DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime);
        DateOnly first = from ?? last.AddDays(1 - DefaultDays);

        if (first > last)
        {
            return ToolText.DatesBackwards();
        }

        if (last.DayNumber - first.DayNumber >= MostDays)
        {
            return new ToolRefusal($"That's more than {MostDays} days, so nothing was looked up. Call again with " +
                                   $"{MostDays} days or fewer.");
        }

        CheckedFilters filters = await filterCheck.CheckAccountsAsync(accountIds, banks, cancellationToken);

        if (filters.Refusal is { } refusal)
        {
            return refusal;
        }

        List<UnusualPayment> found = await unusualActivityReader.GetUnusualAsync(first, last, cancellationToken);

        if (filters.AccountIds is { } narrowedTo)
        {
            found = found.Where(x => narrowedTo.Contains(x.AccountId)).ToList();
        }

        Dictionary<Guid, string> accountNames = (await accountReader.GetAccountsAsync(cancellationToken))
            .ToDictionary(static x => x.Id, AccountLabel.For);

        List<UnusualFound> payments = found
            .Take(ToolText.MostRows)
            .Select(x => Shown(x, accountNames))
            .ToList();

        return new UnusualActivitySummary(first, last, payments, found.Count > ToolText.MostRows)
        {
            Note = payments.Count == 0 ? "Nothing worth a second look was found on those days." : null,
            OnAccounts = filters.AccountNames
        };
    }

    /// <summary>
    /// A payment as the tool gives it, with a link to it on the transactions page.
    /// </summary>
    /// <param name="payment">The payment.</param>
    /// <param name="accountNames">The accounts' names by id.</param>
    private UnusualFound Shown(UnusualPayment payment, Dictionary<Guid, string> accountNames)
    {
        DateOnly from = payment.AlsoPaidOn ?? payment.PaidOn;
        TransactionFilterLink link = new() { From = from, To = payment.PaidOn, Text = payment.Description };
        string? account = accountNames.GetValueOrDefault(payment.AccountId);

        return new UnusualFound(payment.Kind, payment.Description, payment.Amount, payment.PaidOn, account,
            payment.AlsoPaidOn, payment.BillName, payment.BillEndedOn, pageLinks.For(ToolLinks.Transactions, link));
    }
}
