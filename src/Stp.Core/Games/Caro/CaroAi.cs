namespace Stp.Core.Games.Caro;

/// <summary>
/// Trí tuệ nhân tạo (AI) chơi Caro với 3 cấp độ:
/// 1. Dễ (Easy): Ngẫu nhiên trong vùng lân cận các quân đã có, có chút khả năng chặn khi đối thủ có 4 quân.
/// 2. Vừa (Medium): Chấm điểm heuristic từng ô trống dựa trên các mẫu cờ chuỗi 2/3/4 mở/chặn của mình và đối thủ.
///    Ưu tiên: Thắng ngay > Chặn thua ngay > Tạo 4 mở > Tạo 3-3.
/// 3. Khó (Hard): Minimax độ sâu 2-3 kết hợp cắt tỉa Alpha-Beta, sắp xếp nước đi theo heuristic để cắt nhánh sớm,
///    giới hạn thời gian 1.5s và hỗ trợ CancellationToken khi chạy Task.Run.
/// </summary>
public static class CaroAi
{
    private static readonly int[][] Directions = [ [0, 1], [1, 0], [1, 1], [1, -1] ];

    public static async Task<(int R, int C)?> ComputeBestMoveAsync(
        CaroEngine engine,
        CaroAiLevel level,
        CancellationToken cancellationToken = default)
    {
        if (engine.IsGameOver) return null;

        return await Task.Run(() => ComputeBestMove(engine, level, cancellationToken), cancellationToken);
    }

    public static (int R, int C) ComputeBestMove(
        CaroEngine engine,
        CaroAiLevel level,
        CancellationToken cancellationToken = default)
    {
        var candidates = engine.GetCandidateMoves(radius: 2);
        if (candidates.Count == 0)
        {
            return (CaroEngine.BoardSize / 2, CaroEngine.BoardSize / 2);
        }

        return level switch
        {
            CaroAiLevel.Easy => ComputeEasyMove(engine, candidates),
            CaroAiLevel.Medium => ComputeMediumMove(engine, candidates, cancellationToken),
            CaroAiLevel.Hard => ComputeHardMove(engine, candidates, cancellationToken),
            _ => ComputeMediumMove(engine, candidates, cancellationToken)
        };
    }

    private static (int R, int C) ComputeEasyMove(CaroEngine engine, List<CaroPoint> candidates)
    {
        char myPiece = engine.CurrentTurn;
        char oppPiece = myPiece == 'X' ? 'O' : 'X';

        // Có chút khả năng phát hiện nước thắng ngay hoặc chặn 4 quân đối thủ (tỉ lệ 60%)
        if (Random.Shared.Next(100) < 60)
        {
            foreach (var p in candidates)
            {
                if (engine.SimulateWin(p.R, p.C, myPiece)) return (p.R, p.C);
            }
            foreach (var p in candidates)
            {
                if (engine.SimulateWin(p.R, p.C, oppPiece)) return (p.R, p.C);
            }
        }

        // Ngẫu nhiên quanh quân cờ hiện có
        var chosen = candidates[Random.Shared.Next(candidates.Count)];
        return (chosen.R, chosen.C);
    }

    private static (int R, int C) ComputeMediumMove(
        CaroEngine engine,
        List<CaroPoint> candidates,
        CancellationToken cancellationToken)
    {
        char myPiece = engine.CurrentTurn;
        char oppPiece = myPiece == 'X' ? 'O' : 'X';

        // 1. Thắng ngay lập tức
        foreach (var p in candidates)
        {
            if (engine.SimulateWin(p.R, p.C, myPiece)) return (p.R, p.C);
        }

        // 2. Chặn thua ngay lập tức (đối thủ chuẩn bị có 5 quân)
        foreach (var p in candidates)
        {
            if (engine.SimulateWin(p.R, p.C, oppPiece)) return (p.R, p.C);
        }

        // 3. Đánh giá Heuristic từng ô
        CaroPoint best = candidates[0];
        long maxScore = long.MinValue;

        foreach (var p in candidates)
        {
            if (cancellationToken.IsCancellationRequested) break;

            long attack = EvaluateCellPatterns(engine, p.R, p.C, myPiece);
            long defense = EvaluateCellPatterns(engine, p.R, p.C, oppPiece);

            // Tấn công nhân hệ số 1.25 để chủ động tạo chuỗi thắng
            long total = (attack * 5 / 4) + defense;

            if (total > maxScore)
            {
                maxScore = total;
                best = p;
            }
        }

        return (best.R, best.C);
    }

    private static (int R, int C) ComputeHardMove(
        CaroEngine engine,
        List<CaroPoint> candidates,
        CancellationToken cancellationToken)
    {
        char myPiece = engine.CurrentTurn;
        char oppPiece = myPiece == 'X' ? 'O' : 'X';

        // 1. Thắng ngay
        foreach (var p in candidates)
        {
            if (engine.SimulateWin(p.R, p.C, myPiece)) return (p.R, p.C);
        }

        // 2. Chặn thua ngay
        foreach (var p in candidates)
        {
            if (engine.SimulateWin(p.R, p.C, oppPiece)) return (p.R, p.C);
        }

        // 3. Sắp xếp sơ bộ các ứng viên bằng heuristic để tỉa nhánh Alpha-Beta sớm
        var scoredCandidates = candidates
            .Select(p => new
            {
                Point = p,
                Score = (EvaluateCellPatterns(engine, p.R, p.C, myPiece) * 5 / 4) + EvaluateCellPatterns(engine, p.R, p.C, oppPiece)
            })
            .OrderByDescending(x => x.Score)
            .Take(12) // Giới hạn 12 nước đi hứa hẹn nhất để tính sâu
            .Select(x => x.Point)
            .ToList();

        if (scoredCandidates.Count == 0)
        {
            return (CaroEngine.BoardSize / 2, CaroEngine.BoardSize / 2);
        }

        CaroPoint bestMove = scoredCandidates[0];
        long alpha = long.MinValue;
        long beta = long.MaxValue;

        var sim = engine.Clone();
        var startTime = DateTime.UtcNow;
        var timeLimit = TimeSpan.FromMilliseconds(1500);

        foreach (var p in scoredCandidates)
        {
            if (cancellationToken.IsCancellationRequested || (DateTime.UtcNow - startTime) > timeLimit)
                break;

            sim.SetCellDirect(p.R, p.C, myPiece);
            long val = Minimax(sim, depth: 2, isMaximizing: false, myPiece, oppPiece, alpha, beta, startTime, timeLimit, cancellationToken);
            sim.SetCellDirect(p.R, p.C, ' ');

            if (val > alpha)
            {
                alpha = val;
                bestMove = p;
            }
        }

        return (bestMove.R, bestMove.C);
    }

    private static long Minimax(
        CaroEngine sim,
        int depth,
        bool isMaximizing,
        char myPiece,
        char oppPiece,
        long alpha,
        long beta,
        DateTime startTime,
        TimeSpan timeLimit,
        CancellationToken ct)
    {
        if (depth == 0 || ct.IsCancellationRequested || (DateTime.UtcNow - startTime) > timeLimit)
        {
            return EvaluateBoardScore(sim, myPiece, oppPiece);
        }

        var candidates = sim.GetCandidateMoves(radius: 1).Take(8).ToList();
        if (candidates.Count == 0) return 0;

        char piece = isMaximizing ? myPiece : oppPiece;

        if (isMaximizing)
        {
            long maxEval = long.MinValue;
            foreach (var p in candidates)
            {
                sim.SetCellDirect(p.R, p.C, piece);
                if (sim.CheckWinAt(p.R, p.C) != null)
                {
                    sim.SetCellDirect(p.R, p.C, ' ');
                    return 1_000_000 + depth;
                }

                long eval = Minimax(sim, depth - 1, false, myPiece, oppPiece, alpha, beta, startTime, timeLimit, ct);
                sim.SetCellDirect(p.R, p.C, ' ');

                maxEval = Math.Max(maxEval, eval);
                alpha = Math.Max(alpha, eval);
                if (beta <= alpha) break;
            }
            return maxEval;
        }
        else
        {
            long minEval = long.MaxValue;
            foreach (var p in candidates)
            {
                sim.SetCellDirect(p.R, p.C, piece);
                if (sim.CheckWinAt(p.R, p.C) != null)
                {
                    sim.SetCellDirect(p.R, p.C, ' ');
                    return -1_000_000 - depth;
                }

                long eval = Minimax(sim, depth - 1, true, myPiece, oppPiece, alpha, beta, startTime, timeLimit, ct);
                sim.SetCellDirect(p.R, p.C, ' ');

                minEval = Math.Min(minEval, eval);
                beta = Math.Min(beta, eval);
                if (beta <= alpha) break;
            }
            return minEval;
        }
    }

    private static long EvaluateBoardScore(CaroEngine engine, char myPiece, char oppPiece)
    {
        long score = 0;
        for (int r = 0; r < CaroEngine.BoardSize; r++)
        {
            for (int c = 0; c < CaroEngine.BoardSize; c++)
            {
                char cell = engine[r, c];
                if (cell == myPiece) score += EvaluateCellPatterns(engine, r, c, myPiece);
                else if (cell == oppPiece) score -= EvaluateCellPatterns(engine, r, c, oppPiece);
            }
        }
        return score;
    }

    public static long EvaluateCellPatterns(CaroEngine engine, int r, int c, char piece)
    {
        long score = 0;

        foreach (var dir in Directions)
        {
            int count = 1;
            int openEnds = 0;

            // Hướng tiến
            int step = 1;
            while (true)
            {
                int nr = r + dir[0] * step;
                int nc = c + dir[1] * step;
                if (nr < 0 || nr >= CaroEngine.BoardSize || nc < 0 || nc >= CaroEngine.BoardSize) break;
                if (engine[nr, nc] == piece) count++;
                else
                {
                    if (engine[nr, nc] == ' ') openEnds++;
                    break;
                }
                step++;
            }

            // Hướng lùi
            step = 1;
            while (true)
            {
                int nr = r - dir[0] * step;
                int nc = c - dir[1] * step;
                if (nr < 0 || nr >= CaroEngine.BoardSize || nc < 0 || nc >= CaroEngine.BoardSize) break;
                if (engine[nr, nc] == piece) count++;
                else
                {
                    if (engine[nr, nc] == ' ') openEnds++;
                    break;
                }
                step++;
            }

            // Mẫu điểm chuẩn Caro
            if (count >= 5) score += 500_000;
            else if (count == 4) score += openEnds == 2 ? 60_000 : (openEnds == 1 ? 8_000 : 0);
            else if (count == 3) score += openEnds == 2 ? 5_000 : (openEnds == 1 ? 600 : 0);
            else if (count == 2) score += openEnds == 2 ? 400 : (openEnds == 1 ? 50 : 0);
        }

        return score;
    }
}
