using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Domain.NetWorth.Projections;
using FinanceTracker.Infrastructure.Assets;
using ContractAssetKind = FinanceTracker.Contracts.Assets.AssetKind;
using ContractBreakdown = FinanceTracker.Contracts.NetWorth.ProjectionBreakdown;
using ContractGoal = FinanceTracker.Contracts.NetWorth.ProjectionGoal;
using ContractSettings = FinanceTracker.Contracts.NetWorth.ProjectionSettings;
using ContractWithdrawal = FinanceTracker.Contracts.NetWorth.ProjectionWithdrawal;
using DomainAssetKind = FinanceTracker.Domain.Assets.AssetKind;
using DomainBreakdown = FinanceTracker.Domain.NetWorth.Projections.ProjectionBreakdown;
using DomainGoal = FinanceTracker.Domain.NetWorth.Projections.ProjectionGoal;
using DomainSettings = FinanceTracker.Domain.NetWorth.Projections.ProjectionSettings;
using DomainWithdrawal = FinanceTracker.Domain.NetWorth.Projections.ProjectionWithdrawal;

namespace FinanceTracker.Infrastructure.NetWorth;

/// <summary>
/// Maps a net worth projection and its settings between the domain and contracts.
/// </summary>
internal static class ProjectionMapper
{
    /// <summary>
    /// The settings as the user sees them, a rate for every kind of asset, empty where it follows inflation,
    /// and how far each strays.
    /// </summary>
    /// <param name="settings">The settings.</param>
    public static ContractSettings ToContract(DomainSettings settings) => new()
    {
        BornIn = settings.BornIn,
        TargetAge = settings.TargetAge,
        Inflation = settings.Inflation,
        GrowthRates = Enum.GetValues<DomainAssetKind>()
            .Select(x => new ProjectionGrowthRate
            {
                Kind = AssetMapper.ToContract(x),
                Rate = settings.GrowthRates.For(x),
                Swing = settings.Swings.For(x)
            })
            .ToList(),
        MonthlySaving = settings.MonthlySaving,
        AddFreedPayments = settings.AddFreedPayments,
        AddedRises = settings.AddedStaysLevel != true,
        Goal = ToContract(settings.Goal),
        Withdrawals = settings.Withdrawals.Select(ToContract).ToList()
    };

    /// <summary>
    /// The growth rates given, a kind left out following inflation.
    /// </summary>
    /// <param name="rates">The rates given.</param>
    public static ProjectionGrowthRates ToDomain(IReadOnlyList<ProjectionGrowthRate> rates) => new(
        RateFor(rates, ContractAssetKind.Property),
        RateFor(rates, ContractAssetKind.Pension),
        RateFor(rates, ContractAssetKind.Investments),
        RateFor(rates, ContractAssetKind.Vehicle),
        RateFor(rates, ContractAssetKind.Cash),
        RateFor(rates, ContractAssetKind.Other));

    /// <summary>
    /// The swings given, a kind left out or empty starting with its rough figure.
    /// </summary>
    /// <param name="rates">The rates given, with their swings.</param>
    public static ProjectionSwings ToSwings(IReadOnlyList<ProjectionGrowthRate> rates) => new(
        SwingFor(rates, ContractAssetKind.Property),
        SwingFor(rates, ContractAssetKind.Pension),
        SwingFor(rates, ContractAssetKind.Investments),
        SwingFor(rates, ContractAssetKind.Vehicle),
        SwingFor(rates, ContractAssetKind.Cash),
        SwingFor(rates, ContractAssetKind.Other));

    /// <summary>
    /// The goal given, null for none.
    /// </summary>
    /// <param name="goal">The goal.</param>
    public static DomainGoal? ToDomain(ContractGoal? goal)
    {
        if (goal is null)
        {
            return null;
        }

        return new DomainGoal(goal.Amount, goal.Age, goal.LeavesHomeOut);
    }

    /// <summary>
    /// A withdrawal given.
    /// </summary>
    /// <param name="withdrawal">The withdrawal.</param>
    public static DomainWithdrawal ToDomain(ContractWithdrawal withdrawal) =>
        new(withdrawal.Name.Trim(), withdrawal.Amount, withdrawal.Age, AssetMapper.ToDomain(withdrawal.TakenFrom),
            withdrawal.IsKeptAsCash);

    /// <summary>
    /// A point of the projection, to the nearest pound, as pence would claim more than an estimate knows.
    /// </summary>
    /// <param name="year">The point.</param>
    public static ProjectionPoint ToContract(ProjectionYear year) => new()
    {
        On = year.On,
        Age = year.Age,
        Low = Math.Round(year.Low),
        Middle = Math.Round(year.Middle),
        High = Math.Round(year.High),
        WithoutHome = Math.Round(year.WithoutHome)
    };

    /// <summary>
    /// What takes net worth from today's to the end, to the nearest pound.
    /// </summary>
    /// <param name="breakdown">The breakdown.</param>
    public static ContractBreakdown ToContract(DomainBreakdown breakdown)
    {
        DomainBreakdown rounded = breakdown.Rounded();

        return new ContractBreakdown
        {
            Today = rounded.Today,
            PaidIntoAssets = rounded.PaidIntoAssets,
            Saved = rounded.Saved,
            Growth = rounded.Growth,
            DebtsPaidOff = rounded.DebtsPaidOff,
            FreedPayments = rounded.FreedPayments,
            Withdrawn = rounded.Withdrawn,
            End = rounded.End
        };
    }

    /// <summary>
    /// A debt the projection pays off.
    /// </summary>
    /// <param name="payoff">The payoff.</param>
    public static ProjectionPayoff ToContract(ProjectedPayoff payoff) => new()
    {
        Name = payoff.Name,
        On = payoff.On
    };

    /// <summary>
    /// The goal as the user sees it, null for none.
    /// </summary>
    /// <param name="goal">The goal.</param>
    private static ContractGoal? ToContract(DomainGoal? goal)
    {
        if (goal is null)
        {
            return null;
        }

        return new ContractGoal { Amount = goal.Amount, Age = goal.Age, LeavesHomeOut = goal.LeavesHomeOut };
    }

    /// <summary>
    /// A withdrawal as the user sees it.
    /// </summary>
    /// <param name="withdrawal">The withdrawal.</param>
    private static ContractWithdrawal ToContract(DomainWithdrawal withdrawal) => new()
    {
        Name = withdrawal.Name,
        Amount = withdrawal.Amount,
        Age = withdrawal.Age,
        TakenFrom = AssetMapper.ToContract(withdrawal.TakenFrom),
        IsKeptAsCash = withdrawal.IsKeptAsCash
    };

    /// <summary>
    /// The swing given for <paramref name="kind"/>, null when it's left out.
    /// </summary>
    /// <param name="rates">The rates given, with their swings.</param>
    /// <param name="kind">The kind.</param>
    private static decimal? SwingFor(IReadOnlyList<ProjectionGrowthRate> rates, ContractAssetKind kind) =>
        rates.FirstOrDefault(x => x.Kind == kind)?.Swing;

    /// <summary>
    /// The rate given for <paramref name="kind"/>, null when it's left out.
    /// </summary>
    /// <param name="rates">The rates given.</param>
    /// <param name="kind">The kind.</param>
    private static decimal? RateFor(IReadOnlyList<ProjectionGrowthRate> rates, ContractAssetKind kind) =>
        rates.FirstOrDefault(x => x.Kind == kind)?.Rate;
}
