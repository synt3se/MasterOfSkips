using Microsoft.EntityFrameworkCore;

namespace MasterOfSkips.Storage;

public sealed class PostgresDayRepository(string connectionString, int semesterId) : IDayRepository
{
    public async Task<bool> IsDayOpenAsync(int day)
    {
        await using var db = new SemesterDb(connectionString);
        return await db.Days.AnyAsync(d => d.SemesterId == semesterId && d.Day == day && d.Score == null);
    }

    public async Task<DayResult?> FindDayAsync(int day)
    {
        await using var db = new SemesterDb(connectionString);
        var row = await db.Days.AsNoTracking().Include(d => d.Lessons)
            .SingleOrDefaultAsync(d => d.SemesterId == semesterId && d.Day == day && d.Score != null);
        return row?.ToResult();
    }

    public async Task<DayResult?> GetLastCompletedDayAsync()
    {
        await using var db = new SemesterDb(connectionString);
        var row = await db.Days.AsNoTracking().Include(d => d.Lessons)
            .Where(d => d.SemesterId == semesterId && d.Score != null)
            .OrderByDescending(d => d.Day)
            .FirstOrDefaultAsync();
        return row?.ToResult();
    }

    public async Task CreateDayAsync(int day)
    {
        if (day > Curriculum.SemesterLengthDays)
            throw new InvalidDataException($"День {day} за пределами семестра.");

        await using var db = new SemesterDb(connectionString);
        int inserted = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "Days" ("SemesterId", "Day")
            SELECT "Id", {day} FROM "Semesters" WHERE "Id" = {semesterId}
            ON CONFLICT ("SemesterId", "Day") DO NOTHING
            """);
        if (inserted == 0 && !await db.Semesters.AnyAsync(s => s.Id == semesterId))
            throw new KeyNotFoundException($"Семестр {semesterId} не найден.");
    }

    public async Task<LessonResult> AddLessonIfMissingAsync(int day, LessonResult lesson)
    {
        await using var db = new SemesterDb(connectionString);
        // Записываем только в открытый день. Повтор не меняет первый ответ.
        int inserted = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO "Lessons" ("SemesterId", "Day", "Subject", "Attended", "Asked")
            SELECT "SemesterId", "Day", {(int)lesson.Subject}, {lesson.Attended}, {lesson.Asked}
            FROM "Days"
            WHERE "SemesterId" = {semesterId} AND "Day" = {day} AND "Score" IS NULL
            ON CONFLICT ("SemesterId", "Day", "Subject") DO NOTHING
            """);
        if (inserted == 1) return lesson;

        var saved = await db.Lessons.FindAsync(semesterId, day, lesson.Subject);
        if (saved == null) throw new InvalidOperationException($"День {day} не открыт.");
        return saved.ToResult();
    }

    public async Task<int> CountLessonsAsync(int day)
    {
        await using var db = new SemesterDb(connectionString);
        return await db.Days.Where(d => d.SemesterId == semesterId && d.Day == day)
            .Select(d => d.Lessons.Count).SingleAsync();
    }

    public async Task<IReadOnlyList<LessonResult>> LoadLessonsAsync(int day)
    {
        await using var db = new SemesterDb(connectionString);
        var row = await db.Days.AsNoTracking().Include(d => d.Lessons)
            .SingleAsync(d => d.SemesterId == semesterId && d.Day == day);
        return row.Lessons.Select(lesson => lesson.ToResult()).ToArray();
    }

    public async Task<DayResult> SaveDayOutcomeAsync(DayResult result)
    {
        await using var db = new SemesterDb(connectionString);
        var day = db.Days.Where(d => d.SemesterId == semesterId && d.Day == result.Day);
        // Если итог уже записали, условие не даст его заменить.
        int updated = await day.Where(d => d.Score == null).ExecuteUpdateAsync(setters => setters
            .SetProperty(d => d.Score, result.Score)
            .SetProperty(d => d.Expelled, result.Expelled));

        if (updated == 1) return result;
        var saved = await day.AsNoTracking().Include(d => d.Lessons).SingleAsync();
        return saved.ToResult();
    }
}
