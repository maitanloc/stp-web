namespace Stp.Core.Games.Snake;

/// <summary>
/// Trình sinh số ngẫu nhiên phục vụ kiểm thử và mô phỏng xác định được (deterministic testing).
/// </summary>
public interface IRandom
{
    int Next(int maxValue);
    int Next(int minValue, int maxValue);
}

/// <summary>
/// Triển khai IRandom sử dụng System.Random.
/// </summary>
public sealed class SystemRandom : IRandom
{
    private readonly Random _random;

    public SystemRandom(Random? random = null)
    {
        _random = random ?? Random.Shared;
    }

    public SystemRandom(int seed)
    {
        _random = new Random(seed);
    }

    public int Next(int maxValue) => _random.Next(maxValue);

    public int Next(int minValue, int maxValue) => _random.Next(minValue, maxValue);
}
