namespace MasterOfSkips.App;

internal sealed class HttpTeacher(IHttpClientFactory clients, int semesterId,
    Subject subject, CancellationToken token) : ITeacher
{
    public Subject Subject { get; } = subject;

    public static IReadOnlyList<ITeacher> CreateAll(
        IHttpClientFactory clients, int semesterId, CancellationToken token) =>
        Curriculum.Subjects.Select(s => new HttpTeacher(clients, semesterId, s, token)).ToArray();

    public async Task<LessonResult> ConductLessonAsync(int day, bool attended)
    {
        using var client = clients.CreateClient(Subject.ToString());
        string url = $"semesters/{semesterId}/days/{day}";
        using var response = await client.PostAsJsonAsync(url, new Attendance(attended), token);
        response.EnsureSuccessStatusCode();
        var lesson = await response.Content.ReadFromJsonAsync<LessonResult>(AppServices.Json, token);
        if (lesson == null || lesson.Subject != Subject || lesson.Attended != attended)
            throw new InvalidDataException($"Неверный ответ преподавателя. День {day}, предмет {Subject}.");
        return lesson;
    }
}
