namespace MasterOfSkips.Domain;

internal sealed class Classroom
{
    private readonly ITeacher[] _teachers;

    public Classroom(IReadOnlyList<ITeacher> teachers)
    {
        if (teachers.Any(teacher => teacher == null))
            throw new ArgumentException("В списке отсутствует преподаватель.", nameof(teachers));

        _teachers = teachers.OrderBy(teacher => teacher.Subject).ToArray();
        if (!_teachers.Select(teacher => teacher.Subject).SequenceEqual(Curriculum.Subjects))
            throw new ArgumentException("Для каждого предмета нужен ровно один преподаватель.", nameof(teachers));
    }

    public async Task<IReadOnlyList<LessonResult>> ConductLessonsAsync(int day, IReadOnlyList<Subject> attendance)
    {
        var lessons = new List<LessonResult>();
        foreach (var teacher in _teachers)
        {
            bool attended = attendance.Contains(teacher.Subject);
            var lesson = await teacher.ConductLessonAsync(day, attended);
            lessons.Add(lesson);
        }

        return lessons;
    }
}
