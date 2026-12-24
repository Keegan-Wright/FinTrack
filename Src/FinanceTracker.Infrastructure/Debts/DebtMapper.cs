using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Debts;
using FinanceTracker.Domain.OpenBanking.Transactions;
using Debt = FinanceTracker.Contracts.Debts.Debt;
using DebtForecast = FinanceTracker.Contracts.Debts.DebtForecast;
using DomainDebt = FinanceTracker.Domain.Debts.Debt;
using DomainDebtForecast = FinanceTracker.Domain.Debts.DebtForecast;
using DomainDebtPayoffPlan = FinanceTracker.Domain.Debts.DebtPayoffPlan;
using DomainDebtPayoffSettings = FinanceTracker.Domain.Debts.DebtPayoffSettings;
using DomainPayoffStrategy = FinanceTracker.Domain.Debts.PayoffStrategy;
using DebtPayoffSettings = FinanceTracker.Contracts.Debts.DebtPayoffSettings;
using PayoffStrategy = FinanceTracker.Contracts.Debts.PayoffStrategy;

namespace FinanceTracker.Infrastructure.Debts;

/// <summary>
/// Debts between the domain and the API.
/// </summary>
internal static class DebtMapper
{
    /// <param name="debt">The debt.</param>
    /// <param name="accountName">The linked account's name, null when it isn't linked.</param>
    /// <param name="progress">How it's doing.</param>
    /// <param name="property">The property a mortgage is on, null when it's on none the user can see.</param>
    /// <param name="sharedBy">Whoever shares it with the user, null when it's theirs.</param>
    /// <param name="canChange">Whether the user can edit it.</param>
    /// <param name="isInView">Whether it shows in the user's chosen view.</param>
    public static Debt ToContract(DomainDebt debt, string? accountName, DebtProgress progress,
        DebtProperty? property, string? sharedBy = null, bool canChange = true, bool isInView = true) => new()
    {
        Id = debt.Id,
        Name = debt.Name,
        Lender = debt.Lender,
        StartingBalance = debt.StartingBalance,
        StartedOn = debt.StartedOn,
        InterestRate = debt.InterestRate,
        MonthlyPayment = debt.MonthlyPayment,
        AccountId = debt.AccountId,
        AccountName = accountName,
        PayOffGoal = debt.PayOffGoal,
        IsMortgage = debt.IsMortgage,
        DealEndsOn = debt.DealEndsOn,
        PropertyId = debt.PropertyId,
        PropertyName = property?.Name,
        LoanToValue = ToContract(property, progress.Owed),
        Owed = progress.Owed,
        Paid = progress.Paid,
        PaidOffPercent = progress.PaidOffPercent,
        Forecast = ToContract(progress.Forecast),
        OnTrack = progress.OnTrack,
        SharedBy = sharedBy,
        CanChange = canChange,
        BelongsToHouseholdMemberId = debt.BelongsToHouseholdMemberId,
        IsInView = isInView
    };

    /// <summary>
    /// What's owed against the property's value, null when there's no property or it's worth nothing.
    /// </summary>
    /// <param name="property">The property, null for none.</param>
    /// <param name="owed">What's owed today.</param>
    public static DebtLoanToValue? ToContract(DebtProperty? property, decimal owed)
    {
        if (property is null || LoanToValue.Of(owed, property.Value) is not { } loanToValue)
        {
            return null;
        }

        return new DebtLoanToValue
        {
            Percent = loanToValue.Percent,
            PropertyValue = property.Value,
            NextBand = loanToValue.NextBand,
            ToNextBand = loanToValue.ToNextBand
        };
    }

    public static DebtForecast ToContract(DomainDebtForecast forecast) => new()
    {
        PaidOffOn = forecast.PaidOffOn,
        Months = forecast.Months,
        Interest = forecast.Interest
    };

    /// <summary>
    /// One way of paying off <paramref name="debts"/>, each named as the user sees it.
    /// </summary>
    /// <param name="plan">The plan.</param>
    /// <param name="debts">The debts in it, by id.</param>
    public static DebtPayoffOutcome ToContract(DomainDebtPayoffPlan plan, Dictionary<Guid, Debt> debts) => new()
    {
        DebtFreeOn = plan.DebtFreeOn,
        Months = plan.Months,
        Interest = plan.Interest,
        ExtraGoesTo = plan.ExtraGoesTo,
        Debts = plan.Debts.Select(x => ToContract(x, debts[x.Id])).ToList()
    };

    /// <param name="planned">One debt in a plan.</param>
    /// <param name="debt">The debt.</param>
    public static DebtPayoffItem ToContract(PlannedDebt planned, Debt debt) => new()
    {
        DebtId = debt.Id,
        Name = debt.Name,
        Owed = debt.Owed,
        InterestRate = debt.InterestRate,
        MonthlyPayment = debt.MonthlyPayment,
        ThisMonth = planned.FirstMonth,
        DealEndsOn = debt.DealEndsOn,
        Forecast = ToContract(planned.Forecast)
    };

    public static DebtPayoffSettings ToContract(DomainDebtPayoffSettings settings) => new()
    {
        Strategy = ToContract(settings.Strategy),
        Extra = settings.Extra,
        IncludeMortgages = settings.IncludeMortgages
    };

    public static PayoffStrategy ToContract(DomainPayoffStrategy strategy)
    {
        if (strategy == DomainPayoffStrategy.Snowball)
        {
            return PayoffStrategy.Snowball;
        }

        return PayoffStrategy.Avalanche;
    }

    /// <exception cref="ArgumentOutOfRangeException"><paramref name="strategy"/> isn't one.</exception>
    public static DomainPayoffStrategy ToDomain(PayoffStrategy strategy) => strategy switch
    {
        PayoffStrategy.Avalanche => DomainPayoffStrategy.Avalanche,
        PayoffStrategy.Snowball => DomainPayoffStrategy.Snowball,
        _ => throw new ArgumentOutOfRangeException(nameof(strategy), strategy, "Not a payoff strategy.")
    };

    public static DebtBalancePoint ToContract(DebtBalance balance) => new()
    {
        On = balance.On,
        Owed = balance.Owed
    };

    /// <param name="payment">A transaction paying off the debt.</param>
    /// <param name="accountName">The account's name.</param>
    /// <param name="ruleName">The rule that linked it, null when none did.</param>
    public static DebtPaymentItem ToItem(BankTransaction payment, string accountName, string? ruleName) => new()
    {
        TransactionId = payment.Id,
        Description = payment.Description,
        AccountName = accountName,
        Amount = -payment.Amount,
        PaidAt = payment.OccurredAt,
        DecidedBy = DecidedBy(payment.DebtPayment!.Source),
        RuleName = ruleName
    };

    public static TransferDecidedBy DecidedBy(DecisionSource source)
    {
        if (source == DecisionSource.Rule)
        {
            return TransferDecidedBy.Rule;
        }

        return TransferDecidedBy.User;
    }
}
