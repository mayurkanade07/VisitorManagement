namespace VisitorManagement.Api.Configuration;

public class JwtSettings
{
    public const string SectionName = "Jwt";
    public const int MinimumKeyLength = 32;

    public string Issuer { get; set; } = "VisitorManagement.Api";
    public string Audience { get; set; } = "VisitorManagement.Client";

    /// <summary>Secret signing key (at least 32 characters). Supply via user-secrets or environment variable Jwt__SigningKey.</summary>
    public string SigningKey { get; set; } = string.Empty;

    public int ExpiryMinutes { get; set; } = 60;
}
