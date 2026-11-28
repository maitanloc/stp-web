namespace Stp.Core.Games.Snake;

/// <summary>
/// Toạ độ 1 ô trên lưới sân chơi.
/// </summary>
public readonly record struct Point(int X, int Y);

/// <summary>
/// Hướng di chuyển của rắn / đàn gà con.
/// </summary>
public enum Direction
{
    Up,
    Down,
    Left,
    Right
}

/// <summary>
/// Trạng thái vòng đời của ván chơi.
/// </summary>
public enum GameStatus
{
    Ready,
    Running,
    Paused,
    GameOver,
    Won
}

/// <summary>
/// Kết quả sau mỗi bước nhảy thời gian (Tick).
/// </summary>
public sealed record TickResult(
    bool Ate,
    bool GameOver,
    string? Reason,
    int Score
);

/// <summary>
/// Trạng thái bất biến của ván game phục vụ giao diện và API.
/// </summary>
public sealed record SnakeState(
    IReadOnlyList<Point> Body,
    Point Food,
    Direction Direction,
    int Score,
    int FoodEaten,
    int StepMs,
    GameStatus Status,
    string? Reason = null
);

// ==========================================
// TƯƠNG THÍCH NGƯỢC VỚI CODE CŨ (NẾU CÓ)
// ==========================================
public readonly record struct GridPoint(int X, int Y)
{
    public static implicit operator Point(GridPoint p) => new(p.X, p.Y);
    public static implicit operator GridPoint(Point p) => new(p.X, p.Y);
}

public enum SnakeDirection
{
    Up = Direction.Up,
    Down = Direction.Down,
    Left = Direction.Left,
    Right = Direction.Right
}

public sealed record SnakeSnapshot(
    IReadOnlyList<GridPoint> Body,
    GridPoint Food,
    int Score,
    int HighScore,
    int SpeedMs,
    int FoodEaten,
    bool IsGameOver,
    bool IsRunning,
    bool IsPaused,
    bool PassThroughWalls,
    SnakeDirection CurrentDirection
);
