namespace Stp.Core.Games.Snake;

/// <summary>
/// Engine quản lý toàn bộ logic tính toán của game Rắn / Đàn Gà Con ("Sân Sau Cơ Quan").
/// Logic thuần C#, độc lập UI/JS/DateTime, nhận IRandom tiêm vào phục vụ test lặp lại (deterministic).
/// </summary>
public sealed class SnakeEngine
{
    public const int DefaultWidth = 20;
    public const int DefaultHeight = 20;
    public const int InitialStepMs = 150;
    public const int MinStepMs = 70;
    public const int StepReductionMs = 10;
    public const int PointsPerFood = 10;

    private readonly List<Point> _body = new();
    private readonly Queue<Direction> _inputQueue = new(2);
    private readonly IRandom _rng;

    private Direction _currentDirection = Direction.Right;
    private Point _food;
    private int _score;
    private int _foodEaten;
    private int _stepMs = InitialStepMs;
    private GameStatus _status = GameStatus.Ready;
    private string? _reason;

    public int Width { get; }
    public int Height { get; }
    public bool Wrap { get; set; }

    public Direction CurrentDirection => _currentDirection;
    public Point Food => _food;
    public int Score => _score;
    public int FoodEaten => _foodEaten;
    public int StepMs => _stepMs;
    public GameStatus Status => _status;
    public string? Reason => _reason;
    public IReadOnlyList<Point> Body => _body.AsReadOnly();
    public Point Head => _body.Count > 0 ? _body[0] : new Point(0, 0);

    public SnakeEngine(int width = DefaultWidth, int height = DefaultHeight, bool wrap = false, IRandom? rng = null)
    {
        Width = width > 3 ? width : DefaultWidth;
        Height = height > 3 ? height : DefaultHeight;
        Wrap = wrap;
        _rng = rng ?? new SystemRandom();

        Reset();
    }

    /// <summary>
    /// Khởi tạo hoặc đặt lại trạng thái ban đầu của bàn chơi.
    /// Rắn ban đầu dài 3 ô nằm ngang giữa sân, hướng Right.
    /// </summary>
    public void Reset()
    {
        _body.Clear();
        _inputQueue.Clear();

        int midX = Width / 2;
        int midY = Height / 2;

        // Rắn dài 3 ô nằm ngang giữa sân, hướng sang phải: đầu -> thân -> đuôi
        _body.Add(new Point(midX, midY));       // Đầu
        _body.Add(new Point(midX - 1, midY));   // Thân
        _body.Add(new Point(midX - 2, midY));   // Đuôi

        _currentDirection = Direction.Right;
        _score = 0;
        _foodEaten = 0;
        _stepMs = InitialStepMs;
        _status = GameStatus.Ready;
        _reason = null;

        SpawnFood();
    }

    /// <summary>
    /// Bắt đầu hoặc tiếp tục ván đấu từ trạng thái Ready / GameOver / Won.
    /// </summary>
    public void Start()
    {
        if (_status == GameStatus.GameOver || _status == GameStatus.Won)
        {
            Reset();
        }
        _status = GameStatus.Running;
    }

    /// <summary>
    /// Tạm dừng ván game đang chạy.
    /// </summary>
    public void Pause()
    {
        if (_status == GameStatus.Running)
        {
            _status = GameStatus.Paused;
        }
    }

    /// <summary>
    /// Tiếp tục ván game đang tạm dừng.
    /// </summary>
    public void Resume()
    {
        if (_status == GameStatus.Paused)
        {
            _status = GameStatus.Running;
        }
    }

    /// <summary>
    /// Đưa lệnh điều hướng vào hàng đợi (tối đa 2 lệnh).
    /// Bỏ lệnh nếu: hàng đợi đầy (>= 2), trùng hướng cuối trong hàng đợi, hoặc ngược 180 độ.
    /// </summary>
    public bool Enqueue(Direction d)
    {
        if (_status == GameStatus.GameOver || _status == GameStatus.Won)
        {
            return false;
        }

        if (_inputQueue.Count >= 2)
        {
            return false;
        }

        var lastDirection = _inputQueue.Count > 0 ? _inputQueue.Last() : _currentDirection;

        // Bỏ lệnh nếu trùng hướng cuối
        if (d == lastDirection)
        {
            return false;
        }

        // Bỏ lệnh nếu ngược 180 độ so với hướng cuối
        if (IsOpposite(d, lastDirection))
        {
            return false;
        }

        _inputQueue.Enqueue(d);
        return true;
    }

    /// <summary>
    /// Bước nhảy thời gian (Tick): lấy 1 lệnh từ hàng đợi, di chuyển 1 ô,
    /// kiểm tra va chạm tường (hoặc xuyên tường), va chạm thân, ăn mồi.
    /// </summary>
    public TickResult Tick()
    {
        if (_status != GameStatus.Running)
        {
            return new TickResult(false, _status == GameStatus.GameOver, null, _score);
        }

        if (_inputQueue.TryDequeue(out var nextDir))
        {
            _currentDirection = nextDir;
        }

        var head = _body[0];
        int nextX = head.X;
        int nextY = head.Y;

        switch (_currentDirection)
        {
            case Direction.Up: nextY--; break;
            case Direction.Down: nextY++; break;
            case Direction.Left: nextX--; break;
            case Direction.Right: nextX++; break;
        }

        // 1. Kiểm tra va chạm biên tường
        if (nextX < 0 || nextX >= Width || nextY < 0 || nextY >= Height)
        {
            if (Wrap)
            {
                nextX = (nextX % Width + Width) % Width;
                nextY = (nextY % Height + Height) % Height;
            }
            else
            {
                _status = GameStatus.GameOver;
                _reason = "Tường";
                return new TickResult(false, true, "Tường", _score);
            }
        }

        var nextPoint = new Point(nextX, nextY);
        bool ate = (nextPoint == _food);

        // 2. Kiểm tra va chạm thân:
        // Ô đuôi cũ được coi là TRỐNG khi tính va chạm trong bước đó trừ khi bước đó ăn mồi
        int bodyCollisionLimit = ate ? _body.Count : _body.Count - 1;
        for (int i = 0; i < bodyCollisionLimit; i++)
        {
            if (_body[i] == nextPoint)
            {
                _status = GameStatus.GameOver;
                _reason = "Thân";
                return new TickResult(false, true, "Thân", _score);
            }
        }

        // 3. Tiến hành di chuyển rắn
        _body.Insert(0, nextPoint);

        if (ate)
        {
            _score += PointsPerFood;
            _foodEaten++;

            // Tốc độ: bước đầu 150ms, mỗi 5 mồi giảm 10ms, tối thiểu 70ms
            _stepMs = Math.Max(MinStepMs, InitialStepMs - 10 * (_foodEaten / 5));

            bool spawned = SpawnFood();
            if (!spawned)
            {
                _status = GameStatus.Won;
                _reason = "Đầy sân";
                return new TickResult(true, false, "Đầy sân", _score);
            }

            return new TickResult(true, false, null, _score);
        }
        else
        {
            // Bỏ đuôi cũ
            _body.RemoveAt(_body.Count - 1);
            return new TickResult(false, false, null, _score);
        }
    }

    /// <summary>
    /// Sinh mồi ngẫu nhiên trong danh sách các ô trống (không trùng thân).
    /// </summary>
    public bool SpawnFood()
    {
        var occupied = new HashSet<Point>(_body);
        var freeCells = new List<Point>(Width * Height);

        for (int x = 0; x < Width; x++)
        {
            for (int y = 0; y < Height; y++)
            {
                var pt = new Point(x, y);
                if (!occupied.Contains(pt))
                {
                    freeCells.Add(pt);
                }
            }
        }

        if (freeCells.Count == 0)
        {
            return false;
        }

        _food = freeCells[_rng.Next(freeCells.Count)];
        return true;
    }

    public SnakeState GetState() => new(
        _body.AsReadOnly(),
        _food,
        _currentDirection,
        _score,
        _foodEaten,
        _stepMs,
        _status,
        _reason
    );

    private static bool IsOpposite(Direction d1, Direction d2)
    {
        return (d1 == Direction.Up && d2 == Direction.Down) ||
               (d1 == Direction.Down && d2 == Direction.Up) ||
               (d1 == Direction.Left && d2 == Direction.Right) ||
               (d1 == Direction.Right && d2 == Direction.Left);
    }
}
