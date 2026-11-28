namespace Stp.Core.Games.Ludo.Online;

public enum LudoMoveValidationError
{
    None = 0,
    WrongTurn = 1,
    PieceNotOwned = 2,
    IllegalMove = 3,
    DiceNotRolledOrInvalid = 4,
    GameOver = 5
}

public sealed record LudoMoveValidationResult(bool IsValid, LudoMoveValidationError Error, string? Message = null)
{
    public static LudoMoveValidationResult Success() => new(true, LudoMoveValidationError.None);
    public static LudoMoveValidationResult Fail(LudoMoveValidationError error, string message) => new(false, error, message);
}

/// <summary>
/// Trình kiểm tra tính hợp lệ của nước đi cờ Cá Ngựa (Ludo) trên server và client.
/// Server là nguồn sự thật (Source of Truth).
/// </summary>
public static class LudoMoveValidator
{
    public static LudoMoveValidationResult Validate(LudoEngine engine, LudoMove move, LudoColor playerColor)
    {
        if (engine.IsGameOver)
        {
            return LudoMoveValidationResult.Fail(LudoMoveValidationError.GameOver, "Ván đấu đã kết thúc, không thể đi thêm nước mới.");
        }

        if (!engine.HasRolled || engine.LastDiceRoll <= 0)
        {
            return LudoMoveValidationResult.Fail(LudoMoveValidationError.DiceNotRolledOrInvalid, "Chưa đổ xúc xắc hoặc giá trị xúc xắc không hợp lệ.");
        }

        if (engine.CurrentTurnColor != playerColor)
        {
            return LudoMoveValidationResult.Fail(LudoMoveValidationError.WrongTurn, $"Chưa đến lượt của người chơi '{playerColor}'. Lượt hiện tại là '{engine.CurrentTurnColor}'.");
        }

        if (move.Player != playerColor)
        {
            return LudoMoveValidationResult.Fail(LudoMoveValidationError.PieceNotOwned, "Quân cờ không thuộc quyền điều khiển của người chơi.");
        }

        var legalMoves = engine.GetLegalMoves(playerColor, engine.LastDiceRoll);
        bool isLegal = legalMoves.Any(m =>
            m.PieceId == move.PieceId &&
            m.IsDeploy == move.IsDeploy &&
            m.TargetPosition == move.TargetPosition &&
            m.IsHomeTrack == move.IsHomeTrack
        );

        if (!isLegal)
        {
            return LudoMoveValidationResult.Fail(LudoMoveValidationError.IllegalMove, "Nước đi không nằm trong danh sách nước đi hợp lệ.");
        }

        return LudoMoveValidationResult.Success();
    }
}
