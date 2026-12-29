using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VisitorManagement.Application.Dtos;
using VisitorManagement.Application.Entities;

namespace VisitorManagement.IntegrationTests;

public class ApiWorkflowTests : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly ApiFactory _factory;

    public ApiWorkflowTests(ApiFactory factory) => _factory = factory;

    private static CreateVisitorRequest NewVisitor(string name = "Jane Doe") => new()
    {
        VisitorName = name,
        CompanyName = "Contoso Ltd",
        MobileNumber = "+919876543210",
        Email = "jane@contoso.com",
        VisitDateTime = DateTimeOffset.UtcNow.AddDays(7),
        HostId = 1,
        PurposeId = 2,
        Remarks = "Integration test"
    };

    [Fact]
    public async Task Login_WithInvalidCredentials_Returns401WithSafeContractAndCorrelationId()
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Correlation-ID", "test-correlation-0001");

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Username = "admin", Password = "wrong" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(Json);
        Assert.Equal("invalid_credentials", error!.Code);
        Assert.Equal("Invalid username or password. Please verify your credentials and try again.", error.Message);
        Assert.Equal("test-correlation-0001", error.CorrelationId);
        Assert.Equal("test-correlation-0001", response.Headers.GetValues("X-Correlation-ID").Single());
    }

    [Fact]
    public async Task Login_WithValidCredentials_ReturnsJwtAndRole()
    {
        var response = await _factory.CreateClient()
            .PostAsJsonAsync("/api/auth/login", new LoginRequest { Username = "admin", Password = ApiFactory.AdminPassword });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>(Json);
        Assert.Equal("Admin", login!.Role);
        Assert.Equal(3, login.Token.Split('.').Length);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithoutToken_Returns401UnauthorizedContract()
    {
        var response = await _factory.CreateClient().GetAsync("/api/visitors");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(Json);
        Assert.Equal("unauthorized", error!.Code);
        Assert.False(string.IsNullOrWhiteSpace(error.CorrelationId));
    }

    [Fact]
    public async Task CreateVisitor_AsUserRole_Returns403()
    {
        var client = await _factory.UserClientAsync();

        var response = await client.PostAsJsonAsync("/api/visitors", NewVisitor());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(Json);
        Assert.Equal("forbidden", error!.Code);
    }

    [Fact]
    public async Task CreateVisitor_AsAdmin_PersistsListsAndPublishesAuditEventWithSameCorrelationId()
    {
        var client = await _factory.AdminClientAsync();
        client.DefaultRequestHeaders.Add("X-Correlation-ID", "flow-correlation-0002");
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());

        var created = await client.PostAsJsonAsync("/api/visitors", NewVisitor("Workflow Visitor"));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var visitor = await created.Content.ReadFromJsonAsync<VisitorResponse>(Json);
        Assert.Equal("Scheduled", visitor!.Status.ToString());
        Assert.Equal("Aarav Sharma", visitor.HostName);

        var fetched = await client.GetFromJsonAsync<VisitorResponse>($"/api/visitors/{visitor.Id}", Json);
        Assert.Equal("Workflow Visitor", fetched!.VisitorName);

        var page = await client.GetFromJsonAsync<PagedResult<VisitorListItemResponse>>(
            "/api/visitors?search=Workflow&sortBy=visitorName&sortDirection=asc&page=1&pageSize=5", Json);
        Assert.Contains(page!.Items, i => i.Id == visitor.Id);

        Assert.Contains(_factory.Publisher.Messages,
            m => m.VisitorId == visitor.Id && m.CorrelationId == "flow-correlation-0002" && m.EventType == "VisitorCreated");
    }

    [Fact]
    public async Task CreateVisitor_WithInvalidBody_Returns400WithFieldErrors()
    {
        var client = await _factory.AdminClientAsync();
        var request = NewVisitor();
        request.VisitorName = "";
        request.MobileNumber = "abc";
        request.Email = "not-an-email";

        var response = await client.PostAsJsonAsync("/api/visitors", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(Json);
        Assert.Equal("validation_failed", error!.Code);
        Assert.Contains("visitorName", error.Errors!.Keys);
        Assert.Contains("mobileNumber", error.Errors.Keys);
        Assert.Contains("email", error.Errors.Keys);
    }

    [Fact]
    public async Task CreateVisitor_WithPastDate_Returns400FromBusinessRule()
    {
        var client = await _factory.AdminClientAsync();
        var request = NewVisitor();
        request.VisitDateTime = DateTimeOffset.UtcNow.AddDays(-1);

        var response = await client.PostAsJsonAsync("/api/visitors", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(Json);
        Assert.Contains("visitDateTime", error!.Errors!.Keys);
    }

    [Fact]
    public async Task CreateVisitor_SameIdempotencyKeyTwice_CreatesOnlyOneRecord()
    {
        var client = await _factory.AdminClientAsync();
        client.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());

        var first = await client.PostAsJsonAsync("/api/visitors", NewVisitor("Idempotent Visitor"));
        var second = await client.PostAsJsonAsync("/api/visitors", NewVisitor("Idempotent Visitor"));

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var firstBody = await first.Content.ReadFromJsonAsync<VisitorResponse>(Json);
        var secondBody = await second.Content.ReadFromJsonAsync<VisitorResponse>(Json);
        Assert.Equal(firstBody!.Id, secondBody!.Id);
    }

    [Fact]
    public async Task UpdateVisitor_AsAdmin_Succeeds_AndAsUser_IsForbidden()
    {
        var admin = await _factory.AdminClientAsync();
        var created = await (await admin.PostAsJsonAsync("/api/visitors", NewVisitor("To Update")))
            .Content.ReadFromJsonAsync<VisitorResponse>(Json);

        var update = new UpdateVisitorRequest
        {
            VisitorName = "Updated Name", CompanyName = "Contoso Ltd", MobileNumber = "+919876543210", Email = "jane@contoso.com",
            VisitDateTime = DateTimeOffset.UtcNow.AddDays(9), HostId = 3, PurposeId = 1,
            Status = VisitorStatus.Cancelled
        };
        var adminResponse = await admin.PutAsJsonAsync($"/api/visitors/{created!.Id}", update, Json);
        Assert.Equal(HttpStatusCode.OK, adminResponse.StatusCode);
        var updated = await adminResponse.Content.ReadFromJsonAsync<VisitorResponse>(Json);
        Assert.Equal("Updated Name", updated!.VisitorName);
        Assert.Equal("Cancelled", updated.Status.ToString());

        var user = await _factory.UserClientAsync();
        var userResponse = await user.PutAsJsonAsync($"/api/visitors/{created.Id}", update, Json);
        Assert.Equal(HttpStatusCode.Forbidden, userResponse.StatusCode);

        // Cancelled visitors can no longer be edited.
        var again = await admin.PutAsJsonAsync($"/api/visitors/{created.Id}", update, Json);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task GetVisitor_ThatDoesNotExist_Returns404Contract()
    {
        var client = await _factory.UserClientAsync();

        var response = await client.GetAsync("/api/visitors/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>(Json);
        Assert.Equal("not_found", error!.Code);
    }

    [Fact]
    public async Task HostSearch_FiltersByTypedText_AndPurposesAreReturned()
    {
        var client = await _factory.UserClientAsync();

        var hosts = await client.GetFromJsonAsync<List<HostResponse>>("/api/hosts?search=Priya", Json);
        var purposes = await client.GetFromJsonAsync<List<PurposeResponse>>("/api/purposes", Json);

        Assert.Single(hosts!);
        Assert.Equal("Priya Nair", hosts![0].FullName);
        Assert.True(purposes!.Count >= 5);
    }

    [Fact]
    public async Task FeatureFlag_ControlsCsvExport_AndOnlyAdminCanToggleIt()
    {
        var admin = await _factory.AdminClientAsync();
        var user = await _factory.UserClientAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await user.GetAsync("/api/visitors/export")).StatusCode);

        var forbidden = await user.PutAsJsonAsync("/api/feature-flags/VisitorCsvExport", new UpdateFeatureFlagRequest { IsEnabled = true });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        var enabled = await admin.PutAsJsonAsync("/api/feature-flags/VisitorCsvExport", new UpdateFeatureFlagRequest { IsEnabled = true });
        Assert.Equal(HttpStatusCode.OK, enabled.StatusCode);

        var export = await user.GetAsync("/api/visitors/export");
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        Assert.StartsWith("Id,VisitorName,CompanyName,Host,VisitDateUtc,Status", await export.Content.ReadAsStringAsync());

        await admin.PutAsJsonAsync("/api/feature-flags/VisitorCsvExport", new UpdateFeatureFlagRequest { IsEnabled = false });
        Assert.Equal(HttpStatusCode.NotFound, (await user.GetAsync("/api/visitors/export")).StatusCode);
    }

    [Fact]
    public async Task Swagger_DocumentIsGeneratedAndDescribesTheJwtScheme()
    {
        var response = await _factory.CreateClient().GetAsync("/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var document = await response.Content.ReadAsStringAsync();
        Assert.Contains("/api/visitors", document);
        Assert.Contains("\"bearer\"", document);
    }

    [Fact]
    public async Task Health_ReportsHealthyWhenDatabaseIsReachable()
    {
        var response = await _factory.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
