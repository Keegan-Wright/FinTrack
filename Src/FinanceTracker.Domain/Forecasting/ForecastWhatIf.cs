using FinanceTracker.Domain.Bills;

namespace FinanceTracker.Domain.Forecasting;

/// <summary>
/// Applies what if changes to a copy of what a forecast works from, so it can be forecast again and compared.
/// </summary>
/// <remarks>
/// Nothing real changes. A change whose bill, goal or debt has gone changes nothing.
/// </remarks>
public static class ForecastWhatIf
{
    /// <summary>
    /// <paramref name="inputs"/> with <paramref name="changes"/> applied, in order.
    /// </summary>
    /// <param name="inputs">What the forecast works from.</param>
    /// <param name="changes">The changes to try.</param>
    /// <param name="context">The paydays, spending account, goals and debts the changes need.</param>
    public static ForecastInputs Apply(ForecastInputs inputs, IEnumerable<ScenarioChange> changes,
        WhatIfContext context)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(context);

        List<ForecastItem> items = [.. inputs.Items];

        foreach (ScenarioChange change in changes)
        {
            Apply(items, change, inputs, context);
        }

        return inputs with { Items = items };
    }

    /// <summary>
    /// Whether <paramref name="change"/> has something to change, false when its bill, goal or debt has gone.
    /// </summary>
    /// <param name="change">The change.</param>
    /// <param name="billIds">The bills, standing orders and direct debits the user has.</param>
    /// <param name="context">The goals and debts the user has.</param>
    public static bool IsGone(ScenarioChange change, IReadOnlySet<Guid> billIds, WhatIfContext context)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(billIds);
        ArgumentNullException.ThrowIfNull(context);

        if (change.TargetId is not { } targetId)
        {
            return change.Kind is ScenarioChangeKind.CancelBill or ScenarioChangeKind.MoreToGoal
                or ScenarioChangeKind.MoreToDebt;
        }

        return change.Kind switch
        {
            ScenarioChangeKind.CancelBill => !billIds.Contains(targetId),
            ScenarioChangeKind.MoreToGoal => !context.Goals.ContainsKey(targetId),
            ScenarioChangeKind.MoreToDebt => !context.Debts.ContainsKey(targetId),
            _ => false
        };
    }

    /// <summary>
    /// Applies one change to <paramref name="items"/>.
    /// </summary>
    /// <param name="items">The items so far.</param>
    /// <param name="change">The change.</param>
    /// <param name="inputs">What the forecast works from.</param>
    /// <param name="context">The paydays, spending account, goals and debts the changes need.</param>
    private static void Apply(List<ForecastItem> items, ScenarioChange change, ForecastInputs inputs,
        WhatIfContext context)
    {
        switch (change.Kind)
        {
            case ScenarioChangeKind.CancelBill:
                items.RemoveAll(x => x.SourceId is { } source && source == change.TargetId);
                break;
            case ScenarioChangeKind.ChangePay:
                ChangePay(items, change);
                break;
            case ScenarioChangeKind.MoreToGoal:
                items.AddRange(Monthly(change, context.Goals, context));
                break;
            case ScenarioChangeKind.MoreToDebt:
                items.AddRange(Monthly(change, context.Debts, context));
                break;
            case ScenarioChangeKind.OneOffSpend:
                items.AddRange(OneOff(change, inputs, context));
                break;
            case ScenarioChangeKind.NewBill:
                items.AddRange(NewBill(change, inputs, context));
                break;
            case ScenarioChangeKind.TakeLoan:
                items.AddRange(Loan(change, inputs, context));
                break;
        }
    }

    /// <summary>
    /// Pay from the change's day on at its amount.
    /// </summary>
    /// <param name="items">The items so far.</param>
    /// <param name="change">The change.</param>
    private static void ChangePay(List<ForecastItem> items, ScenarioChange change)
    {
        DateOnly from = change.On ?? DateOnly.MinValue;

        for (int i = 0; i < items.Count; i++)
        {
            ForecastItem item = items[i];

            if (item.Kind == ForecastItemKind.Pay && item.On >= from)
            {
                items[i] = item with { Amount = change.Amount };
            }
        }
    }

    /// <summary>
    /// The amount more put towards a goal or debt on each monthly day, out of the spending account and into the goal
    /// or debt's account when the forecast follows it. Nothing when it's gone or there's no spending account.
    /// </summary>
    /// <param name="change">The change.</param>
    /// <param name="targets">The goals or debts, by id.</param>
    /// <param name="context">The paydays and spending account.</param>
    private static IEnumerable<ForecastItem> Monthly(ScenarioChange change,
        IReadOnlyDictionary<Guid, WhatIfTarget> targets, WhatIfContext context)
    {
        if (change.TargetId is not { } targetId || !targets.TryGetValue(targetId, out WhatIfTarget? target) ||
            context.SpendingAccountId is not { } accountId || change.Amount <= 0)
        {
            return [];
        }

        return context.MonthlyDays.Select(day =>
            new ForecastItem(day, accountId, -change.Amount, target.Name, ForecastItemKind.WhatIf, target.AccountId));
    }

    /// <summary>
    /// A one-off spend out of the spending account, nothing when it's outside the forecast or there's no spending
    /// account.
    /// </summary>
    /// <param name="change">The change.</param>
    /// <param name="inputs">What the forecast works from.</param>
    /// <param name="context">The spending account.</param>
    private static IEnumerable<ForecastItem> OneOff(ScenarioChange change, ForecastInputs inputs,
        WhatIfContext context)
    {
        if (change.On is not { } on || on < inputs.Today || on > inputs.Until ||
            context.SpendingAccountId is not { } accountId || change.Amount <= 0)
        {
            return [];
        }

        string name = string.IsNullOrWhiteSpace(change.Name) ? "One-off spend" : change.Name;

        return [new ForecastItem(on, accountId, -change.Amount, name, ForecastItemKind.WhatIf)];
    }

    /// <summary>
    /// A new bill out of the spending account on each of its days in the forecast, from its first payment on. Nothing
    /// without a first payment, how often or a spending account.
    /// </summary>
    /// <param name="change">The change.</param>
    /// <param name="inputs">What the forecast works from.</param>
    /// <param name="context">The spending account.</param>
    private static IEnumerable<ForecastItem> NewBill(ScenarioChange change, ForecastInputs inputs,
        WhatIfContext context)
    {
        if (change.On is not { } first || change.Frequency is not { } frequency ||
            context.SpendingAccountId is not { } accountId || change.Amount <= 0)
        {
            yield break;
        }

        string name = string.IsNullOrWhiteSpace(change.Name) ? "New bill" : change.Name;

        for (int index = 0; ; index++)
        {
            DateOnly due = Due(first, frequency, index);

            if (due > inputs.Until)
            {
                yield break;
            }

            if (due >= inputs.Today)
            {
                yield return new ForecastItem(due, accountId, -change.Amount, name, ForecastItemKind.WhatIf);
            }
        }
    }

    /// <summary>
    /// A loan. On its day, what's borrowed arrives in the spending account when it's paid to the user rather than the
    /// seller, and any deposit goes out of it. Then its repayment goes out a month after, each month for its months.
    /// Only what falls in the forecast. Nothing without a day or a spending account.
    /// </summary>
    /// <param name="change">The change.</param>
    /// <param name="inputs">What the forecast works from.</param>
    /// <param name="context">The spending account.</param>
    private static IEnumerable<ForecastItem> Loan(ScenarioChange change, ForecastInputs inputs,
        WhatIfContext context)
    {
        if (change.On is not { } arrives || context.SpendingAccountId is not { } accountId || change.Amount <= 0)
        {
            yield break;
        }

        string name = string.IsNullOrWhiteSpace(change.Name) ? "Loan" : change.Name;
        bool inForecast = arrives >= inputs.Today && arrives <= inputs.Until;

        if (inForecast && change.ArrivesInAccount == true)
        {
            yield return new ForecastItem(arrives, accountId, change.Amount, name, ForecastItemKind.WhatIf);
        }

        if (inForecast && change.Deposit is > 0)
        {
            yield return new ForecastItem(arrives, accountId, -change.Deposit.Value, $"{name} deposit",
                ForecastItemKind.WhatIf);
        }

        if (change.Repayment is not > 0 || change.Months is not > 0)
        {
            yield break;
        }

        for (int month = 1; month <= change.Months; month++)
        {
            DateOnly due = arrives.AddMonths(month);

            if (due > inputs.Until)
            {
                yield break;
            }

            if (due >= inputs.Today)
            {
                yield return new ForecastItem(due, accountId, -change.Repayment.Value, $"{name} repayment",
                    ForecastItemKind.WhatIf);
            }
        }
    }

    /// <summary>
    /// A bill's <paramref name="index"/>th payment from its first, counted from the first so a month end stays one.
    /// </summary>
    /// <param name="first">Its first payment.</param>
    /// <param name="frequency">How often it's paid.</param>
    /// <param name="index">Which payment, 0 for the first.</param>
    private static DateOnly Due(DateOnly first, BillFrequency frequency, int index) => frequency switch
    {
        BillFrequency.Weekly => first.AddDays(7 * index),
        BillFrequency.Fortnightly => first.AddDays(14 * index),
        BillFrequency.FourWeekly => first.AddDays(28 * index),
        BillFrequency.Quarterly => first.AddMonths(3 * index),
        BillFrequency.Yearly => first.AddYears(index),
        _ => first.AddMonths(index)
    };
}
