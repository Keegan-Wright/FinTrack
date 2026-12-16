using System.ComponentModel;

namespace FinanceTracker.Contracts.Transactions;

/// <summary>
/// One of the user's transactions.
/// </summary>
public class Transaction
{
    /// <summary>
    /// The transaction's id.
    /// </summary>
    [Description("Unique identifier for the transaction")]
    public required Guid TransactionId { get; init; }

    /// <summary>
    /// The bank's description, usually the payee or merchant.
    /// </summary>
    [Description("Description of the transaction")]
    public required string Description { get; init; }

    /// <summary>
    /// <c>Debit</c> or <c>Credit</c>.
    /// </summary>
    [Description("Type of the transaction (e.g., income, expense)")]
    public required string TransactionType { get; init; }

    /// <summary>
    /// The provider's category, e.g. <c>PURCHASE</c> or <c>TRANSFER</c>.
    /// </summary>
    [Description("Category of the transaction (e.g., groceries, utilities)")]
    public required string TransactionCategory { get; init; }

    /// <summary>
    /// Signed in <see cref="Currency"/>: negative is money out, positive is money in.
    /// </summary>
    [Description("Amount of the transaction")]
    public required decimal Amount { get; init; }

    /// <summary>
    /// The ISO 4217 currency code, e.g. <c>GBP</c>.
    /// </summary>
    [Description("Currency code of the transaction")]
    public required string Currency { get; init; }

    /// <summary>
    /// When the transaction happened.
    /// </summary>
    [Description("Date and time when the transaction occurred")]
    public required DateTime TransactionTime { get; init; }

    /// <summary>
    /// Whether the bank hasn't settled it yet.
    /// </summary>
    [Description("Indicates if the transaction is pending")]
    public required bool Pending { get; init; }

    /// <summary>
    /// Provider classifications followed by the names of applied custom classifications.
    /// </summary>
    [Description("List of tags associated with the transaction")]
    public required IEnumerable<string> Tags { get; set; }

    /// <summary>
    /// Whether it counts as income or spending, false for money moved between the user's own accounts or within
    /// their household. Totals of income and spending leave the others out.
    /// </summary>
    [Description("Whether the transaction counts as income or spending rather than a transfer")]
    public bool CountsAsIncomeOrSpending { get; init; } = true;

    /// <summary>
    /// The account it's on.
    /// </summary>
    [Description("The account the transaction is on")]
    public Guid AccountId { get; init; }

    /// <summary>
    /// That account's name.
    /// </summary>
    [Description("Name of the account the transaction is on")]
    public string AccountName { get; init; } = string.Empty;

    /// <summary>
    /// Who shares the account it's on with the user, their first and last name, null when it's their own.
    /// </summary>
    public string? SharedBy { get; init; }

    /// <summary>
    /// Whether the user can only look at it, on an account shared with them without changes allowed.
    /// </summary>
    public bool IsReadOnly { get; init; }

    /// <summary>
    /// Whether it's a transfer and why, null when nothing suggests it is one.
    /// </summary>
    [Description("Whether the transaction is a transfer and why")]
    public TransactionTransfer? Transfer { get; init; }

    /// <summary>
    /// Which bill it pays, null until something decides.
    /// </summary>
    [Description("Which bill the transaction pays, null until matched or decided")]
    public TransactionBill? Bill { get; init; }

    /// <summary>
    /// Which debt it pays off, null until a rule or the user decides.
    /// </summary>
    [Description("Which debt the transaction pays off, null until decided")]
    public TransactionDebt? Debt { get; init; }

    /// <summary>
    /// Which asset it paid money into or took it out of, null until a rule or the user decides.
    /// </summary>
    [Description("Which asset the transaction paid into or took money out of, null until decided")]
    public TransactionAsset? Asset { get; init; }

    /// <summary>
    /// Which of <see cref="Tags"/> the user's rules added, and which rule added each.
    /// </summary>
    [Description("The tags the user's rules added, and which rule added each")]
    public List<TransactionRuleTag> TagsFromRules { get; init; } = [];

    /// <summary>
    /// The bank's classifications that aren't hidden, also among <see cref="Tags"/>.
    /// </summary>
    [Description("The bank's classifications that aren't hidden")]
    public List<string> BankClassifications { get; init; } = [];

    /// <summary>
    /// The bank's classifications hidden by the user or their rules, left out of <see cref="Tags"/>.
    /// </summary>
    [Description("The bank's classifications hidden by the user or their rules")]
    public List<TransactionHiddenClassification> HiddenBankClassifications { get; init; } = [];

    /// <summary>
    /// The user's own tags on it, by name, added by them or their rules, also among <see cref="Tags"/>.
    /// </summary>
    [Description("The user's own tags on the transaction")]
    public List<string> CustomTags { get; set; } = [];

    /// <summary>
    /// The savings goals it counts towards, through the goal's account or tags.
    /// </summary>
    [Description("The savings goals the transaction counts towards")]
    public List<TransactionSavingsGoal> SavingsGoals { get; init; } = [];

    /// <summary>
    /// The parts the user split it into, adding up to <see cref="Amount"/>, empty when it isn't split. A split
    /// transaction's <see cref="CustomTags"/> are its parts tags.
    /// </summary>
    [Description("The parts the transaction is split into, empty when it isn't split")]
    public List<TransactionSplitPart> Splits { get; init; } = [];

    /// <summary>
    /// The name of the rule that split it, null when the user did or it isn't split.
    /// </summary>
    [Description("The rule that split the transaction, null when the user did")]
    public string? SplitRuleName { get; init; }

    /// <summary>
    /// The user's note on it, or one their rule gave, null for none.
    /// </summary>
    [Description("The note on the transaction")]
    public string? Note { get; set; }

    /// <summary>
    /// The name of the rule that gave its <see cref="Note"/>, null when the user wrote it.
    /// </summary>
    [Description("The rule that gave the note, null when the user wrote it")]
    public string? NoteRuleName { get; set; }

    /// <summary>
    /// Whether it's savings interest earned, as the user says or else as the bank's category says.
    /// </summary>
    [Description("Whether it's savings interest earned")]
    public bool IsInterest { get; init; }

    /// <summary>
    /// The last day what was bought can be returned, null for none.
    /// </summary>
    [Description("The last day what was bought can be returned, null for none")]
    public DateOnly? ReturnBy { get; init; }

    /// <summary>
    /// The last day what was bought is under warranty, null for none.
    /// </summary>
    [Description("The last day what was bought is under warranty, null for none")]
    public DateOnly? WarrantyUntil { get; init; }

    /// <summary>
    /// What each of the photos and PDFs kept with it is, oldest first, empty for none.
    /// </summary>
    [Description("What each document kept with it is, e.g. a receipt, empty for none")]
    public List<FinanceTracker.Contracts.Documents.DocumentKind> DocumentKinds { get; init; } = [];

    /// <summary>
    /// The household member the transaction belongs to, null when it's the household's as a whole.
    /// </summary>
    [Description("The household member the transaction belongs to, null when it's the household's as a whole")]
    public Guid? BelongsToHouseholdMemberId { get; init; }

    /// <summary>
    /// Who the transaction belongs to, "You" for the user, null when it's the household's as a whole.
    /// </summary>
    [Description("Who the transaction belongs to, You for the user, empty when it's the household's as a whole")]
    public string? BelongsToName { get; init; }

    /// <summary>
    /// The import it came in with, null when it came from the bank.
    /// </summary>
    [Description("The file import the transaction came in with, null when it came from the bank")]
    public TransactionImportedFrom? ImportedFrom { get; init; }
}
