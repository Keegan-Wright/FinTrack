using System.Globalization;
using FinanceTracker.Client.Common.Components;
using FinanceTracker.Client.Components.Bills;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Transactions;

namespace FinanceTracker.Client.Components.Debts;

/// <summary>
/// How debts read on screen what's owed, its terms, when it's paid off and what paying more would do.
/// </summary>
public static class DebtText
{
    /// <summary>
    /// e.g. <c>£900.00 left of £1,000.00</c>.
    /// </summary>
    /// <param name="debt">The debt.</param>
    public static string OwedOf(Debt debt) =>
        $"{CurrencyFormatter.Format(debt.Owed)} left of {CurrencyFormatter.Format(debt.StartingBalance)}";

    /// <summary>
    /// How much is paid off, 0 to 1.
    /// </summary>
    /// <param name="debt">The debt.</param>
    public static double Progress(Debt debt) => Math.Clamp((double)debt.PaidOffPercent / 100, 0, 1);

    /// <summary>
    /// Whether nothing's owed.
    /// </summary>
    /// <param name="debt">The debt.</param>
    public static bool IsPaidOff(Debt debt) => debt.Owed <= 0;

    /// <summary>
    /// e.g. <c>Car Finance Co · 6.9% APR · £250.00 a month</c>, with the account its balance comes from when linked.
    /// </summary>
    /// <param name="debt">The debt.</param>
    public static string Terms(Debt debt)
    {
        List<string> parts = [];

        if (!string.IsNullOrWhiteSpace(debt.Lender))
        {
            parts.Add(debt.Lender);
        }

        parts.Add(Rate(debt.InterestRate));
        parts.Add($"{CurrencyFormatter.Format(debt.MonthlyPayment)} a month");

        if (debt.AccountId is not null)
        {
            parts.Add($"Balance from {debt.AccountName ?? "a removed account"}");
        }

        return string.Join(" · ", parts);
    }

    /// <summary>
    /// A mortgage's loan to value and deal end, e.g. <c>Mortgage · 72% loan to value · Deal ends 1 Mar 2027</c>. Null
    /// when it isn't a mortgage.
    /// </summary>
    /// <param name="debt">The debt.</param>
    /// <param name="today">Today where the user is.</param>
    public static string? Mortgage(Debt debt, DateOnly today)
    {
        if (!debt.IsMortgage)
        {
            return null;
        }

        List<string> parts = ["Mortgage"];

        if (debt.LoanToValue is { } loanToValue)
        {
            parts.Add($"{Percent(loanToValue.Percent)} loan to value");
        }

        if (DealEnds(debt, today) is { } dealEnds)
        {
            parts.Add(dealEnds);
        }

        return string.Join(" · ", parts);
    }

    /// <summary>
    /// When a mortgage's deal ends, e.g. <c>Deal ends 1 Mar 2027</c> or <c>Deal ended 1 Mar 2026</c>. Null when the
    /// user hasn't said.
    /// </summary>
    /// <param name="debt">The debt.</param>
    /// <param name="today">Today where the user is.</param>
    public static string? DealEnds(Debt debt, DateOnly today)
    {
        if (debt.DealEndsOn is not { } dealEnds)
        {
            return null;
        }

        if (dealEnds < today)
        {
            return $"Deal ended {Day(dealEnds)}";
        }

        return $"Deal ends {Day(dealEnds)}";
    }

    /// <summary>
    /// Whether a mortgage's deal ends within <paramref name="days"/>, time to look at new deals.
    /// </summary>
    /// <param name="debt">The debt.</param>
    /// <param name="today">Today where the user is.</param>
    /// <param name="days">How many days ahead counts as soon.</param>
    public static bool DealEndsSoon(Debt debt, DateOnly today, int days) =>
        debt.DealEndsOn is { } dealEnds && dealEnds >= today && dealEnds.DayNumber - today.DayNumber <= days;

    /// <summary>
    /// What's owed against the property, e.g. <c>72.4% of Home's £250,000.00</c>.
    /// </summary>
    /// <param name="loanToValue">The loan to value.</param>
    /// <param name="propertyName">The property's name.</param>
    public static string LoanToValue(DebtLoanToValue loanToValue, string? propertyName)
    {
        string value = CurrencyFormatter.Format(loanToValue.PropertyValue);

        if (propertyName is null)
        {
            return $"{Percent(loanToValue.Percent)} of the property's {value}";
        }

        return $"{Percent(loanToValue.Percent)} of {propertyName}'s {value}";
    }

    /// <summary>
    /// How much more paying off reaches the next band down, e.g. <c>Pay off £4,200.00 more to reach 75%</c>, or that
    /// it's in the lowest.
    /// </summary>
    /// <param name="loanToValue">The loan to value.</param>
    public static string NextBand(DebtLoanToValue loanToValue)
    {
        if (loanToValue.NextBand is not { } band || loanToValue.ToNextBand is not { } toBand)
        {
            return "It's in the lowest band lenders usually price at";
        }

        return $"Pay off {CurrencyFormatter.Format(toBand)} more to reach {band}%, which can mean a better rate";
    }

    /// <summary>
    /// A percentage to 1 place, e.g. <c>72.4%</c>, or <c>72%</c> when whole.
    /// </summary>
    /// <param name="percent">The percentage.</param>
    private static string Percent(decimal percent) =>
        $"{percent.ToString("0.#", CultureInfo.CurrentCulture)}%";

    /// <summary>
    /// e.g. <c>6.9% APR</c>, or <c>No interest</c>.
    /// </summary>
    /// <param name="interestRate">The yearly rate (APR) as a percentage.</param>
    public static string Rate(decimal interestRate)
    {
        if (interestRate == 0)
        {
            return "No interest";
        }

        return $"{interestRate.ToString("0.##", CultureInfo.CurrentCulture)}% APR";
    }

    /// <summary>
    /// When it's paid off, e.g. <c>Paid off by Mar 2028, 18 more payments</c>.
    /// </summary>
    /// <param name="forecast">The forecast.</param>
    public static string Forecast(DebtForecast forecast)
    {
        if (forecast.PaidOffOn is not { } paidOffOn || forecast.Months is not { } months)
        {
            return "Never paid off at this payment, it doesn't cover the interest";
        }

        if (months == 0)
        {
            return "Paid off";
        }

        string payments = months == 1 ? "1 more payment" : $"{months} more payments";

        return $"Paid off by {Month(paidOffOn)}, {payments}";
    }

    /// <summary>
    /// e.g. <c>£123.45 interest still to pay</c>, null when there's none or it's never paid off.
    /// </summary>
    /// <param name="forecast">The forecast.</param>
    public static string? InterestToPay(DebtForecast forecast)
    {
        if (forecast.Interest is not { } interest || interest <= 0)
        {
            return null;
        }

        return $"{CurrencyFormatter.Format(interest)} interest still to pay";
    }

    /// <summary>
    /// How the forecast stands against the pay-off goal, null without a goal or once it's paid off.
    /// </summary>
    /// <param name="debt">The debt.</param>
    public static string? Goal(Debt debt)
    {
        if (debt.PayOffGoal is not { } goal || IsPaidOff(debt))
        {
            return null;
        }

        if (debt.OnTrack == true)
        {
            return $"On track for your goal of {Month(goal)}";
        }

        return $"Behind your goal of {Month(goal)}";
    }

    /// <summary>
    /// What paying <paramref name="oneOffPayment"/> now and <paramref name="monthlyPayment"/> a month does against its
    /// forecast now, e.g. <c>At £300.00 a month it's paid off by Oct 2027, 7 months sooner, saving £120.00
    /// interest</c>.
    /// </summary>
    /// <param name="now">The forecast paying what's paid now.</param>
    /// <param name="payingMore">The forecast paying more.</param>
    /// <param name="monthlyPayment">What would be paid each month.</param>
    /// <param name="oneOffPayment">What would be paid off now on top, 0 for nothing.</param>
    public static string Compare(DebtForecast now, DebtForecast payingMore, decimal monthlyPayment,
        decimal oneOffPayment = 0)
    {
        string paying = $"At {CurrencyFormatter.Format(monthlyPayment)} a month";

        if (oneOffPayment > 0)
        {
            paying = $"With {CurrencyFormatter.Format(oneOffPayment)} now and " +
                     $"{CurrencyFormatter.Format(monthlyPayment)} a month";
        }

        if (payingMore.PaidOffOn is not { } paidOffOn || payingMore.Months is not { } months)
        {
            return $"{paying} it's never paid off, that doesn't cover the interest";
        }

        string paidOff = $"{paying} it's paid off by {Month(paidOffOn)}";

        if (now.Months is not { } monthsNow)
        {
            return $"{paidOff}, when now it never is";
        }

        int sooner = monthsNow - months;

        if (sooner <= 0)
        {
            return $"{paidOff}, no sooner than now";
        }

        string soonerText = sooner == 1 ? "1 month sooner" : $"{sooner} months sooner";
        decimal saved = (now.Interest ?? 0) - (payingMore.Interest ?? 0);

        if (saved <= 0)
        {
            return $"{paidOff}, {soonerText}";
        }

        return $"{paidOff}, {soonerText}, saving {CurrencyFormatter.Format(saved)} interest";
    }

    /// <summary>
    /// e.g. <c>Car loan</c>, or <c>No debt</c> when the user said it pays none.
    /// </summary>
    /// <param name="debt">The debt.</param>
    public static string Label(TransactionDebt debt) => debt.DebtName ?? "No debt";

    /// <summary>
    /// Who said a transaction pays a debt, e.g. <c>Chosen by you</c> or <c>By your rule Car loan</c>.
    /// </summary>
    /// <param name="decidedBy">Who decided.</param>
    /// <param name="ruleName">The rule that decided, null when it wasn't one.</param>
    /// <param name="ownerName">Whose debt it is when it's the other person's, null when it's the user's.</param>
    public static string Reason(TransferDecidedBy decidedBy, string? ruleName, string? ownerName = null)
    {
        if (decidedBy == TransferDecidedBy.Rule)
        {
            return $"By {BillText.Whose(ownerName)} rule {ruleName}";
        }

        return $"Chosen by {BillText.Who(ownerName)}";
    }

    /// <summary>
    /// For screen readers, e.g. <c>Car loan, £900.00 left of £1,000.00</c>.
    /// </summary>
    /// <param name="debt">The debt.</param>
    public static string BarLabel(Debt debt) => $"{debt.Name}, {OwedOf(debt)}";

    /// <summary>
    /// The month, e.g. <c>Nov 2026</c>.
    /// </summary>
    /// <param name="day">Any day in it.</param>
    public static string Month(DateOnly day) => day.ToString("MMM yyyy", CultureInfo.CurrentCulture);

    /// <summary>
    /// The day, e.g. <c>17 Nov 2026</c>.
    /// </summary>
    /// <param name="day">The day.</param>
    public static string Day(DateOnly day) => day.ToString("d MMM yyyy", CultureInfo.CurrentCulture);

    /// <summary>
    /// Whose a shared debt is and what the user can do, e.g. <c>Jane Doe's · you can change it</c>.
    /// </summary>
    /// <param name="sharedBy">Who shared it.</param>
    /// <param name="canChange">Whether the user can change it.</param>
    public static string SharedText(string sharedBy, bool canChange)
    {
        if (canChange)
        {
            return $"{sharedBy}'s · you can change it";
        }

        return $"{sharedBy}'s · you can see it";
    }

    /// <summary>
    /// How a debt reads where one is picked, with whose it is when it's someone else's, e.g. <c>Car loan · Jane
    /// Doe's</c>.
    /// </summary>
    /// <param name="debt">The debt.</param>
    public static string PickerLabel(Debt debt)
    {
        ArgumentNullException.ThrowIfNull(debt);

        if (debt.SharedBy is { } sharedBy)
        {
            return $"{debt.Name} · {sharedBy}'s";
        }

        return debt.Name;
    }
}
