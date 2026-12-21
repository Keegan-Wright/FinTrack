using ContractBillFrequency = FinanceTracker.Contracts.Bills.BillFrequency;
using DomainBillFrequency = FinanceTracker.Domain.Bills.BillFrequency;
using ContractScenario = FinanceTracker.Contracts.Forecasting.ForecastScenario;
using ContractScenarioChange = FinanceTracker.Contracts.Forecasting.ScenarioChange;
using ContractScenarioChangeKind = FinanceTracker.Contracts.Forecasting.ScenarioChangeKind;
using DomainScenario = FinanceTracker.Domain.Forecasting.ForecastScenario;
using DomainScenarioChange = FinanceTracker.Domain.Forecasting.ScenarioChange;
using DomainScenarioChangeKind = FinanceTracker.Domain.Forecasting.ScenarioChangeKind;

namespace FinanceTracker.Infrastructure.Forecasting;

/// <summary>
/// Between the domain's what ifs and their contracts. The change kinds share values, so they map by value.
/// </summary>
internal static class ForecastScenarioMapper
{
    /// <summary>
    /// A change as the domain tries it, its name trimmed and an empty one left out.
    /// </summary>
    /// <param name="change">The change.</param>
    public static DomainScenarioChange ToDomain(ContractScenarioChange change)
    {
        ArgumentNullException.ThrowIfNull(change);

        string? name = change.Name?.Trim();

        if (string.IsNullOrEmpty(name))
        {
            name = null;
        }

        return new DomainScenarioChange((DomainScenarioChangeKind)change.Kind, change.TargetId, change.Amount,
            change.On, name, (DomainBillFrequency?)change.Frequency, change.Repayment, change.Months, change.Deposit,
            change.ArrivesInAccount);
    }

    /// <summary>
    /// A change as the API sends it.
    /// </summary>
    /// <param name="change">The change.</param>
    public static ContractScenarioChange ToContract(DomainScenarioChange change)
    {
        ArgumentNullException.ThrowIfNull(change);

        return new ContractScenarioChange
        {
            Kind = (ContractScenarioChangeKind)change.Kind,
            TargetId = change.TargetId,
            Amount = change.Amount,
            On = change.On,
            Name = change.Name,
            Frequency = (ContractBillFrequency?)change.Frequency,
            Repayment = change.Repayment,
            Months = change.Months,
            Deposit = change.Deposit,
            ArrivesInAccount = change.ArrivesInAccount
        };
    }

    /// <summary>
    /// A saved what if as the API sends it.
    /// </summary>
    /// <param name="scenario">The what if.</param>
    public static ContractScenario ToContract(DomainScenario scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        return new ContractScenario
        {
            Id = scenario.Id,
            Name = scenario.Name,
            Changes = [.. scenario.Changes.Select(ToContract)]
        };
    }
}
