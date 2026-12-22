using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Persistence;
using FinanceTracker.Ai.Providers;
using FinanceTracker.Contracts;
using FinanceTracker.Infrastructure.Common;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Ai.Services;

/// <inheritdoc cref="IAiModelService"/>
/// <param name="currentUser">The signed in user.</param>
/// <param name="contextFactory">Makes the contexts it reads and saves through.</param>
/// <param name="provider">The AI server.</param>
public sealed class AiModelService(ICurrentUser currentUser,
    IDbContextFactory<FinanceTrackerAiContext> contextFactory, IAiProvider provider) : IAiModelService
{
    /// <inheritdoc/>
    public async Task<AiModels> GetModelsAsync(CancellationToken cancellationToken)
    {
        await using FinanceTrackerAiContext context = await contextFactory.CreateDbContextAsync(cancellationToken);

        return await ModelsAsync(context, cancellationToken);
    }

    /// <inheritdoc/>
    /// <exception cref="NotFoundException">The model isn't one the user can choose.</exception>
    public async Task<AiModels> ChangeModelAsync(ChangeAiModel change, CancellationToken cancellationToken)
    {
        await using FinanceTrackerAiContext context = await contextFactory.CreateDbContextAsync(cancellationToken);

        if (change.Name is not null
            && !await context.AllowedModels.AnyAsync(x => x.Name == change.Name, cancellationToken))
        {
            throw new NotFoundException($"No model {change.Name} the user can choose was found.");
        }

        AiUserSetting? setting = await context.UserSettings
            .SingleOrDefaultAsync(x => x.UserId == currentUser.UserId, cancellationToken);

        if (setting is null)
        {
            setting = new AiUserSetting { UserId = currentUser.UserId };
            context.UserSettings.Add(setting);
        }

        setting.Model = change.Name;
        await context.SaveChangesAsync(cancellationToken);

        return await ModelsAsync(context, cancellationToken);
    }

    /// <summary>
    /// The models the user can choose, read through <paramref name="context"/>.
    /// </summary>
    /// <param name="context">The context to read through.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<AiModels> ModelsAsync(FinanceTrackerAiContext context, CancellationToken cancellationToken)
    {
        List<AiAllowedModel> allowed = await context.AllowedModels.AsNoTracking().ToListAsync(cancellationToken);

        if (allowed.Count == 0)
        {
            // Nothing to choose from, whether or not the AI server answers
            return new AiModels { Reachable = true };
        }

        AiUserSetting? setting = await context.UserSettings.AsNoTracking()
            .SingleOrDefaultAsync(x => x.UserId == currentUser.UserId, cancellationToken);

        List<AiModel> models;

        try
        {
            IReadOnlyList<AiProviderModel> installed = await provider.GetModelsAsync(cancellationToken);

            AiModel[] usable = await Task.WhenAll(installed
                .Where(x => allowed.Exists(model => model.Name == x.Name))
                .Select(x => ModelAsync(x, cancellationToken)));

            models = usable.ToList();
        }
        catch (AiProviderUnavailableException)
        {
            return new AiModels();
        }

        AiModel? chosen = models.Find(x => x.Name == setting?.Model);

        return new AiModels
        {
            Reachable = true,
            Provider = provider.Kind.ToString(),
            Models = models,
            Default = DefaultOf(models, allowed),
            Chosen = chosen?.Name
        };
    }

    /// <summary>
    /// A model as the user chooses it.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<AiModel> ModelAsync(AiProviderModel model, CancellationToken cancellationToken)
    {
        AiModelAbilities abilities = await provider.GetAbilitiesAsync(model.Name, cancellationToken);

        return new AiModel
        {
            Name = model.Name,
            ParameterSize = model.ParameterSize,
            CanThink = abilities.Thinking,
            CanSeeImages = abilities.Vision
        };
    }

    /// <summary>
    /// The model for anyone who hasn't chosen one. The admin's, or the first when that one's been removed from the AI
    /// server, null when there are none.
    /// </summary>
    /// <param name="models">The models installed and allowed.</param>
    /// <param name="allowed">The models allowed, with the admin's default.</param>
    private static string? DefaultOf(List<AiModel> models, List<AiAllowedModel> allowed)
    {
        AiAllowedModel? adminsDefault = allowed.Find(static x => x.IsDefault);
        AiModel? model = models.Find(x => x.Name == adminsDefault?.Name);

        if (model is null && models.Count > 0)
        {
            model = models[0];
        }

        return model?.Name;
    }
}
