using Bunit;
using FinanceTracker.Client.Common.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;

namespace FinanceTracker.Tests.Unit.Client.Common;

public class MenuActionTests : ComponentTestBase
{
    [Test]
    public async Task Click_ActionStillRunning_HasClosedTheMenu()
    {
        // Arrange
        TaskCompletionSource answered = new();
        bool started = false;
        IRenderedComponent<MudPopoverProvider> popovers = Render<MudPopoverProvider>();

        IRenderedComponent<MudMenu> cut = Render<MudMenu>(p => p
            .Add(x => x.Icon, Icons.Material.Filled.MoreVert)
            .Add(x => x.AriaLabel, "Actions for Rent")
            .Add(x => x.ChildContent, Item("Delete", async () =>
            {
                started = true;
                await answered.Task;
            })));

        // Act
        Task click = await RowMenu.StartAsync(cut, popovers, "Rent", "Delete");

        // Assert
        popovers.WaitForAssertion(() =>
        {
            if (popovers.FindAll(".mud-popover-open").Count > 0)
            {
                throw new InvalidOperationException("The menu is still open.");
            }
        });

        await Assert.That(started).IsTrue();
        answered.SetResult();
        await click;
    }

    private static RenderFragment Item(string text, Func<Task> onClick) => builder =>
    {
        builder.OpenComponent<MenuAction>(0);

        builder.AddComponentParameter(1, nameof(MenuAction.OnClick),
            EventCallback.Factory.Create<MouseEventArgs>(new object(), onClick));

        builder.AddComponentParameter(2, nameof(MenuAction.ChildContent),
            (RenderFragment)(content => content.AddContent(0, text)));

        builder.CloseComponent();
    };
}
