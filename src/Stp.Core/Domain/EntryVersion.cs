namespace Stp.Core.Domain;

public sealed class EntryVersion
{
    public string TemplateId { get; set; } = "";
    public int Version { get; set; }
    public Guid EditorId { get; set; }
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
    public string Definition { get; set; } = "";
}
