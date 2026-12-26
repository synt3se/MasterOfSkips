using System.Threading.Channels;

namespace MasterOfSkips.App;

// MassTransit пишет в канал, текущий семестр читает его по одному дню.
internal sealed class LessonNotifications
{
    private readonly Channel<AllLessonsRecorded> _messages = Channel.CreateUnbounded<AllLessonsRecorded>();
    private readonly HashSet<AllLessonsRecorded> _received = [];

    public async Task ReceiveAsync(AllLessonsRecorded message) => await _messages.Writer.WriteAsync(message);

    public async Task WaitAsync(int semesterId, int day, CancellationToken token)
    {
        var expected = new AllLessonsRecorded(semesterId, day);
        while (!_received.Contains(expected))
        {
            var message = await _messages.Reader.ReadAsync(token);
            if (message.SemesterId == semesterId) _received.Add(message);
        }
    }
}
