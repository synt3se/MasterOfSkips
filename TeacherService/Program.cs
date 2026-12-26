using MassTransit;
using MasterOfSkips.Messaging;
using MasterOfSkips.TeacherService;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;
if (!Enum.TryParse<Subject>(config["SKIPS_SUBJECT"], true, out var subject) || !Enum.IsDefined(subject))
    throw new InvalidOperationException("Задайте предмет преподавателя в SKIPS_SUBJECT.");

string history = config["SKIPS_HISTORY"] ?? throw new InvalidOperationException("Укажите SKIPS_HISTORY.");
builder.Services.AddHttpClient("History", client => client.BaseAddress = new Uri(history));

string? broker = config["SKIPS_BROKER"];
if (!string.IsNullOrWhiteSpace(broker))
{
    builder.Services.Configure<MassTransitHostOptions>(options => options.WaitUntilStarted = true);
    builder.Services.AddMassTransit(bus =>
        bus.UsingRabbitMq((_, rabbit) => rabbit.Host(new Uri(broker))));
}

var app = builder.Build();
app.MapGet("/health", () => Results.Ok(subject));

app.MapPost("/semesters/{id:int}/days/{day:int}", async (int id, int day, Attendance attendance,
    IHttpClientFactory clients, [FromServices] ISendEndpointProvider? sender, CancellationToken token) =>
{
    if (id < 1 || day < 1 || day > Curriculum.SemesterLengthDays)
        return Results.BadRequest();

    try
    {
        using var client = clients.CreateClient("History");
        var address = $"/internal/semesters/{id}/days/{day}/{subject}";
        var context = await client.GetFromJsonAsync<TeacherContext>(address, token);
        if (context == null) return Results.StatusCode(StatusCodes.Status502BadGateway);

        ILessonReporter reporter = sender == null
            ? new HttpLessonReporter(client, id, token)
            : new QueueLessonReporter(sender, id, token);

        var assignment = context.Rule.ToAssignment(subject);
        var yesterday = new Yesterday(context.AskedYesterday);
        var teacher = new Teacher(assignment, yesterday, reporter);
        var lesson = await teacher.ConductLessonAsync(day, attendance.Attended);
        return Results.Ok(lesson);
    }
    catch (HttpRequestException ex) when (ex.StatusCode.HasValue)
    {
        return Results.StatusCode((int)ex.StatusCode.Value);
    }
    catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException)
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
});

await app.RunAsync();
