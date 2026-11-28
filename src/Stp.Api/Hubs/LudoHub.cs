using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.AspNetCore.SignalR;
using Stp.Core.Games.Ludo;
using Stp.Core.Games.Ludo.Online;

namespace Stp.Api.Hubs;

/// <summary>
/// Hub SignalR cho game Cờ Cá Ngựa "Luân Chuyển Hồ Sơ" Online thời gian thực giữa cán bộ công sở.
/// Server là nguồn sự thật (Authoritative Server): sinh xúc xắc ngẫu nhiên bảo mật, kiểm tra lượt và tự động gắn Bot AI thay thế.
/// </summary>
public sealed class LudoHub : Hub
{
    private static readonly ConcurrentDictionary<string, LudoRoom> Rooms = new(StringComparer.OrdinalIgnoreCase);

    public record LudoRoomSummary(string RoomId, string HostName, int PlayerCount, DateTime CreatedAtUtc);

    /// <summary>
    /// Lấy danh sách các phòng đang chờ người chơi tham gia.
    /// </summary>
    public Task<List<LudoRoomSummary>> GetWaitingRooms()
    {
        var list = Rooms.Values
            .Where(r => !r.IsFull && !r.Engine.IsGameOver)
            .Select(r => new LudoRoomSummary(r.RoomId, r.HostUserName, r.HumanPlayerCount, r.CreatedAtUtc))
            .OrderByDescending(r => r.CreatedAtUtc)
            .Take(12)
            .ToList();
        return Task.FromResult(list);
    }

    /// <summary>
    /// Tạo phòng chơi mới với mã phòng ngẫu nhiên 4 ký tự.
    /// </summary>
    public async Task<string> CreateRoom(string playerName, int playerCount = 4)
    {
        var roomId = GenerateRoomId();
        var hostName = string.IsNullOrWhiteSpace(playerName) ? "Cán bộ Đỏ" : playerName.Trim();
        var room = new LudoRoom(roomId, Context.ConnectionId, hostName, Math.Clamp(playerCount, 2, 4));

        Rooms[roomId] = room;
        await Groups.AddToGroupAsync(Context.ConnectionId, roomId);
        return roomId;
    }

    /// <summary>
    /// Tham gia vào phòng (làm người chơi nếu còn ghế, hoặc làm khán giả xem).
    /// </summary>
    public async Task<bool> JoinRoom(string roomId, string playerName)
    {
        if (Rooms.TryGetValue(roomId, out var room))
        {
            var cleanName = string.IsNullOrWhiteSpace(playerName) ? "Cán bộ" : playerName.Trim();
            var slot = room.TryJoinSlot(Context.ConnectionId, cleanName);

            await Groups.AddToGroupAsync(Context.ConnectionId, roomId);

            if (slot != null)
            {
                // Thông báo người chơi mới vào ghế
                await Clients.Group(roomId).SendAsync("PlayerJoined", new
                {
                    roomId,
                    color = (int)slot.Color,
                    userName = slot.UserName,
                    state = room.Engine.ToDto()
                });
            }
            else
            {
                // Tham gia làm khán giả (Spectator)
                room.Spectators[Context.ConnectionId] = cleanName;
                await Clients.Caller.SendAsync("SpectatorJoined", new
                {
                    roomId,
                    state = room.Engine.ToDto(),
                    isSpectator = true
                });
            }
            return true;
        }
        return false;
    }

    /// <summary>
    /// Lắc xúc xắc bảo mật phía Server (RandomNumberGenerator).
    /// </summary>
    public async Task RollDice(string roomId)
    {
        if (!Rooms.TryGetValue(roomId, out var room)) return;

        // Chỉ người có lượt mới được lắc
        if (!room.IsCurrentTurn(Context.ConnectionId)) return;
        if (!room.Engine.CanRoll) return;

        var (roll, legalMoves) = room.Engine.RollDice();
        room.TurnStartUtc = DateTime.UtcNow;
        room.LastActivityUtc = DateTime.UtcNow;

        await Clients.Group(roomId).SendAsync("DiceRolled", new
        {
            roll,
            turn = (int)room.Engine.CurrentTurnColor,
            canRoll = room.Engine.CanRoll,
            legalMoves = legalMoves.Select(m => new
            {
                pieceId = m.PieceId,
                player = (int)m.Player,
                isDeploy = m.IsDeploy,
                targetPos = m.TargetPosition,
                isHomeTrack = m.IsHomeTrack,
                isKick = m.IsKick
            }).ToArray()
        });

        // Nếu lượt tiếp theo rơi vào Bot, chạy tự động nước bot
        await ProcessBotTurnIfNeeded(roomId, room);
    }

    /// <summary>
    /// Chọn quân cờ di chuyển.
    /// </summary>
    public async Task SelectMove(string roomId, int pieceId)
    {
        if (!Rooms.TryGetValue(roomId, out var room)) return;

        var callerColor = room.GetPlayerColor(Context.ConnectionId);
        if (callerColor == null || callerColor != room.Engine.CurrentTurnColor) return;

        var legalMoves = room.Engine.GetLegalMoves(callerColor.Value, room.Engine.LastDiceRoll);
        var move = legalMoves.FirstOrDefault(m => m.PieceId == pieceId);
        if (move == null) return;

        var validation = LudoMoveValidator.Validate(room.Engine, move, callerColor.Value);
        if (!validation.IsValid)
        {
            await Clients.Caller.SendAsync("MoveRejected", validation.Message);
            return;
        }

        var result = room.Engine.Apply(move);
        room.TurnStartUtc = DateTime.UtcNow;
        room.LastActivityUtc = DateTime.UtcNow;

        await Clients.Group(roomId).SendAsync("MovePlaced", new
        {
            move = new
            {
                pieceId = move.PieceId,
                player = (int)move.Player,
                isDeploy = move.IsDeploy,
                targetPos = move.TargetPosition,
                isHomeTrack = move.IsHomeTrack,
                isKick = move.IsKick,
                kickedPlayer = move.KickedPlayer.HasValue ? (int?)move.KickedPlayer.Value : null,
                kickedPieceId = move.KickedPieceId
            },
            nextTurn = (int)room.Engine.CurrentTurnColor,
            canRoll = room.Engine.CanRoll,
            isGameOver = room.Engine.IsGameOver,
            winner = room.Engine.Winner?.Name,
            state = room.Engine.ToDto()
        });

        // Chạy lượt kế tiếp nếu là Bot
        await ProcessBotTurnIfNeeded(roomId, room);
    }

    /// <summary>
    /// Gửi biểu cảm nhanh bằng emoji pixel công sở vui nhộn.
    /// </summary>
    public async Task SendQuickEmoji(string roomId, string emojiId)
    {
        if (Rooms.TryGetValue(roomId, out var room))
        {
            var senderName = room.GetSlotByConnection(Context.ConnectionId)?.UserName
                ?? room.Spectators.GetValueOrDefault(Context.ConnectionId, "Khán giả");

            await Clients.Group(roomId).SendAsync("QuickEmojiReceived", new
            {
                sender = senderName,
                emoji = emojiId,
                timestamp = DateTime.UtcNow
            });
        }
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        foreach (var room in Rooms.Values)
        {
            var slot = room.GetSlotByConnection(Context.ConnectionId);
            if (slot != null)
            {
                room.ReplaceWithBot(Context.ConnectionId);
                await Clients.Group(room.RoomId).SendAsync("PlayerReplacedByBot", new
                {
                    color = (int)slot.Color,
                    message = $"Cán bộ {slot.Color} đã ngắt kết nối. Bot AI tự động tiếp quản ván đấu!"
                });
                await ProcessBotTurnIfNeeded(room.RoomId, room);
            }
            room.Spectators.TryRemove(Context.ConnectionId, out _);
        }
        await base.OnDisconnectedAsync(exception);
    }

    private async Task ProcessBotTurnIfNeeded(string roomId, LudoRoom room)
    {
        if (room.Engine.IsGameOver) return;

        var currentSlot = room.GetSlot(room.Engine.CurrentTurnColor);
        if (currentSlot != null && currentSlot.IsBot)
        {
            await Task.Delay(600); // Khoảng dừng tự nhiên để người chơi theo dõi

            if (room.Engine.CanRoll)
            {
                var (roll, legalMoves) = room.Engine.RollDice();
                await Clients.Group(roomId).SendAsync("DiceRolled", new
                {
                    roll,
                    turn = (int)room.Engine.CurrentTurnColor,
                    canRoll = room.Engine.CanRoll,
                    legalMoves = legalMoves.Select(m => new
                    {
                        pieceId = m.PieceId,
                        player = (int)m.Player,
                        isDeploy = m.IsDeploy,
                        targetPos = m.TargetPosition,
                        isHomeTrack = m.IsHomeTrack,
                        isKick = m.IsKick
                    }).ToArray()
                });

                if (legalMoves.Count > 0)
                {
                    await Task.Delay(500);
                    var botMove = room.Engine.SelectBotMove(legalMoves);
                    if (botMove != null)
                    {
                        var result = room.Engine.Apply(botMove);
                        await Clients.Group(roomId).SendAsync("MovePlaced", new
                        {
                            move = new
                            {
                                pieceId = botMove.PieceId,
                                player = (int)botMove.Player,
                                isDeploy = botMove.IsDeploy,
                                targetPos = botMove.TargetPosition,
                                isHomeTrack = botMove.IsHomeTrack,
                                isKick = botMove.IsKick,
                                kickedPlayer = botMove.KickedPlayer.HasValue ? (int?)botMove.KickedPlayer.Value : null,
                                kickedPieceId = botMove.KickedPieceId
                            },
                            nextTurn = (int)room.Engine.CurrentTurnColor,
                            canRoll = room.Engine.CanRoll,
                            isGameOver = room.Engine.IsGameOver,
                            winner = room.Engine.Winner?.Name,
                            state = room.Engine.ToDto()
                        });

                        // Lặp lại nếu bot tiếp tục được thưởng lượt
                        await ProcessBotTurnIfNeeded(roomId, room);
                    }
                }
            }
        }
    }

    private static string GenerateRoomId()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var bytes = RandomNumberGenerator.GetBytes(4);
        var result = new char[4];
        for (int i = 0; i < 4; i++)
        {
            result[i] = chars[bytes[i] % chars.Length];
        }
        return new string(result);
    }
}
