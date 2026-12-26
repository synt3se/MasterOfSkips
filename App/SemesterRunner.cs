namespace MasterOfSkips.App;

internal static class SemesterRunner
{
    internal static bool IsFinished(DayResult? last) =>
        last != null && (last.Expelled || last.Day >= Curriculum.SemesterLengthDays);

    public static async Task RunAsync(Semester semester, int? saveId, int days, CancellationToken token)
    {
        if (saveId != null)
            Console.WriteLine($"Семестр {saveId}. Сохранено дней: {semester.NextDay - 1}.");

        try { PrintDay(await PlayDaysAsync(semester, days, token)); }
        finally
        {
            if (saveId != null && !IsFinished(semester.LastDay))
                Console.WriteLine($"Продолжить: resume {saveId}");
        }
    }

    public static async Task<DayResult> PlayDaysAsync(Semester semester, int days, CancellationToken token = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);
        if (IsFinished(semester.LastDay)) throw new InvalidOperationException("Семестр уже завершён.");

        DayResult last;
        do
        {
            token.ThrowIfCancellationRequested();
            last = await semester.PlayDayAsync();
            days--;
        } while (days > 0 && !IsFinished(last));
        return last;
    }

    public static async Task RunTimedAsync(Semester semester, CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(token))
        {
            var day = await semester.PlayDayAsync();
            PrintDay(day);
            if (day.Expelled) return;
        }
    }

    private static void PrintDay(DayResult result)
    {
        string state = result.Expelled ? " - отчислен" : "";
        double average = (double)result.Score / result.Day;
        Console.WriteLine($"День {result.Day}{state}. Удовольствие: {result.Score}. Среднее за день: {average:F2}.");
    }

    public static async Task PrintStatsAsync(ISkipStrategy strategy, CancellationToken token)
    {
        const int count = 1000;
        int completed = 0;
        int total = 0;
        for (int seed = 0; seed < count; seed++)
        {
            var semester = SemesterFactory.CreateLocal(seed, strategy);
            var last = await PlayDaysAsync(semester, Curriculum.SemesterLengthDays, token);
            total += last.Score;
            if (!last.Expelled) completed++;
        }
        double average = (double)total / count;
        Console.WriteLine($"{strategy.Name}: средний балл {average:F2}, завершили {completed}/{count}.");
    }
}
