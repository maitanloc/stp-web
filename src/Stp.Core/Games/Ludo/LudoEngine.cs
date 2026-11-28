using System.Text.Json;

namespace Stp.Core.Games.Ludo;

/// <summary>
/// Engine quản lý logic Cờ Cá Ngựa "Luân Chuyển Hồ Sơ" (Ludo Archive).
/// Logic thuần C#, độc lập UI, dùng chung giữa client và server, hỗ trợ 2-4 người chơi, bot AI và SignalR.
/// </summary>
public sealed class LudoEngine
{
    // Ô xuất phát của 4 người chơi: Đỏ(0), Xanh dương(13), Vàng(26), Xanh lá(39)
    public static readonly int[] StartTiles = [0, 13, 26, 39];

    // Các ô an toàn có dấu sao trên vòng 52 ô: 4 ô xuất phát + 4 ô sao giữa luồng
    public static readonly int[] SafeTiles = [0, 8, 13, 21, 26, 34, 39, 47];

    private readonly IDiceRoller _diceRoller;
    public LudoRuleOptions Rules { get; }

    public List<LudoPlayer> Players { get; private set; } = new();
    public int CurrentPlayerIndex { get; private set; } = 0;
    public LudoPlayer CurrentPlayer => Players.Count > CurrentPlayerIndex ? Players[CurrentPlayerIndex] : Players[0];
    public LudoColor CurrentTurnColor => CurrentPlayer.Color;

    public int LastDiceRoll { get; private set; } = 0;
    public bool CanRoll { get; private set; } = true;
    public bool HasRolled => !CanRoll && LastDiceRoll > 0;
    public int ConsecutiveSixes { get; private set; } = 0;

    public bool IsGameOver { get; private set; } = false;
    public bool IsFinished => IsGameOver;

    public LudoPlayer? Winner { get; private set; } = null;
    public List<LudoPlayer> Rankings { get; private set; } = new();

    public LudoGameMode Mode { get; set; } = LudoGameMode.VsBots;
    public BotDifficulty BotLevel { get; set; } = BotDifficulty.Normal;

    public LudoMove? LastMove { get; private set; } = null;
    public List<LudoMove> History { get; private set; } = new();

    public LudoEngine(IDiceRoller? diceRoller = null, LudoRuleOptions? rules = null)
    {
        _diceRoller = diceRoller ?? new RandomDiceRoller();
        Rules = rules ?? new LudoRuleOptions();
        InitializePlayers(4);
    }

    /// <summary>
    /// Khởi tạo số lượng người chơi (2 đến 4 người).
    /// </summary>
    public void InitializePlayers(int playerCount, List<string>? customNames = null, bool includeBots = true)
    {
        playerCount = Math.Clamp(playerCount, 2, 4);
        Players.Clear();
        Rankings.Clear();
        History.Clear();
        Winner = null;
        IsGameOver = false;
        CurrentPlayerIndex = 0;
        CanRoll = true;
        LastDiceRoll = 0;
        ConsecutiveSixes = 0;
        LastMove = null;

        string[] defaultNames = ["Cán bộ Đỏ", "Cán bộ Lam", "Cán bộ Vàng", "Cán bộ Lục"];
        var colors = new[] { LudoColor.Red, LudoColor.Blue, LudoColor.Yellow, LudoColor.Green };

        for (int i = 0; i < playerCount; i++)
        {
            var p = new LudoPlayer
            {
                Color = colors[i],
                Name = customNames != null && i < customNames.Count ? customNames[i] : defaultNames[i],
                IsBot = includeBots && i > 0,
                IsActive = true,
                Pieces = Enumerable.Range(0, 4).Select(id => new LudoPiece
                {
                    Id = id,
                    Color = colors[i],
                    State = LudoPieceState.InBarn,
                    TrackPosition = -1,
                    HomeTrackStep = -1,
                    StepsTraveled = 0
                }).ToList()
            };
            Players.Add(p);
        }
    }

    /// <summary>
    /// Đổ xúc xắc qua IDiceRoller.
    /// </summary>
    public (int Dice, List<LudoMove> LegalMoves) RollDice()
    {
        if (!CanRoll || IsGameOver) return (LastDiceRoll, new List<LudoMove>());

        int roll = _diceRoller.Roll();
        return ProcessDiceRoll(roll);
    }

    /// <summary>
    /// Xử lý xúc xắc (hỗ trợ cả server authoritative và unit testing).
    /// </summary>
    public (int Dice, List<LudoMove> LegalMoves) ProcessDiceRoll(int roll)
    {
        roll = Math.Clamp(roll, 1, 6);
        LastDiceRoll = roll;
        CanRoll = false;

        if (roll == 6)
        {
            ConsecutiveSixes++;
            if (Rules.ThreeSixesLoseTurn && ConsecutiveSixes >= 3)
            {
                // Luật phụ: 3 lần 6 liên tiếp mất lượt
                ConsecutiveSixes = 0;
                NextTurn();
                return (roll, new List<LudoMove>());
            }
        }
        else
        {
            ConsecutiveSixes = 0;
        }

        var legalMoves = GetLegalMoves(CurrentTurnColor, roll);

        if (legalMoves.Count == 0)
        {
            // Không có nước đi hợp lệ -> Tự động chuyển lượt
            NextTurn();
        }

        return (roll, legalMoves);
    }

    /// <summary>
    /// Lấy danh sách tất cả các nước đi hợp lệ của một người chơi với giá trị xúc xắc đã đổ.
    /// </summary>
    public List<LudoMove> GetLegalMoves(LudoColor playerColor, int dice)
    {
        var player = Players.FirstOrDefault(p => p.Color == playerColor);
        if (player == null || IsGameOver) return new List<LudoMove>();

        var moves = new List<LudoMove>();
        int startTile = StartTiles[(int)playerColor];

        // 1. Nước ra quân từ chuồng (Cần xúc xắc 6)
        if (dice == 6)
        {
            var barnPiece = player.Pieces.FirstOrDefault(p => p.State == LudoPieceState.InBarn);
            if (barnPiece != null)
            {
                var pieceAtStart = GetPieceAtTrack(startTile);
                if (pieceAtStart == null || pieceAtStart.Color != playerColor)
                {
                    bool isKick = pieceAtStart != null && pieceAtStart.Color != playerColor;
                    moves.Add(new LudoMove(
                        barnPiece.Id,
                        playerColor,
                        IsDeploy: true,
                        TargetPosition: startTile,
                        IsHomeTrack: false,
                        IsKick: isKick,
                        KickedPlayer: isKick ? pieceAtStart!.Color : null,
                        KickedPieceId: isKick ? pieceAtStart!.Id : null
                    ));
                }
            }
        }

        // 2. Nước đi của các quân đang trên đường chạy hoặc trong đường về nhà
        foreach (var piece in player.Pieces)
        {
            if (piece.State == LudoPieceState.OnTrack)
            {
                int newSteps = piece.StepsTraveled + dice;
                if (newSteps < Rules.TotalTrackCells)
                {
                    // Vẫn còn đi trên đường chính 52 ô
                    int targetTile = (piece.TrackPosition + dice) % Rules.TotalTrackCells;
                    var pieceAtTarget = GetPieceAtTrack(targetTile);

                    if (pieceAtTarget == null)
                    {
                        moves.Add(new LudoMove(piece.Id, playerColor, false, targetTile, false, false));
                    }
                    else if (pieceAtTarget.Color != playerColor)
                    {
                        // Kiểm tra ô an toàn: ô an toàn không bị đá
                        bool isSafe = Rules.SafeStartingSquare && IsSafeCell(targetTile);
                        if (!isSafe)
                        {
                            moves.Add(new LudoMove(
                                piece.Id,
                                playerColor,
                                false,
                                targetTile,
                                false,
                                IsKick: true,
                                KickedPlayer: pieceAtTarget.Color,
                                KickedPieceId: pieceAtTarget.Id
                            ));
                        }
                    }
                    else
                    {
                        // Ô đã có quân cùng màu: không thể chồng lên trừ khi có luật phụ rào chắn
                    }
                }
                else
                {
                    // Chuyển vào đường về nhà (HomeTrack 6 bậc)
                    int homeStep = newSteps - Rules.TotalTrackCells;
                    if (homeStep < Rules.HomeTrackCells)
                    {
                        var pieceAtHome = player.Pieces.FirstOrDefault(p => p.State == LudoPieceState.InHomeTrack && p.HomeTrackStep == homeStep);
                        if (pieceAtHome == null)
                        {
                            moves.Add(new LudoMove(piece.Id, playerColor, false, homeStep, true, false));
                        }
                    }
                    // Nếu homeStep >= HomeTrackCells (vượt quá bậc 6) thì không hợp lệ (không vượt quá đích)
                }
            }
            else if (piece.State == LudoPieceState.InHomeTrack)
            {
                // Đi tiếp trong đường về chuồng
                int targetStep = piece.HomeTrackStep + dice;
                if (targetStep < Rules.HomeTrackCells)
                {
                    var pieceAtHome = player.Pieces.FirstOrDefault(p => p.State == LudoPieceState.InHomeTrack && p.HomeTrackStep == targetStep);
                    if (pieceAtHome == null)
                    {
                        moves.Add(new LudoMove(piece.Id, playerColor, false, targetStep, true, false));
                    }
                }
            }
        }

        return moves;
    }

    /// <summary>
    /// Thực hiện một nước đi hợp lệ và trả về kết quả chi tiết LudoStepResult.
    /// </summary>
    public LudoStepResult Apply(LudoMove move)
    {
        var player = Players.FirstOrDefault(p => p.Color == move.Player);
        if (player == null || move.PieceId < 0 || move.PieceId >= player.Pieces.Count)
        {
            return new LudoStepResult(false, null, false, false, null, null, IsGameOver);
        }

        var piece = player.Pieces[move.PieceId];
        LudoPiece? kickedPiece = null;

        // 1. Xử lý đá quân đối phương về chuồng
        if (move.IsKick && move.KickedPlayer.HasValue && move.KickedPieceId.HasValue)
        {
            var oppPlayer = Players.FirstOrDefault(p => p.Color == move.KickedPlayer.Value);
            kickedPiece = oppPlayer?.Pieces.FirstOrDefault(p => p.Id == move.KickedPieceId.Value);
            if (kickedPiece != null)
            {
                kickedPiece.State = LudoPieceState.InBarn;
                kickedPiece.TrackPosition = -1;
                kickedPiece.HomeTrackStep = -1;
                kickedPiece.StepsTraveled = 0;
            }
        }

        bool reachedGoal = false;

        // 2. Cập nhật vị trí quân di chuyển
        if (move.IsDeploy)
        {
            piece.State = LudoPieceState.OnTrack;
            piece.TrackPosition = move.TargetPosition;
            piece.HomeTrackStep = -1;
            piece.StepsTraveled = 0;
        }
        else if (move.IsHomeTrack)
        {
            piece.State = LudoPieceState.InHomeTrack;
            piece.TrackPosition = -1;
            piece.HomeTrackStep = move.TargetPosition;
            piece.StepsTraveled = Rules.TotalTrackCells + move.TargetPosition;

            // Nếu đến bậc cao nhất (bậc 6 -> index 5) thì hoàn thành vào tủ lưu trữ
            if (piece.HomeTrackStep == Rules.HomeTrackCells - 1)
            {
                piece.State = LudoPieceState.Finished;
                reachedGoal = true;
            }
        }
        else
        {
            piece.State = LudoPieceState.OnTrack;
            piece.TrackPosition = move.TargetPosition;
            piece.StepsTraveled += LastDiceRoll;
        }

        LastMove = move;
        History.Add(move);

        // 3. Kiểm tra điều kiện thắng
        if (player.HasWon)
        {
            if (!Rankings.Contains(player))
            {
                Rankings.Add(player);
            }
            if (Winner == null)
            {
                Winner = player;
                IsGameOver = true;
            }
        }

        bool hasBonusTurn = (LastDiceRoll == 6) && !IsGameOver;

        if (hasBonusTurn)
        {
            CanRoll = true;
        }
        else
        {
            NextTurn();
        }

        return new LudoStepResult(
            Success: true,
            Move: move,
            HasBonusTurn: hasBonusTurn,
            PieceReachedGoal: reachedGoal,
            KickedPiece: kickedPiece,
            Winner: Winner,
            IsGameOver: IsGameOver
        );
    }

    /// <summary>
    /// Alias tương thích ngược trả về bool.
    /// </summary>
    public bool ApplyMove(LudoMove move) => Apply(move).Success;

    /// <summary>
    /// Chuyển lượt sang người chơi tiếp theo còn hoạt động.
    /// </summary>
    public void NextTurn()
    {
        CanRoll = true;
        LastDiceRoll = 0;
        ConsecutiveSixes = 0;

        if (IsGameOver || Players.Count == 0) return;

        int tries = 0;
        do
        {
            CurrentPlayerIndex = (CurrentPlayerIndex + 1) % Players.Count;
            tries++;
        } while ((!CurrentPlayer.IsActive || CurrentPlayer.HasWon) && tries <= Players.Count);

        if (tries > Players.Count)
        {
            IsGameOver = true;
        }
    }

    public IReadOnlyList<LudoPlayer> GetRanking() => Rankings.AsReadOnly();

    public static bool IsSafeCell(int tile) => SafeTiles.Contains(tile);

    public LudoPiece? GetPieceAtTrack(int trackPos)
    {
        foreach (var p in Players)
        {
            var piece = p.Pieces.FirstOrDefault(pc => pc.State == LudoPieceState.OnTrack && pc.TrackPosition == trackPos);
            if (piece != null) return piece;
        }
        return null;
    }

    public void SetPieceDirect(LudoColor color, int pieceId, LudoPieceState state, int trackPosition = -1, int homeTrackStep = -1, int stepsTraveled = 0)
    {
        var player = Players.FirstOrDefault(p => p.Color == color);
        if (player != null && pieceId >= 0 && pieceId < player.Pieces.Count)
        {
            var piece = player.Pieces[pieceId];
            piece.State = state;
            piece.TrackPosition = trackPosition;
            piece.HomeTrackStep = homeTrackStep;
            piece.StepsTraveled = stepsTraveled;
        }
    }

    public void SetCurrentPlayerForTesting(int playerIndex, int diceRoll = 0, bool canRoll = false)
    {
        CurrentPlayerIndex = playerIndex;
        LastDiceRoll = diceRoll;
        CanRoll = canRoll;
    }

    public LudoEngine Clone()
    {
        var clone = new LudoEngine(_diceRoller, Rules)
        {
            CurrentPlayerIndex = CurrentPlayerIndex,
            LastDiceRoll = LastDiceRoll,
            CanRoll = CanRoll,
            ConsecutiveSixes = ConsecutiveSixes,
            IsGameOver = IsGameOver,
            Winner = Winner,
            Mode = Mode,
            BotLevel = BotLevel,
            LastMove = LastMove
        };
        clone.Players = Players.Select(p => p.Clone()).ToList();
        clone.Rankings = Rankings.Select(p => clone.Players.First(cp => cp.Color == p.Color)).ToList();
        clone.History = new List<LudoMove>(History);
        return clone;
    }

    public string Serialize()
    {
        var state = new
        {
            currentPlayerIndex = CurrentPlayerIndex,
            lastDiceRoll = LastDiceRoll,
            canRoll = CanRoll,
            consecutiveSixes = ConsecutiveSixes,
            isGameOver = IsGameOver,
            players = Players.Select(p => new
            {
                color = (int)p.Color,
                name = p.Name,
                isBot = p.IsBot,
                isActive = p.IsActive,
                pieces = p.Pieces.Select(pc => new
                {
                    id = pc.Id,
                    state = (int)pc.State,
                    trackPos = pc.TrackPosition,
                    homeStep = pc.HomeTrackStep,
                    steps = pc.StepsTraveled
                }).ToArray()
            }).ToArray()
        };
        return JsonSerializer.Serialize(state);
    }

    /// <summary>
    /// Chọn nước đi tối ưu cho Bot AI dựa theo danh sách nước hợp lệ và độ khó cấu hình.
    /// </summary>
    public LudoMove? SelectBotMove(IReadOnlyList<LudoMove> legalMoves)
    {
        return LudoBot.SelectMove(this, CurrentTurnColor, legalMoves, BotLevel);
    }

    public object ToDto()
    {
        return new
        {
            currentPlayer = CurrentPlayerIndex,
            currentTurnColor = (int)CurrentTurnColor,
            canRoll = CanRoll,
            lastDiceRoll = LastDiceRoll,
            isGameOver = IsGameOver,
            winner = Winner?.Name,
            players = Players.Select(p => new
            {
                color = (int)p.Color,
                name = p.Name,
                isBot = p.IsBot,
                finishedCount = p.FinishedCount,
                hasWon = p.HasWon,
                pieces = p.Pieces.Select(pc => new
                {
                    id = pc.Id,
                    state = (int)pc.State,
                    trackPos = pc.TrackPosition,
                    homeStep = pc.HomeTrackStep
                }).ToArray()
            }).ToArray(),
            lastMove = LastMove != null ? new
            {
                pieceId = LastMove.PieceId,
                player = (int)LastMove.Player,
                isDeploy = LastMove.IsDeploy,
                targetPos = LastMove.TargetPosition,
                isHomeTrack = LastMove.IsHomeTrack,
                isKick = LastMove.IsKick,
                kickedPlayer = LastMove.KickedPlayer.HasValue ? (int?)LastMove.KickedPlayer.Value : null,
                kickedPieceId = LastMove.KickedPieceId
            } : null
        };
    }
}
