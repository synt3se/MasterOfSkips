using System.Text.Json.Serialization;

namespace MasterOfSkips.Messaging;

public sealed record HistoryMode(string Profile, string Database, string? Queue);
public sealed record Attendance([property: JsonRequired] bool Attended);
public sealed record TeacherAnswer([property: JsonRequired] bool Asked);

public sealed record LessonReported(
    [property: JsonRequired] int SemesterId,
    [property: JsonRequired] int Day,
    [property: JsonRequired] LessonResult Lesson);

public sealed record AllLessonsRecorded(int SemesterId, int Day);

public static class Queues
{
    public static string Lessons => Environment.GetEnvironmentVariable("SKIPS_QUEUE") ?? "skips-lessons";
    public static string Notifications => Lessons + "-recorded";
}
