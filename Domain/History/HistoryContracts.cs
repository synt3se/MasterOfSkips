namespace MasterOfSkips.Domain;

public interface ISemesterHistory
{
    Task StartDayAsync(int day);
    Task<DayResult> FinishDayAsync(DayResult expected);
}

public interface ITeacherHistory
{
    Task<IReadOnlyList<Subject>> GetSubjectsAskedYesterdayAsync(int today);
}

public interface ILessonReporter
{
    Task ReportLessonResultAsync(int day, LessonResult lesson);
}

public interface IDayRepository
{
    Task<DayResult?> GetLastCompletedDayAsync();
    Task CreateDayAsync(int day);
    Task<LessonResult> AddLessonIfMissingAsync(int day, LessonResult lesson);
    Task<int> CountLessonsAsync(int day);
    Task<IReadOnlyList<LessonResult>> LoadLessonsAsync(int day);
    Task<DayResult> SaveDayOutcomeAsync(DayResult result);
}
