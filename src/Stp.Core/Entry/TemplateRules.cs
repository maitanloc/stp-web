using System.Text.Json;
using System.Text.RegularExpressions;

namespace Stp.Core.Entry;

public record EntryField(string Key, int Slot, string Label, bool Required,
    string[]? Options = null, string? Fallback = null, string? When = null);

public record EntryTemplate(string Id, string Code, string Name, string Variant, string Source,
    int Version, string Body, EntryField[] Fields, string[] Papers, string Prefix, string Separator,
    int? From = null, int? To = null, string? Author = null);

public static class TemplateRules
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public static readonly EntryTemplate[] Defaults = Load();

    private static EntryTemplate[] Load()
    {
        using var stream = typeof(TemplateRules).Assembly.GetManifestResourceStream("Entry.templates.json")!;
        return JsonSerializer.Deserialize<EntryTemplate[]>(stream, Json)!;
    }

    public static bool Valid(EntryTemplate t)
    {
        if (!Regex.IsMatch(t.Id ?? "", @"^[\w-]{1,64}$") || !Regex.IsMatch(t.Code ?? "", @"^[\w-]{1,32}$")
            || string.IsNullOrWhiteSpace(t.Name) || string.IsNullOrWhiteSpace(t.Variant)
            || string.IsNullOrWhiteSpace(t.Body) || t.Body.Length > 4000 || t.From > t.To
            || t.Fields is not {Length: > 0 and <= 32} || t.Papers is not {Length: <= 200}
            || t.Papers.Any(string.IsNullOrWhiteSpace) || t.Prefix == null || t.Separator == null)
            return false;
        var keys = new HashSet<string>();
        var slots = new HashSet<int>();
        foreach (var f in t.Fields)
        {
            if (f == null || string.IsNullOrWhiteSpace(f.Label) || !Regex.IsMatch(f.Key ?? "", "^[a-zA-Z][a-zA-Z0-9_]{0,49}$")
                || f.Key is "attachments" or "constructor" or "prototype" or "toString"
                || !string.IsNullOrEmpty(f.When) && !keys.Contains(f.When)
                || !keys.Add(f.Key!) || f.Slot < 1 || !slots.Add(f.Slot)) return false;
        }
        var remaining = Regex.Replace(t.Body, @"\{\{(\w+)\}\}", m =>
        {
            var k = m.Groups[1].Value;
            return keys.Contains(k) || k == "attachments" || int.TryParse(k, out var n) && slots.Contains(n) ? "" : m.Value;
        });
        return !Regex.IsMatch(remaining, @"[{}\[\]]|theo mẫu hs|tham khảo mẫu|ai tạo|dữ liệu thử nghiệm|ghi chú nội bộ", RegexOptions.IgnoreCase)
            && t.Fields.Any(f => f.Required && (t.Body.Contains("{{" + f.Key + "}}") || t.Body.Contains("{{" + f.Slot + "}}")));
    }
}
