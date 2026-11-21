using System.Text;
using RelayFox.Api.Modules.Environments.Contracts;
using RelayFox.Api.Modules.Requests.Domain;
using RelayFox.Api.Shared.Templating;

namespace RelayFox.Api.Modules.Requests.Templating;

public sealed record ResolvedRequest(
    HttpRequestSpec Real,
    HttpRequestSpec Masked,
    IReadOnlySet<string> Used,
    IReadOnlySet<string> Missing,
    bool HadPlaceholders,
    IReadOnlyCollection<string> SecretValues);

public static class RequestTemplateResolver
{
    public static ResolvedRequest Resolve(HttpRequestSpec spec, VariableScope scope)
    {
        var context = new RenderContext(scope);

        var url = context.Render(spec.Url);
        var headers = context.RenderMultiValue(spec.Headers);
        var query = context.RenderMultiValue(spec.Query);
        var body = spec.HasTextBody && spec.Body.Length > 0
            ? context.Render(Encoding.UTF8.GetString(spec.Body))
            : null;

        var real = spec with
        {
            Url = url.Real,
            Headers = headers.Real,
            Query = query.Real,
            Body = body is null ? spec.Body : Encoding.UTF8.GetBytes(body.Real),
        };
        var masked = spec with
        {
            Url = url.Masked,
            Headers = headers.Masked,
            Query = query.Masked,
            Body = body is null ? spec.Body : Encoding.UTF8.GetBytes(body.Masked),
        };

        var secretValues = context.Used
            .Select(name => scope.Variables[name])
            .Where(variable => variable.Secret && variable.Value.Length > 0)
            .Select(variable => variable.Value)
            .ToArray();

        return new ResolvedRequest(real, masked, context.Used, context.Missing, context.HadPlaceholders, secretValues);
    }

    private sealed class RenderContext(VariableScope scope)
    {
        public HashSet<string> Used { get; } = new(StringComparer.OrdinalIgnoreCase);

        public HashSet<string> Missing { get; } = new(StringComparer.OrdinalIgnoreCase);

        public bool HadPlaceholders { get; private set; }

        public TemplateRender Render(string text)
        {
            var template = PlaceholderTemplate.Parse(text);
            HadPlaceholders |= template.HasPlaceholders;
            var render = template.Render(Lookup);
            Used.UnionWith(render.Used);
            Missing.UnionWith(render.Missing);
            return render;
        }

        public (Dictionary<string, string[]> Real, Dictionary<string, string[]> Masked) RenderMultiValue(Dictionary<string, string[]> values)
        {
            var real = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            var masked = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, entries) in values)
            {
                var renderedKey = Render(key);
                var renderedValues = entries.Select(Render).ToArray();
                real[renderedKey.Real] = [.. renderedValues.Select(value => value.Real)];
                masked[renderedKey.Masked] = [.. renderedValues.Select(value => value.Masked)];
            }

            return (real, masked);
        }

        private TemplateValue? Lookup(string name) =>
            scope.Variables.TryGetValue(name, out var variable) ? new TemplateValue(variable.Value, variable.Secret) : null;
    }
}
