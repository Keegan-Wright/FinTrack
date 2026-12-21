using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class ChangeTransactionsValidatorTests : UnitTestBase
{
    private readonly ChangeTransactionsValidator _subject = new();

    [Test]
    public async Task ValidateAsync_Chosen_IsValid() =>
        await Assert.That((await _subject.ValidateAsync(new ChangeTransactions
        {
            TransactionIds = [Guid.NewGuid()], Change = BulkChange.MarkAsTransfer
        }, CancellationToken)).IsValid).IsTrue();

    [Test]
    public async Task ValidateAsync_ByFilter_IsValid() =>
        await Assert.That((await _subject.ValidateAsync(new ChangeTransactions
        {
            Filter = new FilterTransactions(), Change = BulkChange.MarkAsTransfer
        }, CancellationToken)).IsValid).IsTrue();

    [Test]
    public async Task ValidateAsync_NeitherChosenNorFilter_IsInvalid() =>
        await Assert.That(await ErrorsAsync(new ChangeTransactions { Change = BulkChange.MarkAsTransfer }))
            .IsEquivalentTo([nameof(ChangeTransactions.TransactionIds)]);

    [Test]
    public async Task ValidateAsync_ChosenAndFilter_IsInvalid() =>
        await Assert.That(await ErrorsAsync(new ChangeTransactions
            {
                TransactionIds = [Guid.NewGuid()], Filter = new FilterTransactions(), Change = BulkChange.PayBill
            }))
            .IsEquivalentTo([nameof(ChangeTransactions.TransactionIds)]);

    [Test]
    public async Task ValidateAsync_TooManyChosen_IsInvalid() =>
        await Assert.That(await ErrorsAsync(new ChangeTransactions
            {
                TransactionIds = Enumerable.Range(0, ChangeTransactions.MaxTransactions + 1)
                    .Select(static _ => Guid.NewGuid()).ToList(),
                Change = BulkChange.MarkAsTransfer
            }))
            .IsEquivalentTo([nameof(ChangeTransactions.TransactionIds)]);

    [Test]
    [Arguments(BulkChange.AddTags)]
    [Arguments(BulkChange.RemoveTags)]
    public async Task ValidateAsync_TagsWithoutATag_IsInvalid(BulkChange change) =>
        await Assert.That(await ErrorsAsync(new ChangeTransactions
            {
                TransactionIds = [Guid.NewGuid()], Change = change
            }))
            .IsEquivalentTo([nameof(ChangeTransactions.TagIds)]);

    [Test]
    public async Task ValidateAsync_UnknownChange_IsInvalid() =>
        await Assert.That(await ErrorsAsync(new ChangeTransactions
            {
                TransactionIds = [Guid.NewGuid()], Change = (BulkChange)99
            }))
            .IsEquivalentTo([nameof(ChangeTransactions.Change)]);

    private async Task<List<string>> ErrorsAsync(ChangeTransactions request)
    {
        ValidationResult result = await _subject.ValidateAsync(request, CancellationToken);

        return result.Errors.Select(static x => x.PropertyName).Distinct().ToList();
    }
}
