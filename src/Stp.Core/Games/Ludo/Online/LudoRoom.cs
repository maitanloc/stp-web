using System.Collections.Concurrent;

namespace Stp.Core.Games.Ludo.Online;

public sealed class LudoPlayerSlot
{
    public LudoColor Color { get; set; }
    public string? ConnectionId { get; set; }
    public string UserName { get; set; } = "Cán bộ";
    public bool IsBot { get; set; } = false;
    public bool IsConnected { get; set; } = true;
    public int TimeoutCount { get; set; } = 0;
}

/// <summary>
/// Trạng thái phòng chơi Cờ Cá Ngựa Online qua SignalR (Server-authoritative).
/// Quản lý 2-4 ghế người chơi, khán giả, đồng hồ đếm ngược 20s và tự động thay bot khi mất kết nối.
/// </summary>
public sealed class LudoRoom
{
    public string RoomId { get; }
    public string HostConnectionId { get; set; }
    public string HostUserName { get; set; }

    public LudoEngine Engine { get; }
    public DateTime CreatedAtUtc { get; } = DateTime.UtcNow;
    public DateTime LastActivityUtc { get; set; } = DateTime.UtcNow;

    // 20s turn timer cho chế độ online công sở
    public DateTime TurnStartUtc { get; set; } = DateTime.UtcNow;
    public const int TurnTimeoutSeconds = 20;

    // 4 ghế ngồi: Đỏ (Host), Lam, Vàng, Lục
    public List<LudoPlayerSlot> Slots { get; } = new();

    // Danh sách khán giả xem trận đấu
    public ConcurrentDictionary<string, string> Spectators { get; } = new(StringComparer.Ordinal);

    public LudoRoom(string roomId, string hostConnectionId, string hostUserName, int totalPlayers = 4)
    {
        RoomId = roomId;
        HostConnectionId = hostConnectionId;
        HostUserName = hostUserName;

        Engine = new LudoEngine(new RandomDiceRoller());
        Engine.Mode = LudoGameMode.Online;

        // Khởi tạo ghế chơi
        var colors = new[] { LudoColor.Red, LudoColor.Blue, LudoColor.Yellow, LudoColor.Green };
        for (int i = 0; i < totalPlayers; i++)
        {
            var isHost = (i == 0);
            Slots.Add(new LudoPlayerSlot
            {
                Color = colors[i],
                ConnectionId = isHost ? hostConnectionId : null,
                UserName = isHost ? hostUserName : $"Cán bộ {colors[i]} (Bot)",
                IsBot = !isHost,
                IsConnected = isHost
            });
        }
    }

    public int HumanPlayerCount => Slots.Count(s => !s.IsBot && s.IsConnected);
    public bool IsFull => Slots.All(s => !s.IsBot);

    public LudoPlayerSlot? GetSlot(LudoColor color) => Slots.FirstOrDefault(s => s.Color == color);

    public LudoPlayerSlot? GetSlotByConnection(string connectionId) =>
        Slots.FirstOrDefault(s => s.ConnectionId == connectionId);

    public LudoColor? GetPlayerColor(string connectionId) =>
        GetSlotByConnection(connectionId)?.Color;

    public bool IsCurrentTurn(string connectionId)
    {
        var slot = GetSlotByConnection(connectionId);
        return slot != null && slot.Color == Engine.CurrentTurnColor;
    }

    /// <summary>
    /// Thêm người chơi vào ghế trống tiếp theo (thay thế cho Bot).
    /// </summary>
    public LudoPlayerSlot? TryJoinSlot(string connectionId, string userName)
    {
        var emptySlot = Slots.FirstOrDefault(s => s.IsBot || string.IsNullOrEmpty(s.ConnectionId));
        if (emptySlot != null)
        {
            emptySlot.ConnectionId = connectionId;
            emptySlot.UserName = string.IsNullOrWhiteSpace(userName) ? $"Cán bộ {emptySlot.Color}" : userName.Trim();
            emptySlot.IsBot = false;
            emptySlot.IsConnected = true;
            emptySlot.TimeoutCount = 0;
            return emptySlot;
        }
        return null;
    }

    /// <summary>
    /// Khi người chơi mất kết nối hoặc thoát, Bot AI tự động nhảy vào thay thế để ván đấu tiếp diễn.
    /// </summary>
    public void ReplaceWithBot(string connectionId)
    {
        var slot = GetSlotByConnection(connectionId);
        if (slot != null)
        {
            slot.IsBot = true;
            slot.IsConnected = false;
            slot.UserName = $"Bot thay ({slot.UserName})";
        }
    }
}
