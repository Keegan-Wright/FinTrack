using FinanceTracker.Contracts.Assets;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// What the signed in user owns that isn't synced, e.g. their home or a pension, and what each is worth over time.
/// Net worth counts each from its first value on, see <see cref="INetWorthService"/>. Their own, and those another
/// person shares with them. A shared one is changed only when its owner allows changes, and deleted only by its owner.
/// </summary>
public interface IAssetsService
{
    /// <summary>
    /// All of the user's assets and those shared with them, by name.
    /// </summary>
    IAsyncEnumerable<Asset> GetAssetsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// One of the user's assets, or one shared with them.
    /// </summary>
    /// <exception cref="NotFoundException">The user can't see an asset with <paramref name="id"/>.</exception>
    Task<Asset> GetAssetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Adds an asset with its first value. Validate the request with <see cref="Validation.NewAssetValidator"/>
    /// first.
    /// </summary>
    /// <returns>The asset as stored, with its new id.</returns>
    /// <exception cref="InvalidOperationException">Its value is for a day after today.</exception>
    /// <exception cref="NameTakenException">The user already has an asset called that, in any case.</exception>
    Task<Asset> AddAssetAsync(NewAsset asset, CancellationToken cancellationToken);

    /// <summary>
    /// Changes one of the user's assets' name, kind and reminder. Validate the request with
    /// <see cref="Validation.SaveAssetValidator"/> first.
    /// </summary>
    /// <exception cref="NotFoundException">The user can't change an asset with <paramref name="id"/>.</exception>
    /// <exception cref="NameTakenException">Its owner already has another asset called that, in any case.
    /// </exception>
    Task<Asset> UpdateAssetAsync(Guid id, SaveAsset asset, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes one of the user's assets, and with it its history. Net worth no longer counts it on any day.
    /// </summary>
    /// <exception cref="NotFoundException">The user has no asset with <paramref name="id"/>.</exception>
    Task DeleteAssetAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Says what one of the user's assets is worth from a day on, replacing a value already given for that day.
    /// Validate the request with <see cref="Validation.SetAssetValueValidator"/> first.
    /// </summary>
    /// <returns>The asset as it is now.</returns>
    /// <exception cref="NotFoundException">The user can't change an asset with <paramref name="id"/>.</exception>
    /// <exception cref="InvalidOperationException">The day is after today.</exception>
    Task<Asset> SetValueAsync(Guid id, SetAssetValue value, CancellationToken cancellationToken);

    /// <summary>
    /// The user says which asset a transaction paid money into or took it out of, or that it's for none. Rules leave
    /// it alone after.
    /// </summary>
    /// <returns>The transaction as it is now.</returns>
    /// <exception cref="NotFoundException">The user can't change a transaction with <paramref name="transactionId"/>,
    /// or can't change an asset with <see cref="PayIntoAsset.AssetId"/>.</exception>
    Task<Transactions.Transaction> PayIntoAssetAsync(Guid transactionId, PayIntoAsset payment,
        CancellationToken cancellationToken);

    /// <summary>
    /// Takes the value given for <paramref name="on"/> out of one of the user's assets' history.
    /// </summary>
    /// <returns>The asset as it is now.</returns>
    /// <exception cref="NotFoundException">The user can't change an asset with <paramref name="id"/>, or it has no
    /// value for that day.</exception>
    /// <exception cref="InvalidOperationException">It's the asset's only value.</exception>
    Task<Asset> RemoveValueAsync(Guid id, DateOnly on, CancellationToken cancellationToken);
}
