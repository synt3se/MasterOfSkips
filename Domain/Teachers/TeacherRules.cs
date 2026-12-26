namespace MasterOfSkips.Domain;

public interface ITeacherRule
{
    bool ShouldAsk(int day, IReadOnlyList<Subject> askedYesterday);
}

public sealed class CoinRule(ICoin coin) : ITeacherRule
{
    public ICoin Coin { get; } = coin ?? throw new ArgumentNullException(nameof(coin));

    public bool ShouldAsk(int day, IReadOnlyList<Subject> askedYesterday) => Coin.Flip(day);
}

public sealed class CopyRule(Subject source) : ITeacherRule
{
    public Subject Source { get; } = Curriculum.CheckSubject(source);

    public bool ShouldAsk(int day, IReadOnlyList<Subject> askedYesterday) => askedYesterday.Contains(Source);
}

public sealed class XorRule : ITeacherRule
{
    public Subject First { get; }
    public Subject Second { get; }

    public XorRule(Subject first, Subject second)
    {
        First = Curriculum.CheckSubject(first);
        Second = Curriculum.CheckSubject(second);
        if (first == second)
            throw new ArgumentException("Для XOR нужны два разных предмета.", nameof(second));
    }

    // Спрашиваем, если вчера спросили ровно по одному из двух предметов.
    public bool ShouldAsk(int day, IReadOnlyList<Subject> askedYesterday) =>
        askedYesterday.Contains(First) != askedYesterday.Contains(Second);
}
