namespace MasterOfSkips.Domain;

public sealed class Semester(ISkipStrategy strategy, IReadOnlyList<ITeacher> teachers,
    ISemesterHistory history, IReadOnlyList<DayResult> completedDays)
{
    private readonly ISemesterHistory _history = history ?? throw new ArgumentNullException(nameof(history));
    private readonly Student _student = new Student(strategy, completedDays);
    private readonly Classroom _classroom = new Classroom(teachers);

    public DayResult? LastDay { get; private set; } = completedDays.LastOrDefault();
    public int NextDay => (LastDay?.Day ?? 0) + 1;
    public int Score => _student.Score;
    public bool Expelled => LastDay?.Expelled ?? false;

    public async Task<DayResult> PlayDayAsync()
    {
        if (Expelled)
            throw new InvalidOperationException("После отчисления семестр окончен.");

        int day = NextDay;
        await _history.StartDayAsync(day);
        var attendance = _student.PlanDay(day);
        var lessons = await _classroom.ConductLessonsAsync(day, attendance);

        bool expelled = DeanOffice.MustExpel(lessons);
        int score = Student.CalculateScore(Score, lessons, expelled);

        var expected = new DayResult(day, lessons, score, expelled);
        var result = await _history.FinishDayAsync(expected);
        if (!expected.Matches(result))
            throw new InvalidDataException($"История подтвердила другой результат дня {day}.");

        _student.FinishDay(result);
        LastDay = result;
        return result;
    }
}
