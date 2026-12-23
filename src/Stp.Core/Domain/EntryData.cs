namespace Stp.Core.Domain;

public sealed class EntryData
{
    public Guid UserId { get; set; }
    public string Kind { get; set; } = "";
    public Guid ItemId { get; set; }
    public string Payload { get; set; } = "";
    public DateTime SavedUtc { get; set; } = DateTime.UtcNow;
}
