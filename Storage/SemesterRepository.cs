using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MasterOfSkips.Storage;

public sealed class SemesterRepository(string connectionString)
{
    public string DatabaseName => new NpgsqlConnectionStringBuilder(connectionString).Database
        ?? throw new InvalidOperationException("Укажите Database в SKIPS_DB.");

    public async Task InitializeAsync()
    {
        await using var db = new SemesterDb(connectionString);
        if (await db.Database.EnsureCreatedAsync()) return;

        // EnsureCreated не меняет старую схему, в которой день сразу имел итог.
        bool supportsOpenDays = await db.Database.SqlQuery<bool>($"""
            SELECT COUNT(*) = 2 AS "Value" FROM information_schema.columns
            WHERE table_schema = current_schema() AND table_name = 'Days'
              AND column_name IN ('Score', 'Expelled') AND is_nullable = 'YES'
            """).SingleAsync();
        if (!supportsOpenDays)
            throw new InvalidOperationException("Схема базы не поддерживает незавершённые дни. Укажите новую пустую БД.");
    }

    public async Task<SavedSemester> CreateAsync(int seed, string strategy, IReadOnlyList<TeacherAssignment> assignments)
    {
        var ordered = assignments.OrderBy(assignment => assignment.Subject).ToArray();
        CheckSubjects(ordered.Select(assignment => assignment.Subject));
        var semester = new SemesterRow
        {
            Seed = seed,
            Strategy = strategy,
            Teachers = ordered.Select(assignment => TeacherRow.FromAssignment(assignment, seed)).ToList()
        };

        await using var db = new SemesterDb(connectionString);
        db.Semesters.Add(semester);
        await db.SaveChangesAsync();
        return new SavedSemester(semester.Id, seed, strategy, ordered, []);
    }

    public async Task<SavedSemester> LoadAsync(int id)
    {
        await using var db = new SemesterDb(connectionString);
        var saved = await db.Semesters.AsNoTracking().AsSplitQuery()
            .Include(s => s.Teachers)
            .Include(s => s.Days.Where(d => d.Score != null)).ThenInclude(d => d.Lessons)
            .SingleOrDefaultAsync(s => s.Id == id)
            ?? throw new KeyNotFoundException($"Семестр {id} не найден.");

        var ordered = saved.Teachers.OrderBy(t => t.Subject).ToArray();
        CheckSubjects(ordered.Select(t => t.Subject));
        var assignments = ordered.Select(row => row.ReadRule(saved.Seed).ToAssignment(row.Subject)).ToArray();
        var days = saved.Days.OrderBy(row => row.Day).Select(row => row.ToResult()).ToList();
        if (days.Count > Curriculum.SemesterLengthDays)
            throw new InvalidDataException($"День {days.Count} за пределами семестра.");
        return new SavedSemester(id, saved.Seed, saved.Strategy, assignments, days);
    }

    public PostgresDayRepository GetDayRepository(int id) => new PostgresDayRepository(connectionString, id);

    public async Task<TeacherRuleData> LoadRuleAsync(int id, Subject subject)
    {
        await using var db = new SemesterDb(connectionString);
        var saved = await db.Semesters.AsNoTracking()
            .Include(s => s.Teachers.Where(t => t.Subject == subject))
            .SingleOrDefaultAsync(s => s.Id == id)
            ?? throw new KeyNotFoundException($"Семестр {id} не найден.");
        var row = saved.Teachers.SingleOrDefault()
            ?? throw new KeyNotFoundException($"В семестре {id} нет преподавателя по предмету {subject}.");
        var rule = row.ReadRule(saved.Seed);
        // Проверяем, что правило можно восстановить, до отправки преподавателю.
        rule.ToAssignment(subject);
        return rule;
    }

    private static void CheckSubjects(IEnumerable<Subject> subjects)
    {
        if (!subjects.SequenceEqual(Curriculum.Subjects))
            throw new InvalidDataException("Для каждого предмета нужен ровно один преподаватель.");
    }
}
