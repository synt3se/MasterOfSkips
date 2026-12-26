namespace MasterOfSkips.Domain;

public interface ICoin
{
    bool Flip(int day);
}

public sealed class SeededCoin(int seed, Subject subject) : ICoin
{
    public int Seed { get; } = seed;
    public Subject Subject { get; } = Curriculum.CheckSubject(subject);

    public bool Flip(int day)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(day, 1);

        // Один и тот же урок даёт один ответ при любом порядке вызовов.
        ulong lessonNumber = (ulong)day * (ulong)Curriculum.Subjects.Count + (uint)Subject;
        return (SplitMix64((uint)Seed, lessonNumber) & 1) != 0;
    }

    private static ulong SplitMix64(uint seed, ulong index)
    {
        // Коэффициенты и сдвиги алгоритма SplitMix64 сохраняют последовательность прежних семестров.
        const ulong increment = 0x9E3779B97F4A7C15UL;
        const ulong firstMultiplier = 0xBF58476D1CE4E5B9UL;
        const ulong secondMultiplier = 0x94D049BB133111EBUL;
        unchecked
        {
            ulong value = seed + increment * index;
            value = (value ^ (value >> 30)) * firstMultiplier;
            value = (value ^ (value >> 27)) * secondMultiplier;
            return value ^ (value >> 31);
        }
    }
}
