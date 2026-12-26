namespace MasterOfSkips.Storage;

internal sealed class DayRow
{
    public int SemesterId { get; init; }
    public int Day { get; init; }
    public int? Score { get; set; }
    public bool? Expelled { get; set; }
    public List<LessonRow> Lessons { get; init; } = new List<LessonRow>();

    public DayResult ToResult()
    {
        if (Score == null || Expelled == null)
            throw new InvalidOperationException($"День {Day} ещё не завершён.");

        var lessons = Lessons.Select(lesson => lesson.ToResult()).ToArray();
        return new DayResult(Day, lessons, Score.Value, Expelled.Value);
    }
}

internal sealed class LessonRow
{
    public int SemesterId { get; init; }
    public int Day { get; init; }
    public Subject Subject { get; init; }
    public bool Attended { get; init; }
    public bool Asked { get; init; }

    public LessonResult ToResult() => new LessonResult(Subject, Attended, Asked);
}
