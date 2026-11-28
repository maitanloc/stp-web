using Stp.Core.Games.Caro;
using Stp.Core.Games.Caro.Online;
using Xunit;

namespace Stp.Tests.Games;

public sealed class CaroMoveValidatorTests
{
    [Fact]
    public void ValidateMove_WrongTurn_ReturnsWrongTurnError()
    {
        var engine = new CaroEngine(); // Mặc định X đi trước
        Assert.Equal('X', engine.CurrentTurn);

        // Người chơi 'O' gửi nước đi khi đang là lượt của 'X'
        var result = CaroMoveValidator.Validate(engine, 7, 7, 'O');

        Assert.False(result.IsValid);
        Assert.Equal(CaroMoveValidationError.WrongTurn, result.Error);
        Assert.Contains("Chưa đến lượt", result.Message);
    }

    [Fact]
    public void ValidateMove_CellOccupied_ReturnsCellOccupiedError()
    {
        var engine = new CaroEngine();
        Assert.True(engine.Place(7, 7, 'X'));
        Assert.Equal('O', engine.CurrentTurn);

        // 'O' cố tình đánh vào ô (7, 7) đã có quân 'X'
        var result = CaroMoveValidator.Validate(engine, 7, 7, 'O');

        Assert.False(result.IsValid);
        Assert.Equal(CaroMoveValidationError.CellOccupied, result.Error);
        Assert.Contains("đã có quân cờ", result.Message);
    }

    [Theory]
    [InlineData(-1, 5)]
    [InlineData(15, 0)]
    [InlineData(7, -1)]
    [InlineData(7, 15)]
    [InlineData(20, 20)]
    public void ValidateMove_OutOfBounds_ReturnsOutOfBoundsError(int r, int c)
    {
        var engine = new CaroEngine();

        var result = CaroMoveValidator.Validate(engine, r, c, 'X');

        Assert.False(result.IsValid);
        Assert.Equal(CaroMoveValidationError.OutOfBounds, result.Error);
        Assert.Contains("ngoài phạm vi bàn cờ", result.Message);
    }
}
