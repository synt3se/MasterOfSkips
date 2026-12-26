namespace MasterOfSkips.Domain;

internal sealed class Student(ISkipStrategy strategy, IReadOnlyList<DayResult> completedDays)
{
    private const int DailyPastryPoints = 1;
    private readonly ISkipStrategy _strategy = strategy ?? throw new ArgumentNullException(nameof(strategy));
    private readonly Observations _observations = new Observations(completedDays);

    public int Score { get; private set; } = completedDays.LastOrDefault()?.Score ?? 0;

    public IReadOnlyList<Subject> PlanDay(int day)
    {
        var plan = _strategy.DecideDay(day, _observations);
        if (plan == null || plan.Length != Curriculum.Subjects.Count)
            throw new InvalidOperationException("Стратегия должна выбрать посещение для каждого предмета.");

        return Curriculum.Subjects.Where(subject => plan[(int)subject]).ToArray();
    }

    public static int CalculateScore(int previousScore, IReadOnlyList<LessonResult> lessons, bool expelled)
    {
        if (expelled) return 0;
        int skipped = lessons.Count(lesson => !lesson.Attended);
        return previousScore + DailyPastryPoints + skipped;
    }

    public void FinishDay(DayResult result)
    {
        _observations.AddDay(result);
        Score = result.Score;
    }

    private sealed class Observations : IReadOnlyStudentHistory
    {
        // null означает прогул. На посещённой паре ответ всегда true или false.
        private readonly List<bool?[]> _days = [];

        public Observations(IReadOnlyList<DayResult> completedDays)
        {
            DayResult? previous = null;
            foreach (var day in completedDays)
            {
                if (day == null) throw new InvalidDataException("В сохранении отсутствует результат дня.");
                History.CheckNextDay(previous, day.Day);
                AddDay(day);
                previous = day;
            }
        }

        public void AddDay(DayResult result)
        {
            var answers = result.Lessons.Select(lesson => lesson.Attended ? lesson.Asked : (bool?)null);
            _days.Add(answers.ToArray());
        }

        public bool Attended(int day, Subject subject) => WasAsked(day, subject).HasValue;

        public bool? WasAsked(int day, Subject subject)
        {
            Curriculum.CheckSubject(subject);
            if (day < 1 || day > _days.Count) return null;
            return _days[day - 1][(int)subject];
        }
    }
}
