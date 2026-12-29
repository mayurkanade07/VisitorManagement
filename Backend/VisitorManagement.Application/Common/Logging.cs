using Microsoft.Extensions.Logging;

namespace VisitorManagement.Application.Common;

public static class LogSources
{
    public const string Ui = "UI";
    public const string Api = "API";
    public const string Db = "DB";
    public const string Function = "FUNCTION";
}

public static class LoggerScopeExtensions
{
    /// <summary>
    /// Adds the structured Source (UI/API/DB/FUNCTION) and Operation properties to every log written inside the scope.
    /// The CorrelationId is already in an outer scope created by the middleware / function.
    /// </summary>
    public static IDisposable? BeginSourceScope(this ILogger logger, string source, string operation) =>
        logger.BeginScope(new Dictionary<string, object>
        {
            ["Source"] = source,
            ["Operation"] = operation
        });
}

public static class FeatureNames
{
    public const string VisitorCsvExport = "VisitorCsvExport";
}

public static class AuditEventTypes
{
    public const string VisitorCreated = "VisitorCreated";
    public const string VisitorUpdated = "VisitorUpdated";
}
