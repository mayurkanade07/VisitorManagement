using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using VisitorManagement.Api.Authentication;
using VisitorManagement.Api.Configuration;
using VisitorManagement.Api.Middleware;
using VisitorManagement.Application;
using VisitorManagement.Application.Dtos;
using VisitorManagement.Application.Interfaces.Services;
using VisitorManagement.Infrastructure;
using VisitorManagement.Infrastructure.Data;

var builder = WebApplication.CreateBuilder(args);

// Structured (JSON) console logs; scopes carry CorrelationId, Source and Operation on every line.
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(options =>
{
    options.IncludeScopes = true;
    options.UseUtcTimestamp = true;
});
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning);

// ---- Configuration / options -------------------------------------------------------------
builder.Services
    .AddOptions<JwtSettings>()
    .Bind(builder.Configuration.GetSection(JwtSettings.SectionName))
    .Validate(s => !string.IsNullOrWhiteSpace(s.SigningKey) && s.SigningKey.Length >= JwtSettings.MinimumKeyLength,
        "Jwt:SigningKey must be configured (user-secrets or Jwt__SigningKey) and be at least 32 characters.")
    .ValidateOnStart();

// ---- Layers -----------------------------------------------------------------------------
builder.Services.AddApplicationServices();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICorrelationIdAccessor, HttpContextCorrelationIdAccessor>();
builder.Services.AddScoped<ITokenService, BearerIssuer>();

// ---- Controllers, JSON and validation responses -----------------------------------------
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services
    .AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState
                .Where(e => e.Value is { Errors.Count: > 0 })
                .ToDictionary(
                    e => ToFieldName(e.Key),
                    e => e.Value!.Errors
                        .Select(x => x.Exception is not null || string.IsNullOrWhiteSpace(x.ErrorMessage) ? "Invalid value." : x.ErrorMessage)
                        .ToArray());

            context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger("Validation")
                .LogWarning("Request validation failed for fields {Fields}", string.Join(',', errors.Keys));

            var body = new ErrorResponse(StatusCodes.Status400BadRequest, "validation_failed",
                "One or more fields are invalid.", CorrelationIdMiddleware.Get(context.HttpContext), errors);
            return new ObjectResult(body) { StatusCode = StatusCodes.Status400BadRequest };
        };
    });

// ---- Authentication / authorization -----------------------------------------------------
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

// Bearer options are configured lazily from IOptions<JwtSettings> so the signing key is read from the final configuration.
builder.Services
    .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtSettings>>((options, jwtOptions) =>
    {
        var jwt = jwtOptions.Value;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            RoleClaimType = ClaimTypes.Role,
            NameClaimType = ClaimTypes.Name
        };

        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                // Log only the failure type - never the token itself.
                context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger("Authentication")
                    .LogWarning("Bearer token rejected: {Reason}", context.Exception.GetType().Name);
                return Task.CompletedTask;
            },
            OnChallenge = context =>
            {
                context.HandleResponse();
                return ErrorResponseWriter.WriteAsync(context.HttpContext, StatusCodes.Status401Unauthorized, "unauthorized",
                    "Your session is missing or has expired. Please sign in again.");
            },
            OnForbidden = context =>
            {
                context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger("Authorization")
                    .LogWarning("Access forbidden for user {UserId} on {Path}",
                        context.HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier), context.HttpContext.Request.Path.Value);
                return ErrorResponseWriter.WriteAsync(context.HttpContext, StatusCodes.Status403Forbidden, "forbidden",
                    "You do not have permission to perform this action.");
            }
        };
    });

// Secure by default: every endpoint needs a signed-in user unless it is explicitly [AllowAnonymous].
builder.Services.AddAuthorization(options =>
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

// ---- CORS: only the configured front-end origins -----------------------------------------
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? new[] { "http://localhost:5173" };
builder.Services.AddCors(options => options.AddPolicy("Frontend", policy =>
    policy.WithOrigins(allowedOrigins)
        .WithHeaders("Authorization", "Content-Type", "X-Correlation-ID", "Idempotency-Key")
        .WithMethods("GET", "POST", "PUT", "OPTIONS")
        .WithExposedHeaders("X-Correlation-ID", "Content-Disposition")));

// ---- Rate limiting on the login endpoint (brute-force protection) ------------------------
var loginPermits = builder.Configuration.GetValue("RateLimiting:LoginPermitsPerMinute", 20);
builder.Services.AddRateLimiter(options =>
{
    options.OnRejected = (context, _) => new ValueTask(ErrorResponseWriter.WriteAsync(
        context.HttpContext, StatusCodes.Status429TooManyRequests, "rate_limited",
        "Too many attempts. Please wait a minute and try again."));
    options.AddPolicy("login", httpContext => RateLimitPartition.GetFixedWindowLimiter(
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = loginPermits, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

// ---- Swagger, health checks, telemetry ---------------------------------------------------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Visitor Management API", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste the token returned by POST /api/auth/login."
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddHealthChecks().AddDbContextCheck<VisitorDbContext>("sql");

// Application Insights is enabled only when a connection string is supplied (no paid resource is required).
if (!string.IsNullOrWhiteSpace(builder.Configuration["ApplicationInsights:ConnectionString"]))
{
    builder.Services.AddApplicationInsightsTelemetry();
}

var app = builder.Build();

// ---- Pipeline ----------------------------------------------------------------------------
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();

// Swagger must run before authorization, otherwise the fallback policy would block the OpenAPI document.
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("Frontend");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();

// ---- Database initialisation (migrations + demo users) -----------------------------------
if (app.Configuration.GetValue<bool>("Database:InitializeOnStartup"))
{
    using var scope = app.Services.CreateScope();
    var initializer = scope.ServiceProvider.GetRequiredService<DatabaseInitializer>();
    try
    {
        await initializer.InitializeAsync(app.Configuration.GetValue("Database:ApplyMigrations", true), CancellationToken.None);
    }
    catch (Exception ex)
    {
        app.Logger.LogCritical(ex,
            "Database initialisation failed. Check that SQL Server is running, the connection string is correct and the migrations were applied (Scripts\\setup-database.ps1). See Docs\\TROUBLESHOOTING.md.");
        throw;
    }
}

app.Run();

static string ToFieldName(string key)
{
    var name = key.StartsWith("$.", StringComparison.Ordinal) ? key[2..] : key;
    if (string.IsNullOrEmpty(name))
    {
        return "request";
    }

    return char.ToLowerInvariant(name[0]) + name[1..];
}

public partial class Program;
