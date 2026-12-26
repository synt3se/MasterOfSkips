using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MasterOfSkips.App;
using MasterOfSkips.Messaging;

namespace MasterOfSkips.Integration.Tests;

public class HttpHistoryTests
{
    [Test]
    public void MissingAnswerCannotBeRecordedAsFalse()
    {
        var lesson = JsonSerializer.SerializeToElement(new { Subject = Subject.Physics, Attended = false });
        var report = JsonSerializer.SerializeToElement(new { SemesterId = 7, Day = 1, Lesson = lesson });
        Assert.Throws<JsonException>(() => report.Deserialize<LessonReported>());
        Assert.Throws<JsonException>(() => lesson.Deserialize<LessonResult>(AppServices.Json));
    }

    [Test]
    public void ReportCarriesTheLessonWithBothAnswersFalse()
    {
        var lesson = new LessonResult(Subject.Physics, false, false);
        var json = JsonSerializer.SerializeToElement(new { SemesterId = 7, Day = 1, Lesson = lesson });
        Assert.That(json.Deserialize<LessonReported>(), Is.EqualTo(new LessonReported(7, 1, lesson)));
    }

    [TestCase(2, 1, false, true, false, TestName = "История вернула другой день")]
    [TestCase(1, 2, false, true, false, TestName = "История вернула другой счёт")]
    [TestCase(1, 1, true, true, false, TestName = "История изменила решение об отчислении")]
    [TestCase(1, 1, false, false, false, TestName = "История изменила посещение одной пары")]
    [TestCase(1, 1, false, true, true, TestName = "История изменила ответ одного преподавателя")]
    public void SemesterRejectsDifferentDayResults(int day, int score, bool expelled, bool attended, bool asked)
    {
        var lessons = Curriculum.Subjects.Select(s => new LessonResult(s, true, false)).ToArray();
        lessons[(int)Subject.Programming] = new LessonResult(Subject.Programming, attended, asked);
        using var server = new TestServer(new DayResult(day, lessons, score, expelled));
        var teachers = HttpTeacher.CreateAll(server, 42, CancellationToken.None);
        var history = new HttpHistory(server, 42, null, CancellationToken.None);
        var semester = new Semester(new RuleFilterStrategy(), teachers, history, []);

        Assert.ThrowsAsync<InvalidDataException>(() => semester.PlayDayAsync());
        Assert.That(server.FinishRequests, Is.EqualTo(1));
        Assert.That(semester.LastDay, Is.Null);
    }

    [Test]
    public async Task EachTeacherReceivesTheAttendanceForTheirSubject()
    {
        using var server = new TestServer();
        var teachers = HttpTeacher.CreateAll(server, 42, CancellationToken.None);
        bool[] plan = { true, false, false, true, false, true };

        foreach (var teacher in teachers)
            await teacher.ConductLessonAsync(8, plan[(int)teacher.Subject]);

        Assert.That(server.Lessons.Select(lesson => lesson.Subject), Is.EqualTo(Curriculum.Subjects));
        Assert.That(server.Lessons.Select(lesson => lesson.Attended), Is.EqualTo(plan));
    }

    [Test]
    public async Task OnlyTheExpectedSemesterAndDayCanStartTheFinalHttpRequest()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var notifications = new LessonNotifications();
        await notifications.ReceiveAsync(new AllLessonsRecorded(42, 37));
        await notifications.ReceiveAsync(new AllLessonsRecorded(42, 37));
        await notifications.ReceiveAsync(new AllLessonsRecorded(43, 38));
        await notifications.WaitAsync(42, 37, timeout.Token);
        var lessons = Curriculum.Subjects.Select(s => new LessonResult(s, true, false)).ToArray();
        var expected = new DayResult(38, lessons, 38, false);
        using var server = new TestServer(expected);
        var history = new HttpHistory(server, 42, notifications, timeout.Token);

        var finish = history.FinishDayAsync(expected);
        Assert.That(finish.IsCompleted, Is.False);
        Assert.That(server.FinishRequests, Is.Zero);

        await notifications.ReceiveAsync(new AllLessonsRecorded(42, 38));
        await finish;
        Assert.That(server.FinishRequests, Is.EqualTo(1));

        // Повторный PUT после потери HTTP-ответа не требует второго события.
        await history.FinishDayAsync(expected);
        Assert.That(server.FinishRequests, Is.EqualTo(2));
    }

    [Test]
    public void WaitingForLessonsCanBeCancelled()
    {
        var notifications = new LessonNotifications();
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var waiting = notifications.WaitAsync(42, 1, stop.Token);
        stop.Cancel();
        Assert.CatchAsync<OperationCanceledException>(() => waiting);
    }

    // Имена клиентов подставляем как имена хостов, чтобы видеть, к кому ушёл запрос.
    private sealed class TestServer(DayResult? result = null) : HttpMessageHandler, IHttpClientFactory
    {
        public List<LessonResult> Lessons { get; } = new();
        public int FinishRequests { get; private set; }

        public HttpClient CreateClient(string name) =>
            new HttpClient(this, disposeHandler: false) { BaseAddress = new Uri($"http://{name}/") };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var address = request.RequestUri!;
            if (address.Host == "history")
            {
                if (request.Method == HttpMethod.Post)
                    return new HttpResponseMessage(HttpStatusCode.NoContent);

                Assert.That(request.Method, Is.EqualTo(HttpMethod.Put));
                FinishRequests++;
                return new HttpResponseMessage { Content = JsonContent.Create(result) };
            }

            Assert.That(request.Method, Is.EqualTo(HttpMethod.Post));
            if (result == null)
                Assert.That(address.AbsolutePath, Is.EqualTo("/semesters/42/days/8"));
            var subject = Enum.Parse<Subject>(address.Host, ignoreCase: true);
            var attendance = await request.Content!.ReadFromJsonAsync<Attendance>(token);
            var lesson = new LessonResult(subject, attendance!.Attended, false);
            Lessons.Add(lesson);
            return new HttpResponseMessage { Content = JsonContent.Create(lesson) };
        }
    }
}
