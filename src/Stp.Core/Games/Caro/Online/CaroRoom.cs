using System.Collections.Concurrent;

namespace Stp.Core.Games.Caro.Online;

/// <summary>
/// Trạng thái phòng đấu Caro Online qua SignalR (Server là nguồn sự thật).
/// </summary>
public sealed class CaroRoom
{
    public string RoomId { get; }
    public string HostConnectionId { get; set; }
    public string HostUserName { get; set; }
    public string? GuestConnectionId { get; set; }
    public string? GuestUserName { get; set; }

    public CaroEngine Engine { get; }
    public DateTime CreatedAtUtc { get; } = DateTime.UtcNow;
    public DateTime LastActivityUtc { get; set; } = DateTime.UtcNow;

    // 30s turn timer do server theo dõi
    public DateTime TurnStartUtc { get; set; } = DateTime.UtcNow;
    public int HostTimeouts { get; set; } = 0;
    public int GuestTimeouts { get; set; } = 0;

    // Lời xin hòa / xin đi lại
    public string? PendingDrawOfferFrom { get; set; }
    public string? PendingUndoRequestFrom { get; set; }

    // Danh sách khán giả xem trận (spectators)
    public ConcurrentDictionary<string, string> Spectators { get; } = new(StringComparer.Ordinal);

    public CaroRoom(string roomId, string hostConnectionId, string hostUserName, CaroRuleOptions? rules = null)
    {
        RoomId = roomId;
        HostConnectionId = hostConnectionId;
        HostUserName = hostUserName;
        Engine = new CaroEngine(rules ?? new CaroRuleOptions());
    }

    public bool IsFull => GuestConnectionId != null;

    public char GetPlayerPiece(string connectionId)
    {
        if (connectionId == HostConnectionId) return 'X';
        if (connectionId == GuestConnectionId) return 'O';
        return ' ';
    }

    public void Reset()
    {
        Engine.Reset();
        TurnStartUtc = DateTime.UtcNow;
        LastActivityUtc = DateTime.UtcNow;
        HostTimeouts = 0;
        GuestTimeouts = 0;
        PendingDrawOfferFrom = null;
        PendingUndoRequestFrom = null;
    }
}
