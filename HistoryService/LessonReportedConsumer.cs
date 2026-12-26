using MassTransit;
using MasterOfSkips.Messaging;

namespace MasterOfSkips.HistoryService;

internal sealed class LessonReportedConsumer(Func<int, int, History> historyFor)
{
    public async Task Consume(ConsumeContext<LessonReported> context)
    {
        var report = context.Message;
        var history = historyFor(report.SemesterId, report.Day);
        var notification = await RecordAsync(history, report);
        if (notification == null) return;

        var queue = await context.GetSendEndpoint(new Uri("queue:" + Queues.Notifications));
        await queue.Send(notification, context.CancellationToken);
    }

    internal static async Task<AllLessonsRecorded?> RecordAsync(History history, LessonReported report)
    {
        ArgumentNullException.ThrowIfNull(report.Lesson);
        await history.ReportLessonResultAsync(report.Day, report.Lesson);

        // После сбоя запись уже могла сохраниться, а уведомление ещё не уйти.
        if (!await history.AreAllLessonsRecordedAsync(report.Day)) return null;
        return new AllLessonsRecorded(report.SemesterId, report.Day);
    }
}
