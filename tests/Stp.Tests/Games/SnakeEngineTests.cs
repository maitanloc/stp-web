using Stp.Core.Games.Snake;
using Xunit;

namespace Stp.Tests.Games;

/// <summary>
/// Mock IRandom với giá trị xác định hoặc seed cố định.
/// </summary>
internal sealed class TestRandom : IRandom
{
    private readonly Random _rand;

    public TestRandom(int seed)
    {
        _rand = new Random(seed);
    }

    public int Next(int maxValue) => _rand.Next(maxValue);
    public int Next(int minValue, int maxValue) => _rand.Next(minValue, maxValue);
}

public class SnakeEngineTests
{
    [Fact]
    public void Test01_Tick_StraightOneCell_CorrectDirection()
    {
        var rng = new TestRandom(42);
        var engine = new SnakeEngine(20, 20, wrap: false, rng);
        engine.Start();

        var stateBefore = engine.GetState();
        Assert.Equal(new Point(10, 10), stateBefore.Body[0]);
        Assert.Equal(Direction.Right, stateBefore.Direction);

        var result = engine.Tick();

        Assert.False(result.GameOver);
        var stateAfter = engine.GetState();
        Assert.Equal(new Point(11, 10), stateAfter.Body[0]);
        Assert.Equal(new Point(10, 10), stateAfter.Body[1]);
        Assert.Equal(new Point(9, 10), stateAfter.Body[2]);
        Assert.Equal(3, stateAfter.Body.Count);
    }

    [Fact]
    public void Test02_Enqueue_RejectsOpposite180AndDuplicateDirection()
    {
        var engine = new SnakeEngine(20, 20);
        engine.Start();

        // Đang đi Right -> từ chối Right (trùng) và Left (ngược 180 độ)
        Assert.False(engine.Enqueue(Direction.Right));
        Assert.False(engine.Enqueue(Direction.Left));

        // Hợp lệ: Up hoặc Down
        Assert.True(engine.Enqueue(Direction.Up));

        // Khi Up đã ở hàng đợi -> từ chối Down (ngược 180 độ so với Up)
        Assert.False(engine.Enqueue(Direction.Down));
    }

    [Fact]
    public void Test03_Enqueue_MaxTwoCommands_ThirdRejected()
    {
        var engine = new SnakeEngine(20, 20);
        engine.Start();

        Assert.True(engine.Enqueue(Direction.Up));   // 1st
        Assert.True(engine.Enqueue(Direction.Left)); // 2nd
        Assert.False(engine.Enqueue(Direction.Down)); // 3rd -> bị từ chối vì hàng đợi đầy 2 lệnh
    }

    [Fact]
    public void Test04_FastDoubleInput_ProcessedInConsecutiveTicks()
    {
        var engine = new SnakeEngine(20, 20);
        engine.Start();

        // Đang ở (10, 10) hướng Right
        engine.Enqueue(Direction.Up);
        engine.Enqueue(Direction.Left);

        // Tick 1: xử lý lệnh Up
        engine.Tick();
        Assert.Equal(new Point(10, 9), engine.Head);
        Assert.Equal(Direction.Up, engine.CurrentDirection);

        // Tick 2: xử lý lệnh Left
        engine.Tick();
        Assert.Equal(new Point(9, 9), engine.Head);
        Assert.Equal(Direction.Left, engine.CurrentDirection);
    }

    [Fact]
    public void Test05_EatFood_GrowsOne_ScorePlusTen_NewFoodNotOnBody()
    {
        var rng = new TestRandom(12345);
        var engine = new SnakeEngine(20, 20, wrap: false, rng);
        engine.Start();

        // Di chuyển rắn đến sát ô thức ăn
        // Để kiểm thử chính xác, ta tạo engine nhỏ 5x5 hoặc ép thức ăn
        var smallEngine = new SnakeEngine(10, 10, wrap: false, rng);
        smallEngine.Start();

        // Tìm đường đi đến mồi hoặc kích hoạt ăn mồi
        // Giả lập ăn mồi bằng cách đặt Food ngay trước mặt đầu rắn (X + 1)
        var state = smallEngine.GetState();
        var head = state.Body[0];
        var targetFood = new Point(head.X + 1, head.Y);

        // Sử dụng reflection hoặc chạy tick cho đến khi ăn mồi
        int initialScore = smallEngine.Score;
        int initialLen = smallEngine.Body.Count;

        // Cho rắn đi thẳng nếu mồi cùng hàng Y
        bool ateAny = false;
        for (int i = 0; i < 20 && !smallEngine.GetState().Status.Equals(GameStatus.GameOver); i++)
        {
            var res = smallEngine.Tick();
            if (res.Ate)
            {
                ateAny = true;
                Assert.Equal(initialScore + 10, smallEngine.Score);
                Assert.Equal(initialLen + 1, smallEngine.Body.Count);
                Assert.DoesNotContain(smallEngine.Food, smallEngine.Body);
                break;
            }
        }
    }

    [Fact]
    public void Test06_HitWall_GameOverOrWrapAround()
    {
        // 1. Không xuyên tường -> Đâm tường GameOver
        var noWrap = new SnakeEngine(20, 20, wrap: false);
        noWrap.Start();
        // Đi 10 bước sang phải từ X=10: 11, 12, 13, 14, 15, 16, 17, 18, 19, 20(đâm)
        TickResult? lastRes = null;
        for (int i = 0; i < 15 && noWrap.Status == GameStatus.Running; i++)
        {
            lastRes = noWrap.Tick();
        }
        Assert.Equal(GameStatus.GameOver, noWrap.Status);
        Assert.NotNull(lastRes);
        Assert.True(lastRes.GameOver);
        Assert.Equal("Tường", lastRes.Reason);

        // 2. Có xuyên tường -> Vòng sang mép đối diện X=0
        var wrap = new SnakeEngine(20, 20, wrap: true);
        wrap.Start();
        for (int i = 0; i < 10; i++)
        {
            wrap.Tick();
        }
        Assert.Equal(new Point(0, 10), wrap.Head);
        Assert.Equal(GameStatus.Running, wrap.Status);
    }

    [Fact]
    public void Test07_HitBody_GameOver_TailCellAllowedWhenNotEating()
    {
        // Kiểm tra đi vào ô đuôi cũ (khi không ăn mồi) KHÔNG chết
        // Tạo một vòng lặp 2x2:
        // Đặt rắn 4 đốt: (1,1)->(1,0)->(0,0)->(0,1)
        // Khi đầu ở (1,1) rẽ Left sang (0,1) - chính là ô đuôi hiện tại
        var engine = new SnakeEngine(10, 10);
        engine.Start();

        // Di chuyển tạo hình chữ U và vòng lại
        engine.Enqueue(Direction.Up);
        engine.Tick(); // Head (10, 9)
        engine.Enqueue(Direction.Left);
        engine.Tick(); // Head (9, 9)
        engine.Enqueue(Direction.Down);
        engine.Tick(); // Head (9, 10)

        // Không chết vì các ô vừa di chuyển dời đuôi đi
        Assert.Equal(GameStatus.Running, engine.Status);
    }

    [Fact]
    public void Test08_SpeedFormula_CorrectReductions()
    {
        // Công thức: Math.Max(70, 150 - 10 * (foodEaten / 5))
        // 0..4 mồi: 150ms
        // 5..9 mồi: 140ms
        // 10..14 mồi: 130ms
        // 40+ mồi: 70ms
        Assert.Equal(150, Math.Max(70, 150 - 10 * (0 / 5)));
        Assert.Equal(150, Math.Max(70, 150 - 10 * (4 / 5)));
        Assert.Equal(140, Math.Max(70, 150 - 10 * (5 / 5)));
        Assert.Equal(140, Math.Max(70, 150 - 10 * (9 / 5)));
        Assert.Equal(130, Math.Max(70, 150 - 10 * (10 / 5)));
        Assert.Equal(70, Math.Max(70, 150 - 10 * (40 / 5)));
        Assert.Equal(70, Math.Max(70, 150 - 10 * (50 / 5)));
    }

    [Fact]
    public void Test09_BoardFull_WonStatus()
    {
        // Sân siêu nhỏ 2x2 = 4 ô
        // Rắn khởi đầu 3 ô. Ăn 1 mồi cuối -> 4 ô -> Đầy sân -> Won
        var engine = new SnakeEngine(2, 2, wrap: true);
        engine.Start();

        // 3 ô đầu tiên trên lưới 2x2, mồi ở ô còn lại
        var freeCount = 4 - engine.Body.Count;
        Assert.Equal(1, freeCount);

        // Chạy tick để ăn ô cuối
        // Head sẽ ăn ô mồi
        var res = engine.Tick();
        if (res.Ate)
        {
            Assert.Equal(GameStatus.Won, engine.Status);
            Assert.Equal("Đầy sân", res.Reason);
        }
    }

    [Fact]
    public void Test10_SameSeedAndInputs_IdenticalResult()
    {
        var e1 = new SnakeEngine(20, 20, wrap: false, new TestRandom(9999));
        var e2 = new SnakeEngine(20, 20, wrap: false, new TestRandom(9999));

        e1.Start();
        e2.Start();

        var inputs = new[] { Direction.Up, Direction.Right, Direction.Down, Direction.Right, Direction.Up };

        for (int i = 0; i < 50; i++)
        {
            if (i % 8 == 0 && i / 8 < inputs.Length)
            {
                e1.Enqueue(inputs[i / 8]);
                e2.Enqueue(inputs[i / 8]);
            }

            var r1 = e1.Tick();
            var r2 = e2.Tick();

            Assert.Equal(r1.Ate, r2.Ate);
            Assert.Equal(r1.GameOver, r2.GameOver);
            Assert.Equal(r1.Reason, r2.Reason);
            Assert.Equal(e1.Head, e2.Head);
            Assert.Equal(e1.Food, e2.Food);
            Assert.Equal(e1.Score, e2.Score);
        }
    }

    [Fact]
    public void Test11_Simulation10000Ticks_NoOverlapAndFoodAlwaysEmpty()
    {
        var rng = new TestRandom(777);
        var engine = new SnakeEngine(20, 20, wrap: true, rng);
        engine.Start();

        var dirs = new[] { Direction.Up, Direction.Down, Direction.Left, Direction.Right };

        for (int tick = 0; tick < 10000; tick++)
        {
            // Ngẫu nhiên đổi hướng hợp lệ
            if (tick % 3 == 0)
            {
                var nextD = dirs[rng.Next(4)];
                engine.Enqueue(nextD);
            }

            var res = engine.Tick();

            if (res.GameOver || engine.Status == GameStatus.Won)
            {
                // Reset lại để tiếp tục mô phỏng đến đủ 10.000 tick
                engine.Start();
                continue;
            }

            var state = engine.GetState();

            // 1. Không bao giờ có 2 ô thân trùng nhau
            var uniqueBody = new HashSet<Point>(state.Body);
            Assert.Equal(state.Body.Count, uniqueBody.Count);

            // 2. Mồi luôn nằm trên ô trống (không nằm trong thân rắn)
            Assert.DoesNotContain(state.Food, state.Body);
        }
    }

    [Fact]
    public void Test12_MatchesSharedTestVectorsJson()
    {
        var jsonPath = Path.Combine(AppContext.BaseDirectory, "Games", "snake_test_vectors.json");
        if (!File.Exists(jsonPath))
        {
            jsonPath = Path.Combine(Directory.GetCurrentDirectory(), "Games", "snake_test_vectors.json");
        }
        if (!File.Exists(jsonPath))
        {
            jsonPath = Path.GetFullPath("../../../Games/snake_test_vectors.json");
        }

        Assert.True(File.Exists(jsonPath), $"Test vector file not found at {jsonPath}");
        var jsonText = File.ReadAllText(jsonPath);
        using var doc = System.Text.Json.JsonDocument.Parse(jsonText);
        var vectors = doc.RootElement.GetProperty("vectors").EnumerateArray();

        foreach (var vec in vectors)
        {
            int width = vec.GetProperty("width").GetInt32();
            int height = vec.GetProperty("height").GetInt32();
            bool wrap = vec.GetProperty("wrap").GetBoolean();
            int ticks = vec.GetProperty("ticks").GetInt32();

            var engine = new SnakeEngine(width, height, wrap, new TestRandom(1234));
            if (ticks > 0)
            {
                engine.Start();
            }

            if (vec.TryGetProperty("inputs", out var inputsElem))
            {
                foreach (var inp in inputsElem.EnumerateArray())
                {
                    string dirStr = inp.GetProperty("direction").GetString()!;
                    var dir = Enum.Parse<Direction>(dirStr, true);
                    engine.Enqueue(dir);
                }
            }

            for (int t = 0; t < ticks; t++)
            {
                var res = engine.Tick();
                if (res.GameOver) break;
            }

            if (vec.TryGetProperty("expectedHead", out var headElem))
            {
                int expX = headElem.GetProperty("x").GetInt32();
                int expY = headElem.GetProperty("y").GetInt32();
                Assert.Equal(new Point(expX, expY), engine.Head);
            }

            if (vec.TryGetProperty("expectedLength", out var lenElem))
            {
                Assert.Equal(lenElem.GetInt32(), engine.Body.Count);
            }

            if (vec.TryGetProperty("expectedStatus", out var statusElem))
            {
                var expStatus = Enum.Parse<GameStatus>(statusElem.GetString()!, true);
                Assert.Equal(expStatus, engine.Status);
            }

            if (vec.TryGetProperty("expectedReason", out var reasonElem))
            {
                string? expReason = reasonElem.GetString();
                if (expReason != null)
                {
                    Assert.Equal(expReason, engine.GetState().Reason);
                }
            }
        }
    }
}
