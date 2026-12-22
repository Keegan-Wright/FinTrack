using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Budgets;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.Documents;
using FinanceTracker.Contracts.Rules;
using FinanceTracker.Contracts.SavedViews;
using FinanceTracker.Contracts.SavingsGoals;
using FinanceTracker.Contracts.Search;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Domain.Search;
using FinanceTracker.Generated.Attributes;
using FinanceTracker.Generated.Enums;
using FinanceTracker.Infrastructure.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using HouseholdMember = FinanceTracker.Contracts.HouseholdMember.HouseholdMember;

namespace FinanceTracker.Infrastructure.Search;

/// <inheritdoc cref="ISearchService"/>
/// <remarks>
/// Names come through each kind's own service, so what's shared with the user is found by the same rules as on its
/// page.
/// </remarks>
[InjectionCategory(InjectionCategoryType.Service, ServiceDestinationType.Server)]
[Scoped<ISearchService>]
public class SearchService : ServiceBase<SearchService>, ISearchService
{
    private readonly IBudgetsService _budgetsService;
    private readonly IClassificationService _classificationService;
    private readonly ISavingsGoalsService _savingsGoalsService;
    private readonly IBillsService _billsService;
    private readonly IDebtsService _debtsService;
    private readonly IHouseholdMemberService _householdMemberService;
    private readonly IRulesService _rulesService;
    private readonly ISavedViewsService _savedViewsService;
    private readonly IAssetsService _assetsService;
    private readonly IDocumentsService _documentsService;

    /// <param name="currentUser">The signed in user, or who the work runs as.</param>
    /// <param name="financeTrackerContextFactory">Makes the contexts it reads and saves through.</param>
    /// <param name="logger">Its logger.</param>
    /// <param name="budgetsService">Gives the budgets, and the accounts the user can see.</param>
    /// <param name="classificationService">Gives the tags.</param>
    /// <param name="savingsGoalsService">Gives the savings goals.</param>
    /// <param name="billsService">Gives the bills.</param>
    /// <param name="debtsService">Gives the debts.</param>
    /// <param name="householdMemberService">Gives the household members.</param>
    /// <param name="rulesService">Gives the rules.</param>
    /// <param name="savedViewsService">Gives the saved views.</param>
    /// <param name="assetsService">Gives the assets.</param>
    /// <param name="documentsService">Gives the documents.</param>
    public SearchService(ICurrentUser currentUser,
        IDbContextFactory<FinanceTrackerContext> financeTrackerContextFactory, ILogger<SearchService> logger,
        IBudgetsService budgetsService, IClassificationService classificationService,
        ISavingsGoalsService savingsGoalsService, IBillsService billsService, IDebtsService debtsService,
        IHouseholdMemberService householdMemberService, IRulesService rulesService,
        ISavedViewsService savedViewsService, IAssetsService assetsService, IDocumentsService documentsService)
        : base(currentUser, financeTrackerContextFactory, logger)
    {
        _budgetsService = budgetsService;
        _classificationService = classificationService;
        _savingsGoalsService = savingsGoalsService;
        _billsService = billsService;
        _debtsService = debtsService;
        _householdMemberService = householdMemberService;
        _rulesService = rulesService;
        _savedViewsService = savedViewsService;
        _assetsService = assetsService;
        _documentsService = documentsService;
    }

    /// <inheritdoc/>
    public async Task<List<SearchName>> GetNamesAsync(CancellationToken cancellationToken)
    {
        List<SearchName> names = [];

        // The accounts the user can give budgets are every account they can see, cards included
        await foreach (BudgetAccount account in _budgetsService.GetAccountsAsync(cancellationToken))
        {
            names.Add(Name(SearchNameKind.Account, account.AccountId, account.Name));
        }

        await foreach (Contracts.Classifications.Classification tag in
                       _classificationService.GetAllCustomClassificationsAsync(cancellationToken))
        {
            if (!string.IsNullOrWhiteSpace(tag.Tag))
            {
                names.Add(Name(SearchNameKind.Tag, tag.ClassificationId, tag.Tag));
            }
        }

        await foreach (Budget budget in _budgetsService.GetBudgetsAsync(cancellationToken))
        {
            names.Add(Name(SearchNameKind.Budget, budget.Id, budget.Name));
        }

        await foreach (Budget oneOff in _budgetsService.GetOneOffBudgetsAsync(cancellationToken))
        {
            names.Add(Name(SearchNameKind.Budget, oneOff.Id, oneOff.Name));
        }

        await foreach (SavingsGoal goal in _savingsGoalsService.GetSavingsGoalsAsync(cancellationToken))
        {
            names.Add(Name(SearchNameKind.SavingsGoal, goal.Id, goal.Name));
        }

        await foreach (Bill bill in _billsService.GetBillsAsync(cancellationToken))
        {
            names.Add(Name(SearchNameKind.Bill, bill.Id, bill.Name));
        }

        await foreach (Debt debt in _debtsService.GetDebtsAsync(cancellationToken))
        {
            names.Add(Name(SearchNameKind.Debt, debt.Id, debt.Name));
        }

        // The people in the household, but not the current user
        await foreach (HouseholdMember member in _householdMemberService.GetHouseholdMembersAsync(cancellationToken)
                           .Where(static x => !x.IsYou).WithCancellation(cancellationToken))
        {
            names.Add(Name(SearchNameKind.HouseholdMember, member.Id, $"{member.FirstName} {member.LastName}".Trim()));
        }

        await foreach (Rule rule in _rulesService.GetRulesAsync(cancellationToken))
        {
            names.Add(Name(SearchNameKind.Rule, rule.Id, rule.Name));
        }

        foreach (SavedView view in await _savedViewsService.GetSavedViewsAsync(cancellationToken))
        {
            names.Add(new SearchName { Kind = SearchNameKind.SavedView, Id = view.Id, Name = view.Name,
                Link = view.Link });
        }

        await foreach (Asset asset in _assetsService.GetAssetsAsync(cancellationToken))
        {
            names.Add(Name(SearchNameKind.Asset, asset.Id, asset.Name));
        }

        // Only by file name, not the text read from receipts
        foreach (DocumentedTransaction documented in
                 await _documentsService.GetDocumentedTransactionsAsync(cancellationToken))
        {
            foreach (Document document in documented.Documents)
            {
                names.Add(new SearchName
                {
                    Kind = SearchNameKind.Document,
                    Id = document.Id,
                    Name = document.FileName,
                    Detail = documented.Transaction.Description
                });
            }
        }

        return names;
    }

    /// <inheritdoc/>
    public async Task<List<string>> GetRecentSearchesAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        RecentSearches? recent = await context.RecentSearches.AsNoTracking()
            .SingleOrDefaultAsync(x => x.UserId == UserId, cancellationToken);

        if (recent is null)
        {
            return [];
        }

        return recent.Searches.ToList();
    }

    /// <inheritdoc/>
    public async Task<List<string>> RememberSearchAsync(RememberSearch request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        RecentSearches? recent = await context.RecentSearches
            .SingleOrDefaultAsync(x => x.UserId == UserId, cancellationToken);

        if (recent is null)
        {
            recent = new RecentSearches(UserId);
            context.RecentSearches.Add(recent);
        }

        recent.Remember(request.Search);
        await context.SaveChangesAsync(cancellationToken);

        return recent.Searches.ToList();
    }

    /// <inheritdoc/>
    public async Task ClearRecentSearchesAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerContext context =
            await FinanceTrackerContextFactory.CreateDbContextAsync(cancellationToken);

        await context.RecentSearches
            .Where(x => x.UserId == UserId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>
    /// One name search finds.
    /// </summary>
    /// <param name="kind">What kind of thing it is.</param>
    /// <param name="id">Its id.</param>
    /// <param name="name">What it's called.</param>
    private static SearchName Name(SearchNameKind kind, Guid id, string name) =>
        new() { Kind = kind, Id = id, Name = name };
}
