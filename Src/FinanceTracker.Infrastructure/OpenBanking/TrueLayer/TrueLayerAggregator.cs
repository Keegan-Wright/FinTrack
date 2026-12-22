using System.Runtime.CompilerServices;
using FinanceTracker.Contracts.OpenBanking;
using FinanceTracker.Domain.OpenBanking.Accounts;
using FinanceTracker.Domain.OpenBanking.Connections;
using FinanceTracker.Domain.OpenBanking.Transactions;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.OpenBanking.TrueLayer.Contracts;

namespace FinanceTracker.Infrastructure.OpenBanking.TrueLayer;

/// <summary>
/// Reaches banks through TrueLayer, mapping its answers into FinTrack's shapes. Cards are separate endpoints of
/// their own and need the <c>cards</c> scope.
/// </summary>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<IBankAggregator>]
public sealed class TrueLayerAggregator : IBankAggregator
{
    /// <summary>
    /// The consent scope that lets a connection read its cards. Connections without it aren't asked for cards.
    /// </summary>
    private const string CardsScope = "cards";

    private readonly ITrueLayerApiService _trueLayerApiService;
    private readonly TrueLayerOpenBankingConfiguration _trueLayerOpenBankingConfiguration;

    /// <param name="trueLayerApiService">Calls TrueLayer.</param>
    /// <param name="trueLayerOpenBankingConfiguration">TrueLayer's settings.</param>
    public TrueLayerAggregator(ITrueLayerApiService trueLayerApiService,
        TrueLayerOpenBankingConfiguration trueLayerOpenBankingConfiguration)
    {
        _trueLayerApiService = trueLayerApiService;
        _trueLayerOpenBankingConfiguration = trueLayerOpenBankingConfiguration;
    }

    /// <inheritdoc/>
    public BankAggregator Kind => BankAggregator.TrueLayer;

    /// <inheritdoc/>
    public bool ConnectsOneBankAtATime => false;

    /// <inheritdoc/>
    public bool GivesRecurringPayments => true;

    /// <inheritdoc/>
    public bool IsConfigured => _trueLayerOpenBankingConfiguration.IsConfigured;

    /// <inheritdoc/>
    public async IAsyncEnumerable<OpenBankingProvider> GetBanksAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (ExternalOpenBankingProvider provider in _trueLayerApiService
                           .GetAvailableProvidersAsync(cancellationToken).WithCancellation(cancellationToken))
        {
            yield return await provider.ToContractAsync(cancellationToken);
        }
    }

    /// <inheritdoc/>
    public Task<string> GetAuthUrlAsync(IEnumerable<string> providerIds, IEnumerable<string> scopes, string state,
        CancellationToken cancellationToken) =>
        Task.FromResult(_trueLayerApiService.BuildAuthUrl(providerIds, scopes, state));

    /// <inheritdoc/>
    public async Task<AggregatorTokens> ExchangeCodeAsync(string accessCode, CancellationToken cancellationToken)
    {
        ExternalOpenBankingAccessResponse tokens =
            await _trueLayerApiService.ExchangeCodeForAccessTokenAsync(accessCode, cancellationToken);

        return tokens.ToTokens();
    }

    /// <inheritdoc/>
    public async Task<AggregatorTokens> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        ExternalOpenBankingAccessResponse tokens =
            await _trueLayerApiService.GetAccessTokenByRefreshTokenAsync(refreshToken, cancellationToken);

        return tokens.ToTokens();
    }

    /// <inheritdoc/>
    /// <remarks>TrueLayer's renewal link takes no state, so none comes back with the code.</remarks>
    public Task<string> GetRenewalUrlAsync(string refreshToken, string state, CancellationToken cancellationToken) =>
        _trueLayerApiService.GetReauthenticationUrlAsync(refreshToken, cancellationToken);

    /// <inheritdoc/>
    /// <remarks>TrueLayer ends a connection with its access token, so a fresh one is got first.</remarks>
    public async Task RevokeAsync(string refreshToken, CancellationToken cancellationToken)
    {
        ExternalOpenBankingAccessResponse tokens =
            await _trueLayerApiService.GetAccessTokenByRefreshTokenAsync(refreshToken, cancellationToken);

        await _trueLayerApiService.DeleteConnectionAsync(tokens.AccessToken, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<AggregatorConnection>> GetConnectionsAsync(string accessToken,
        CancellationToken cancellationToken)
    {
        ExternalOpenBankingAccountConnectionResponse response =
            await _trueLayerApiService.GetProviderInformation(accessToken, cancellationToken);

        List<AggregatorConnection> connections = [];

        await foreach (ExternalOpenBankingAccountConnection connection in

                       (response.Results ?? throw new InvalidOperationException())
                       .WithCancellation(cancellationToken))
        {
            connections.Add(await connection.ToConnectionAsync(cancellationToken));
        }

        return connections;
    }

    /// <inheritdoc/>
    public Task<byte[]> GetLogoAsync(string logoUri, CancellationToken cancellationToken) =>
        _trueLayerApiService.GetProviderLogoAsync(logoUri, cancellationToken);

    /// <inheritdoc/>
    public async Task<List<AggregatorAccount>> GetAccountsAsync(string accessToken,
        CancellationToken cancellationToken)
    {
        ExternalOpenBankingListAllAccountsResponse response =
            await _trueLayerApiService.GetAllAccountsAsync(accessToken, cancellationToken);

        return await ListAsync(response.Results, static x => x.ToAccount(), cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<AggregatorCard>> GetCardsAsync(BankAuthorisation authorisation, string accessToken,
        CancellationToken cancellationToken)
    {
        if (!authorisation.Scopes.Contains(CardsScope))
        {
            return [];
        }

        ExternalOpenBankingListAllCardsResponse response =
            await _trueLayerApiService.GetAllCardsAsync(accessToken, cancellationToken);

        return await ListAsync(response.Results, static x => x.ToCard(), cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<AccountBalance>> GetBalancesAsync(BankAccount account, string accessToken,
        CancellationToken cancellationToken)
    {
        if (account.Kind == BankAccountKind.Card)
        {
            ExternalOpenBankingGetAccountBalanceResponse card =
                await _trueLayerApiService.GetCardBalanceAsync(ExternalIdOf(account), accessToken, cancellationToken);

            return await ListAsync(card.Results, static x => x.ToCardBalance(), cancellationToken);
        }

        ExternalOpenBankingGetAccountBalanceResponse response =
            await _trueLayerApiService.GetAccountBalanceAsync(ExternalIdOf(account), accessToken, cancellationToken);

        return await ListAsync(response.Results, static x => x.ToAccountBalance(), cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<TransactionDetails>> GetTransactionsAsync(BankAccount account, string accessToken,
        DateTime? from, CancellationToken cancellationToken)
    {
        ExternalOpenBankingAccountTransactionsResponse response;

        if (account.Kind == BankAccountKind.Card)
        {
            response = await _trueLayerApiService.GetCardTransactionsAsync(ExternalIdOf(account), accessToken, from,
                cancellationToken);
        }
        else
        {
            response = await _trueLayerApiService.GetAccountTransactionsAsync(ExternalIdOf(account), accessToken, from,
                cancellationToken);
        }

        return await ToDetailsAsync(account, response, isPending: false, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<TransactionDetails>> GetPendingTransactionsAsync(BankAccount account, string accessToken,
        CancellationToken cancellationToken)
    {
        ExternalOpenBankingAccountTransactionsResponse response;

        if (account.Kind == BankAccountKind.Card)
        {
            response = await _trueLayerApiService.GetCardPendingTransactionsAsync(ExternalIdOf(account), accessToken,
                null, cancellationToken);
        }
        else
        {
            response = await _trueLayerApiService.GetAccountPendingTransactionsAsync(ExternalIdOf(account),
                accessToken, null, cancellationToken);
        }

        return await ToDetailsAsync(account, response, isPending: true, cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<StandingOrderDetails>> GetStandingOrdersAsync(BankAccount account, string accessToken,
        CancellationToken cancellationToken)
    {
        ExternalOpenBankingAccountStandingOrdersResponse response =
            await _trueLayerApiService.GetAccountStandingOrdersAsync(ExternalIdOf(account), accessToken,
                cancellationToken);

        return await ListAsync(response.Results, static x => x.ToDetails(), cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<List<DirectDebitDetails>> GetDirectDebitsAsync(BankAccount account, string accessToken,
        CancellationToken cancellationToken)
    {
        ExternalOpenBankingAccountDirectDebitsResponse response =
            await _trueLayerApiService.GetAccountDirectDebitsAsync(ExternalIdOf(account), accessToken,
                cancellationToken);

        return await ListAsync(response.Results, static x => x.ToDetails(), cancellationToken);
    }

    /// <summary>
    /// The account's id with TrueLayer.
    /// </summary>
    /// <param name="account">The account or card.</param>
    /// <exception cref="InvalidOperationException">It hasn't been seen through TrueLayer.</exception>
    private string ExternalIdOf(BankAccount account) =>
        account.ExternalIdThrough(Kind)
        ?? throw new InvalidOperationException($"Account {account.Id} has no id with {Kind}.");

    /// <summary>
    /// The transactions in our terms, a card's signed by their type.
    /// </summary>
    /// <param name="account">The account or card.</param>
    /// <param name="response">What TrueLayer sent.</param>
    /// <param name="isPending">Whether they're pending.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<List<TransactionDetails>> ToDetailsAsync(BankAccount account,
        ExternalOpenBankingAccountTransactionsResponse response, bool isPending, CancellationToken cancellationToken)
    {
        List<TransactionDetails> details = [];

        if (response.Results is null)
        {
            return details;
        }

        await foreach (ExternalOpenBankingAccountTransaction transaction in response.Results
                           .WithCancellation(cancellationToken))
        {
            if (account.Kind == BankAccountKind.Card)
            {
                details.Add(await transaction.ToCardDetailsAsync(isPending, cancellationToken));
            }
            else
            {
                details.Add(await transaction.ToDetailsAsync(isPending, cancellationToken));
            }
        }

        return details;
    }

    /// <summary>
    /// Each of TrueLayer's results mapped, none when it sent none.
    /// </summary>
    /// <typeparam name="TExternal">TrueLayer's shape.</typeparam>
    /// <typeparam name="T">Ours.</typeparam>
    /// <param name="results">TrueLayer's results.</param>
    /// <param name="map">Maps one.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<List<T>> ListAsync<TExternal, T>(IAsyncEnumerable<TExternal>? results,
        Func<TExternal, T> map, CancellationToken cancellationToken)
    {
        if (results is null)
        {
            return [];
        }

        return await results.Select(map).ToListAsync(cancellationToken);
    }
}
