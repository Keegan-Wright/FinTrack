using System.Globalization;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Domain.Rules;

namespace FinanceTracker.Infrastructure.OtherApps;

/// <summary>
/// The amounts a rule's condition takes, both ends included, null for no end. Apps compare amounts in different ways,
/// e.g. with a sign or without, and at least or more than, so each is turned into a range and back.
/// </summary>
/// <param name="Low">The smallest amount, null for no smallest.</param>
/// <param name="High">The largest amount, null for no largest.</param>
internal sealed record AmountRange(decimal? Low, decimal? High)
{
    /// <summary>
    /// The smallest step between two amounts.
    /// </summary>
    private const decimal Penny = 0.01m;

    /// <summary>
    /// The range one of FinTrack's amount conditions takes, whichever way the money went.
    /// </summary>
    /// <param name="condition">The condition.</param>
    public static AmountRange Of(AppRuleCondition condition)
    {
        ArgumentNullException.ThrowIfNull(condition);

        decimal value = decimal.Parse(condition.Value, CultureInfo.InvariantCulture);

        switch (condition.Operator)
        {
            case RuleOperator.GreaterThan:
                return new AmountRange(value + Penny, null);
            case RuleOperator.LessThan:
                return new AmountRange(null, value - Penny);
            case RuleOperator.Between:
                return new AmountRange(value, decimal.Parse(condition.SecondValue!, CultureInfo.InvariantCulture));
            default:
                return new AmountRange(value, value);
        }
    }

    /// <summary>
    /// FinTrack's conditions for a range of amounts with their sign, money out negative. The way the money went, and
    /// how much. Null when it takes some of both and FinTrack can't say it.
    /// </summary>
    public List<AppRuleCondition>? SignedConditions()
    {
        if (Low >= 0)
        {
            return [TypeIs(TransactionType.Credit), .. Conditions()];
        }

        if (High <= 0)
        {
            return [TypeIs(TransactionType.Debit), .. new AmountRange(-High, -Low).Conditions()];
        }

        if (Low is not null && Low == -High)
        {
            return new AmountRange(null, High).Conditions();
        }

        return null;
    }

    /// <summary>
    /// FinTrack's conditions for a range of amounts without their sign, none when it takes every amount.
    /// </summary>
    public List<AppRuleCondition> Conditions()
    {
        bool hasLow = Low > Penny;

        if (hasLow && High is not null)
        {
            if (Low == High)
            {
                return [Amount(RuleOperator.Equals, High.Value)];
            }

            return [Amount(RuleOperator.Between, Low!.Value) with { SecondValue = Text(High.Value) }];
        }

        if (hasLow)
        {
            return [Amount(RuleOperator.GreaterThan, Low!.Value - Penny)];
        }

        if (High is not null)
        {
            return [Amount(RuleOperator.LessThan, High.Value + Penny)];
        }

        return [];
    }

    /// <summary>
    /// The condition that money went one way.
    /// </summary>
    /// <param name="type">The way it went.</param>
    public static AppRuleCondition TypeIs(TransactionType type) =>
        new(RuleField.Type, RuleOperator.Equals, type.ToString());

    /// <summary>
    /// A condition on the amount.
    /// </summary>
    /// <param name="operator">How it's compared.</param>
    /// <param name="value">What it's compared with.</param>
    private static AppRuleCondition Amount(RuleOperator @operator, decimal value) =>
        new(RuleField.Amount, @operator, Text(value));

    /// <summary>
    /// An amount as rules keep it, e.g. 12.50.
    /// </summary>
    /// <param name="value">The amount.</param>
    private static string Text(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);
}
