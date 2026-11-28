namespace Stp.Core.Games.Caro;

public readonly record struct CaroPoint(int R, int C)
{
    public override string ToString() => $"({R},{C})";
}

public enum CaroGameMode
{
    VsAi,
    PassAndPlay, // 2 người chơi chung 1 máy
    Online,      // Chơi online qua SignalR với đồng nghiệp
    Spectator    // Xem trận (chỉ đọc)
}

public enum CaroAiLevel
{
    Easy,
    Medium,
    Hard
}

public sealed record CaroWinResult(
    bool HasWon,
    char Winner,
    IReadOnlyList<CaroPoint> WinningLine
);

public sealed record CaroMove(int R, int C, char Player);

public sealed record CaroRuleOptions(
    bool BlockBothEnds = false,      // Chặn 2 đầu bởi quân đối phương thì không tính thắng
    bool AllowOverline = true        // 6+ quân vẫn tính thắng (mặc định Gomoku tự do)
);

public sealed record CaroSnapshot(
    char[,] Board,
    char CurrentTurn,
    CaroGameMode Mode,
    CaroAiLevel AiLevel,
    bool IsThinking,
    bool IsGameOver,
    CaroWinResult? WinResult,
    CaroMove? LastMove,
    int MoveCount
);
