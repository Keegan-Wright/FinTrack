using System.Text;
using FinanceTracker.Contracts.Reviews;
using FinanceTracker.Infrastructure.Reviews;
using FinanceTracker.Tests.Unit.Shared;
using QuestPDF.Fluent;

namespace FinanceTracker.Tests.Unit.Infrastructure.Services.Reviews;

public class ReviewDocumentTests
{
    [Test]
    public async Task GeneratePdf_FullReview_IsAPdf()
    {
        // Arrange
        using CultureScope culture = new();

        // Act
        byte[] pdf = new ReviewDocument(ReviewSamples.October(), new DateOnly(2026, 11, 3), TimeZoneInfo.Utc)
            .GeneratePdf();

        // Assert
        await Assert.That(Encoding.ASCII.GetString(pdf, 0, 5)).IsEqualTo("%PDF-");
    }

    [Test]
    public async Task GeneratePdf_EmptyReview_StillLaysOut()
    {
        // Arrange
        using CultureScope culture = new();
        MonthlyReview review = new()
        {
            Month = new DateOnly(2026, 10, 1), Start = new DateOnly(2026, 10, 1), End = new DateOnly(2026, 10, 31)
        };

        // Act
        byte[] pdf = new ReviewDocument(review, new DateOnly(2026, 11, 3), TimeZoneInfo.Utc).GeneratePdf();

        // Assert
        await Assert.That(pdf.Length).IsGreaterThan(0);
    }

    [Test]
    public async Task GeneratePdf_FullYear_IsAPdf()
    {
        // Arrange
        using CultureScope culture = new();
        YearInReview year = ReviewSamples.Year2026();
        year.NetWorth.Add(new ReviewNetWorthPoint { Date = new DateOnly(2026, 1, 31), NetWorth = 5000m });
        year.NetWorth.Add(new ReviewNetWorthPoint { Date = new DateOnly(2026, 2, 28), NetWorth = 5400m });

        // Act
        byte[] pdf = new YearReviewDocument(year, new DateOnly(2027, 1, 1)).GeneratePdf();

        // Assert
        await Assert.That(Encoding.ASCII.GetString(pdf, 0, 5)).IsEqualTo("%PDF-");
    }

    [Test]
    public async Task GeneratePdf_EmptyYear_StillLaysOut()
    {
        // Arrange
        using CultureScope culture = new();

        YearInReview year =
            new() { Start = new DateOnly(2026, 4, 6), End = new DateOnly(2027, 4, 5), IsTaxYear = true };

        // Act
        byte[] pdf = new YearReviewDocument(year, new DateOnly(2027, 4, 6)).GeneratePdf();

        // Assert
        await Assert.That(pdf.Length).IsGreaterThan(0);
    }
}
