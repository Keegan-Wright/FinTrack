using FinanceTracker.Ai.Contracts;
using FinanceTracker.Ai.Persistence;
using FinanceTracker.Ai.Providers;
using FinanceTracker.Contracts;
using Microsoft.EntityFrameworkCore;

namespace FinanceTracker.Ai.Services;

/// <inheritdoc cref="IAiModelSettingsService"/>
/// <param name="contextFactory">Makes the contexts it reads and saves through.</param>
/// <param name="provider">The AI server.</param>
/// <param name="aiSettings">Says whether the chat is on.</param>
public sealed class AiModelSettingsService(IDbContextFactory<FinanceTrackerAiContext> contextFactory,
    IAiProvider provider, AiSettings aiSettings) : IAiModelSettingsService
{
    /// <inheritdoc/>
    public async Task<AiModelSettings> GetSettingsAsync(CancellationToken cancellationToken)
    {
        if (!aiSettings.ChatEnabled)
        {
            // Nothing uses the models, so the AI server isn't asked for them
            return new AiModelSettings();
        }

        await using FinanceTrackerAiContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
        List<AiAllowedModel> allowed = await context.AllowedModels.AsNoTracking().ToListAsync(cancellationToken);

        return await SettingsAsync(allowed, cancellationToken);
    }

    /// <inheritdoc/>
    /// <exception cref="NotFoundException">A model being allowed isn't installed, or can't call tools.</exception>
    /// <exception cref="AiProviderUnavailableException">The AI server couldn't be asked about a model being
    /// allowed.</exception>
    public async Task<AiModelSettings> SaveSettingsAsync(SaveAiModelSettings settings,
        CancellationToken cancellationToken)
    {
        await using FinanceTrackerAiContext context = await contextFactory.CreateDbContextAsync(cancellationToken);
        List<AiAllowedModel> before = await context.AllowedModels.ToListAsync(cancellationToken);
        HashSet<string> names = settings.Allowed.ToHashSet(StringComparer.Ordinal);

        List<string> added = names.Except(before.Select(static x => x.Name), StringComparer.Ordinal).ToList();

        foreach (string name in added)
        {
            AiModelAbilities abilities = await provider.GetAbilitiesAsync(name, cancellationToken);

            if (!abilities.Tools)
            {
                throw new NotFoundException($"No model {name} that can call tools is installed.");
            }
        }

        context.AllowedModels.RemoveRange(before.Where(x => !names.Contains(x.Name)));
        List<AiAllowedModel> allowed = before.Where(x => names.Contains(x.Name)).ToList();

        foreach (string name in added)
        {
            AiAllowedModel model = new() { Name = name };
            context.AllowedModels.Add(model);
            allowed.Add(model);
        }

        foreach (AiAllowedModel model in allowed)
        {
            model.IsDefault = model.Name == settings.Default;
        }

        await context.SaveChangesAsync(cancellationToken);

        return await SettingsAsync(allowed, cancellationToken);
    }

    /// <summary>
    /// The models installed and allowed.
    /// </summary>
    /// <param name="allowed">The models allowed.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<AiModelSettings> SettingsAsync(List<AiAllowedModel> allowed,
        CancellationToken cancellationToken)
    {
        List<AiModelSetting>? installed = await InstalledAsync(allowed, cancellationToken);
        List<AiModelSetting> models = installed ?? [];

        models.AddRange(allowed
            .Where(x => models.All(model => model.Name != x.Name))
            .Select(static x => new AiModelSetting { Name = x.Name, Allowed = true, IsDefault = x.IsDefault })
            .ToList());

        return new AiModelSettings
        {
            ChatEnabled = aiSettings.ChatEnabled,
            Reachable = installed is not null,
            Models = models.OrderBy(static x => x.Name, StringComparer.Ordinal).ToList()
        };
    }

    /// <summary>
    /// The models installed, null when the AI server couldn't be reached.
    /// </summary>
    /// <param name="allowed">The models allowed.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<List<AiModelSetting>?> InstalledAsync(List<AiAllowedModel> allowed,
        CancellationToken cancellationToken)
    {
        try
        {
            IReadOnlyList<AiProviderModel> installed = await provider.GetModelsAsync(cancellationToken);

            AiModelSetting[] settings = await Task.WhenAll(installed.Select(x =>
                SettingAsync(x, allowed.Find(model => model.Name == x.Name), cancellationToken)));

            return settings.ToList();
        }
        catch (AiProviderUnavailableException)
        {
            return null;
        }
    }

    /// <summary>
    /// An installed model.
    /// </summary>
    /// <param name="model">The model.</param>
    /// <param name="allowed">Its row when it's allowed, null when it isn't.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    private async Task<AiModelSetting> SettingAsync(AiProviderModel model, AiAllowedModel? allowed,
        CancellationToken cancellationToken)
    {
        AiModelAbilities abilities = await provider.GetAbilitiesAsync(model.Name, cancellationToken);

        return new AiModelSetting
        {
            Name = model.Name,
            ParameterSize = model.ParameterSize,
            SizeInBytes = model.SizeInBytes,
            Installed = true,
            CanUseTools = abilities.Tools,
            Allowed = allowed is not null,
            IsDefault = allowed?.IsDefault == true
        };
    }
}
