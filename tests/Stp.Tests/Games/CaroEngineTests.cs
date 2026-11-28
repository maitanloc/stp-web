using Stp.Core.Games.Caro;
using Xunit;

namespace Stp.Tests.Games;

public sealed class CaroEngineTests
{
    [Fact]
    public void CheckWin_FourDirections_DetectsWinCorrectly()
    {
        // 1. Thắng theo hàng ngang (Horizontal)
        var engineH = new CaroEngine();
        for (int c = 3; c <= 6; c++)
        {
            Assert.True(engineH.Place(7, c, 'X'));
            Assert.True(engineH.Place(0, c, 'O'));
        }
        Assert.True(engineH.Place(7, 7, 'X'));
        Assert.True(engineH.IsGameOver);
        Assert.NotNull(engineH.WinResult);
        Assert.Equal('X', engineH.WinResult.Winner);
        Assert.Equal(5, engineH.WinResult.WinningLine.Count);

        // 2. Thắng theo hàng dọc (Vertical)
        var engineV = new CaroEngine();
        for (int r = 2; r <= 5; r++)
        {
            Assert.True(engineV.Place(r, 5, 'X'));
            Assert.True(engineV.Place(0, r, 'O'));
        }
        Assert.True(engineV.Place(6, 5, 'X'));
        Assert.True(engineV.IsGameOver);
        Assert.NotNull(engineV.WinResult);
        Assert.Equal('X', engineV.WinResult.Winner);
        Assert.Equal(5, engineV.WinResult.WinningLine.Count);

        // 3. Thắng theo đường chéo chính (Diagonal \)
        var engineD = new CaroEngine();
        for (int i = 2; i <= 5; i++)
        {
            Assert.True(engineD.Place(i, i, 'X'));
            Assert.True(engineD.Place(0, i, 'O'));
        }
        Assert.True(engineD.Place(6, 6, 'X'));
        Assert.True(engineD.IsGameOver);
        Assert.NotNull(engineD.WinResult);
        Assert.Equal('X', engineD.WinResult.Winner);
        Assert.Equal(5, engineD.WinResult.WinningLine.Count);

        // 4. Thắng theo đường chéo phụ (Anti-diagonal /)
        var engineAD = new CaroEngine();
        int[] rows = [2, 3, 4, 5, 6];
        int[] cols = [8, 7, 6, 5, 4];
        for (int i = 0; i < 4; i++)
        {
            Assert.True(engineAD.Place(rows[i], cols[i], 'X'));
            Assert.True(engineAD.Place(0, i, 'O'));
        }
        Assert.True(engineAD.Place(rows[4], cols[4], 'X'));
        Assert.True(engineAD.IsGameOver);
        Assert.NotNull(engineAD.WinResult);
        Assert.Equal('X', engineAD.WinResult.Winner);
        Assert.Equal(5, engineAD.WinResult.WinningLine.Count);
    }

    [Fact]
    public void CheckDraw_WhenBoardFullWithoutWinner_ReturnsDraw()
    {
        var engine = new CaroEngine();

        // Điền đầy bàn cờ 15x15 bằng mẫu xen kẽ: (r / 3 + c) % 2
        // Hàng xen kẽ X, O, X, O... đảm bảo không bao giờ có 5 quân liên tiếp ở bất kỳ hướng nào
        var chars = new char[CaroEngine.TotalCells];
        int idx = 0;

        for (int r = 0; r < CaroEngine.BoardSize; r++)
        {
            for (int c = 0; c < CaroEngine.BoardSize; c++)
            {
                chars[idx++] = ((r / 3 + c) % 2 == 0) ? 'X' : 'O';
            }
        }

        var stateStr = new string(chars);
        engine.Deserialize(stateStr);

        Assert.True(engine.IsGameOver);
        Assert.True(engine.IsDraw);
        Assert.Null(engine.WinResult);
    }

    [Fact]
    public void Place_CellAlreadyOccupied_ReturnsFalseAndRejects()
    {
        var engine = new CaroEngine();
        Assert.True(engine.Place(7, 7, 'X'));
        Assert.Equal('X', engine[7, 7]);

        // Đặt quân 'O' vào đúng ô (7, 7) đã có quân -> phải bị từ chối
        Assert.False(engine.Place(7, 7, 'O'));
        Assert.Equal('X', engine[7, 7]);
        Assert.Equal('O', engine.CurrentTurn); // Lượt vẫn giữ nguyên của O
    }

    [Fact]
    public void Undo_RestoresPreviousBoardStateAndTurn()
    {
        var engine = new CaroEngine();
        Assert.True(engine.Place(7, 7, 'X'));
        Assert.True(engine.Place(7, 8, 'O'));
        Assert.Equal(2, engine.History.Count);
        Assert.Equal('X', engine.CurrentTurn);

        // Undo nước cờ của 'O'
        Assert.True(engine.Undo());
        Assert.Single(engine.History);
        Assert.Equal(' ', engine[7, 8]);
        Assert.Equal('O', engine.CurrentTurn);

        // Undo tiếp nước cờ của 'X'
        Assert.True(engine.Undo());
        Assert.Empty(engine.History);
        Assert.Equal(' ', engine[7, 7]);
        Assert.Equal('X', engine.CurrentTurn);
    }

    [Fact]
    public void CheckWin_OverlineAndBlockBothEndsRule()
    {
        // 1. Kiểm tra tạo chuỗi 6 quân (Overline) bằng 1 nước đi nối giữa 2 cụm:
        // Đặt sẵn: (7, 1)='X', (7, 2)='X'  [ô trống (7, 3)]  (7, 4)='X', (7, 5)='X', (7, 6)='X'
        var engine = new CaroEngine(new CaroRuleOptions(BlockBothEnds: false, AllowOverline: true));
        engine.SetCellDirect(7, 1, 'X');
        engine.SetCellDirect(7, 2, 'X');
        engine.SetCellDirect(7, 4, 'X');
        engine.SetCellDirect(7, 5, 'X');
        engine.SetCellDirect(7, 6, 'X');

        // Nước đi đánh vào ô (7, 3) nối liền thành chuỗi 6 quân X liên tiếp
        Assert.True(engine.Place(7, 3, 'X'));
        Assert.True(engine.IsGameOver);
        Assert.NotNull(engine.WinResult);
        Assert.True(engine.WinResult.WinningLine.Count >= 5);

        // 2. Kiểm tra tùy chọn chặn 2 đầu (BlockBothEnds = true)
        var blockedEngine = new CaroEngine(new CaroRuleOptions(BlockBothEnds: true, AllowOverline: true));
        // Xếp đối thủ chặn trước ở đầu trái (7, 1) và đầu phải (7, 7)
        blockedEngine.SetCellDirect(7, 1, 'O');
        blockedEngine.SetCellDirect(7, 7, 'O');

        // Đặt 5 quân X ở giữa (7, 2..6)
        for (int c = 2; c <= 6; c++)
        {
            blockedEngine.SetCellDirect(7, c, 'X');
        }

        // Kiểm tra tại ô (7, 6) -> vì bị 'O' chặn cả (7, 1) và (7, 7), CheckWinAt phải trả về null (chưa thắng)
        var result = blockedEngine.CheckWinAt(7, 6);
        Assert.Null(result);

        // Nếu chỉ bị chặn 1 đầu (bỏ chặn ở (7, 1)), phải tính thắng
        blockedEngine.SetCellDirect(7, 1, ' ');
        var winResult = blockedEngine.CheckWinAt(7, 6);
        Assert.NotNull(winResult);
        Assert.True(winResult.HasWon);
    }

    [Fact]
    public void SerializeAndDeserialize_PreservesExactBoardState()
    {
        var engine = new CaroEngine();
        engine.Place(7, 7, 'X');
        engine.Place(6, 6, 'O');
        engine.Place(8, 8, 'X');

        string serialized = engine.Serialize();
        Assert.Equal(225, serialized.Length);

        var restored = new CaroEngine();
        restored.Deserialize(serialized);

        Assert.Equal('X', restored[7, 7]);
        Assert.Equal('O', restored[6, 6]);
        Assert.Equal('X', restored[8, 8]);
        Assert.Equal('O', restored.CurrentTurn);
    }
}
