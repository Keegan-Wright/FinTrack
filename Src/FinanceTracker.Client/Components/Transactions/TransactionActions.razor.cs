using FinanceTracker.Client.Common;
using FinanceTracker.Client.Components.Assets;
using FinanceTracker.Client.Components.Bills;
using FinanceTracker.Client.Components.BulkChanges;
using FinanceTracker.Client.Components.Debts;
using FinanceTracker.Client.Components.Dialogs;
using FinanceTracker.Client.Components.MoneyOwed;
using FinanceTracker.Contracts;
using FinanceTracker.Contracts.Assets;
using FinanceTracker.Contracts.Bills;
using FinanceTracker.Contracts.Classifications;
using FinanceTracker.Contracts.Debts;
using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Contracts.MoneyOwed;
using FinanceTracker.Contracts.Services;
using FinanceTracker.Contracts.Transactions;
using Microsoft.AspNetCore.Components;
using MudBlazor;

namespace FinanceTracker.Client.Components.Transactions;

/// <summary>
/// What can be done to a transaction, from a grid row's menu or the details dialog. Placed once around what offers
/// them, which it reaches as a cascading value, and says through <see cref="OnChanged"/> whenever a transaction
/// changes.
/// </summary>
public sealed partial class TransactionActions : IDisposable
{
    private readonly CancellationTokenSource _cancellationSource = new();

    /// <summary>
    /// What offers the actions.
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>
    /// Called with a transaction as it is now, after it changes, so the page can swap it in.
    /// </summary>
    [Parameter]
    public EventCallback<Transaction> OnChanged { get; set; }

    /// <summary>
    /// The shared UI state, for the loading overlay and the count of transfers to review.
    /// </summary>
    [CascadingParameter]
    private ApplicationState ApplicationState { get; set; } = null!;

    [Inject] private ITransactionsService TransactionsService { get; set; } = null!;

    [Inject] private IClassificationService ClassificationsService { get; set; } = null!;

    [Inject] private ITransfersService TransfersService { get; set; } = null!;

    [Inject] private IBillsService BillsService { get; set; } = null!;

    [Inject] private IDebtsService DebtsService { get; set; } = null!;

    [Inject] private IAssetsService AssetsService { get; set; } = null!;

    [Inject] private IMoneyOwedService MoneyOwedService { get; set; } = null!;

    [Inject] private IHouseholdMemberService HouseholdMemberService { get; set; } = null!;

    [Inject] private IBulkChangesService BulkChangesService { get; set; } = null!;

    [Inject] private IDialogService DialogService { get; set; } = null!;

    [Inject] private ISnackbar Snackbar { get; set; } = null!;

    [Inject] private NavigationManager NavigationManager { get; set; } = null!;

    /// <summary>
    /// Stops outstanding work once the page is left.
    /// </summary>
    private CancellationToken Cancellation => _cancellationSource.Token;

    /// <summary>
    /// Shows everything about a transaction in the dialog.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public async Task ShowDetailsAsync(Transaction transaction)
    {
        DialogParameters<TransactionDetailsDialog> dialogParameters = new()
        {
            { x => x.Transaction, transaction },
            { x => x.OnAddTags, EventCallback.Factory.Create(this, () => AddClassificationsAsync(transaction)) },
            {
                x => x.OnRemoveTags,
                EventCallback.Factory.Create(this, () => RemoveClassificationsAsync(transaction))
            },
            { x => x.OnEditNote, EventCallback.Factory.Create(this, () => EditNoteAsync(transaction)) },
            {
                x => x.OnChangeBelonging,
                EventCallback.Factory.Create(this, () => ChangeBelongingAsync(transaction))
            },
            { x => x.OnCreateRule, EventCallback.Factory.Create(this, () => CreateRuleFrom(transaction)) },
            { x => x.OnPayBill, EventCallback.Factory.Create(this, () => PayBillAsync(transaction)) },
            { x => x.OnPayDebt, EventCallback.Factory.Create(this, () => PayDebtAsync(transaction)) },
            { x => x.OnPayIntoAsset, EventCallback.Factory.Create(this, () => PayIntoAssetAsync(transaction)) },
            { x => x.OnChangeInterest, EventCallback.Factory.Create(this, () => ChangeInterestAsync(transaction)) },
            {
                x => x.OnChangePurchaseDates,
                EventCallback.Factory.Create(this, () => ChangePurchaseDatesAsync(transaction))
            },
            { x => x.OnShowDocuments, EventCallback.Factory.Create(this, () => ShowDocumentsAsync(transaction)) },
            {
                x => x.OnExpectMoneyBack,
                EventCallback.Factory.Create(this, () => ExpectMoneyBackAsync(transaction))
            },
            { x => x.OnSplit, EventCallback.Factory.Create(this, () => SplitAsync(transaction)) },
            { x => x.OnUnsplit, EventCallback.Factory.Create(this, () => UnsplitAsync(transaction)) },
            {
                x => x.OnHideClassification,
                classification => ChangeBankClassificationAsync(transaction, classification, hide: true)
            },
            {
                x => x.OnShowClassification,
                classification => ChangeBankClassificationAsync(transaction, classification, hide: false)
            },
            {
                x => x.OnTransferAction,
                EventCallback.Factory.Create<TransferAction>(this, action => DecideTransferAsync(transaction, action))
            }
        };

        // The provider's defaults give it the close button
        await DialogService.ShowAsync<TransactionDetailsDialog>(null, dialogParameters);
    }

    /// <summary>
    /// Saves the user's transfer choice for a transaction.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="action">What the user chose.</param>
    public async Task DecideTransferAsync(Transaction transaction, TransferAction action)
    {
        try
        {
            ShowLoading("Updating transfers");
            Guid id = transaction.TransactionId;

            IReadOnlyList<Transaction> changed = action switch
            {
                TransferAction.MarkAsTransfer => await TransfersService.MarkAsTransferAsync(id, Cancellation),
                TransferAction.NotATransfer => await TransfersService.MarkNotATransferAsync(id, Cancellation),
                _ => await TransfersService.ResetTransferAsync(id, Cancellation)
            };

            // The decision can change the other half too, swap in each that's listed
            foreach (Transaction updated in changed)
            {
                await OnChanged.InvokeAsync(updated);
            }

            ApplicationState.TransfersToReview = await TransfersService.GetReviewCountAsync(Cancellation);

            Snackbar.Add(action switch
            {
                TransferAction.MarkAsTransfer => "Marked as a transfer, it no longer counts as income or spending",
                TransferAction.NotATransfer => "It counts as income or spending now",
                _ => "FinTrack will decide this one"
            }, Severity.Success);
        }
        catch (Exception)
        {
            Snackbar.Add("Couldn't update that, try again", Severity.Error);
        }
        finally
        {
            HideLoading();
        }
    }

    /// <summary>
    /// Asks which bill <paramref name="transaction"/> pays, then swaps in how it is now.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public async Task PayBillAsync(Transaction transaction)
    {
        List<Bill> bills =
            TransactionChoices.For(await BillsService.GetBillsAsync(Cancellation).ToListAsync(Cancellation),
            static x => x.SharedBy, transaction);

        DialogParameters<PayBillDialog> parameters = new()
        {
            { x => x.Transaction, transaction },
            { x => x.Bills, bills }
        };

        IDialogReference dialog = await DialogService.ShowAsync<PayBillDialog>(null, parameters);
        DialogResult? result = await dialog.Result;

        if (result is null || result.Canceled)
        {
            return;
        }

        try
        {
            ShowLoading("Saving");

            Transaction updated = await BillsService.PayBillAsync(transaction.TransactionId, (PayBill)result.Data!,
                Cancellation);

            await OnChanged.InvokeAsync(updated);

            Snackbar.Add(updated.Bill?.BillName is { } name ? $"It pays {name} now" : "It pays no bill now",
                Severity.Success);
        }
        catch (Exception)
        {
            Snackbar.Add("Couldn't save that, try again", Severity.Error);
        }
        finally
        {
            HideLoading();
        }
    }

    /// <summary>
    /// Asks which debt <paramref name="transaction"/> pays off, then swaps in how it is now.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public async Task PayDebtAsync(Transaction transaction)
    {
        List<Debt> debts =
            TransactionChoices.For(await DebtsService.GetDebtsAsync(Cancellation).ToListAsync(Cancellation),
            static x => x.SharedBy, transaction);

        DialogParameters<PayDebtDialog> parameters = new()
        {
            { x => x.Transaction, transaction },
            { x => x.Debts, debts }
        };

        IDialogReference dialog = await DialogService.ShowAsync<PayDebtDialog>(null, parameters);
        DialogResult? result = await dialog.Result;

        if (result is null || result.Canceled)
        {
            return;
        }

        try
        {
            ShowLoading("Saving");

            Transaction updated = await DebtsService.PayDebtAsync(transaction.TransactionId, (PayDebt)result.Data!,
                Cancellation);

            await OnChanged.InvokeAsync(updated);

            Snackbar.Add(updated.Debt?.DebtName is { } name ? $"It pays off {name} now" : "It pays off no debt now",
                Severity.Success);
        }
        catch (Exception)
        {
            Snackbar.Add("Couldn't save that, try again", Severity.Error);
        }
        finally
        {
            HideLoading();
        }
    }

    /// <summary>
    /// Asks which asset <paramref name="transaction"/> paid into or took money out of, then swaps in how it is now.
    /// Only assets the user can change are offered, as linking one moves its value.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public async Task PayIntoAssetAsync(Transaction transaction)
    {
        List<Asset> changeable = await ChangeableAssetsAsync();
        DialogParameters<PayIntoAssetDialog> parameters = new()
        {
            { x => x.Transaction, transaction },
            { x => x.AssetChoices, TransactionChoices.For(changeable, static x => x.SharedBy, transaction) }
        };

        IDialogReference dialog = await DialogService.ShowAsync<PayIntoAssetDialog>(null, parameters);
        DialogResult? result = await dialog.Result;

        if (result is null || result.Canceled)
        {
            return;
        }

        try
        {
            ShowLoading("Saving");

            Transaction updated = await AssetsService.PayIntoAssetAsync(transaction.TransactionId,
                (PayIntoAsset)result.Data!, Cancellation);

            await OnChanged.InvokeAsync(updated);

            string done = "It's for no asset now";

            if (updated.Asset?.AssetName is { } name)
            {
                done = $"It's linked to {name} now";
            }

            Snackbar.Add(done, Severity.Success);
        }
        catch (Exception)
        {
            Snackbar.Add("Couldn't save that, try again", Severity.Error);
        }
        finally
        {
            HideLoading();
        }
    }

    /// <summary>
    /// Asks how much the user expects back for <paramref name="transaction"/>, who from and by when, then watches for
    /// it.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public async Task ExpectMoneyBackAsync(Transaction transaction)
    {
        DialogParameters<ExpectMoneyBackDialog> parameters = new() { { x => x.Transaction, transaction } };
        IDialogReference dialog = await DialogService.ShowAsync<ExpectMoneyBackDialog>(null, parameters);
        DialogResult? result = await dialog.Result;

        if (result is null || result.Canceled)
        {
            return;
        }

        try
        {
            ShowLoading("Saving");
            OwedMoney owed = await MoneyOwedService.ExpectAsync((ExpectMoneyBack)result.Data!, Cancellation);
            Snackbar.Add(MoneyOwedText.Saved(owed), Severity.Success);
        }
        catch (Exception)
        {
            Snackbar.Add("Couldn't save that, try again", Severity.Error);
        }
        finally
        {
            HideLoading();
        }
    }

    /// <summary>
    /// Asks how to split <paramref name="transaction"/>, then swaps in how it is now.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public async Task SplitAsync(Transaction transaction)
    {
        List<Classification> own = TransactionChoices.For(await ClassificationsService
            .GetAllCustomClassificationsAsync(Cancellation).ToListAsync(Cancellation), static x => x.SharedBy,
                transaction);

        DialogParameters<SplitTransactionDialog> parameters = new()
        {
            { x => x.Transaction, transaction },
            { x => x.Tags, SplitText.TagChoices(own, transaction) },
            { x => x.Members, await SplitMembersAsync(transaction) }
        };
        DialogOptions options = new() { MaxWidth = MaxWidth.Medium, FullWidth = true };

        IDialogReference dialog = await DialogService.ShowAsync<SplitTransactionDialog>(null, parameters, options);
        DialogResult? result = await dialog.Result;

        if (result is null || result.Canceled)
        {
            return;
        }

        try
        {
            ShowLoading("Saving");
            SplitTransaction request = (SplitTransaction)result.Data!;

            Transaction updated =
                await TransactionsService.SplitAsync(transaction.TransactionId, request, Cancellation);

            await OnChanged.InvokeAsync(updated);
            Snackbar.Add($"Split into {request.Parts.Count} parts", Severity.Success);
        }
        catch (CannotSplitTransactionException ex)
        {
            Snackbar.Add(ex.Message, Severity.Warning);
        }
        catch (Exception)
        {
            Snackbar.Add("Couldn't split it, try again", Severity.Error);
        }
        finally
        {
            HideLoading();
        }
    }

    /// <summary>
    /// Says <paramref name="transaction"/> is savings interest earned, or takes that back, for the tax year.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public async Task ChangeInterestAsync(Transaction transaction)
    {
        bool isInterest = !transaction.IsInterest;

        try
        {
            ShowLoading("Saving");

            Transaction updated = await TransactionsService.ChangeInterestAsync(transaction.TransactionId,
                new ChangeTransactionInterest { IsInterest = isInterest }, Cancellation);

            await OnChanged.InvokeAsync(updated);
            Snackbar.Add(InterestText.Saved(isInterest), Severity.Success);
        }
        catch (NotFoundException)
        {
            Snackbar.Add("That transaction can't be changed any more", Severity.Error);
        }
        catch (Exception)
        {
            Snackbar.Add("Couldn't save that, try again", Severity.Error);
        }
        finally
        {
            HideLoading();
        }
    }

    /// <summary>
    /// Puts <paramref name="transaction"/> back together once the user confirms, keeping its parts' tags.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public async Task UnsplitAsync(Transaction transaction)
    {
        bool? confirmed = await DialogService.ShowMessageBoxAsync("Remove the split?",
            "It counts as one amount again, with all its parts' tags.", yesText: "Remove split",
            cancelText: "Cancel");

        if (confirmed != true)
        {
            return;
        }

        try
        {
            ShowLoading("Saving");
            Transaction updated = await TransactionsService.UnsplitAsync(transaction.TransactionId, Cancellation);
            await OnChanged.InvokeAsync(updated);
            Snackbar.Add("Split removed", Severity.Success);
        }
        catch (Exception)
        {
            Snackbar.Add("Couldn't remove the split, try again", Severity.Error);
        }
        finally
        {
            HideLoading();
        }
    }

    /// <summary>
    /// Goes to a new rule started from the transaction.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public void CreateRuleFrom(Transaction transaction) =>
        NavigationManager.NavigateTo($"Rules/new?from={transaction.TransactionId}");

    /// <summary>
    /// Adds tags to a transaction from the dialog.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public async Task AddClassificationsAsync(Transaction transaction)
    {
        List<Classification> classifications = TransactionChoices.For(await ClassificationsService
            .GetAllCustomClassificationsAsync(Cancellation).ToListAsync(Cancellation), static x => x.SharedBy,
                transaction);

        if (classifications.Count == 0)
        {
            Snackbar.Add("You haven't made any tags yet, add some on the Tags page first", Severity.Info);

            return;
        }

        DialogParameters<AddClassificationsToTransactionDialog> dialogParameters = new()
        {
            { x => x.TransactionId, transaction.TransactionId },
            { x => x.Classifications, classifications }
        };

        IDialogReference dialogRef =
            await DialogService.ShowAsync<AddClassificationsToTransactionDialog>(null, dialogParameters);

        DialogResult? dialogActionResult = await dialogRef.Result;

        if (dialogActionResult is null || dialogActionResult.Canceled)
        {
            return;
        }

        try
        {
            ShowLoading("Adding tags");

            AddCustomClassificationsToTransaction classificationsToAdd =
                (AddCustomClassificationsToTransaction)dialogActionResult.Data!;

            await ClassificationsService.AddCustomClassificationsToTransactionAsync(classificationsToAdd,
                Cancellation);

            HashSet<Guid> added = classificationsToAdd.Classifications.Select(static c => c.ClassificationId)
                .ToHashSet();

            List<string> addedTags = classifications.Where(x => added.Contains(x.ClassificationId))
                .Select(static x => x.Tag!)
                .ToList();

            transaction.Tags = transaction.Tags.Concat(addedTags).Distinct().ToList();
            transaction.CustomTags = transaction.CustomTags.Concat(addedTags).Distinct().ToList();
            await OnChanged.InvokeAsync(transaction);
            Snackbar.Add("Tags added", Severity.Success);
        }
        catch (Exception)
        {
            Snackbar.Add("Couldn't add those tags, try again", Severity.Error);
        }
        finally
        {
            HideLoading();
        }
    }

    /// <summary>
    /// Takes the tags the user picks off a transaction, through the same change as for many at once.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public async Task RemoveClassificationsAsync(Transaction transaction)
    {
        HashSet<string> onIt = transaction.CustomTags.ToHashSet();

        List<Classification> tags = await ClassificationsService.GetAllCustomClassificationsAsync(Cancellation)
            .Where(x => x.Tag is not null && onIt.Contains(x.Tag))
            .ToListAsync(Cancellation);

        if (tags.Count == 0)
        {
            Snackbar.Add("Those tags come from someone else, only they can take them off", Severity.Info);

            return;
        }

        DialogParameters<RemoveTagsFromTransactionDialog> parameters = new() { { x => x.Classifications, tags } };
        IDialogReference dialog = await DialogService.ShowAsync<RemoveTagsFromTransactionDialog>(null, parameters);
        DialogResult? result = await dialog.Result;

        if (result is null || result.Canceled || result.Data is not List<Guid> tagIds)
        {
            return;
        }

        try
        {
            ShowLoading("Removing tags");

            await BulkChangesService.ChangeAsync(new ChangeTransactions
            {
                TransactionIds = [transaction.TransactionId], Change = BulkChange.RemoveTags, TagIds = tagIds
            }, Cancellation);

            HashSet<string> removed = tags.Where(x => tagIds.Contains(x.ClassificationId))
                .Select(static x => x.Tag!)
                .ToHashSet();

            transaction.CustomTags = transaction.CustomTags.Where(x => !removed.Contains(x)).ToList();
            transaction.Tags = transaction.Tags.Where(x => !removed.Contains(x)).ToList();
            await OnChanged.InvokeAsync(transaction);
            Snackbar.Add("Tags removed", Severity.Success);
        }
        catch (NotFoundException)
        {
            Snackbar.Add("That tag can't be used any more", Severity.Error);
        }
        catch (Exception)
        {
            Snackbar.Add("Couldn't remove those tags, try again", Severity.Error);
        }
        finally
        {
            HideLoading();
        }
    }

    /// <summary>
    /// Sets the last day to return what a transaction bought, and its warranty's end, from the dialog, or clears them.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public async Task ChangePurchaseDatesAsync(Transaction transaction)
    {
        DialogParameters<PurchaseDatesDialog> parameters = new() { { x => x.Transaction, transaction } };
        IDialogReference dialog = await DialogService.ShowAsync<PurchaseDatesDialog>(null, parameters);
        DialogResult? result = await dialog.Result;

        if (result is null || result.Canceled || result.Data is not ChangePurchaseDates request)
        {
            return;
        }

        try
        {
            ShowLoading("Saving");

            Transaction updated = await TransactionsService.ChangePurchaseDatesAsync(transaction.TransactionId,
                request, Cancellation);

            await OnChanged.InvokeAsync(updated);
            Snackbar.Add("Return and warranty dates saved", Severity.Success);
        }
        catch (RuleBrokenException ex)
        {
            Snackbar.Add(ex.Message, Severity.Warning);
        }
        catch (NotFoundException)
        {
            Snackbar.Add("That transaction can't be changed any more", Severity.Error);
        }
        catch (Exception)
        {
            Snackbar.Add("Couldn't save the dates, try again", Severity.Error);
        }
        finally
        {
            HideLoading();
        }
    }

    /// <summary>
    /// Shows a transaction's documents, where they're added and deleted. Its row is shown again after each change, for
    /// its count.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public async Task ShowDocumentsAsync(Transaction transaction)
    {
        DialogParameters<DocumentsDialog> parameters = new()
        {
            { x => x.Transaction, transaction },
            { x => x.OnChanged, EventCallback.Factory.Create(this, () => RefreshAsync(transaction)) }
        };

        // The provider's defaults give it the close button
        await DialogService.ShowAsync<DocumentsDialog>(null, parameters);
    }

    /// <summary>
    /// Writes the note on a transaction from the dialog, or clears it.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public async Task EditNoteAsync(Transaction transaction)
    {
        DialogParameters<TransactionNoteDialog> parameters = new()
        {
            { x => x.Note, transaction.Note },
            { x => x.RuleName, transaction.NoteRuleName }
        };

        IDialogReference dialog = await DialogService.ShowAsync<TransactionNoteDialog>(null, parameters);
        DialogResult? result = await dialog.Result;

        if (result is null || result.Canceled || result.Data is not ChangeTransactionNote request)
        {
            return;
        }

        try
        {
            ShowLoading("Saving the note");

            Transaction updated = await TransactionsService.ChangeNoteAsync(transaction.TransactionId, request,
                Cancellation);

            await OnChanged.InvokeAsync(updated);
            Snackbar.Add("Note saved", Severity.Success);
        }
        catch (NotFoundException)
        {
            Snackbar.Add("That transaction can't be changed any more", Severity.Error);
        }
        catch (Exception)
        {
            Snackbar.Add("Couldn't save the note, try again", Severity.Error);
        }
        finally
        {
            HideLoading();
        }
    }

    /// <summary>
    /// Says who in the household a transaction belongs to, from the dialog.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    public async Task ChangeBelongingAsync(Transaction transaction)
    {
        DialogParameters<TransactionBelongingDialog> parameters = new()
        {
            { x => x.BelongsToHouseholdMemberId, transaction.BelongsToHouseholdMemberId }
        };

        IDialogReference dialog = await DialogService.ShowAsync<TransactionBelongingDialog>(null, parameters);
        DialogResult? result = await dialog.Result;

        if (result is null || result.Canceled || result.Data is not ChangeTransactionBelonging request)
        {
            return;
        }

        try
        {
            ShowLoading("Saving who it belongs to");

            Transaction updated = await TransactionsService.ChangeBelongingAsync(transaction.TransactionId, request,
                Cancellation);

            await OnChanged.InvokeAsync(updated);
            Snackbar.Add("Saved who it belongs to", Severity.Success);
        }
        catch (NotFoundException)
        {
            Snackbar.Add("That transaction can't be changed any more", Severity.Error);
        }
        catch (Exception)
        {
            Snackbar.Add("Couldn't save who it belongs to, try again", Severity.Error);
        }
        finally
        {
            HideLoading();
        }
    }

    /// <summary>
    /// Asks what a change to many transactions at once needs, and confirms it.
    /// </summary>
    /// <param name="change">The change.</param>
    /// <param name="count">How many transactions it's for.</param>
    /// <param name="filters">The filter bar's options, for the bills and debts to choose from.</param>
    /// <returns>The change without its transactions, null when the user cancels.</returns>
    public async Task<ChangeTransactions?> AskBulkChangeAsync(BulkChange change, int count,
        TransactionFilterOptions filters)
    {
        List<Classification> tags = [];

        if (change is BulkChange.AddTags or BulkChange.RemoveTags)
        {
            tags = await ClassificationsService.GetAllCustomClassificationsAsync(Cancellation)
                .ToListAsync(Cancellation);
        }

        List<TransactionLinkFilter> assets = [];

        if (change == BulkChange.PayIntoAsset)
        {
            assets = (await ChangeableAssetsAsync())
                .ConvertAll(static x => new TransactionLinkFilter(x.Id, AssetText.PickerLabel(x)));
        }

        DialogParameters<BulkChangeDialog> parameters = new()
        {
            { x => x.Change, change },
            { x => x.Count, count },
            { x => x.Tags, tags },
            { x => x.Bills, filters.Bills },
            { x => x.Debts, filters.Debts },
            { x => x.AssetChoices, assets }
        };
        IDialogReference dialog = await DialogService.ShowAsync<BulkChangeDialog>(null, parameters);
        DialogResult? result = await dialog.Result;

        if (result is null || result.Canceled)
        {
            return null;
        }

        return result.Data as ChangeTransactions;
    }

    /// <summary>
    /// Cancels outstanding work. Cancelled, not disposed, as work still running reads the token once it resumes.
    /// </summary>
    public void Dispose() => _cancellationSource.Cancel();

    /// <summary>
    /// Hides or shows one of the bank's classifications on <paramref name="transaction"/>, swapping in how it is now.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    /// <param name="classification">The bank's classification.</param>
    /// <param name="hide">Whether to hide it, rather than show it.</param>
    /// <returns>The transaction as it is now, null when it couldn't be changed.</returns>
    private async Task<Transaction?> ChangeBankClassificationAsync(Transaction transaction, string classification,
        bool hide)
    {
        ChangeBankClassification request = new() { Classification = classification };

        try
        {
            Transaction updated;

            if (hide)
            {
                updated = await TransactionsService.HideBankClassificationAsync(transaction.TransactionId, request,
                    Cancellation);
            }
            else
            {
                updated = await TransactionsService.ShowBankClassificationAsync(transaction.TransactionId, request,
                    Cancellation);
            }

            await OnChanged.InvokeAsync(updated);

            return updated;
        }
        catch (Exception)
        {
            Snackbar.Add($"Couldn't {(hide ? "hide" : "show")} {classification}, try again", Severity.Error);

            return null;
        }
    }

    /// <summary>
    /// The assets the user can change, their own and those shared with changes allowed.
    /// </summary>
    private async Task<List<Asset>> ChangeableAssetsAsync()
    {
        List<Asset> assets = await AssetsService.GetAssetsAsync(Cancellation).ToListAsync(Cancellation);

        return assets.Where(static x => x.CanChange).ToList();
    }

    /// <summary>
    /// The household members a part of <paramref name="transaction"/> can be for. Only the user's own money out can
    /// be shared with someone.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    private async Task<List<HouseholdMember>> SplitMembersAsync(Transaction transaction)
    {
        if (transaction.SharedBy is not null || transaction.Amount >= 0)
        {
            return [];
        }

        return await HouseholdMemberService.GetHouseholdMembersAsync(Cancellation)
            .Where(static x => !x.IsYou)
            .ToListAsync(Cancellation);
    }

    /// <summary>
    /// Fetches a transaction again and shows it as it is now. Left as it was when it can't be fetched.
    /// </summary>
    /// <param name="transaction">The transaction.</param>
    private async Task RefreshAsync(Transaction transaction)
    {
        try
        {
            await OnChanged.InvokeAsync(await TransactionsService.GetTransactionAsync(transaction.TransactionId,
                Cancellation));
        }
        catch (Exception)
        {
            // Shown again with the next search
        }
    }

    /// <summary>
    /// Blocks the page with the loading overlay while a change saves.
    /// </summary>
    /// <param name="message">What's saving.</param>
    private void ShowLoading(string message) => ApplicationState.ShowLoading(message);

    /// <summary>
    /// Takes the loading overlay away.
    /// </summary>
    private void HideLoading() => ApplicationState.HideLoading();
}
