namespace Stp.Core.Games.Caro.Online;

public enum CaroMoveValidationError
{
    None = 0,
    OutOfBounds = 1,
    WrongTurn = 2,
    CellOccupied = 3,
    GameOver = 4
}

public sealed record CaroMoveValidationResult(bool IsValid, CaroMoveValidationError Error, string? Message = null)
{
    public static CaroMoveValidationResult Success() => new(true, CaroMoveValidationError.None);
    public static CaroMoveValidationResult Fail(CaroMoveValidationError error, string message) => new(false, error, message);
}

/// <summary>
/// Trình kiểm tra tính hợp lệ của nước đi cờ Caro trên server SignalR và client.
/// Server là nguồn sự thật (Source of Truth), ngăn chặn mọi hành vi gian lận.
/// </summary>
public static class CaroMoveValidator
{
    public static CaroMoveValidationResult Validate(CaroEngine engine, int r, int c, char player)
    {
        if (engine.IsGameOver)
        {
            return CaroMoveValidationResult.Fail(CaroMoveValidationError.GameOver, "Ván đấu đã kết thúc, không thể đi thêm nước mới.");
        }

        if (r < 0 || r >= CaroEngine.BoardSize || c < 0 || c >= CaroEngine.BoardSize)
        {
            return CaroMoveValidationResult.Fail(
                CaroMoveValidationError.OutOfBounds,
                $"Tọa độ ({r}, {c}) nằm ngoài phạm vi bàn cờ 15x15 (0..14)."
            );
        }

        if (engine.CurrentTurn != player)
        {
            return CaroMoveValidationResult.Fail(
                CaroMoveValidationError.WrongTurn,
                $"Chưa đến lượt của người chơi '{player}'. Lượt hiện tại là '{engine.CurrentTurn}'."
            );
        }

        if (engine[r, c] != ' ')
        {
            return CaroMoveValidationResult.Fail(
                CaroMoveValidationError.CellOccupied,
                $"Ô ({r}, {c}) đã có quân cờ '{engine[r, c]}', không thể đặt đè lên."
            );
        }

        return CaroMoveValidationResult.Success();
    }
}
