using FinanceTracker.Contracts.Documents;
using FinanceTracker.Contracts.Renewals;

namespace FinanceTracker.Client.Components.Documents;

/// <summary>
/// A renewal with the documents kept with it, as the documents page lists it.
/// </summary>
/// <param name="Renewal">The renewal.</param>
/// <param name="Documents">Its documents.</param>
public sealed record DocumentedRenewal(Renewal Renewal, List<Document> Documents);
