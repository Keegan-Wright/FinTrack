using System.ComponentModel;
using FinanceTracker.Contracts.PayPeriods;
using FinanceTracker.Contracts.Services;

namespace FinanceTracker.Ai.Tools.Pay;

/// <summary>
/// Tools for the user's pay.
/// </summary>
/// <param name="payPeriodsService">Reads the pay, the same as the budgets page.</param>
/// <param name="pageLinks">Makes the links to the pages its results can be checked on.</param>
public sealed class PayTools(IPayPeriodsService payPeriodsService, PageLinks pageLinks)
{
    /// <summary>
    /// Goes with no pay.
    /// </summary>
    private const string NoPay =
        "FinTrack hasn't picked up any pay, which takes three payments from the same payer in three months. Say " +
        "that, rather than that the user isn't paid.";

    /// <summary>
    /// The user's pay.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    [AiTool("get_pay")]
    [Description("Shows the user's pay: how much, from whom, when it comes in, when it's next expected, and the " +
        "dates of the pay period today is in. Also any other regular income.")]
    public async Task<PaySummary> GetPayAsync(CancellationToken cancellationToken = default)
    {
        YourPay yourPay = await payPeriodsService.GetYourPayAsync(cancellationToken);
        List<PayFound> incomes = [];
        await foreach (Income income in payPeriodsService.GetIncomesAsync(cancellationToken))
        {
            incomes.Add(ToFound(income));
        }

        PayFound? pay = yourPay.Pay is null ? null : ToFound(yourPay.Pay);
        DateOnly? nextPayOn = yourPay.FollowsPay ? yourPay.CurrentPeriod.End.AddDays(1) : null;
        bool nothingFound = pay is null && incomes.Count == 0;
        return new PaySummary(pay, yourPay.FollowsPay, yourPay.CurrentPeriod.Start, yourPay.CurrentPeriod.End,
            nextPayOn, incomes, nothingFound ? NoPay : ToolText.FromBanks, pageLinks.For(ToolLinks.Budgets));
    }

    /// <summary>
    /// What a model sees of an income.
    /// </summary>
    /// <param name="income">The income.</param>
    private static PayFound ToFound(Income income)
    {
        string paidOn = income.Kind == PayDayKind.LastWorkingDay
            ? "The month's last working day"
            : $"Day {income.Day} of the month, or the working day before";
        return new PayFound(income.Name, income.AccountName, income.Amount, paidOn, income.LastPaidOn);
    }
}
