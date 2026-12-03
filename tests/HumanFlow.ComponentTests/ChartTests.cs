using HumanFlow.Web.Components.Shared.Charts;

namespace HumanFlow.ComponentTests;

/// <summary>Gráficos SVG propios: una marca por dato, con su valor al pasar el mouse.</summary>
public sealed class ChartTests : BunitContext
{
    private static readonly ChartPoint[] Areas = [new("Ventas", 5), new("Finanzas", 3), new("Sistemas", 2)];

    [Fact]
    public void bar_chart_draws_one_bar_per_point_with_titles()
    {
        var cut = Render<BarChart>(p => p.Add(x => x.Points, Areas).Add(x => x.Title, "Dotación por área"));

        Assert.Equal(3, cut.FindAll("rect.hf-chart-bar").Count);
        Assert.Contains("Ventas: 5", cut.FindAll("title").Select(t => t.TextContent));
        Assert.Equal("Dotación por área", cut.Find("svg").GetAttribute("aria-label"));
    }

    [Fact]
    public void bar_lengths_are_proportional()
    {
        var cut = Render<BarChart>(p => p.Add(x => x.Points, Areas).Add(x => x.Title, "Áreas"));

        var widths = cut.FindAll("rect.hf-chart-bar").Select(r => double.Parse(r.GetAttribute("width")!, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        Assert.Equal(widths[0] * 3 / 5, widths[1], 3);
    }

    [Fact]
    public void line_chart_has_one_point_per_month()
    {
        ChartPoint[] months = [new("oct", 10), new("nov", 12), new("dic", 11)];
        var cut = Render<LineChart>(p => p.Add(x => x.Points, months).Add(x => x.Title, "Dotación").Add(x => x.Suffix, " personas"));

        Assert.Single(cut.FindAll("polyline.hf-chart-line"));
        Assert.Equal(3, cut.FindAll("circle.hf-chart-dot").Count);
        Assert.Contains("nov: 12 personas", cut.FindAll("title").Select(t => t.TextContent));
    }

    [Fact]
    public void empty_chart_shows_message()
    {
        var cut = Render<BarChart>(p => p.Add(x => x.Points, Array.Empty<ChartPoint>()).Add(x => x.Title, "Áreas"));

        Assert.Equal("Sin datos para graficar.", cut.Find(".hf-chart-empty").TextContent.Trim());
        Assert.Empty(cut.FindAll("svg"));
    }
}
