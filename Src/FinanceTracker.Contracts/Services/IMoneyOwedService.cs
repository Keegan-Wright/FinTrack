using FinanceTracker.Contracts.MoneyOwed;

namespace FinanceTracker.Contracts.Services;

/// <summary>
/// Money the user expects back for payments, which FinTrack watches for coming in.
/// </summary>
public interface IMoneyOwedService
{
    /// <summary>
    /// Everything the user expects back, still to come first by the day it's due, then what came back, newest first.
    /// </summary>
    /// <param name="cancellationToken">Stops the work.</param>
    IAsyncEnumerable<OwedMoney> GetOwedAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Starts watching for money back for a payment, ticking it off straight away when it has already come in.
    /// </summary>
    /// <param name="request">The payment, how much, who from and by when.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<OwedMoney> ExpectAsync(ExpectMoneyBack request, CancellationToken cancellationToken);

    /// <summary>
    /// The money in the user could say brought it back, the likeliest first.
    /// </summary>
    /// <param name="id">Which it is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    IAsyncEnumerable<MoneyInChoice> GetMoneyInAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Ticks it off as back, brought by money in the user chose or another way, e.g. in cash. When it's already back
    /// this changes what brought it, e.g. FinTrack matched the wrong money in.
    /// </summary>
    /// <param name="id">Which it is.</param>
    /// <param name="request">The money in that brought it back, if any.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task TickOffAsync(Guid id, TickOffMoneyBack request, CancellationToken cancellationToken);

    /// <summary>
    /// Stops watching for it.
    /// </summary>
    /// <param name="id">Which it is.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task RemoveAsync(Guid id, CancellationToken cancellationToken);
}
