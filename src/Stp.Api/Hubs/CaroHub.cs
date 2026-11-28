using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using Stp.Core.Games.Caro;
using Stp.Core.Games.Caro.Online;

namespace Stp.Api.Hubs;

/// <summary>
/// Hub SignalR phục vụ chế độ đánh Caro Online thời gian thực giữa anh em đồng nghiệp công sở.
/// Server là nguồn sự thật (Authoritative Server).
/// </summary>
public sealed class CaroHub : Hub
{
    private static readonly ConcurrentDictionary<string, CaroRoom> Rooms = new(StringComparer.OrdinalIgnoreCase);

    public record RoomSummary(string RoomId, string HostName, int PlayerCount, DateTime CreatedAtUtc);

    /// <summary>
    /// Lấy danh sách các phòng đang chờ người chơi tham gia.
    /// </summary>
    public Task<List<RoomSummary>> GetWaitingRooms()
    {
        var list = Rooms.Values
            .Where(r => r.GuestConnectionId == null && !r.Engine.IsGameOver)
            .Select(r => new RoomSummary(r.RoomId, r.HostUserName, 1, r.CreatedAtUtc))
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(12)
            .ToList();
        return Task.FromResult(list);
    }

    /// <summary>
    /// Tạo một phòng chơi mới với mã phòng ngẫu nhiên 4 ký tự.
    /// </summary>
    public async Task<string> CreateRoom(string playerName)
    {
        var roomId = GenerateRoomId();
        var hostName = string.IsNullOrWhiteSpace(playerName) ? "Người chơi X" : playerName.Trim();
        var room = new CaroRoom(roomId, Context.ConnectionId, hostName);

        Rooms[roomId] = room;
        await Groups.AddToGroupAsync(Context.ConnectionId, roomId);
        return roomId;
    }

    /// <summary>
    /// Tham gia vào một phòng chơi đã có (đối thủ hoặc khán giả xem).
    /// </summary>
    public async Task<bool> JoinRoom(string roomId, string playerName)
    {
        if (Rooms.TryGetValue(roomId, out var room))
        {
            var cleanName = string.IsNullOrWhiteSpace(playerName) ? "Người chơi" : playerName.Trim();

            if (room.GuestConnectionId == null)
            {
                room.GuestConnectionId = Context.ConnectionId;
                room.GuestUserName = cleanName;
                await Groups.AddToGroupAsync(Context.ConnectionId, roomId);

                // Báo cho cả 2 bên trận đấu đã bắt đầu
                await Clients.Group(roomId).SendAsync("GameStarted", new
                {
                    room.RoomId,
                    HostName = room.HostUserName,
                    GuestName = room.GuestUserName,
                    YourPiece = Context.ConnectionId == room.HostConnectionId ? "X" : "O",
                    Turn = room.Engine.CurrentTurn.ToString()
                });
                return true;
            }
            else
            {
                // Khán giả (Spectator)
                room.Spectators[Context.ConnectionId] = cleanName;
                await Groups.AddToGroupAsync(Context.ConnectionId, roomId);
                await Clients.Caller.SendAsync("SpectatorJoined", new
                {
                    room.RoomId,
                    HostName = room.HostUserName,
                    GuestName = room.GuestUserName,
                    Board = room.Engine.Serialize(),
                    Turn = room.Engine.CurrentTurn.ToString(),
                    IsGameOver = room.Engine.IsGameOver
                });
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Người chơi thực hiện nước đi trên bàn cờ.
    /// Server kiểm tra lượt, tọa độ, ô trống và tính toán thắng/thua/hòa.
    /// </summary>
    public async Task MakeMove(string roomId, int r, int c)
    {
        if (!Rooms.TryGetValue(roomId, out var room)) return;

        char playerPiece = room.GetPlayerPiece(Context.ConnectionId);
        if (playerPiece == ' ') return; // Không phải người chơi trong ván

        var validation = CaroMoveValidator.Validate(room.Engine, r, c, playerPiece);
        if (!validation.IsValid)
        {
            await Clients.Caller.SendAsync("MoveRejected", validation.Message);
            return;
        }

        // Đặt quân qua Engine
        bool placed = room.Engine.Place(r, c, playerPiece);
        if (!placed) return;

        room.TurnStartUtc = DateTime.UtcNow;
        room.LastActivityUtc = DateTime.UtcNow;

        var winResult = room.Engine.WinResult;
        var winLineCoords = winResult?.WinningLine?.Select(p => new { r = p.R, c = p.C }).ToList();

        // Gửi nước đi hợp lệ tới toàn bộ người trong phòng (người chơi + khán giả)
        await Clients.Group(roomId).SendAsync("MovePlaced", new
        {
            r,
            c,
            player = playerPiece.ToString(),
            nextTurn = room.Engine.CurrentTurn.ToString(),
            isGameOver = room.Engine.IsGameOver,
            isDraw = room.Engine.IsDraw,
            winner = room.Engine.Winner?.ToString(),
            winningLine = winLineCoords
        });
    }

    /// <summary>
    /// Gửi biểu cảm nhanh bằng emoji pixel (Bộ 8-10 emoji công sở vui nhộn).
    /// </summary>
    public async Task SendQuickEmoji(string roomId, string emojiId)
    {
        if (Rooms.TryGetValue(roomId, out var room))
        {
            var senderPiece = room.GetPlayerPiece(Context.ConnectionId);
            await Clients.Group(roomId).SendAsync("EmojiReceived", new
            {
                emojiId,
                senderPiece = senderPiece.ToString(),
                senderName = senderPiece == 'X' ? room.HostUserName : (senderPiece == 'O' ? room.GuestUserName : "Khán giả")
            });
        }
    }

    /// <summary>
    /// Đầu hàng ván đấu.
    /// </summary>
    public async Task Surrender(string roomId)
    {
        if (Rooms.TryGetValue(roomId, out var room) && !room.Engine.IsGameOver)
        {
            char playerPiece = room.GetPlayerPiece(Context.ConnectionId);
            if (playerPiece == ' ') return;

            char winnerPiece = playerPiece == 'X' ? 'O' : 'X';
            await Clients.Group(roomId).SendAsync("GameOverSurrendered", new
            {
                surrenderedBy = playerPiece.ToString(),
                winner = winnerPiece.ToString()
            });
        }
    }

    /// <summary>
    /// Chơi lại ván mới trong cùng phòng.
    /// </summary>
    public async Task RestartRoom(string roomId)
    {
        if (Rooms.TryGetValue(roomId, out var room))
        {
            room.Reset();
            await Clients.Group(roomId).SendAsync("RoomRestarted", new
            {
                room.RoomId,
                Turn = room.Engine.CurrentTurn.ToString()
            });
        }
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        // Thông báo khi đối thủ hoặc khán giả ngắt kết nối
        var userRooms = Rooms.Values.Where(r => r.HostConnectionId == Context.ConnectionId || r.GuestConnectionId == Context.ConnectionId).ToList();
        foreach (var r in userRooms)
        {
            await Clients.Group(r.RoomId).SendAsync("OpponentDisconnected", new
            {
                disconnectedConnectionId = Context.ConnectionId
            });
            Rooms.TryRemove(r.RoomId, out _);
        }

        // Nếu là khán giả rời đi
        foreach (var r in Rooms.Values)
        {
            r.Spectators.TryRemove(Context.ConnectionId, out _);
        }

        await base.OnDisconnectedAsync(exception);
    }

    private static string GenerateRoomId()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var rng = Random.Shared;
        string code;
        do
        {
            code = new string(Enumerable.Range(0, 4).Select(_ => chars[rng.Next(chars.Length)]).ToArray());
        } while (Rooms.ContainsKey(code));
        return code;
    }
}
