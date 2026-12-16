using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Accounts;

namespace FinanceTracker.Domain.Imports;

/// <summary>
/// Transactions brought into one of the user's accounts from a file, e.g. a bank's export from before it was
/// connected. Undone as a whole, its transactions deleted with it. How the file was read is kept, so the next file
/// from the same bank reads the same way.
/// </summary>
public sealed class TransactionImport : AggregateRoot
{
    /// <summary>
    /// The longest a <see cref="FileName"/> is kept, longer ones lose the end of their name but keep the extension.
    /// </summary>
    public const int MaxFileNameLength = 200;

    [Obsolete("EF Use Only")]
#pragma warning disable CS8618 // EF Core sets the properties when it materialises the entity
    private TransactionImport()
    {
    }
#pragma warning restore CS8618

    /// <param name="userId">Who imported it.</param>
    /// <param name="accountId">The account it went into.</param>
    /// <param name="fileName">What the file was called.</param>
    /// <param name="from">The first day of its transactions.</param>
    /// <param name="to">The last day of its transactions.</param>
    /// <param name="transactionCount">How many transactions it brought in.</param>
    /// <param name="readAs">How the file was read.</param>
    private TransactionImport(Guid userId, Guid accountId, string fileName, DateOnly from, DateOnly to,
        int transactionCount, string? readAs)
        : base(userId)
    {
        AccountId = accountId;
        FileName = fileName;
        From = from;
        To = to;
        TransactionCount = transactionCount;
        ReadAs = readAs;
    }

    /// <summary>
    /// The account it went into.
    /// </summary>
    public Guid AccountId { get; private set; }

    /// <summary>
    /// What the file was called.
    /// </summary>
    public string FileName { get; private set; }

    /// <summary>
    /// The first day of its transactions.
    /// </summary>
    public DateOnly From { get; private set; }

    /// <summary>
    /// The last day of its transactions.
    /// </summary>
    public DateOnly To { get; private set; }

    /// <summary>
    /// How many transactions it brought in.
    /// </summary>
    public int TransactionCount { get; private set; }

    /// <summary>
    /// How the file was read, e.g. a CSV's columns and how its days are written, as the app wrote it down. Null for
    /// a file that says it all itself.
    /// </summary>
    public string? ReadAs { get; private set; }

    /// <summary>
    /// An import into <paramref name="account"/> of transactions from <paramref name="from"/> to
    /// <paramref name="to"/>.
    /// </summary>
    /// <param name="account">The account they go into.</param>
    /// <param name="fileName">What the file is called, null or blank for none.</param>
    /// <param name="from">The first day of the transactions.</param>
    /// <param name="to">The last day of the transactions.</param>
    /// <param name="transactionCount">How many transactions it brings in.</param>
    /// <param name="readAs">How the file was read, null when there was nothing to choose.</param>
    /// <exception cref="DomainRuleException">There's nothing to import, or the days are the wrong way round.
    /// </exception>
    public static TransactionImport Record(BankAccount account, string? fileName, DateOnly from, DateOnly to,
        int transactionCount, string? readAs)
    {
        ArgumentNullException.ThrowIfNull(account);

        if (transactionCount <= 0)
        {
            throw new DomainRuleException("There's nothing new to import.");
        }

        if (to < from)
        {
            throw new DomainRuleException("The last day can't be before the first.");
        }

        return new TransactionImport(account.UserId, account.Id, Shortened(fileName), from, to, transactionCount,
            readAs);
    }

    /// <summary>
    /// The file's name, cut to <see cref="MaxFileNameLength"/> keeping its extension, or <c>file</c> when it has
    /// none.
    /// </summary>
    /// <param name="fileName">What the file is called.</param>
    private static string Shortened(string? fileName)
    {
        string name = fileName?.Trim() ?? "";

        if (name.Length == 0)
        {
            return "file";
        }

        if (name.Length <= MaxFileNameLength)
        {
            return name;
        }

        string extension = Path.GetExtension(name);

        if (extension.Length >= MaxFileNameLength)
        {
            return name[..MaxFileNameLength];
        }

        return name[..(MaxFileNameLength - extension.Length)] + extension;
    }
}
