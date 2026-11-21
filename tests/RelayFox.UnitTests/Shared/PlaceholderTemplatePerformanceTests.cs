using System.Diagnostics;
using RelayFox.Api.Shared.Templating;

namespace RelayFox.UnitTests.Shared;

public sealed class PlaceholderTemplatePerformanceTests
{
    private const int Placeholders = 50;
    private const int VariableCount = 500;
    private const int Iterations = 200;
    private static readonly TimeSpan Budget = TimeSpan.FromMilliseconds(5);

    [Fact]
    public void Rendering_50_placeholders_with_500_variables_stays_under_5ms_p95()
    {
        var variables = Enumerable.Range(0, VariableCount)
            .ToDictionary(i => $"var{i}", i => new TemplateValue(new string('v', 64), Secret: i % 3 == 0), StringComparer.OrdinalIgnoreCase);
        var template = string.Join("/", Enumerable.Range(0, Placeholders).Select(i => $"seg{{{{var{i * 7 % VariableCount}}}}}"));
        var timings = new List<TimeSpan>(Iterations);

        for (var i = 0; i < Iterations; i++)
        {
            var watch = Stopwatch.StartNew();
            var render = PlaceholderTemplate.Parse(template).Render(name => variables.GetValueOrDefault(name));
            watch.Stop();
            Assert.Empty(render.Missing);
            timings.Add(watch.Elapsed);
        }

        var p95 = timings.Order().ElementAt((int)Math.Ceiling(Iterations * 0.95) - 1);
        Assert.True(p95 < Budget, $"p95 was {p95.TotalMilliseconds:F3} ms.");
    }
}
