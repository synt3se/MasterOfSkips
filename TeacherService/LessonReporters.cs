using MassTransit;
using MasterOfSkips.Messaging;

namespace MasterOfSkips.TeacherService;

internal sealed class HttpLessonReporter(HttpClient history, int semesterId, CancellationToken token)
    : ILessonReporter
{
    public async Task ReportLessonResultAsync(int day, LessonResult lesson)
    {
        var report = new LessonReported(semesterId, day, lesson);
        using var response = await history.PostAsJsonAsync("/internal/lessons", report, token);
        response.EnsureSuccessStatusCode();
    }
}

internal sealed class QueueLessonReporter(ISendEndpointProvider sender, int semesterId, CancellationToken token)
    : ILessonReporter
{
    public async Task ReportLessonResultAsync(int day, LessonResult lesson)
    {
        var report = new LessonReported(semesterId, day, lesson);
        var queue = await sender.GetSendEndpoint(new Uri("queue:" + Queues.Lessons)).WaitAsync(token);
        await queue.Send(report, token);
    }
}
