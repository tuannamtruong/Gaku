using AngleSharp.Dom;
using Bunit;
using Xunit;
using FluentAssertions;
using Gaku.Web.Components.Layout;

namespace Gaku.Web.Tests.Components;

public class NavMenuTests : TestContext
{
    [Fact]
    public void Render_NoParameters_ContainsMapLink()
    {
        var cut = RenderComponent<NavMenu>();

        IRefreshableElementCollection<IElement> links = cut.FindAll("a");
        links.Should().Contain(l => l.TextContent.Contains("Map"));
    }

    [Fact]
    public void Render_NoParameters_ContainsTrailsLink()
    {
        var cut = RenderComponent<NavMenu>();

        IRefreshableElementCollection<IElement> links = cut.FindAll("a");
        links.Should().Contain(l => l.TextContent.Contains("Trails"));
    }

    [Fact]
    public void Render_NoParameters_ContainsBrandName()
    {
        var cut = RenderComponent<NavMenu>();

        cut.Markup.Should().Contain("Gaku");
    }
}
