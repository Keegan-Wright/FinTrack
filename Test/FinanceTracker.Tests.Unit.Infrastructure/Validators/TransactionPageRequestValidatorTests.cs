using FinanceTracker.Contracts.Transactions;
using FinanceTracker.Contracts.Validation;
using FinanceTracker.Tests.Unit.Shared;
using FluentValidation.Results;

namespace FinanceTracker.Tests.Unit.Infrastructure.Validators;

public class TransactionPageRequestValidatorTests : UnitTestBase
{
    private readonly TransactionPageRequestValidator _subject = new();

    [Test]
    public async Task ValidateAsync_APageSorted_IsValid()
    {
        // Arrange
        TransactionPageRequest request = new()
        {
            Page = 3,
            PageSize = TransactionPageRequest.MaxPageSize,
            Sorts = [new TransactionSort { Column = TransactionSortColumn.Amount, Descending = true }]
        };

        // Act
        ValidationResult result = await _subject.ValidateAsync(request, CancellationToken);

        // Assert
        await Assert.That(result.IsValid).IsTrue();
    }

    [Test]
    public async Task ValidateAsync_PageBeforeTheFirst_SaysSo()
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new TransactionPageRequest { Page = -1 },
            CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).IsEquivalentTo(["Choose a page from 0"]);
    }

    [Test]
    [Arguments(0)]
    [Arguments(TransactionPageRequest.MaxPageSize + 1)]
    public async Task ValidateAsync_PageSizeOutOfRange_SaysSo(int pageSize)
    {
        // Act
        ValidationResult result = await _subject.ValidateAsync(new TransactionPageRequest { PageSize = pageSize },
            CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).IsEquivalentTo(
            [$"Choose a page size from 1 to {TransactionPageRequest.MaxPageSize}"]);
    }

    [Test]
    public async Task ValidateAsync_UnknownSortColumn_SaysSo()
    {
        // Arrange
        TransactionPageRequest request = new() { Sorts = [new TransactionSort { Column = (TransactionSortColumn)99 }] };

        // Act
        ValidationResult result = await _subject.ValidateAsync(request, CancellationToken);

        // Assert
        await Assert.That(result.Errors.Select(static x => x.ErrorMessage)).IsEquivalentTo(
            ["Choose a column to sort by"]);
    }
}
