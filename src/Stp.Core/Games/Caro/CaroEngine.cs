namespace Stp.Core.Games.Caro;

/// <summary>
/// Engine quản lý logic bàn cờ Caro 15x15 (Gomoku).
/// Logic thuần C#, độc lập UI, dùng chung giữa client và server SignalR, hỗ trợ kiểm thử Unit Test.
/// </summary>
public sealed class CaroEngine
{
    public const int BoardSize = 15;
    public const int TotalCells = BoardSize * BoardSize; // 225 ô

    private readonly char[,] _board = new char[BoardSize, BoardSize];
    private readonly List<CaroMove> _history = new();

    public CaroRuleOptions Rules { get; set; }
    public char CurrentTurn { get; private set; } = 'X';
    public CaroGameMode Mode { get; set; } = CaroGameMode.VsAi;
    public CaroAiLevel AiLevel { get; set; } = CaroAiLevel.Medium;
    public bool IsThinking { get; set; }
    public bool IsGameOver { get; private set; }
    public bool IsDraw { get; private set; }
    public CaroWinResult? WinResult { get; private set; }
    public char? Winner => WinResult?.Winner;
    public CaroMove? LastMove => _history.Count > 0 ? _history[^1] : null;
    public IReadOnlyList<CaroMove> History => _history.AsReadOnly();

    public char this[int r, int c] => _board[r, c];

    public CaroEngine(CaroRuleOptions? rules = null)
    {
        Rules = rules ?? new CaroRuleOptions();
        Reset();
    }

    /// <summary>
    /// Khởi tạo lại toàn bộ bàn cờ rỗng, X đi trước.
    /// </summary>
    public void Reset()
    {
        for (int r = 0; r < BoardSize; r++)
        {
            for (int c = 0; c < BoardSize; c++)
            {
                _board[r, c] = ' ';
            }
        }

        _history.Clear();
        CurrentTurn = 'X';
        IsGameOver = false;
        IsDraw = false;
        WinResult = null;
        IsThinking = false;
    }

    /// <summary>
    /// Kiểm tra nước đi (r, c) có hợp lệ cho người chơi 'player' không.
    /// </summary>
    public bool IsLegal(int r, int c, char player)
    {
        if (IsGameOver || IsThinking) return false;
        if (r < 0 || r >= BoardSize || c < 0 || c >= BoardSize) return false;
        if (_board[r, c] != ' ') return false;
        if (player != 'X' && player != 'O') return false;
        if (CurrentTurn != player) return false;
        return true;
    }

    /// <summary>
    /// Kiểm tra nước đi (r, c) có hợp lệ cho người chơi hiện tại không.
    /// </summary>
    public bool IsLegal(int r, int c) => IsLegal(r, c, CurrentTurn);

    /// <summary>
    /// Đặt quân cờ tại tọa độ (r, c) với người chơi xác định.
    /// </summary>
    public bool Place(int r, int c, char player)
    {
        if (!IsLegal(r, c, player)) return false;

        _board[r, c] = player;
        var move = new CaroMove(r, c, player);
        _history.Add(move);

        // Kiểm tra chiến thắng
        var win = CheckWinAt(r, c);
        if (win != null)
        {
            WinResult = win;
            IsGameOver = true;
            IsDraw = false;
            return true;
        }

        // Kiểm tra hòa khi hết ô
        if (_history.Count >= TotalCells)
        {
            IsGameOver = true;
            IsDraw = true;
            WinResult = null;
            return true;
        }

        // Đổi lượt đi
        CurrentTurn = CurrentTurn == 'X' ? 'O' : 'X';
        return true;
    }

    /// <summary>
    /// Đặt quân cờ cho người chơi có lượt hiện tại.
    /// </summary>
    public bool Place(int r, int c) => Place(r, c, CurrentTurn);

    /// <summary>
    /// Bí danh (Alias) cho Place(r, c).
    /// </summary>
    public bool MakeMove(int r, int c) => Place(r, c);

    /// <summary>
    /// Bí danh (Alias) cho Place(r, c, player).
    /// </summary>
    public bool MakeMove(int r, int c, char player) => Place(r, c, player);

    /// <summary>
    /// Hoàn tác nước đi (Undo).
    /// </summary>
    public bool Undo()
    {
        if (_history.Count == 0 || IsThinking) return false;

        var last = _history[^1];
        _board[last.R, last.C] = ' ';
        _history.RemoveAt(_history.Count - 1);

        CurrentTurn = last.Player;
        IsGameOver = false;
        IsDraw = false;
        WinResult = null;
        return true;
    }

    /// <summary>
    /// Kiểm tra 5 quân liên tiếp tại nước vừa đánh theo 4 hướng (ngang, dọc, 2 chéo).
    /// Hỗ trợ quy tắc chặn 2 đầu nếu bật Rules.BlockBothEnds.
    /// </summary>
    public CaroWinResult? CheckWinAt(int lastR, int lastC)
    {
        if (lastR < 0 || lastR >= BoardSize || lastC < 0 || lastC >= BoardSize) return null;
        char piece = _board[lastR, lastC];
        if (piece == ' ') return null;

        char oppPiece = piece == 'X' ? 'O' : 'X';
        int[][] directions = [ [0, 1], [1, 0], [1, 1], [1, -1] ];

        foreach (var dir in directions)
        {
            var line = new List<CaroPoint> { new(lastR, lastC) };

            // Tiến
            int stepF = 1;
            while (true)
            {
                int nr = lastR + dir[0] * stepF;
                int nc = lastC + dir[1] * stepF;
                if (nr < 0 || nr >= BoardSize || nc < 0 || nc >= BoardSize || _board[nr, nc] != piece) break;
                line.Add(new CaroPoint(nr, nc));
                stepF++;
            }

            // Lùi
            int stepB = 1;
            while (true)
            {
                int nr = lastR - dir[0] * stepB;
                int nc = lastC - dir[1] * stepB;
                if (nr < 0 || nr >= BoardSize || nc < 0 || nc >= BoardSize || _board[nr, nc] != piece) break;
                line.Add(new CaroPoint(nr, nc));
                stepB++;
            }

            if (line.Count >= 5)
            {
                // Kiểm tra luật chặn 2 đầu nếu được kích hoạt
                if (Rules.BlockBothEnds)
                {
                    // Ô đầu tiến
                    int headR = lastR + dir[0] * stepF;
                    int headC = lastC + dir[1] * stepF;
                    bool headBlocked = (headR >= 0 && headR < BoardSize && headC >= 0 && headC < BoardSize)
                        ? _board[headR, headC] == oppPiece
                        : false; // Chạm mép bàn cờ không coi là đối phương chặn

                    // Ô đầu lùi
                    int tailR = lastR - dir[0] * stepB;
                    int tailC = lastC - dir[1] * stepB;
                    bool tailBlocked = (tailR >= 0 && tailR < BoardSize && tailC >= 0 && tailC < BoardSize)
                        ? _board[tailR, tailC] == oppPiece
                        : false;

                    // Nếu bị chặn cả 2 đầu bởi quân đối phương -> không tính thắng
                    if (headBlocked && tailBlocked)
                    {
                        continue;
                    }
                }

                // Sắp xếp tọa độ các ô thắng theo thứ tự liên tục
                var sorted = line.OrderBy(p => p.R).ThenBy(p => p.C).ToList();
                return new CaroWinResult(true, piece, sorted);
            }
        }

        return null;
    }

    /// <summary>
    /// Thử giả lập đặt quân tại (r, c) và kiểm tra có tạo chuỗi thắng không (phục vụ AI).
    /// </summary>
    public bool SimulateWin(int r, int c, char piece)
    {
        if (r < 0 || r >= BoardSize || c < 0 || c >= BoardSize || _board[r, c] != ' ') return false;
        _board[r, c] = piece;
        var win = CheckWinAt(r, c);
        _board[r, c] = ' ';
        return win != null;
    }

    /// <summary>
    /// Gán trực tiếp ô cờ (dùng cho Unit Test và Minimax simulation).
    /// </summary>
    public void SetCellDirect(int r, int c, char piece)
    {
        _board[r, c] = piece;
    }

    /// <summary>
    /// Lấy danh sách các ô trống nằm trong bán kính radius quanh các quân cờ đã có.
    /// </summary>
    public List<CaroPoint> GetCandidateMoves(int radius = 2)
    {
        var candidates = new HashSet<CaroPoint>();
        bool hasPieces = false;

        for (int r = 0; r < BoardSize; r++)
        {
            for (int c = 0; c < BoardSize; c++)
            {
                if (_board[r, c] != ' ')
                {
                    hasPieces = true;
                    for (int dr = -radius; dr <= radius; dr++)
                    {
                        for (int dc = -radius; dc <= radius; dc++)
                        {
                            int nr = r + dr;
                            int nc = c + dc;
                            if (nr >= 0 && nr < BoardSize && nc >= 0 && nc < BoardSize && _board[nr, nc] == ' ')
                            {
                                candidates.Add(new CaroPoint(nr, nc));
                            }
                        }
                    }
                }
            }
        }

        if (!hasPieces)
        {
            return new List<CaroPoint> { new(BoardSize / 2, BoardSize / 2) };
        }

        return candidates.ToList();
    }

    /// <summary>
    /// Sao chép sâu (Deep Clone) trạng thái bàn cờ hiện tại.
    /// </summary>
    public CaroEngine Clone()
    {
        var clone = new CaroEngine(new CaroRuleOptions(Rules.BlockBothEnds, Rules.AllowOverline))
        {
            CurrentTurn = CurrentTurn,
            Mode = Mode,
            AiLevel = AiLevel,
            IsThinking = IsThinking,
            IsGameOver = IsGameOver,
            IsDraw = IsDraw,
            WinResult = WinResult
        };

        for (int r = 0; r < BoardSize; r++)
        {
            for (int c = 0; c < BoardSize; c++)
            {
                clone._board[r, c] = _board[r, c];
            }
        }

        foreach (var m in _history)
        {
            clone._history.Add(new CaroMove(m.R, m.C, m.Player));
        }

        return clone;
    }

    /// <summary>
    /// Tuần tự hóa trạng thái bàn cờ thành chuỗi gọn 225 ký tự (' ', 'X', 'O').
    /// </summary>
    public string Serialize()
    {
        var chars = new char[TotalCells];
        int idx = 0;
        for (int r = 0; r < BoardSize; r++)
        {
            for (int c = 0; c < BoardSize; c++)
            {
                chars[idx++] = _board[r, c];
            }
        }
        return new string(chars);
    }

    /// <summary>
    /// Khôi phục trạng thái từ chuỗi 225 ký tự.
    /// </summary>
    public void Deserialize(string serializedState)
    {
        if (string.IsNullOrEmpty(serializedState) || serializedState.Length < TotalCells)
        {
            throw new ArgumentException($"Chuỗi serialize phải có độ dài ít nhất {TotalCells} ký tự", nameof(serializedState));
        }

        Reset();
        int countX = 0;
        int countO = 0;
        int idx = 0;

        for (int r = 0; r < BoardSize; r++)
        {
            for (int c = 0; c < BoardSize; c++)
            {
                char ch = serializedState[idx++];
                if (ch == 'X')
                {
                    _board[r, c] = 'X';
                    countX++;
                }
                else if (ch == 'O')
                {
                    _board[r, c] = 'O';
                    countO++;
                }
                else
                {
                    _board[r, c] = ' ';
                }
            }
        }

        // Lượt đi tiếp theo dựa trên số lượng quân đã đặt
        CurrentTurn = countX > countO ? 'O' : 'X';

        // Kiểm tra xem trạng thái nạp vào đã có ai thắng hay chưa
        for (int r = 0; r < BoardSize; r++)
        {
            for (int c = 0; c < BoardSize; c++)
            {
                if (_board[r, c] != ' ')
                {
                    var win = CheckWinAt(r, c);
                    if (win != null)
                    {
                        WinResult = win;
                        IsGameOver = true;
                        IsDraw = false;
                        return;
                    }
                }
            }
        }

        if (countX + countO >= TotalCells)
        {
            IsGameOver = true;
            IsDraw = true;
        }
    }

    /// <summary>
    /// Xuất DTO truyền sang JavaScript Renderer.
    /// </summary>
    public object ToDto()
    {
        var boardList = new string[BoardSize];
        for (int r = 0; r < BoardSize; r++)
        {
            var chars = new char[BoardSize];
            for (int c = 0; c < BoardSize; c++)
                chars[c] = _board[r, c];
            boardList[r] = new string(chars);
        }

        return new
        {
            board = boardList,
            currentTurn = CurrentTurn.ToString(),
            mode = Mode.ToString(),
            aiLevel = AiLevel.ToString(),
            isThinking = IsThinking,
            isGameOver = IsGameOver,
            isDraw = IsDraw,
            hasWon = WinResult?.HasWon ?? false,
            winner = WinResult?.Winner.ToString(),
            winningLine = WinResult?.WinningLine?.Select(p => new { r = p.R, c = p.C }).ToArray(),
            lastMove = LastMove != null ? new { r = LastMove.R, c = LastMove.C, player = LastMove.Player.ToString() } : null,
            moveCount = _history.Count
        };
    }
}
