using Bunit;
using FinanceTracker.Client.Components.Common;
using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace FinanceTracker.Tests.Unit.Client.Household;

public class BelongsToSelectTests : ComponentTestBase
{
    private readonly IHouseholdMemberService _householdMemberService = Substitute.For<IHouseholdMemberService>();

    public BelongsToSelectTests() => Services.AddSingleton(_householdMemberService);

    [Test]
    public async Task Render_OnlyTheUser_ShowsNothing()
    {
        // Arrange
        Members(Member("Alex", isYou: true));

        // Act
        IRenderedComponent<BelongsToSelect> cut = Render<BelongsToSelect>();

        // Assert
        await Assert.That(cut.Markup.Trim()).IsEmpty();
    }

    [Test]
    public async Task Render_SomeoneElseInTheHousehold_OffersWhoItBelongsTo()
    {
        // Arrange
        HouseholdMember sam = Member("Sam", isYou: false);
        Members(Member("Alex", isYou: true), sam);

        // Act
        IRenderedComponent<BelongsToSelect> cut = Render<BelongsToSelect>(p => p.Add(x => x.Value, sam.Id));

        // Assert
        using (Assert.Multiple())
        {
            await Assert.That(cut.Markup).Contains("Belongs to");
            await Assert.That(cut.Markup).Contains("Sam Example");
        }
    }

    private void Members(params HouseholdMember[] members) =>
        _householdMemberService.GetHouseholdMembersAsync(Arg.Any<CancellationToken>())
            .Returns(_ => members.ToAsyncEnumerable());

    private static HouseholdMember Member(string firstName, bool isYou) => new()
    {
        Id = Guid.NewGuid(), FirstName = firstName, LastName = "Example", IsYou = isYou
    };
}
