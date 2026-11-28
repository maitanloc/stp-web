namespace Stp.Core.Games.Ludo;

/// <summary>
/// Trí tuệ nhân tạo (Bot AI) cho Cờ Cá Ngựa "Luân Chuyển Hồ Sơ".
/// Dùng trong chế độ Offline (đấu với 1-3 bot) và dùng trên Server để tự động thay thế người chơi bị mất kết nối.
/// </summary>
public static class LudoBot
{
    /// <summary>
    /// Lựa chọn nước đi tốt nhất từ danh sách các nước đi hợp lệ theo độ khó.
    /// </summary>
    public static LudoMove? SelectMove(
        LudoEngine engine,
        LudoColor botColor,
        IReadOnlyList<LudoMove> legalMoves,
        BotDifficulty difficulty = BotDifficulty.Normal)
    {
        if (legalMoves.Count == 0) return null;
        if (legalMoves.Count == 1) return legalMoves[0];

        // 1. Mức DỄ: Chọn ngẫu nhiên nước đi hợp lệ
        if (difficulty == BotDifficulty.Easy)
        {
            int index = Random.Shared.Next(legalMoves.Count);
            return legalMoves[index];
        }

        // 2. Mức THƯỜNG (Chiến thuật cơ quan tư pháp):
        // Thứ tự ưu tiên chuẩn theo prompt:
        // Đá quân đối thủ > Đưa quân vào đích > Ra quân > Thoát nguy hiểm > Đi quân xa nhất

        // Ưu tiên 1: Đá quân đối thủ (hiệu ứng "Bổ sung hồ sơ")
        var kickMoves = legalMoves.Where(m => m.IsKick).ToList();
        if (kickMoves.Count > 0)
        {
            // Nếu có nhiều nước đá, ưu tiên đá quân đối phương đã đi xa nhất
            return kickMoves
                .OrderByDescending(m => GetOpponentPieceSteps(engine, m.KickedPlayer, m.KickedPieceId))
                .First();
        }

        // Ưu tiên 2: Đưa quân vào đích an toàn (tủ lưu trữ - bậc 6) hoặc tiến sâu trong HomeTrack
        var reachGoalMoves = legalMoves
            .Where(m => m.IsHomeTrack && m.TargetPosition == engine.Rules.HomeTrackCells - 1)
            .ToList();
        if (reachGoalMoves.Count > 0)
        {
            return reachGoalMoves.First();
        }

        var homeTrackMoves = legalMoves
            .Where(m => m.IsHomeTrack)
            .OrderByDescending(m => m.TargetPosition)
            .ToList();
        if (homeTrackMoves.Count > 0)
        {
            return homeTrackMoves.First();
        }

        // Ưu tiên 3: Ra quân khỏi khay chuồng (khi đổ 6)
        var deployMoves = legalMoves.Where(m => m.IsDeploy).ToList();
        if (deployMoves.Count > 0)
        {
            return deployMoves.First();
        }

        // Ưu tiên 4: Thoát nguy hiểm (quân đang bị đối thủ đứng trong phạm vi 1-6 ô sau lưng)
        var dangerEvadeMoves = legalMoves
            .Where(m => !m.IsDeploy && IsPieceInDanger(engine, botColor, m.PieceId))
            .ToList();
        if (dangerEvadeMoves.Count > 0)
        {
            return dangerEvadeMoves.First();
        }

        // Ưu tiên 5: Đi quân đang đi xa nhất để sớm tiến vào đường về đích
        var player = engine.Players.FirstOrDefault(p => p.Color == botColor);
        if (player != null)
        {
            return legalMoves
                .OrderByDescending(m =>
                {
                    var pc = player.Pieces.FirstOrDefault(p => p.Id == m.PieceId);
                    return pc?.StepsTraveled ?? 0;
                })
                .First();
        }

        return legalMoves.First();
    }

    /// <summary>
    /// Kiểm tra xem quân cờ có đang gặp nguy hiểm (có đối thủ ở phía sau 1..6 ô và ô hiện tại không phải ô an toàn).
    /// </summary>
    public static bool IsPieceInDanger(LudoEngine engine, LudoColor myColor, int pieceId)
    {
        var myPlayer = engine.Players.FirstOrDefault(p => p.Color == myColor);
        var myPiece = myPlayer?.Pieces.FirstOrDefault(p => p.Id == pieceId);

        if (myPiece == null || myPiece.State != LudoPieceState.OnTrack || myPiece.TrackPosition < 0)
        {
            return false;
        }

        // Nếu đang đứng trên ô an toàn có sao thì không thể bị đá -> không nguy hiểm
        if (LudoEngine.IsSafeCell(myPiece.TrackPosition))
        {
            return false;
        }

        int myPos = myPiece.TrackPosition;
        int total = engine.Rules.TotalTrackCells; // 52

        // Quét 6 ô phía sau lưng
        for (int stepBehind = 1; stepBehind <= 6; stepBehind++)
        {
            int checkPos = (myPos - stepBehind + total) % total;

            foreach (var opponent in engine.Players)
            {
                if (opponent.Color == myColor) continue;

                var threateningPiece = opponent.Pieces.FirstOrDefault(
                    p => p.State == LudoPieceState.OnTrack && p.TrackPosition == checkPos
                );

                if (threateningPiece != null)
                {
                    // Đối thủ có thể đổ từ 1..6 để đá quân mình
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Lấy tổng số bước mà quân đối thủ đã đi để đo lường độ giá trị khi đá.
    /// </summary>
    private static int GetOpponentPieceSteps(LudoEngine engine, LudoColor? opponentColor, int? pieceId)
    {
        if (!opponentColor.HasValue || !pieceId.HasValue) return 0;
        var opp = engine.Players.FirstOrDefault(p => p.Color == opponentColor.Value);
        var pc = opp?.Pieces.FirstOrDefault(p => p.Id == pieceId.Value);
        return pc?.StepsTraveled ?? 0;
    }
}
