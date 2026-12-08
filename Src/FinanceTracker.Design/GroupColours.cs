namespace FinanceTracker.Design;

/// <summary>
/// The colours needs, wants and savings are shown in, on the needs and wants report. A shade for each mode, each
/// 5:1 or more on its surface (WCAG AA), and apart from each other in hue as well as lightness.
/// </summary>
public static class GroupColours
{
    /// <summary>Needs in light mode, a blue 5.8:1 on white.</summary>
    public const string LightNeed = "#1565C0";

    /// <summary>Wants in light mode, an amber 5.0:1 on white.</summary>
    public const string LightWant = "#B45309";

    /// <summary>Savings in light mode, a teal 5.3:1 on white.</summary>
    public const string LightSavings = "#00796B";

    /// <summary>Needs in dark mode, a blue 6.8:1 on the dark surface.</summary>
    public const string DarkNeed = "#42A5F5";

    /// <summary>Wants in dark mode, an amber 9.3:1 on the dark surface.</summary>
    public const string DarkWant = "#FFA726";

    /// <summary>Savings in dark mode, a teal 7.4:1 on the dark surface.</summary>
    public const string DarkSavings = "#4DB6AC";
}
