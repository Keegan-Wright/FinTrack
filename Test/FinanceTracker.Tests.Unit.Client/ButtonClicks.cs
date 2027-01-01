using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace FinanceTracker.Tests.Unit.Client;

/// <summary>
/// Clicks a button by what it says, as a user would. It's found and clicked in one go on the renderer, as one found
/// first can be drawn again before it's clicked when the tests are busy, which fails the click.
/// </summary>
public static class ButtonClicks
{
    extension<TComponent>(IRenderedComponent<TComponent> cut) where TComponent : IComponent
    {
        /// <summary>
        /// Clicks the button that says <paramref name="text"/>, without waiting for what the click does.
        /// </summary>
        /// <param name="text">What it says.</param>
        public void ClickButton(string text) =>
            cut.InvokeAsync(() => cut.ButtonSaying(text).Click()).GetAwaiter().GetResult();

        /// <summary>
        /// Clicks the button that says <paramref name="text"/>.
        /// </summary>
        /// <param name="text">What it says.</param>
        /// <returns>What the click does, to await once any dialog it opens has been answered.</returns>
        public Task ClickButtonAsync(string text) =>
            cut.InvokeAsync(() => cut.ButtonSaying(text).ClickAsync(new MouseEventArgs()));

        /// <summary>
        /// The one button that says <paramref name="text"/>.
        /// </summary>
        /// <param name="text">What it says.</param>
        private IElement ButtonSaying(string text) =>
            cut.FindAll("button").Single(x => x.TextContent.Trim() == text);
    }
}
