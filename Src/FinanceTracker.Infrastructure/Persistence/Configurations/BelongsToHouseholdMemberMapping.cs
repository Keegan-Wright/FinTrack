using FinanceTracker.Domain.Common;
using FinanceTracker.Domain.Household;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FinanceTracker.Infrastructure.Persistence.Configurations;

/// <summary>
/// Maps who something belongs to, see <see cref="IBelongsToHouseholdMember"/>.
/// </summary>
internal static class BelongsToHouseholdMemberMapping
{
    extension<T>(EntityTypeBuilder<T> builder) where T : class, IBelongsToHouseholdMember
    {
        /// <summary>
        /// Points <see cref="IBelongsToHouseholdMember.BelongsToHouseholdMemberId"/> at its member. Kept plain, as
        /// Just me filters on it in the database. Deleting the member makes it the household's again in code first,
        /// so its integrity tag is made again, this only backs that up.
        /// </summary>
        public void BelongsToHouseholdMember() =>
            builder.HasOne<HouseholdMember>()
                .WithMany()
                .HasForeignKey(x => x.BelongsToHouseholdMemberId)
                .OnDelete(DeleteBehavior.SetNull);
    }
}
