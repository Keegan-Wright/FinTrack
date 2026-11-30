using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Persistence;
using FinanceTracker.Ai.Providers;
using FinanceTracker.Contracts.Auth;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace FinanceTracker.Ai.Api;

/// <summary>
/// Maps the AI module's API onto the app's, so it shares the app's sign in, token and request rules.
/// </summary>
public static class AiEndpoints
{
    extension(RouteGroupBuilder api)
    {
        /// <summary>
        /// <see cref="IAiService"/> and <see cref="IAiModelService"/> for any signed in user, and
        /// <see cref="IAiModelSettingsService"/> for admins, then the chat.
        /// </summary>
        public RouteGroupBuilder MapAiEndpoints()
        {
            api.MapGet(AiRoutes.Status, ([FromServices] IAiService service, CancellationToken cancellationToken) =>
                service.GetStatusAsync(cancellationToken));

            api.MapPut(AiRoutes.OptIn, (ChangeAiOptIn change, [FromServices] IAiService service,
                    CancellationToken cancellationToken) =>
                service.ChangeOptInAsync(change, cancellationToken));

            api.MapGet(AiRoutes.Models, ([FromServices] IAiModelService service,
                    CancellationToken cancellationToken) =>
                service.GetModelsAsync(cancellationToken));

            api.MapPut(AiRoutes.ChosenModel, (ChangeAiModel change, [FromServices] IAiModelService service,
                    CancellationToken cancellationToken) =>
                service.ChangeModelAsync(change, cancellationToken));

            RouteGroupBuilder settings = api.MapGroup(AiRoutes.ModelSettings)
                .RequireAuthorization(static policy => policy.RequireRole(FinTrackRoles.Admin));

            settings.MapGet(string.Empty, ([FromServices] IAiModelSettingsService service,
                    CancellationToken cancellationToken) =>
                service.GetSettingsAsync(cancellationToken));

            settings.MapPut(string.Empty, SaveModelSettingsAsync);

            return api.MapAiChatEndpoints();
        }
    }

    /// <summary>
    /// Saves which models users may use. Answers 400 for settings that don't make sense and 503 when the AI server
    /// couldn't be asked about a model.
    /// </summary>
    /// <param name="settings">The models allowed and the default.</param>
    /// <param name="service">Saves them.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private static async Task<Results<Ok<AiModelSettings>, ValidationProblem, ProblemHttpResult>>
        SaveModelSettingsAsync(SaveAiModelSettings settings, [FromServices] IAiModelSettingsService service,
            CancellationToken cancellationToken)
    {
        if (settings.Allowed.Any(static x => string.IsNullOrWhiteSpace(x) || x.Length > AiAllowedModel.NameMaxLength))
        {
            return Invalid(nameof(SaveAiModelSettings.Allowed), "A model's name is empty or too long.");
        }

        if (settings.Allowed.Count == 0 && settings.Default is not null)
        {
            return Invalid(nameof(SaveAiModelSettings.Default), "There's no default without any models.");
        }

        if (settings.Allowed.Count > 0 && !settings.Allowed.Contains(settings.Default))
        {
            return Invalid(nameof(SaveAiModelSettings.Default), "Choose a default from the models users may use.");
        }

        try
        {
            return TypedResults.Ok(await service.SaveSettingsAsync(settings, cancellationToken));
        }
        catch (AiProviderUnavailableException)
        {
            return TypedResults.Problem("Ollama couldn't be reached.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }
    }

    /// <summary>
    /// A 400 saying what's wrong with one field.
    /// </summary>
    /// <param name="field">The field.</param>
    /// <param name="message">What's wrong.</param>
    private static ValidationProblem Invalid(string field, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [field] = [message] });
}
