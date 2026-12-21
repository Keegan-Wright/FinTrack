using FinanceTracker.Client.Common;
using FinanceTracker.Client.Navigation;
using Bunit;
#if FINTRACK_AI
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Ai.Contracts.Reviews;
using FinanceTracker.Client.Ai;
using Microsoft.AspNetCore.Components.WebAssembly.Services;
#endif
using FinanceTracker.Client.Common.Modules;
using FinanceTracker.Contracts.Backups;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Sharing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MudBlazor.Services;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client;

/// <summary>
/// A bUnit context per test with MudBlazor's services. JS interop is loose, so
/// MudBlazor's calls return defaults and a test only sets up the calls it checks. bUnit's waits get
/// <see cref="TestTimeouts.Wait"/> rather than its own second, which a busy parallel run can miss.
/// </summary>
/// <remarks>
/// Amounts and dates render in the current culture, wrap the render in a <see cref="CultureScope"/>.
/// </remarks>
public abstract class ComponentTestBase : BunitContext
{
    protected ComponentTestBase()
    {
        DefaultWaitTimeout = TestTimeouts.Wait;
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices();
        Services.AddScoped<IPageLinks, PageLinks>();

        // The money pages' Including household or Just me switch, on Including household. A test about sharing
        // registers its own, which wins
        ISharingService sharing = Substitute.For<ISharingService>();

        sharing.GetViewAsync(Arg.Any<CancellationToken>())
            .Returns(new SharingView { IncludesShared = true });

        Services.AddSingleton(sharing);

        // The money pages' note about other currencies, with no accounts so it says nothing. A test about accounts
        // registers its own, which wins
        IAccountService accounts = Substitute.For<IAccountService>();

        accounts.GetAccountsAndMostRecentTransactionsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<FinanceTracker.Contracts.Account.AccountAndTransactions>());

        Services.AddSingleton(accounts);

        // The belongs to picker in the item dialogs, hidden as there's no one else in the household. A test about the
        // household registers its own, which wins
        IHouseholdMemberService householdMembers = Substitute.For<IHouseholdMemberService>();

        householdMembers.GetHouseholdMembersAsync(Arg.Any<CancellationToken>())
            .Returns(_ => AsyncEnumerable.Empty<FinanceTracker.Contracts.HouseholdMember.HouseholdMember>());

        Services.AddSingleton(householdMembers);

        // Your data's import section, with no accounts to import into. A test about importing registers its own, which
        // wins
        IImportsService imports = Substitute.For<IImportsService>();
        imports.GetImportAccountsAsync(Arg.Any<CancellationToken>()).Returns([]);
        Services.AddSingleton(imports);

#if FINTRACK_AI
        // The layout loads the AI module in the AI build. Outside the browser loading finds the assembly the tests
        // already reference
        Services.AddSingleton<LazyAssemblyLoader>();
        Services.AddSingleton<IClientModules, AiModuleLoader>();
        // AI isn't set up unless a test says so, so its components stay hidden. A test about AI registers its own,
        // which wins
        IAiService ai = Substitute.For<IAiService>();
        ai.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(new AiStatus());
        Services.AddSingleton(ai);
        Services.AddSingleton<AiStatusState>();
        Services.AddSingleton(Substitute.For<IAiModelService>());
        Services.AddSingleton(Substitute.For<IAiModelSettingsService>());
        Services.AddSingleton(Substitute.For<IAiConversationService>());
        Services.AddSingleton(Substitute.For<IAiChatService>());
        Services.AddSingleton(Substitute.For<IAiReviewSummaryService>());
#endif
        // The admin menu's Backups link asks whether backups are on, off unless a test says otherwise
        IBackupService backups = Substitute.For<IBackupService>();
        backups.GetStatusAsync(Arg.Any<CancellationToken>()).Returns(new BackupStatus { IsEnabled = false });
        Services.AddSingleton(backups);
        Services.TryAddSingleton<IClientModules, NoClientModules>();
    }
}
