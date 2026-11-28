using Stp.Core.Games.Ludo;
using Xunit;

namespace Stp.Tests.Games;

public sealed class LudoEngineTests
{
    // 1. Không ra quân khi chưa đổ 6
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void CannotDeployWithoutRollingSix(int roll)
    {
        var dice = new FixedDiceRoller(roll);
        var engine = new LudoEngine(dice);

        var (diceRoll, legalMoves) = engine.RollDice();

        Assert.Equal(roll, diceRoll);
        Assert.Empty(legalMoves); // Tất cả 4 quân đều đang trong chuồng, không thể ra quân
    }

    // 2. Đổ 6 được thêm lượt
    [Fact]
    public void RollingSixGrantsBonusTurn()
    {
        var dice = new FixedDiceRoller(6, 4);
        var engine = new LudoEngine(dice);

        var (diceRoll, legalMoves) = engine.RollDice();
        Assert.Equal(6, diceRoll);
        Assert.Single(legalMoves);
        Assert.True(legalMoves[0].IsDeploy);

        // Đi nước ra quân
        var result = engine.Apply(legalMoves[0]);

        Assert.True(result.Success);
        Assert.True(result.HasBonusTurn);
        Assert.True(engine.CanRoll);
        Assert.Equal(LudoColor.Red, engine.CurrentTurnColor); // Vẫn là lượt của người Đỏ

        // Đổ xúc xắc lượt thưởng
        var (secondRoll, secondMoves) = engine.RollDice();
        Assert.Equal(4, secondRoll);
        Assert.Single(secondMoves);
        Assert.Equal(4, secondMoves[0].TargetPosition);
    }

    // 3. Đá quân đối thủ về khay (hiệu ứng Bổ sung hồ sơ)
    [Fact]
    public void LandingOnOpponentKicksToYard()
    {
        var dice = new FixedDiceRoller(3);
        var engine = new LudoEngine(dice);

        // Đặt quân Đỏ tại ô 2 (trên track)
        engine.SetPieceDirect(LudoColor.Red, 0, LudoPieceState.OnTrack, trackPosition: 2, stepsTraveled: 2);

        // Đặt quân Lam tại ô 5 (không phải ô an toàn)
        engine.SetPieceDirect(LudoColor.Blue, 0, LudoPieceState.OnTrack, trackPosition: 5, stepsTraveled: 5);

        var (roll, legalMoves) = engine.RollDice();
        Assert.Equal(3, roll);

        var kickMove = Assert.Single(legalMoves);
        Assert.True(kickMove.IsKick);
        Assert.Equal(LudoColor.Blue, kickMove.KickedPlayer);
        Assert.Equal(0, kickMove.KickedPieceId);

        var result = engine.Apply(kickMove);
        Assert.True(result.Success);
        Assert.NotNull(result.KickedPiece);
        Assert.Equal(LudoPieceState.InBarn, result.KickedPiece!.State);
        Assert.Equal(-1, result.KickedPiece.TrackPosition);
        Assert.Equal(0, result.KickedPiece.StepsTraveled);
    }

    // 4. Ô an toàn không bị đá
    [Fact]
    public void SafeCellProtectsFromKick()
    {
        var dice = new FixedDiceRoller(5);
        var engine = new LudoEngine(dice);

        // Đặt quân Đỏ tại ô 3
        engine.SetPieceDirect(LudoColor.Red, 0, LudoPieceState.OnTrack, trackPosition: 3, stepsTraveled: 3);

        // Đặt quân Lam tại ô 8 (ô 8 là ô an toàn có sao)
        engine.SetPieceDirect(LudoColor.Blue, 0, LudoPieceState.OnTrack, trackPosition: 8, stepsTraveled: 8);

        var (roll, legalMoves) = engine.RollDice();
        Assert.Equal(5, roll);

        // Quân Đỏ không thể đáp xuống ô 8 để đá quân Lam vì ô 8 là ô an toàn
        Assert.DoesNotContain(legalMoves, m => m.TargetPosition == 8 && m.IsKick);
    }

    // 5. Không vượt quá đích (về chuồng đích 6 bậc)
    [Fact]
    public void CannotOvershootHomeGoal()
    {
        var dice = new FixedDiceRoller(4);
        var engine = new LudoEngine(dice);

        // Quân Đỏ đã vào đường về nhà bậc 4 (index 3), chỉ cần 2 bước nữa để tới bậc 6 (index 5)
        engine.SetPieceDirect(LudoColor.Red, 0, LudoPieceState.InHomeTrack, trackPosition: -1, homeTrackStep: 3, stepsTraveled: 55);

        var (roll, legalMoves) = engine.RollDice();
        Assert.Equal(4, roll);

        // Đổ 4: 3 + 4 = 7 vượt quá 6 bậc (max step = 5) -> Nước đi không hợp lệ
        Assert.Empty(legalMoves);
    }

    // 6. Về đủ 4 quân thì thắng cuộc và xếp hạng
    [Fact]
    public void FourPiecesHomeTriggersWinAndRanking()
    {
        var dice = new FixedDiceRoller(1);
        var engine = new LudoEngine(dice);

        // 3 quân đầu của người Đỏ đã hoàn thành
        engine.SetPieceDirect(LudoColor.Red, 0, LudoPieceState.Finished, -1, 5, 57);
        engine.SetPieceDirect(LudoColor.Red, 1, LudoPieceState.Finished, -1, 5, 57);
        engine.SetPieceDirect(LudoColor.Red, 2, LudoPieceState.Finished, -1, 5, 57);

        // Quân thứ 4 đang ở bậc 5 (index 4), cần đúng 1 bước để vào bậc 6 (index 5)
        engine.SetPieceDirect(LudoColor.Red, 3, LudoPieceState.InHomeTrack, -1, homeTrackStep: 4, stepsTraveled: 56);

        var (roll, legalMoves) = engine.RollDice();
        Assert.Equal(1, roll);
        Assert.Single(legalMoves);

        var result = engine.Apply(legalMoves[0]);

        Assert.True(result.Success);
        Assert.True(result.PieceReachedGoal);
        Assert.True(engine.IsGameOver);
        Assert.True(engine.IsFinished);
        Assert.Equal(LudoColor.Red, engine.Winner!.Color);
        Assert.Single(engine.GetRanking());
        Assert.Equal(LudoColor.Red, engine.GetRanking()[0].Color);
    }

    // 7. Không có nước hợp lệ thì mất lượt
    [Fact]
    public void NoLegalMovesPassesTurnToNextPlayer()
    {
        // Đổ 2 khi tất cả quân ở trong chuồng -> mất lượt
        var dice = new FixedDiceRoller(2);
        var engine = new LudoEngine(dice);

        Assert.Equal(LudoColor.Red, engine.CurrentTurnColor);

        var (roll, legalMoves) = engine.RollDice();

        Assert.Equal(2, roll);
        Assert.Empty(legalMoves);

        // Đã tự động chuyển lượt sang người chơi kế tiếp (Lam)
        Assert.Equal(LudoColor.Blue, engine.CurrentTurnColor);
        Assert.True(engine.CanRoll);
    }

    // 8. Quay vòng đúng qua ô 52 vào đường về nhà
    [Fact]
    public void TrackClockwiseLoopEntersHomeTrack()
    {
        var dice = new FixedDiceRoller(3);
        var engine = new LudoEngine(dice);

        // Người Lam (Color = Blue = 1, StartTile = 13).
        // Đi hết 51 bước quanh vòng 52 ô (đang ở ô 12, ngay trước StartTile 13).
        engine.SetCurrentPlayerForTesting(playerIndex: 1, diceRoll: 0, canRoll: true);
        engine.SetPieceDirect(LudoColor.Blue, 0, LudoPieceState.OnTrack, trackPosition: 12, homeTrackStep: -1, stepsTraveled: 51);

        var (roll, legalMoves) = engine.RollDice();
        Assert.Equal(3, roll);

        var move = Assert.Single(legalMoves);
        Assert.True(move.IsHomeTrack);
        // 51 + 3 = 54 -> 54 - 52 = bậc 2 (index 2) trong HomeTrack
        Assert.Equal(2, move.TargetPosition);

        var result = engine.Apply(move);
        Assert.True(result.Success);

        var bluePiece = engine.Players[1].Pieces[0];
        Assert.Equal(LudoPieceState.InHomeTrack, bluePiece.State);
        Assert.Equal(2, bluePiece.HomeTrackStep);
        Assert.Equal(-1, bluePiece.TrackPosition);
        Assert.Equal(54, bluePiece.StepsTraveled);
    }

    // 9. Bot không bao giờ chọn nước đi ngoài danh sách hợp lệ (Easy & Normal)
    [Fact]
    public void Bot_NeverSelectsMoveOutsideLegalList()
    {
        var dice = new FixedDiceRoller(6);
        var engine = new LudoEngine(dice);
        var (_, legalMoves) = engine.RollDice();

        Assert.NotEmpty(legalMoves);

        // Test Easy bot
        var easyMove = LudoBot.SelectMove(engine, LudoColor.Red, legalMoves, BotDifficulty.Easy);
        Assert.NotNull(easyMove);
        Assert.Contains(easyMove, legalMoves);

        // Test Normal bot
        var normalMove = LudoBot.SelectMove(engine, LudoColor.Red, legalMoves, BotDifficulty.Normal);
        Assert.NotNull(normalMove);
        Assert.Contains(normalMove, legalMoves);
    }

    // 10. Bot Normal ưu tiên đá quân đối phương (Bổ sung hồ sơ)
    [Fact]
    public void Bot_Normal_PrioritizesKickOverOtherMoves()
    {
        var dice = new FixedDiceRoller(3);
        var engine = new LudoEngine(dice);

        // Quân Đỏ 0 tại ô 2 -> đổ 3 tới ô 5 (đá quân Lam)
        engine.SetPieceDirect(LudoColor.Red, 0, LudoPieceState.OnTrack, trackPosition: 2, stepsTraveled: 2);
        // Quân Đỏ 1 tại ô 10 -> đổ 3 tới ô 13 (không đá ai)
        engine.SetPieceDirect(LudoColor.Red, 1, LudoPieceState.OnTrack, trackPosition: 10, stepsTraveled: 10);
        // Quân Lam tại ô 5
        engine.SetPieceDirect(LudoColor.Blue, 0, LudoPieceState.OnTrack, trackPosition: 5, stepsTraveled: 5);

        var (_, legalMoves) = engine.RollDice();
        Assert.Equal(2, legalMoves.Count);

        var chosen = LudoBot.SelectMove(engine, LudoColor.Red, legalMoves, BotDifficulty.Normal);
        Assert.NotNull(chosen);
        Assert.True(chosen.IsKick);
        Assert.Equal(0, chosen.PieceId);
    }

    // 11. Bot Normal ưu tiên đưa quân về đích an toàn
    [Fact]
    public void Bot_Normal_PrioritizesGoalOverDeploy()
    {
        var dice = new FixedDiceRoller(6);
        var engine = new LudoEngine(dice);

        // Quân Đỏ 0 trong HomeTrack tại bậc 4 (đổ 6 không vào được vì vượt, nhưng bậc 0 -> đổ 5 vào bậc 5)
        // Hãy đặt quân Đỏ 0 tại stepsTraveled = 51 (ngay trước đích), đổ 6 -> 57 - 52 = 5 (vào đích)
        engine.SetPieceDirect(LudoColor.Red, 0, LudoPieceState.OnTrack, trackPosition: 51, stepsTraveled: 51);
        // Quân Đỏ 1 còn trong chuồng (đổ 6 có thể ra quân)

        var (_, legalMoves) = engine.RollDice();
        // Có 2 nước đi: ra quân Đỏ 1 hoặc đưa Đỏ 0 về đích bậc 5
        Assert.Equal(2, legalMoves.Count);

        var chosen = LudoBot.SelectMove(engine, LudoColor.Red, legalMoves, BotDifficulty.Normal);
        Assert.NotNull(chosen);
        Assert.Equal(0, chosen.PieceId);
        Assert.True(chosen.IsHomeTrack);
        Assert.Equal(5, chosen.TargetPosition); // Bậc 5 (ô cuối)
    }

    // 12. Bot Normal ưu tiên ra quân khi có thể
    [Fact]
    public void Bot_Normal_PrioritizesDeployOverNormalMove()
    {
        var dice = new FixedDiceRoller(6);
        var engine = new LudoEngine(dice);

        // Quân Đỏ 0 ở ô an toàn 8 (không gặp nguy hiểm)
        engine.SetPieceDirect(LudoColor.Red, 0, LudoPieceState.OnTrack, trackPosition: 8, stepsTraveled: 8);
        // Quân Đỏ 1 ở trong chuồng

        var (_, legalMoves) = engine.RollDice();
        Assert.Equal(2, legalMoves.Count);

        var chosen = LudoBot.SelectMove(engine, LudoColor.Red, legalMoves, BotDifficulty.Normal);
        Assert.NotNull(chosen);
        Assert.True(chosen.IsDeploy);
    }

    // 13. Bot Normal ưu tiên chạy thoát khỏi đối thủ bám đuổi phía sau
    [Fact]
    public void Bot_Normal_EvadesDanger()
    {
        var dice = new FixedDiceRoller(2);
        var engine = new LudoEngine(dice);

        // Quân Đỏ 0 tại ô 5 (không phải ô an toàn), bị quân Lam tại ô 2 bám đuổi (cách 3 ô)
        engine.SetPieceDirect(LudoColor.Red, 0, LudoPieceState.OnTrack, trackPosition: 5, stepsTraveled: 5);
        engine.SetPieceDirect(LudoColor.Blue, 0, LudoPieceState.OnTrack, trackPosition: 2, stepsTraveled: 2);

        // Quân Đỏ 1 tại ô an toàn 8 (không thể bị đá)
        engine.SetPieceDirect(LudoColor.Red, 1, LudoPieceState.OnTrack, trackPosition: 8, stepsTraveled: 8);

        var (_, legalMoves) = engine.RollDice();
        Assert.Equal(2, legalMoves.Count);

        var chosen = LudoBot.SelectMove(engine, LudoColor.Red, legalMoves, BotDifficulty.Normal);
        Assert.NotNull(chosen);
        // Quân Đỏ 0 đang gặp nguy hiểm nên phải chạy trước
        Assert.Equal(0, chosen.PieceId);
    }
}
