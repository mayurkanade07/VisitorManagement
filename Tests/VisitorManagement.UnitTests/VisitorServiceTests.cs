using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using VisitorManagement.Application.Dtos;
using VisitorManagement.Application.Entities;
using VisitorManagement.Application.Exceptions;
using VisitorManagement.Application.Interfaces.Repositories;
using VisitorManagement.Application.Interfaces.Services;
using VisitorManagement.Application.Services;

namespace VisitorManagement.UnitTests;

public class FixedTimeProvider : TimeProvider
{
    private readonly DateTimeOffset _now;

    public FixedTimeProvider(DateTimeOffset now) => _now = now;

    public override DateTimeOffset GetUtcNow() => _now;
}

public class VisitorServiceTests
{
    private static readonly DateTimeOffset Now = new(2030, 1, 10, 9, 0, 0, TimeSpan.Zero);

    private readonly Mock<IVisitorRepository> _visitors = new();
    private readonly Mock<IHostRepository> _hosts = new();
    private readonly Mock<IPurposeRepository> _purposes = new();
    private readonly Mock<IAuditEventRepository> _auditEvents = new();
    private readonly Mock<IAuditEventPublisher> _publisher = new();
    private readonly Mock<ICorrelationIdAccessor> _correlation = new();

    public VisitorServiceTests()
    {
        _correlation.Setup(c => c.CorrelationId).Returns("corr-1234567890");
        _hosts.Setup(h => h.GetActiveByIdAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Host { Id = 1, FullName = "Aarav Sharma", Department = "Engineering", Email = "a@example.com" });
        _purposes.Setup(p => p.GetActiveByIdAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Purpose { Id = 2, Name = "Interview" });
        _publisher.Setup(p => p.PublishAsync(It.IsAny<AuditEventMessage>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
    }

    private VisitorService CreateSut() => new(
        _visitors.Object, _hosts.Object, _purposes.Object, _auditEvents.Object, _publisher.Object,
        _correlation.Object, new FixedTimeProvider(Now), NullLogger<VisitorService>.Instance);

    private static CreateVisitorRequest ValidRequest(DateTimeOffset? visitDate = null) => new()
    {
        VisitorName = "  Jane Doe ",
        CompanyName = "Contoso",
        MobileNumber = "+919876543210",
        Email = "jane@contoso.com",
        VisitDateTime = visitDate ?? Now.AddDays(1),
        HostId = 1,
        PurposeId = 2,
        Remarks = "  "
    };

    [Fact]
    public async Task Create_WithValidRequest_SavesVisitorAndAuditEventWithCorrelationIdAndPublishes()
    {
        Visitor? savedVisitor = null;
        AuditEvent? savedEvent = null;
        _visitors.Setup(v => v.AddAsync(It.IsAny<Visitor>(), It.IsAny<AuditEvent>(), It.IsAny<CancellationToken>()))
            .Callback<Visitor, AuditEvent, CancellationToken>((v, a, _) =>
            {
                v.Id = 42;
                savedVisitor = v;
                savedEvent = a;
            })
            .Returns(Task.CompletedTask);

        var result = await CreateSut().CreateAsync(ValidRequest(), actorUserId: 7, idempotencyKey: null, CancellationToken.None);

        Assert.False(result.IsReplay);
        Assert.Equal(42, result.Visitor.Id);
        Assert.Equal("Aarav Sharma", result.Visitor.HostName);
        Assert.Equal("Jane Doe", savedVisitor!.VisitorName);
        Assert.Null(savedVisitor.Remarks);
        Assert.Equal(VisitorStatus.Scheduled, savedVisitor.Status);
        Assert.Equal("corr-1234567890", savedEvent!.CorrelationId);
        _publisher.Verify(p => p.PublishAsync(
            It.Is<AuditEventMessage>(m => m.VisitorId == 42 && m.CorrelationId == "corr-1234567890" && m.EventType == "VisitorCreated"),
            It.IsAny<CancellationToken>()), Times.Once);
        _auditEvents.Verify(a => a.MarkPublishedAsync(savedEvent.Id, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Create_WithPastVisitDate_ThrowsValidationAndDoesNotSave()
    {
        var sut = CreateSut();

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            sut.CreateAsync(ValidRequest(Now.AddMinutes(-5)), 7, null, CancellationToken.None));

        Assert.Contains("visitDateTime", ex.Errors.Keys);
        _visitors.Verify(v => v.AddAsync(It.IsAny<Visitor>(), It.IsAny<AuditEvent>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_WithUnknownHost_ThrowsValidationForHostId()
    {
        var request = ValidRequest();
        request.HostId = 999;

        var ex = await Assert.ThrowsAsync<ValidationException>(() =>
            CreateSut().CreateAsync(request, 7, null, CancellationToken.None));

        Assert.Contains("hostId", ex.Errors.Keys);
    }

    [Fact]
    public async Task Create_WhenQueuePublishFails_StillSucceedsAndLeavesEventUnpublished()
    {
        _visitors.Setup(v => v.AddAsync(It.IsAny<Visitor>(), It.IsAny<AuditEvent>(), It.IsAny<CancellationToken>()))
            .Callback<Visitor, AuditEvent, CancellationToken>((v, _, _) => v.Id = 5)
            .Returns(Task.CompletedTask);
        _publisher.Setup(p => p.PublishAsync(It.IsAny<AuditEventMessage>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("queue down"));

        var result = await CreateSut().CreateAsync(ValidRequest(), 7, null, CancellationToken.None);

        Assert.Equal(5, result.Visitor.Id);
        _auditEvents.Verify(a => a.MarkPublishedAsync(It.IsAny<Guid>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Create_WithRepeatedIdempotencyKey_ReturnsExistingVisitorWithoutSavingAgain()
    {
        var existing = new Visitor
        {
            Id = 11, VisitorName = "Jane", CompanyName = "C", MobileNumber = "1234567890", Email = "j@c.com",
            VisitDateTimeUtc = Now.UtcDateTime.AddDays(1), HostId = 1, PurposeId = 2, CreatedByUserId = 7,
            Host = new Host { Id = 1, FullName = "Aarav Sharma" }, Purpose = new Purpose { Id = 2, Name = "Interview" }
        };
        _visitors.Setup(v => v.GetByIdempotencyKeyAsync("key-12345678", It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var result = await CreateSut().CreateAsync(ValidRequest(), 7, "key-12345678", CancellationToken.None);

        Assert.True(result.IsReplay);
        Assert.Equal(11, result.Visitor.Id);
        _visitors.Verify(v => v.AddAsync(It.IsAny<Visitor>(), It.IsAny<AuditEvent>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Update_OfCompletedVisitor_ThrowsConflict()
    {
        _visitors.Setup(v => v.GetByIdAsync(3, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Visitor { Id = 3, Status = VisitorStatus.Completed });
        var request = new UpdateVisitorRequest
        {
            VisitorName = "J", CompanyName = "C", MobileNumber = "1234567890", Email = "j@c.com",
            VisitDateTime = Now.AddDays(2), HostId = 1, PurposeId = 2, Status = VisitorStatus.Scheduled
        };

        await Assert.ThrowsAsync<ConflictException>(() => CreateSut().UpdateAsync(3, request, 7, CancellationToken.None));
    }

    [Fact]
    public async Task Update_OfMissingVisitor_ThrowsNotFound()
    {
        _visitors.Setup(v => v.GetByIdAsync(404, It.IsAny<CancellationToken>())).ReturnsAsync((Visitor?)null);
        var request = new UpdateVisitorRequest { Status = VisitorStatus.Scheduled };

        await Assert.ThrowsAsync<NotFoundException>(() => CreateSut().UpdateAsync(404, request, 7, CancellationToken.None));
    }

    [Fact]
    public async Task Update_WithUnchangedPastDate_IsAllowedSoAdminCanCompleteTheVisit()
    {
        var pastVisit = Now.UtcDateTime.AddHours(-3);
        var visitor = new Visitor
        {
            Id = 8, VisitorName = "Jane", CompanyName = "C", MobileNumber = "1234567890", Email = "j@c.com",
            VisitDateTimeUtc = pastVisit, HostId = 1, PurposeId = 2, Status = VisitorStatus.Scheduled
        };
        _visitors.Setup(v => v.GetByIdAsync(8, It.IsAny<CancellationToken>())).ReturnsAsync(visitor);
        var request = new UpdateVisitorRequest
        {
            VisitorName = "Jane", CompanyName = "C", MobileNumber = "1234567890", Email = "j@c.com",
            VisitDateTime = new DateTimeOffset(pastVisit.AddSeconds(20), TimeSpan.Zero),
            HostId = 1, PurposeId = 2, Status = VisitorStatus.Completed
        };

        var response = await CreateSut().UpdateAsync(8, request, 7, CancellationToken.None);

        Assert.Equal(VisitorStatus.Completed, response.Status);
        Assert.Equal(pastVisit, visitor.VisitDateTimeUtc);
    }
}
