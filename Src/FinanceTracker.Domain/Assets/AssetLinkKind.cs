namespace FinanceTracker.Domain.Assets;

/// <summary>
/// What a transaction linked to an asset is to it, see <see cref="AssetPayment"/>. One or the other, never both, so the
/// same money never counts twice.
/// </summary>
public enum AssetLinkKind
{
    /// <summary>
    /// Money paid into the asset or taken out of it, which changes its value.
    /// </summary>
    Value = 0,

    /// <summary>
    /// A cost of owning it, e.g. fuel or repairs, which leaves its value alone. Money in, e.g. a refund, takes off.
    /// </summary>
    Cost = 1
}
