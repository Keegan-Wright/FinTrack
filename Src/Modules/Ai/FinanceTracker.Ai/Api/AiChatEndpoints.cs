using System.Runtime.CompilerServices;
using FinanceTracker.Ai.Chat;
using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Contracts.Chat;
using FinanceTracker.Ai.Contracts.Reviews;
using FinanceTracker.Ai.Providers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace FinanceTracker.Ai.Api;

/// <summary>
/// Maps the chat and the user's conversations onto the app's API.
/// </summary>
public static class AiChatEndpoints
{
    /// <summary>
    /// nginx holds a response back and sends it in blocks unless it's told not to, so an answer wouldn't show as it
    /// arrives. Other proxies ignore this.
    /// </summary>
    private const string BufferingHeader = "X-Accel-Buffering";

    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IAiChatService"/> and <see cref="IAiConversationService"/>, for any signed in user.
        /// </summary>
        public RouteGroupBuilder MapAiChatEndpoints()
        {
            api.MapPost(AiRoutes.Chat, AskAsync);
            api.MapPost(AiRoutes.ReviewSummary, WriteReviewSummaryAsync);

            api.MapGet(AiRoutes.Conversations, ([FromServices] IAiConversationService service,
                    CancellationToken cancellationToken) =>
                service.GetConversationsAsync(cancellationToken));

            api.MapDelete(AiRoutes.Conversations, ([FromServices] IAiConversationService service,
                    CancellationToken cancellationToken) =>
                service.DeleteAllConversationsAsync(cancellationToken));

            api.MapGet($"{AiRoutes.Conversations}/{{id:guid}}", GetConversationAsync);
            api.MapPut($"{AiRoutes.Conversations}/{{id:guid}}", RenameAsync);
            api.MapDelete($"{AiRoutes.Conversations}/{{id:guid}}", DeleteAsync);

            return api;
        }
    }

    /// <summary>
    /// Writes a summary of a review, see <see cref="IAiReviewSummaryService"/>. It's 400 for a month that doesn't
    /// exist, 403 when AI isn't turned on, 409 when they already have an answer on its way and 503 when the provider
    /// can't be reached.
    /// </summary>
    /// <param name="write">Which review.</param>
    /// <param name="aiReviewSummaryService">Writes it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Results<Ok<AiReviewSummary>, ProblemHttpResult>> WriteReviewSummaryAsync(
        WriteReviewSummary write, [FromServices] IAiReviewSummaryService aiReviewSummaryService,
        CancellationToken cancellationToken)
    {
        try
        {
            return TypedResults.Ok(await aiReviewSummaryService.WriteAsync(write, cancellationToken));
        }
        catch (ArgumentException ex)
        {
            return TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
        catch (AiTurnedOffException ex)
        {
            return TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status403Forbidden);
        }
        catch (AiBusyException ex)
        {
            return TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
        }
        catch (AiProviderUnavailableException ex)
        {
            return TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    /// <summary>
    /// Asks a question and streams the answer as server-sent events. A question that can't be asked is answered
    /// before anything's streamed. It's 400 for one that's empty or too long, 403 when AI isn't turned on, and 404
    /// for a conversation or model that isn't the user's to use. It's 409 when they already have an answer on its way
    /// and 503 when the provider can't be reached.
    /// </summary>
    /// <param name="ask">The question.</param>
    /// <param name="service">Answers it.</param>
    /// <param name="response">The response.</param>
    /// <param name="cancellationToken">Cancelled when the user stops the answer, or leaves.</param>
    private static async Task<Results<ServerSentEventsResult<AiChatUpdate>, ProblemHttpResult>> AskAsync(AskAi ask,
        [FromServices] IAiChatService service, HttpResponse response, CancellationToken cancellationToken)
    {
        IAsyncEnumerator<AiChatUpdate> updates =
            service.AskAsync(ask, cancellationToken).GetAsyncEnumerator(cancellationToken);

        // However the request ends, so what had arrived is saved
        response.RegisterForDisposeAsync(updates);

        try
        {
            // The first update comes once the question has been accepted
            await updates.MoveNextAsync();
        }
        catch (ArgumentException ex)
        {
            return TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
        catch (AiTurnedOffException ex)
        {
            return TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status403Forbidden);
        }
        catch (AiBusyException ex)
        {
            return TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status409Conflict);
        }
        catch (AiProviderUnavailableException ex)
        {
            return TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        response.Headers[BufferingHeader] = "no";

        return TypedResults.ServerSentEvents(FromCurrentAsync(updates, cancellationToken));
    }

    /// <summary>
    /// The update <paramref name="updates"/> is on and the rest of them.
    /// </summary>
    /// <param name="updates">The updates, on the first.</param>
    /// <param name="cancellationToken">Stops the answer.</param>
    private static async IAsyncEnumerable<AiChatUpdate> FromCurrentAsync(IAsyncEnumerator<AiChatUpdate> updates,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        do
        {
            yield return updates.Current;
        } while (!cancellationToken.IsCancellationRequested && await updates.MoveNextAsync());
    }

    /// <summary>
    /// One conversation in full, 404 when the user has none by that id.
    /// </summary>
    /// <param name="id">The conversation.</param>
    /// <param name="service">Reads it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Results<Ok<AiConversation>, NotFound>> GetConversationAsync(Guid id,
        [FromServices] IAiConversationService service, CancellationToken cancellationToken)
    {
        AiConversation? conversation = await service.GetConversationAsync(id, cancellationToken);

        if (conversation is null)
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Ok(conversation);
    }

    /// <summary>
    /// Renames a conversation, 400 for a title that's empty or too long and 404 when the user has none by that id.
    /// </summary>
    /// <param name="id">The conversation.</param>
    /// <param name="rename">The new title.</param>
    /// <param name="service">Renames it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> RenameAsync(Guid id,
        RenameAiConversation rename, [FromServices] IAiConversationService service,
        CancellationToken cancellationToken)
    {
        try
        {
            if (await service.RenameConversationAsync(id, rename, cancellationToken))
            {
                return TypedResults.NoContent();
            }

            return TypedResults.NotFound();
        }
        catch (ArgumentException ex)
        {
            return TypedResults.Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    /// <summary>
    /// Deletes a conversation, 404 when the user has none by that id.
    /// </summary>
    /// <param name="id">The conversation.</param>
    /// <param name="service">Deletes it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Results<NoContent, NotFound>> DeleteAsync(Guid id,
        [FromServices] IAiConversationService service, CancellationToken cancellationToken)
    {
        if (await service.DeleteConversationAsync(id, cancellationToken))
        {
            return TypedResults.NoContent();
        }

        return TypedResults.NotFound();
    }
}
