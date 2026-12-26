using MassTransit;
using MasterOfSkips.HistoryService;
using MasterOfSkips.Messaging;
using MasterOfSkips.Storage;

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.RespectRequiredConstructorParameters = true);
var config = builder.Configuration;
string database = config["SKIPS_DB"] ?? throw new InvalidOperationException("Укажите SKIPS_DB.");
int internalPort = config.GetValue("SKIPS_INTERNAL_PORT", 8081);
string broker = config["SKIPS_BROKER"] ?? "";
bool usesQueue = !string.IsNullOrWhiteSpace(broker);

var semesters = new SemesterRepository(database);
await semesters.InitializeAsync();

if (usesQueue)
{
    builder.Services.Configure<MassTransitHostOptions>(options => options.WaitUntilStarted = true);
    var consumer = new LessonReportedConsumer(HistoryFor);
    builder.Services.AddMassTransit(bus => bus.UsingRabbitMq((_, rabbit) =>
    {
        rabbit.Host(new Uri(broker));
        rabbit.ReceiveEndpoint(Queues.Lessons, queue =>
        {
            queue.Durable = true;
            queue.UseMessageRetry(retry => retry.Interval(3, TimeSpan.FromSeconds(1)));
            queue.Handler<LessonReported>(consumer.Consume);
        });
    }));
}

var app = builder.Build();
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (KeyNotFoundException ex)
    {
        await Results.NotFound(ex.Message).ExecuteAsync(context);
    }
    catch (Exception ex) when (ex is InvalidDataException || ex is InvalidOperationException)
    {
        await Results.Conflict(ex.Message).ExecuteAsync(context);
    }
});

app.MapGet("/health", () => Results.Ok());
app.MapGet("/mode", () => new HistoryMode(usesQueue ? "queue" : "network", semesters.DatabaseName,
    usesQueue ? Queues.Lessons : null));

const string dayRoute = "/semesters/{id:int}/days/{day:int}";
app.MapPost(dayRoute, async (int id, int day) =>
{
    await HistoryFor(id, day).StartDayAsync(day);
    return Results.NoContent();
});

app.MapPut(dayRoute, async (int id, int day, DayResult result) =>
{
    if (result.Day != day) return Results.BadRequest();
    return Results.Ok(await HistoryFor(id, day).FinishDayAsync(result));
});

app.MapGet(dayRoute, async (int id, int day) =>
{
    var saved = await semesters.GetDayRepository(id).FindDayAsync(day);
    return saved == null ? Results.NotFound() : Results.Ok(saved);
});

app.MapGet(dayRoute + "/{subject}", async (int id, int day, Subject subject) =>
{
    if (!Enum.IsDefined(subject)) return Results.BadRequest();
    var saved = await semesters.GetDayRepository(id).FindDayAsync(day);
    if (saved == null) return Results.NotFound();
    return Results.Ok(new TeacherAnswer(saved.Lessons[(int)subject].Asked));
});

// Порт преподавателей доступен только внутри сети сервисов.
app.MapGet("/internal" + dayRoute + "/{subject}", async (int id, int day, Subject subject, HttpContext http) =>
{
    if (http.Connection.LocalPort != internalPort) return Results.NotFound();
    if (!Enum.IsDefined(subject)) return Results.BadRequest();
    var history = HistoryFor(id, day);
    var rule = await semesters.LoadRuleAsync(id, subject);
    if (!await semesters.GetDayRepository(id).IsDayOpenAsync(day))
        return Results.Conflict($"День {day} не открыт.");

    var yesterday = await history.GetSubjectsAskedYesterdayAsync(day);
    return Results.Ok(new TeacherContext(rule, yesterday.ToArray()));
});

if (!usesQueue)
{
    app.MapPost("/internal/lessons", async (LessonReported report, HttpContext http) =>
    {
        if (http.Connection.LocalPort != internalPort) return Results.NotFound();
        if (report.Lesson == null || !Enum.IsDefined(report.Lesson.Subject)) return Results.BadRequest();
        var history = HistoryFor(report.SemesterId, report.Day);
        await history.ReportLessonResultAsync(report.Day, report.Lesson);
        return Results.NoContent();
    });
}

await app.RunAsync();

History HistoryFor(int id, int day)
{
    if (id < 1 || day < 1 || day > Curriculum.SemesterLengthDays)
        throw new InvalidDataException("Неверный номер семестра или дня.");
    return new History(semesters.GetDayRepository(id));
}
