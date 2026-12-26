namespace MasterOfSkips.Domain;

public interface IRandomSource
{
    T Pick<T>(IReadOnlyList<T> options);
}

public sealed class SeededRandomSource(int seed) : IRandomSource
{
    private readonly Random _random = new Random(seed);

    public T Pick<T>(IReadOnlyList<T> options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.Count == 0)
            throw new ArgumentException("Для выбора нужен хотя бы один вариант.", nameof(options));

        return options[_random.Next(options.Count)];
    }
}
