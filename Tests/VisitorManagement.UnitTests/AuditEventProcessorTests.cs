using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using VisitorManagement.Application.Dtos;
using VisitorManagement.Application.Entities;
using VisitorManagement.Functions;
using VisitorManagement.Infrastructure.Data;

namespace VisitorManagement.UnitTests;

/// <summary>Runs the Function's business logic against an in-memory SQLite database (supports ExecuteUpdate).</summary>
public class AuditEventProcessorTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly VisitorDbContext _db;
    private readonly Guid _eventId = Guid.NewGuid();

    public AuditEventProcessorTests()
    {
        _connection.Open();
        _db = new VisitorDbContext(new DbContextOptionsBuilder<VisitorDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();

        _db.Users.Add(new User { Id = 1, Username = "admin", PasswordHash = "x", RoleId = 1, CreatedAtUtc = DateTime.UtcNow });
        _db.SaveChanges();
        _db.Visitors.Add(new Visitor
        {
            Id = 1, VisitorName = "Jane", CompanyName = "C", MobileNumber = "1234567890", Email = "j@c.com",
            VisitDateTimeUtc = DateTime.UtcNow.AddDays(1), HostId = 1, PurposeId = 1, CreatedByUserId = 1, CreatedAtUtc = DateTime.UtcNow
        });
        _db.SaveChanges();
        _db.AuditEvents.Add(new AuditEvent
        {
            Id = _eventId, EventType = "VisitorCreated", VisitorId = 1, ActorUserId = 1,
            CorrelationId = "corr-1234567890", OccurredAtUtc = DateTime.UtcNow
        });
        _db.SaveChanges();
    }

    private AuditEventProcessor CreateSut() =>
        new(_db, TimeProvider.System, NullLogger<AuditEventProcessor>.Instance);

    private AuditEventMessage Message(Guid? id = null) =>
        new(id ?? _eventId, "VisitorCreated", 1, "corr-1234567890", 1, DateTime.UtcNow);

    [Fact]
    public async Task Process_FirstDelivery_MarksEventProcessed()
    {
        var result = await CreateSut().ProcessAsync(Message(), CancellationToken.None);

        Assert.Equal(AuditProcessingResult.Processed, result);
        var stored = await _db.AuditEvents.AsNoTracking().SingleAsync(a => a.Id == _eventId);
        Assert.NotNull(stored.ProcessedAtUtc);
    }

    [Fact]
    public async Task Process_SameMessageTwice_SecondDeliveryIsSkippedAsDuplicate()
    {
        var sut = CreateSut();

        var first = await sut.ProcessAsync(Message(), CancellationToken.None);
        var firstProcessedAt = (await _db.AuditEvents.AsNoTracking().SingleAsync(a => a.Id == _eventId)).ProcessedAtUtc;
        var second = await sut.ProcessAsync(Message(), CancellationToken.None);

        Assert.Equal(AuditProcessingResult.Processed, first);
        Assert.Equal(AuditProcessingResult.DuplicateSkipped, second);
        Assert.Equal(firstProcessedAt, (await _db.AuditEvents.AsNoTracking().SingleAsync(a => a.Id == _eventId)).ProcessedAtUtc);
    }

    [Fact]
    public async Task Process_UnknownEvent_ThrowsSoTheRuntimeRetriesAndEventuallyPoisonsIt()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateSut().ProcessAsync(Message(Guid.NewGuid()), CancellationToken.None));
    }

    [Fact]
    public async Task Process_MessageWithoutCorrelationId_IsRejected()
    {
        var invalid = new AuditEventMessage(_eventId, "VisitorCreated", 1, "", 1, DateTime.UtcNow);

        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateSut().ProcessAsync(invalid, CancellationToken.None));
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }
}
