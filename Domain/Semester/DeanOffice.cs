namespace MasterOfSkips.Domain;

public static class DeanOffice
{
    public static bool MustExpel(IReadOnlyList<LessonResult> lessons) =>
        lessons.Any(lesson => !lesson.Attended && lesson.Asked);
}
