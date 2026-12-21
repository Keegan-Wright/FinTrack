using FinanceTracker.Contracts.NetWorth;
using FinanceTracker.Domain.NetWorth.Projections;
using FinanceTracker.Infrastructure.Assets;
using ContractAssetKind = FinanceTracker.Contracts.Assets.AssetKind;
using ContractSettings = FinanceTracker.Contracts.NetWorth.ProjectionSettings;
using DomainAssetKind = FinanceTracker.Domain.Assets.AssetKind;
using DomainSettings = FinanceTracker.Domain.NetWorth.Projections.ProjectionSettings;

namespace FinanceTracker.Infrastructure.NetWorth;

/// <summary>
/// Maps a net worth projection and its settings between the domain and contracts.
/// </summary>
internal static class ProjectionMapper
{
    /// <summary>
    /// The settings as the user sees them, a rate for every kind of asset, empty where it follows inflation.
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
                Rate = settings.GrowthRates.For(x)
            })
            .ToList(),
        MonthlySaving = settings.MonthlySaving,
        AddFreedPayments = settings.AddFreedPayments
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
    /// A debt the projection pays off.
    /// </summary>
    /// <param name="payoff">The payoff.</param>
    public static ProjectionPayoff ToContract(ProjectedPayoff payoff) => new()
    {
        Name = payoff.Name,
        On = payoff.On
    };

    /// <summary>
    /// The rate given for <paramref name="kind"/>, null when it's left out.
    /// </summary>
    /// <param name="rates">The rates given.</param>
    /// <param name="kind">The kind.</param>
    private static decimal? RateFor(IReadOnlyList<ProjectionGrowthRate> rates, ContractAssetKind kind) =>
        rates.FirstOrDefault(x => x.Kind == kind)?.Rate;
}
