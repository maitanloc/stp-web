using System.Text.Json;
using System.Text.Json.Nodes;

namespace Stp.Api.Services;

public sealed class EntryCatalog(IConfiguration settings, IWebHostEnvironment env)
{
    private readonly string path = settings["SmartEntry:CatalogPath"] ??
        Path.GetFullPath(Path.Combine(env.ContentRootPath, "../../.private/entry.json"));
    private readonly object gate = new();
    private DateTime stamp;
    private JsonObject? snapshot;

    public JsonObject? Read()
    {
        lock (gate)
        {
            if (!File.Exists(path)) return null;
            var changed = File.GetLastWriteTimeUtc(path);
            if (stamp == changed && snapshot != null) return snapshot;
            var data = JsonNode.Parse(File.ReadAllBytes(path))!.AsObject();
            if (data["schemaVersion"]?.GetValue<string>() != "1.0.0") throw new InvalidDataException();
            var client = new JsonObject();
            foreach (var k in new[] {"schemaVersion","yearIndex","byYear","byTab","templates","categories",
                "formats","paperLabels","placeholderByYear","fieldDefinitions"})
                client[k] = data[k]?.DeepClone() ?? throw new InvalidDataException();
            client["masterFallback"] = new JsonObject { ["categories"] = data["masterFallback"]!["categories"]!.DeepClone() };
            RemoveReferences(client);
            stamp = changed;
            return snapshot = client;
        }
    }

    private static void RemoveReferences(JsonNode node)
    {
        if (node is JsonObject obj)
        {
            obj.Remove("sources");
            obj.Remove("reviewPapers");
            foreach (var (_, value) in obj)
                if (value != null) RemoveReferences(value);
        }
        else if (node is JsonArray list)
            foreach (var child in list)
                if (child != null) RemoveReferences(child);
    }
}
