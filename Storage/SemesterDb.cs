using Microsoft.EntityFrameworkCore;

namespace MasterOfSkips.Storage;

internal sealed class SemesterDb(string connectionString) : DbContext
{
    public DbSet<SemesterRow> Semesters => Set<SemesterRow>();
    public DbSet<TeacherRow> Teachers => Set<TeacherRow>();
    public DbSet<DayRow> Days => Set<DayRow>();
    public DbSet<LessonRow> Lessons => Set<LessonRow>();

    protected override void OnConfiguring(DbContextOptionsBuilder options) =>
        options.UseNpgsql(connectionString);

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<TeacherRow>().HasKey(t => new { t.SemesterId, t.Subject });
        model.Entity<TeacherRow>().Property(t => t.Kind).HasConversion<string>();
        model.Entity<DayRow>().HasKey(d => new { d.SemesterId, d.Day });
        model.Entity<DayRow>().ToTable(table => table.HasCheckConstraint(
            "CK_Days_Outcome", "(\"Score\" IS NULL) = (\"Expelled\" IS NULL)"));
        model.Entity<LessonRow>().HasKey(l => new { l.SemesterId, l.Day, l.Subject });

        model.Entity<SemesterRow>().HasMany(s => s.Teachers).WithOne().HasForeignKey(t => t.SemesterId);
        model.Entity<SemesterRow>().HasMany(s => s.Days).WithOne().HasForeignKey(d => d.SemesterId);
        model.Entity<DayRow>().HasMany(d => d.Lessons).WithOne().HasForeignKey(l => new { l.SemesterId, l.Day });
    }
}

internal sealed class SemesterRow
{
    public int Id { get; set; }
    public int Seed { get; init; }
    public required string Strategy { get; init; }
    public List<TeacherRow> Teachers { get; init; } = [];
    public List<DayRow> Days { get; init; } = [];
}
