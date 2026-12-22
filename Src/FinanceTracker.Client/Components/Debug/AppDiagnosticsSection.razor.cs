using System.Globalization;
using FinanceTracker.Client.Common;
using FinanceTracker.Client.Common.Modules;
using Microsoft.AspNetCore.Components;

namespace FinanceTracker.Client.Components.Debug;

/// <summary>
/// What this tab is running, on the Debug page.
/// </summary>
public sealed partial class AppDiagnosticsSection
{
    private string _aiModuleText = "Not loaded from here yet";

    /// <summary>
    /// Whether this build has the AI module. Not a constant, which would leave the markup for the other build as
    /// unreachable code.
    /// </summary>
#if FINTRACK_AI
    private static bool AiModuleBuiltIn => true;
#else
    private static bool AiModuleBuiltIn => false;
#endif

    /// <summary>
    /// Whether this build was compiled ahead of time.
    /// </summary>
#if FINTRACK_WASM_AOT
    private static bool CompiledAheadOfTime => true;
#else
    private static bool CompiledAheadOfTime => false;
#endif

    /// <summary>
    /// Gives the time zone and today's date.
    /// </summary>
    [Inject]
    private TimeProvider TimeProvider { get; set; } = null!;

    /// <summary>
    /// Loads the AI module when asked to.
    /// </summary>
    [Inject]
    private IClientModules ClientModules { get; set; } = null!;

    /// <summary>
    /// Where the page is running, and whether it answers clicks yet.
    /// </summary>
    private string RunningText
    {
        get
        {
            if (RendererInfo.IsInteractive)
            {
                return $"{RendererInfo.Name}, interactive";
            }

            return $"{RendererInfo.Name}, not interactive yet";
        }
    }

    /// <summary>
    /// Which optional parts this build has.
    /// </summary>
    private static string BuiltWithText
    {
        get
        {
            string aiModule = AiModuleBuiltIn ? "The AI module" : "No AI module";
            string compiled = CompiledAheadOfTime ? "compiled ahead of time" : "not compiled ahead of time";

            return $"{aiModule}, {compiled}";
        }
    }

    /// <summary>
    /// The culture, with money and today's date as it shows them.
    /// </summary>
    private string CultureText
    {
        get
        {
            CultureInfo culture = CultureInfo.CurrentCulture;
            DateTimeOffset now = TimeProvider.GetLocalNow();
            string money = 1234.5m.ToString("C", culture);
            string today = now.ToString("D", culture);

            return $"{culture.Name}, {money}, {today}";
        }
    }

    /// <summary>
    /// The time zone, with the time it makes it now.
    /// </summary>
    private string TimeZoneText
    {
        get
        {
            DateTimeOffset now = TimeProvider.GetLocalNow();

            return $"{TimeProvider.LocalTimeZone.Id}, {now:HH:mm}";
        }
    }

    /// <summary>
    /// Loads the AI module, or finds it already loaded, and says how that went.
    /// </summary>
    private async Task LoadAiModuleAsync()
    {
        ApplicationState.ShowLoading("Loading the AI module");

        try
        {
            await ClientModules.LoadAsync();
            _aiModuleText = "Loaded";
        }
        catch (Exception exception)
        {
            _aiModuleText = $"Couldn't load, {exception.Message}";
        }
        finally
        {
            ApplicationState.HideLoading();
        }
    }
}
