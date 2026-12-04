using System.Reflection;
using System.Text.Json;
namespace Gtm;

internal static class Words
{
    static readonly Dictionary<string, Dictionary<string, string>> Catalog = new();
    static Words()
    {
        var assembly = Assembly.GetExecutingAssembly();
        foreach (var language in new[] { "vi", "en", "zh" })
        {
            var resource = assembly.GetManifestResourceNames().Single(n => n.EndsWith(".Resources." + language + ".json"));
            using var stream = assembly.GetManifestResourceStream(resource)!;
            Catalog[language] = JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
        }
    }
    public static string Get(string text, string language)
    {
        if (Catalog.GetValueOrDefault(language)?.TryGetValue(text, out var value) == true) return value;
        var parts = text.Split('|'); return language == "zh" ? parts[^1] : language == "en" && parts.Length == 3 ? parts[1] : parts[0];
    }
}
