namespace MasterOfSkips.Domain;

public sealed class InMemoryDayRepository : IDayRepository
{
    private readonly List<DayResult> _completed = [];
    private Dictionary<Subject, LessonResult>? _currentLessons;

    public IReadOnlyList<DayResult> LoadCompletedDays() => _completed.ToArray();

    public Task<DayResult?> GetLastCompletedDayAsync() => Task.FromResult(_completed.LastOrDefault());

    public Task CreateDayAsync(int day)
    {
        if (day != _completed.Count + 1)
            throw new InvalidOperationException($"Нельзя открыть день {day}.");
        _currentLessons ??= new Dictionary<Subject, LessonResult>();
        return Task.CompletedTask;
    }

    public Task<LessonResult> AddLessonIfMissingAsync(int day, LessonResult lesson)
    {
        var completed = FindCompletedDay(day);
        if (completed != null)
            return Task.FromResult(completed.Lessons[(int)lesson.Subject]);

        var lessons = RequireOpenDay(day);
        lessons.TryAdd(lesson.Subject, lesson);
        return Task.FromResult(lessons[lesson.Subject]);
    }

    public Task<int> CountLessonsAsync(int day)
    {
        int count = FindCompletedDay(day)?.Lessons.Count ?? RequireOpenDay(day).Count;
        return Task.FromResult(count);
    }

    public Task<IReadOnlyList<LessonResult>> LoadLessonsAsync(int day)
    {
        var lessons = FindCompletedDay(day)?.Lessons ?? RequireOpenDay(day).Values.ToArray();
        return Task.FromResult(lessons);
    }

    public Task<DayResult> SaveDayOutcomeAsync(DayResult result)
    {
        var completed = FindCompletedDay(result.Day);
        if (completed != null) return Task.FromResult(completed);

        RequireOpenDay(result.Day);
        _completed.Add(result);
        _currentLessons = null;
        return Task.FromResult(result);
    }

    private DayResult? FindCompletedDay(int day) => _completed.ElementAtOrDefault(day - 1);

    private Dictionary<Subject, LessonResult> RequireOpenDay(int day)
    {
        if (_currentLessons == null || day != _completed.Count + 1)
            throw new InvalidOperationException($"День {day} не открыт.");
        return _currentLessons;
    }
}
