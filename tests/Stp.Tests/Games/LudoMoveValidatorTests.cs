using Stp.Core.Games.Ludo;
using Stp.Core.Games.Ludo.Online;
using Xunit;

namespace Stp.Tests.Games;

public sealed class LudoMoveValidatorTests
{
    // 1. Sai lượt: Người chơi gửi nước đi khi chưa đến lượt mình
    [Fact]
    public void ValidateMove_WrongTurn_ReturnsWrongTurnError()
    {
        var dice = new FixedDiceRoller(6);
        var engine = new LudoEngine(dice);
        engine.RollDice(); // Lượt người Đỏ (Red)

        // Người Lam (Blue) cố gửi nước đi
        var move = new LudoMove(0, LudoColor.Blue, true, 13, false, false);
        var result = LudoMoveValidator.Validate(engine, move, LudoColor.Blue);

        Assert.False(result.IsValid);
        Assert.Equal(LudoMoveValidationError.WrongTurn, result.Error);
    }

    // 2. Quân không thuộc người chơi
    [Fact]
    public void ValidateMove_PieceNotOwned_ReturnsPieceNotOwnedError()
    {
        var dice = new FixedDiceRoller(6);
        var engine = new LudoEngine(dice);
        engine.RollDice(); // Lượt người Đỏ (Red)

        // Người Đỏ nhưng lại gửi mã quân của người Lam
        var move = new LudoMove(0, LudoColor.Blue, true, 13, false, false);
        var result = LudoMoveValidator.Validate(engine, move, LudoColor.Red);

        Assert.False(result.IsValid);
        Assert.Equal(LudoMoveValidationError.PieceNotOwned, result.Error);
    }

    // 3. Nước không hợp lệ (không nằm trong GetLegalMoves)
    [Fact]
    public void ValidateMove_IllegalMove_ReturnsIllegalMoveError()
    {
        var dice = new FixedDiceRoller(6);
        var engine = new LudoEngine(dice);
        engine.RollDice(); // Lượt người Đỏ (Red)

        // Cố di chuyển đến ô 30 không hợp lệ khi chỉ có nước ra quân ô 0
        var illegalMove = new LudoMove(0, LudoColor.Red, false, 30, false, false);
        var result = LudoMoveValidator.Validate(engine, illegalMove, LudoColor.Red);

        Assert.False(result.IsValid);
        Assert.Equal(LudoMoveValidationError.IllegalMove, result.Error);
    }

    // 4. Gửi lệnh khi chưa đổ xúc xắc
    [Fact]
    public void ValidateMove_DiceNotRolled_ReturnsDiceNotRolledError()
    {
        var engine = new LudoEngine(); // Chưa gọi RollDice()

        var move = new LudoMove(0, LudoColor.Red, true, 0, false, false);
        var result = LudoMoveValidator.Validate(engine, move, LudoColor.Red);

        Assert.False(result.IsValid);
        Assert.Equal(LudoMoveValidationError.DiceNotRolledOrInvalid, result.Error);
    }
}
