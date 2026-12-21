#if DEBUG
using System.Globalization;
using System.Text;
using FinanceTracker.Contracts.Imports;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Imports;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Sharing;
using FinanceTracker.Infrastructure.Common.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Infrastructure.Imports;

// The Debug page's test history, debug builds only, see TestHistory
public sealed partial class ImportsService
{
    /// <inheritdoc/>
    public async Task CopyHistoryBackAsync(CancellationToken cancellationToken)
    {
        List<ImportAccount> accounts = await GetImportAccountsAsync(cancellationToken);
        HashSet<Guid> seenByOthers = await SeenByOthersAsync(cancellationToken);

        foreach (ImportAccount account in accounts.Where(x => !seenByOthers.Contains(x.Id)))
        {
            string? file = await TestHistoryFileAsync(account.Id, cancellationToken);

            if (file is null)
            {
                continue;
            }

            ImportOptions options = new()
            {
                HasHeader = true,
                Date = 0,
                Description = 1,
                Amount = 2,
                DateFormat = "yyyy-MM-dd"
            };

            try
            {
                using MemoryStream content = new(Encoding.UTF8.GetBytes(file));

                await ImportAsync(account.Id, TestHistory.FileName, content, options, includePossible: false,
                    cancellationToken);
            }
            catch (DomainRuleException)
            {
                // Nothing new, e.g. copied already
            }
        }
    }

    /// <summary>
    /// The user's accounts someone else sees, shared with them or one half of a joint account, so a copy never shows to
    /// anyone but the user.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<HashSet<Guid>> SeenByOthersAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        List<Guid> shared = await context.Shares.AsNoTracking()
            .Where(static x => x.ItemType == ShareItemType.BankAccount)
            .Select(static x => x.ItemId)
            .ToListAsync(cancellationToken);

        List<JointAccount> joint = await context.JointAccounts.AsNoTracking().ToListAsync(cancellationToken);

        return
        [
            .. shared,
            .. joint.Select(static x => x.ShownAccountId),
            .. joint.Select(static x => x.HiddenAccountId)
        ];
    }

    /// <summary>
    /// A CSV of the account's own history copied back, step by step, to <see cref="TestHistory.Years"/> before today,
    /// spending a little cheaper the further back it goes. Null when there's nothing to copy.
    /// </summary>
    /// <param name="accountId">The account.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<string?> TestHistoryFileAsync(Guid accountId, CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        // Names are encrypted, so they're compared once decrypted
        List<TransactionImport> imports = await context.TransactionImports.OwnedBy(UserId).AsNoTracking()
            .Where(x => x.AccountId == accountId)
            .ToListAsync(cancellationToken);

        List<Guid> testImportIds = imports
            .Where(static x => x.FileName == TestHistory.FileName)
            .Select(static x => x.Id)
            .ToList();

        List<BankTransaction> transactions = await context.BankTransactions.OwnedBy(UserId).AsNoTracking()
            .Where(x => x.AccountId == accountId && !x.IsPending)
            .ToListAsync(cancellationToken);

        TimeZoneInfo timeZone = _timeProvider.LocalTimeZone;

        List<TestHistoryRow> rows = transactions
            .Where(x => x.ImportId is null || !testImportIds.Contains(x.ImportId.Value))
            .Select(x => new TestHistoryRow(
                DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(x.OccurredAt, timeZone)), x.Description,
                x.Amount))
            .ToList();

        if (rows.Count == 0)
        {
            return null;
        }

        DateOnly today = DateOnly.FromDateTime(_timeProvider.GetLocalNow().DateTime);
        DateOnly cutOff = today.AddYears(-TestHistory.Years);
        DateOnly first = rows.Min(static x => x.Day);
        DateOnly last = rows.Max(static x => x.Day);
        int stepMonths = StepMonths(first, last);

        StringBuilder file = new();
        file.AppendLine("Date,Description,Amount");

        for (int step = 1; last.AddMonths(-step * stepMonths) >= cutOff; step++)
        {
            int monthsBack = step * stepMonths;

            foreach (TestHistoryRow row in rows)
            {
                DateOnly day = row.Day.AddMonths(-monthsBack);

                if (day >= first || day < cutOff)
                {
                    continue;
                }

                decimal amount = CheaperBy(row.Description, row.Amount, monthsBack);

                file.Append(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                    .Append(',')
                    .Append(Quoted(row.Description))
                    .Append(',')
                    .AppendLine(amount.ToString("0.00", CultureInfo.InvariantCulture));
            }
        }

        return file.ToString();
    }

    /// <summary>
    /// How many months each copy steps back, the history's length rounded up, at most a year so yearly bills stay on
    /// their day.
    /// </summary>
    /// <param name="first">The history's first day.</param>
    /// <param name="last">The history's last day.</param>
    private static int StepMonths(DateOnly first, DateOnly last)
    {
        int months = (last.Year - first.Year) * 12 + last.Month - first.Month + 1;

        return Math.Clamp(months, 1, 12);
    }

    /// <summary>
    /// Spending made 2% to 8% a year cheaper, the same rate for the same description, money in kept as it is.
    /// </summary>
    /// <param name="description">What the transaction was.</param>
    /// <param name="amount">What it was.</param>
    /// <param name="monthsBack">How far back the copy is.</param>
    private static decimal CheaperBy(string description, decimal amount, int monthsBack)
    {
        if (amount >= 0)
        {
            return amount;
        }

        int code = 0;

        foreach (char letter in description)
        {
            code = (code * 31 + letter) % 1000;
        }

        decimal yearlyRate = (2 + code % 7) / 100m;
        decimal rate = yearlyRate * monthsBack / 12m;

        return Math.Round(amount * (1 - rate), 2, MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// A value written as a quoted CSV field.
    /// </summary>
    /// <param name="value">The value.</param>
    private static string Quoted(string value) => "\"" + value.Replace("\"", "\"\"") + "\"";
}
#endif
