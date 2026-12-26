using System.Text.Json.Serialization;

namespace MasterOfSkips.Domain;

public sealed record LessonResult(
    [property: JsonRequired] Subject Subject,
    [property: JsonRequired] bool Attended,
    [property: JsonRequired] bool Asked);

public sealed class DayResult
{
    public int Day { get; }
    public IReadOnlyList<LessonResult> Lessons { get; }
    public int Score { get; }
    public bool Expelled { get; }

    public DayResult(int day, IReadOnlyList<LessonResult> lessons, int score, bool expelled)
    {
        if (day < 1)
            throw new InvalidDataException($"Неверный номер дня {day}.");

        if (lessons == null || lessons.Any(lesson => lesson == null))
            throw new InvalidDataException($"День {day}. Отсутствуют результаты занятий.");
        var ordered = lessons.OrderBy(lesson => lesson.Subject).ToArray();
        if (!ordered.Select(lesson => lesson.Subject).SequenceEqual(Curriculum.Subjects))
            throw new InvalidDataException($"День {day}. Нужен один результат для каждого предмета.");

        Day = day;
        Lessons = Array.AsReadOnly(ordered);
        Score = score;
        Expelled = expelled;
    }

    public bool Matches(DayResult? other) =>
        other != null && Day == other.Day && Score == other.Score &&
        Expelled == other.Expelled && Lessons.SequenceEqual(other.Lessons);
}
