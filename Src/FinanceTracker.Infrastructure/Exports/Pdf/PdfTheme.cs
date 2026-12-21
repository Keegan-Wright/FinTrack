using FinanceTracker.Design;

namespace FinanceTracker.Infrastructure.Exports.Pdf;

/// <summary>
/// The app's look for its PDFs. The light palette and money colours from <c>FinanceTracker.Design</c>, which the
/// client's theme and charts use too, and the PDFs' own sizes.
/// </summary>
internal static class PdfTheme
{
    public const string FontFamily = AppTypeface.FontFamily;

    public const string Primary = LightPalette.Primary;
    public const string TextPrimary = LightPalette.TextPrimary;
    public const string TextSecondary = LightPalette.TextSecondary;
    public const string Background = LightPalette.Background;
    public const string Divider = LightPalette.Divider;
    public const string TableLines = LightPalette.TableLines;
    public const string Warning = LightPalette.Warning;
    public const string Info = LightPalette.Info;

    // The light shades, as the PDFs are white paper
    public const string MoneyIn = MoneyColours.LightMoneyIn;
    public const string MoneyOut = MoneyColours.LightMoneyOut;
    public const string Need = GroupColours.LightNeed;
    public const string Want = GroupColours.LightWant;
    public const string Savings = GroupColours.LightSavings;

    /// <summary>
    /// The app's corners in points, 6 being the app's 8px at 72 points to 96 pixels an inch.
    /// </summary>
    public const float CornerRadius = AppShape.CornerRadiusPixels * 0.75f;

    public const float BodySize = 9;
    public const float SmallSize = 7.5f;

    /// <summary>
    /// What's left after money out, the brand colour, or money out's when below zero.
    /// </summary>
    /// <param name="net">What's left after money out.</param>
    public static string NetColour(decimal net)
    {
        if (net < 0)
        {
            return MoneyOut;
        }

        return Primary;
    }

    /// <summary>
    /// <paramref name="colour"/> as it looks at <paramref name="strength"/> on white paper, e.g. 0.25 for a light
    /// shade, as the page mixes it with its background.
    /// </summary>
    /// <param name="colour">A colour as <c>#RRGGBB</c>.</param>
    /// <param name="strength">How much of the colour, from 0 for white to 1 for all of it.</param>
    public static string Tint(string colour, double strength)
    {
        int red = Convert.ToInt32(colour[1..3], 16);
        int green = Convert.ToInt32(colour[3..5], 16);
        int blue = Convert.ToInt32(colour[5..7], 16);

        return $"#{Mixed(red, strength):X2}{Mixed(green, strength):X2}{Mixed(blue, strength):X2}";
    }

    /// <summary>
    /// One part of a colour mixed with white.
    /// </summary>
    /// <param name="part">The red, green or blue part, 0 to 255.</param>
    /// <param name="strength">How much of the colour, from 0 for white to 1 for all of it.</param>
    private static int Mixed(int part, double strength) =>
        (int)Math.Round(255 - (255 - part) * Math.Clamp(strength, 0, 1), MidpointRounding.AwayFromZero);
}
