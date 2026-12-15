using FinanceTracker.Contracts.Api;
using FinanceTracker.Contracts.Household;
using FinanceTracker.Contracts.HouseholdMember;
using FinanceTracker.Contracts.Services;
using Microsoft.AspNetCore.Http.HttpResults;
using HouseholdMember = FinanceTracker.Contracts.HouseholdMember.HouseholdMember;

namespace FinanceTracker.Api;

/// <summary>
/// Maps the household member API.
/// </summary>
public static class HouseholdMemberEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IHouseholdMemberService"/> at <see cref="ApiRoutes.HouseholdMembers"/>.
        /// </summary>
        public RouteGroupBuilder MapHouseholdMemberEndpoints()
        {
            RouteGroupBuilder members = api.MapGroup(ApiRoutes.HouseholdMembers);

            members.MapGet(string.Empty, (IHouseholdMemberService service, CancellationToken cancellationToken) =>
                service.GetHouseholdMembersAsync(cancellationToken));

            members.MapGet("income", async Task<Ok<HouseholdIncome>> (IHouseholdMemberService service,
                    CancellationToken cancellationToken) =>
                TypedResults.Ok(await service.GetHouseholdIncomeAsync(cancellationToken)));

            members.MapPost(string.Empty, async Task<Ok<HouseholdMember>> (AddHouseholdMember request,
                        IHouseholdMemberService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.AddHouseholdMemberAsync(request, cancellationToken)))
                .Validated<AddHouseholdMember>()
                .ConflictWhenNameTaken();

            members.MapPut("{id:guid}", async Task<Ok<HouseholdMember>> (Guid id, UpdateHouseholdMember request,
                        IHouseholdMemberService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.UpdateHouseholdMemberAsync(id, request, cancellationToken)))
                .Validated<UpdateHouseholdMember>()
                .ConflictWhenNameTaken();

            members.MapPut("you/income", async Task<Ok<HouseholdMember>> (UpdateOwnIncome request,
                        IHouseholdMemberService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.UpdateOwnIncomeAsync(request, cancellationToken)))
                .Validated<UpdateOwnIncome>();

            members.MapPut("{id:guid}/recognition", async Task<Ok<HouseholdMemberRecognitionSaved>> (Guid id,
                        UpdateHouseholdMemberRecognition request, IHouseholdMemberService service,
                        CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.UpdateRecognitionAsync(id, request, cancellationToken)))
                .Validated<UpdateHouseholdMemberRecognition>();

            members.MapPut("{id:guid}/link", async Task<Ok<HouseholdMember>> (Guid id, LinkHouseholdMember request,
                        IHouseholdMemberService service, CancellationToken cancellationToken) =>
                    TypedResults.Ok(await service.LinkHouseholdMemberAsync(id, request, cancellationToken)))
                .ConflictWhenNameTaken();

            members.MapDelete("{id:guid}", (Guid id, IHouseholdMemberService service,
                    CancellationToken cancellationToken) => service.DeleteHouseholdMemberAsync(id, cancellationToken))
                .NotFoundWhenNone();

            return api;
        }
    }
}
