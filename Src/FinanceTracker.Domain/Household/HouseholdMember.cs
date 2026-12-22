using System.Diagnostics.CodeAnalysis;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Accounts;

namespace FinanceTracker.Domain.Household;

/// <summary>
/// User defined house hold members
/// A house hold member might pull more than their own finances into the app, this allowes other incomes to be factored
/// in.
/// </summary>
public sealed class HouseholdMember : AggregateRoot
{
    private readonly List<AccountIdentifier> _linkedAccounts = [];
    private readonly List<string> _payeeNames = [];

    [Obsolete("EF Use Only")]
#pragma warning disable CS8618 // EF Core sets the properties when it materialises the entity
    private HouseholdMember()
    {
    }
#pragma warning restore CS8618

    /// <param name="userId">The user whose household they're in.</param>
    /// <param name="firstName">Their first name.</param>
    /// <param name="lastName">Their last name.</param>
    /// <param name="monthlyIncome">What they earn a month, null when not given.</param>
    public HouseholdMember(Guid userId, string firstName, string lastName, decimal? monthlyIncome) : base(userId)
    {
        Rename(firstName, lastName);
        ChangeMonthlyIncome(monthlyIncome);
    }

    /// <param name="userId">The user whose household they're in.</param>
    private HouseholdMember(Guid userId) : base(userId)
    {
        FirstName = string.Empty;
        LastName = string.Empty;
    }

    /// <summary>
    /// The owner themselves, so their own income is part of the household's. Every user has one, see
    /// <see cref="ForSelf"/>, and it can't be linked, recognised or removed.
    /// </summary>
    public bool IsSelf { get; private set; }

    /// <summary>
    /// Whether <see cref="MonthlyIncome"/> is filled in from the owner's pay as it's found, see
    /// <see cref="FollowPay"/>. Only the owner's own member follows pay, until they give an income themselves.
    /// </summary>
    public bool IncomeFollowsPay { get; private set; }

    /// <summary>
    /// Their first name.
    /// </summary>
    public string FirstName { get; private set; }

    /// <summary>
    /// Their last name.
    /// </summary>
    public string LastName { get; private set; }

    /// <summary>
    /// What the member earns a month, null when not given.
    /// </summary>
    public decimal? MonthlyIncome { get; private set; }

    /// <summary>
    /// The FinTrack user the member is, once the owner links them, someone they're linked with. Linking gives the
    /// member that user's name at the time, which the owner can still change. Their income stays the owner's to give.
    /// Null for a member who isn't a user.
    /// </summary>
    public Guid? LinkedUserId { get; private set; }

    /// <summary>
    /// The member's own accounts, which aren't connected to the app. Money to or from them is a household transfer.
    /// </summary>
    public IReadOnlyList<AccountIdentifier> LinkedAccounts => _linkedAccounts.AsReadOnly();

    /// <summary>
    /// How the member appears in transaction descriptions, e.g. <c>J Smith</c>. For banks that name the payer or
    /// payee but not their account.
    /// </summary>
    public IReadOnlyList<string> PayeeNames => _payeeNames.AsReadOnly();

    /// <summary>
    /// The owner's own member, named as they are, their income filled in from their pay once it's found.
    /// </summary>
    /// <param name="userId">The owner.</param>
    /// <param name="firstName">The owner's first name.</param>
    /// <param name="lastName">The owner's last name, empty when they have none, e.g. from a sign in provider.</param>
    public static HouseholdMember ForSelf(Guid userId, string firstName, string lastName)
    {
        HouseholdMember self = new(userId);
        self.IsSelf = true;
        self.IncomeFollowsPay = true;
        self.TakeUserName(firstName, lastName);

        return self;
    }

    /// <summary>
    /// Makes this member the owner themselves, for an owner who had already added themselves by hand. Their income
    /// follows pay only when they hadn't given one.
    /// </summary>
    /// <param name="firstName">The owner's first name.</param>
    /// <param name="lastName">The owner's last name, may be empty.</param>
    /// <exception cref="InvalidOperationException">The member is linked to another user, so isn't the owner.
    /// </exception>
    public void BecomeSelf(string firstName, string lastName)
    {
        if (LinkedUserId is not null)
        {
            throw new InvalidOperationException("A member linked to another user can't be the owner.");
        }

        IsSelf = true;
        IncomeFollowsPay = MonthlyIncome is null or 0;
        TakeUserName(firstName, lastName);
    }

    /// <summary>
    /// Gives the owner's own member the owner's name, as it is on their profile.
    /// </summary>
    /// <param name="firstName">The owner's first name.</param>
    /// <param name="lastName">The owner's last name, may be empty.</param>
    /// <exception cref="InvalidOperationException">It isn't the owner's own member.</exception>
    [MemberNotNull(nameof(FirstName), nameof(LastName))]
    public void TakeUserName(string firstName, string lastName)
    {
        if (!IsSelf)
        {
            throw new InvalidOperationException("Only the owner's own member takes their name.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(firstName);
        ArgumentNullException.ThrowIfNull(lastName);
        FirstName = firstName.Trim();
        LastName = lastName.Trim();
    }

    /// <summary>
    /// Fills in the owner's income from their pay, while it follows pay.
    /// </summary>
    /// <param name="amount">Their latest pay.</param>
    /// <returns>Whether the income changed.</returns>
    public bool FollowPay(decimal amount)
    {
        if (!IsSelf || !IncomeFollowsPay || amount <= 0 || MonthlyIncome == amount)
        {
            return false;
        }

        MonthlyIncome = amount;

        return true;
    }

    /// <summary>
    /// The owner chose their own income. Either it follows their pay, or it's what they gave, which pay no longer
    /// changes.
    /// </summary>
    /// <param name="monthlyIncome">What they earn a month, kept as it is when it follows pay.</param>
    /// <param name="followsPay">Whether it follows their pay.</param>
    /// <exception cref="InvalidOperationException">It isn't the owner's own member.</exception>
    public void ChooseOwnIncome(decimal? monthlyIncome, bool followsPay)
    {
        if (!IsSelf)
        {
            throw new InvalidOperationException("Only the owner's own income can follow their pay.");
        }

        IncomeFollowsPay = followsPay;

        if (!followsPay)
        {
            ChangeMonthlyIncome(monthlyIncome);
        }
    }

    /// <summary>
    /// Changes their name.
    /// </summary>
    /// <param name="firstName">Their first name.</param>
    /// <param name="lastName">Their last name.</param>
    [MemberNotNull(nameof(FirstName), nameof(LastName))]
    public void Rename(string firstName, string lastName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(firstName);
        ArgumentException.ThrowIfNullOrWhiteSpace(lastName);
        FirstName = firstName;
        LastName = lastName;
    }

    /// <summary>
    /// The member is <paramref name="userId"/>, taking their name.
    /// </summary>
    /// <param name="userId">The user they are.</param>
    /// <param name="firstName">That user's first name.</param>
    /// <param name="lastName">That user's last name.</param>
    /// <exception cref="ArgumentException">It's the member's owner, who can't be in their own household.</exception>
    public void LinkToUser(Guid userId, string firstName, string lastName)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(userId, Guid.Empty);

        if (IsSelf)
        {
            throw new InvalidOperationException("The owner's own member can't be linked to another user.");
        }

        if (userId == UserId)
        {
            throw new ArgumentException("A household member can't be its owner.", nameof(userId));
        }

        Rename(firstName, lastName);
        LinkedUserId = userId;
    }

    /// <summary>
    /// The member is no longer known to be a user, keeping the name they had.
    /// </summary>
    public void UnlinkUser() => LinkedUserId = null;

    /// <summary>
    /// Changes what they earn a month.
    /// </summary>
    /// <param name="monthlyIncome">What they earn, null when not given.</param>
    public void ChangeMonthlyIncome(decimal? monthlyIncome)
    {
        if (monthlyIncome.HasValue)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(monthlyIncome.Value, nameof(monthlyIncome));
        }

        MonthlyIncome = monthlyIncome;
    }

    /// <summary>
    /// Links one of the member's accounts, ignored when it's already linked.
    /// </summary>
    /// <param name="account">The account to link.</param>
    public void LinkAccount(AccountIdentifier account)
    {
        ArgumentNullException.ThrowIfNull(account);

        if (!_linkedAccounts.Contains(account))
        {
            _linkedAccounts.Add(account);
        }
    }

    /// <summary>
    /// Adds a name the member is paid or pays as, ignored when it's already there in any case.
    /// </summary>
    /// <param name="payeeName">The name as it appears in transaction descriptions.</param>
    public void AddPayeeName(string payeeName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(payeeName);

        string trimmed = payeeName.Trim();

        if (!_payeeNames.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
        {
            _payeeNames.Add(trimmed);
        }
    }

    /// <summary>
    /// Replaces how the member is recognised with <paramref name="payeeNames"/> and
    /// <paramref name="linkedAccounts"/>, duplicates dropped as <see cref="AddPayeeName"/> and
    /// <see cref="LinkAccount"/> do. Nothing changes when any of them is invalid.
    /// </summary>
    /// <param name="payeeNames">The names they're paid or pay as.</param>
    /// <param name="linkedAccounts">Their own accounts.</param>
    public void ReplaceRecognition(IEnumerable<string> payeeNames, IEnumerable<AccountIdentifier> linkedAccounts)
    {
        ArgumentNullException.ThrowIfNull(payeeNames);
        ArgumentNullException.ThrowIfNull(linkedAccounts);

        List<string> names = payeeNames.ToList();
        List<AccountIdentifier> accounts = linkedAccounts.ToList();

        foreach (string name in names)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name, nameof(payeeNames));
        }

        foreach (AccountIdentifier account in accounts)
        {
            ArgumentNullException.ThrowIfNull(account, nameof(linkedAccounts));
        }

        _payeeNames.Clear();
        _linkedAccounts.Clear();
        names.ForEach(AddPayeeName);
        accounts.ForEach(LinkAccount);
    }

    /// <summary>
    /// Whether a transaction is money to or from this member, its reference names one of their linked accounts or
    /// one of <paramref name="theirOwnAccounts"/>, or its description starts with one of their payee names.
    /// </summary>
    /// <param name="description">The transaction's description.</param>
    /// <param name="reference">The transaction's reference.</param>
    /// <param name="theirOwnAccounts">For a member who's a user, see <see cref="LinkedUserId"/>, the accounts they've
    /// connected themselves, so money to or from any of them is recognised without the owner adding them.</param>
    /// <remarks>
    /// Starts with rather than equals, as banks add to the name, e.g. <c>J SMITH 01JAN26</c>, and ignoring
    /// case as banks often use capitals. The name has to end at a word boundary, so <c>J Smith</c> doesn't recognise
    /// <c>J SMITHSON LTD</c>.
    /// </remarks>
    public bool Recognises(string? description, string? reference,
        IReadOnlyCollection<AccountIdentifier>? theirOwnAccounts = null) =>
        _linkedAccounts.Any(x => x.IsNamedIn(reference)) ||
        (theirOwnAccounts ?? []).Any(x => x.IsNamedIn(reference)) ||
        _payeeNames.Any(x => StartsWithName(description, x));

    /// <summary>
    /// Whether <paramref name="description"/> starts with <paramref name="payeeName"/> in any case, ending at a word
    /// boundary.
    /// </summary>
    /// <param name="description">The transaction's description.</param>
    /// <param name="payeeName">One of the member's payee names.</param>
    private static bool StartsWithName(string? description, string payeeName)
    {
        ReadOnlySpan<char> text = description.AsSpan().TrimStart();

        return text.StartsWith(payeeName, StringComparison.OrdinalIgnoreCase) &&
               (text.Length == payeeName.Length || !char.IsLetterOrDigit(text[payeeName.Length]));
    }
}
