using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.OpenBanking.Transactions;

namespace FinanceTracker.Domain.MoneyOwed;

/// <summary>
/// Money the user expects back for a payment, e.g. a refund or a friend paying their share. Watches for it
/// coming in, see <see cref="MoneyBackMatcher"/>, and says when it's late. The payment is kept as it was, so it
/// still reads after a pending payment is replaced by its booked one.
/// </summary>
public sealed class ExpectedMoney : AggregateRoot
{
    /// <summary>
    /// The longest who it's from can be.
    /// </summary>
    public const int MaxFromLength = 100;

    /// <summary>
    /// How many days to wait for it, unless the user says.
    /// </summary>
    public const int DefaultDays = 14;

    [Obsolete("EF Use Only")]
#pragma warning disable CS8618 // EF Core sets the properties when it materialises the entity
    private ExpectedMoney()
    {
    }
#pragma warning restore CS8618

    /// <param name="userId">The user it belongs to.</param>
    /// <param name="payment">The payment it's for, money out.</param>
    /// <param name="paidOn">The payment's day, where the user is.</param>
    /// <param name="amount">How much is expected back, more than 0.</param>
    /// <param name="from">Who from, null when not said.</param>
    /// <param name="dueOn">The day it should be back by.</param>
    /// <exception cref="DomainRuleException">The payment isn't money out, or the rest isn't valid.</exception>
    public ExpectedMoney(Guid userId, BankTransaction payment, DateOnly paidOn, decimal amount, string? from,
        DateOnly dueOn) : base(userId)
    {
        ArgumentNullException.ThrowIfNull(payment);

        if (payment.Amount >= 0)
        {
            throw new DomainRuleException("Money back can only be expected for money out.");
        }

        TransactionId = payment.Id;
        Description = payment.Description;
        Paid = -payment.Amount;
        PaidOn = paidOn;
        Change(amount, from, dueOn);
    }

    /// <summary>
    /// The payment it's for.
    /// </summary>
    public Guid TransactionId { get; private set; }

    /// <summary>
    /// What the bank called the payment.
    /// </summary>
    public string Description { get; private set; }

    /// <summary>
    /// What was paid, more than 0.
    /// </summary>
    public decimal Paid { get; private set; }

    /// <summary>
    /// The day it was paid, where the user is. Money back is looked for from then.
    /// </summary>
    public DateOnly PaidOn { get; private set; }

    /// <summary>
    /// How much is expected back, more than 0.
    /// </summary>
    public decimal Amount { get; private set; }

    /// <summary>
    /// Who it's expected from, null when not said.
    /// </summary>
    public string? From { get; private set; }

    /// <summary>
    /// The day it should be back by.
    /// </summary>
    public DateOnly DueOn { get; private set; }

    /// <summary>
    /// The day it came back, null while it's still to come.
    /// </summary>
    public DateOnly? BackOn { get; private set; }

    /// <summary>
    /// The money in that brought it back, null while it's still to come or when the user ticked it off themselves.
    /// </summary>
    public Guid? BackTransactionId { get; private set; }

    /// <summary>
    /// Whether it has come back.
    /// </summary>
    public bool IsBack => BackOn is not null;

    /// <summary>
    /// Whether it's still to come after the day it should have been back by.
    /// </summary>
    /// <param name="today">Today where the user is.</param>
    public bool IsLate(DateOnly today) => !IsBack && today > DueOn;

    /// <summary>
    /// Changes how much, who from and by when.
    /// </summary>
    /// <param name="amount">How much is expected back, more than 0.</param>
    /// <param name="from">Who from, null or blank when not said.</param>
    /// <param name="dueOn">The day it should be back by, not before the payment.</param>
    /// <exception cref="DomainRuleException">The amount isn't more than 0, who from is too long, or the day is
    /// before the payment.</exception>
    public void Change(decimal amount, string? from, DateOnly dueOn)
    {
        if (amount <= 0)
        {
            throw new DomainRuleException("The money expected back has to be more than nothing.");
        }

        string? trimmed = string.IsNullOrWhiteSpace(from) ? null : from.Trim();

        if (trimmed?.Length > MaxFromLength)
        {
            throw new DomainRuleException($"Who it's from can't be longer than {MaxFromLength} characters.");
        }

        if (dueOn < PaidOn)
        {
            throw new DomainRuleException("The day it's due back can't be before it was paid.");
        }

        Amount = amount;
        From = trimmed;
        DueOn = dueOn;
    }

    /// <summary>
    /// Ticks it off as back, brought by <paramref name="moneyIn"/>.
    /// </summary>
    /// <param name="moneyIn">The money in.</param>
    /// <param name="on">The day it came, where the user is.</param>
    public void CameBack(Guid moneyIn, DateOnly on)
    {
        BackTransactionId = moneyIn;
        BackOn = on;
    }

    /// <summary>
    /// The user ticks it off themselves, e.g. it came back in cash.
    /// </summary>
    /// <param name="on">Today where the user is.</param>
    public void TickedOff(DateOnly on)
    {
        BackTransactionId = null;
        BackOn = on;
    }
}
