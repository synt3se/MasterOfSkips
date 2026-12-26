namespace MasterOfSkips.Domain;

public sealed class History(IDayRepository repository) : ISemesterHistory, ITeacherHistory, ILessonReporter
{
    public async Task StartDayAsync(int day)
    {
        CheckNextDay(await repository.GetLastCompletedDayAsync(), day);
        await repository.CreateDayAsync(day);
    }

    public async Task<IReadOnlyList<Subject>> GetSubjectsAskedYesterdayAsync(int today)
    {
        var yesterday = await repository.GetLastCompletedDayAsync();
        CheckNextDay(yesterday, today);
        if (yesterday == null) return Array.Empty<Subject>();

        return yesterday.Lessons.Where(lesson => lesson.Asked)
                                .Select(lesson => lesson.Subject).ToArray();
    }

    public async Task ReportLessonResultAsync(int day, LessonResult lesson)
    {
        Curriculum.CheckSubject(lesson.Subject);
        var saved = await repository.AddLessonIfMissingAsync(day, lesson);
        if (saved != lesson)
            throw new InvalidOperationException($"Другой ответ по предмету {lesson.Subject} за день {day}.");
    }

    public async Task<bool> AreAllLessonsRecordedAsync(int day)
    {
        int count = await repository.CountLessonsAsync(day);
        return count == Curriculum.Subjects.Count;
    }

    public async Task<DayResult> FinishDayAsync(DayResult expected)
    {
        var lessons = await repository.LoadLessonsAsync(expected.Day);
        var recorded = new DayResult(expected.Day, lessons, expected.Score, expected.Expelled);
        if (!expected.Matches(recorded))
            throw new InvalidDataException($"Занятия за день {expected.Day} не совпадают с историей.");

        var saved = await repository.SaveDayOutcomeAsync(recorded);
        if (!expected.Matches(saved))
            throw new InvalidOperationException("День уже завершён с другим итогом.");
        return saved;
    }

    internal static void CheckNextDay(DayResult? previous, int day)
    {
        if (previous?.Expelled == true)
            throw new InvalidDataException("После отчисления семестр окончен.");
        int expected = (previous?.Day ?? 0) + 1;
        if (day != expected)
            throw new InvalidDataException($"Ожидался день {expected}, получен {day}.");
    }
}
