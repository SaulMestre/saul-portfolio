using System.Globalization;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Portfolio.Api.Administration;

public sealed record AdminOptions
{
    public const string SectionName = "Admin";
    public const string DisabledReasonCode = "admin_disabled";
    public const string IncompleteConfigurationReasonCode = "admin_configuration_incomplete";

    public bool Enabled { get; init; }
    public bool AuditRetentionEnabled { get; init; }
    public AdminGitHubOptions GitHub { get; init; } = new();
    public string? FrontendOrigin { get; init; }
    public string? DatabaseConnection { get; init; }
    internal bool HasInvalidEnabledSetting { get; init; }

    public static AdminOptions Bind(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        var enabledValue = section["Enabled"];
        var enabledIsValid = bool.TryParse(enabledValue, out var enabled);

        return new AdminOptions
        {
            Enabled = enabledIsValid && enabled,
            AuditRetentionEnabled = bool.TryParse(section["AuditRetentionEnabled"], out var retentionEnabled) && retentionEnabled,
            GitHub = new AdminGitHubOptions
            {
                ClientId = section["GitHub:ClientId"],
                ClientSecret = section["GitHub:ClientSecret"],
                OwnerUserId = section["GitHub:OwnerUserId"],
                CallbackUrl = section["GitHub:CallbackUrl"]
            },
            FrontendOrigin = section["FrontendOrigin"],
            DatabaseConnection = section["DatabaseConnection"],
            HasInvalidEnabledSetting = enabledValue is not null && !enabledIsValid
        };
    }

    public AdminAvailability GetAvailability()
    {
        if (!Enabled && !HasInvalidEnabledSetting)
        {
            return new AdminAvailability(false, DisabledReasonCode);
        }

        if (HasInvalidEnabledSetting || !HasCompleteConfiguration())
        {
            return new AdminAvailability(false, IncompleteConfigurationReasonCode);
        }

        return new AdminAvailability(true, null);
    }

    private bool HasCompleteConfiguration() =>
        !string.IsNullOrWhiteSpace(GitHub.ClientId) &&
        !string.IsNullOrWhiteSpace(GitHub.ClientSecret) &&
        long.TryParse(GitHub.OwnerUserId, NumberStyles.None, CultureInfo.InvariantCulture, out var ownerId) &&
        ownerId > 0 &&
        IsLoopbackUrl(GitHub.CallbackUrl, "/signin-github") &&
        IsLoopbackOrigin(FrontendOrigin) &&
        IsValidDatabaseConnection(DatabaseConnection);

    private static bool IsValidDatabaseConnection(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        try
        {
            var connection = new NpgsqlConnectionStringBuilder(value);
            return !string.IsNullOrWhiteSpace(connection.Host) &&
                !string.IsNullOrWhiteSpace(connection.Database) &&
                !string.IsNullOrWhiteSpace(connection.Username);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool IsLoopbackUrl(string? value, string path) =>
        TryGetLoopbackHttpUri(value, out var uri) &&
        uri is not null &&
        string.Equals(uri.AbsolutePath, path, StringComparison.Ordinal) &&
        string.IsNullOrEmpty(uri.Query) &&
        string.IsNullOrEmpty(uri.Fragment);

    private static bool IsLoopbackOrigin(string? value) =>
        TryGetLoopbackHttpUri(value, out var uri) &&
        uri is not null &&
        uri.AbsolutePath == "/" &&
        string.IsNullOrEmpty(uri.Query) &&
        string.IsNullOrEmpty(uri.Fragment) &&
        string.Equals(value, uri.GetLeftPart(UriPartial.Authority), StringComparison.Ordinal);

    private static bool TryGetLoopbackHttpUri(string? value, out Uri? uri)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out var parsed) &&
            parsed.IsLoopback &&
            (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps) &&
            string.IsNullOrEmpty(parsed.UserInfo))
        {
            uri = parsed;
            return true;
        }

        uri = null;
        return false;
    }
}

public sealed record AdminGitHubOptions
{
    public string? ClientId { get; init; }
    public string? ClientSecret { get; init; }
    public string? OwnerUserId { get; init; }
    public string? CallbackUrl { get; init; }
}

public sealed record AdminAvailability(bool IsAvailable, string? ReasonCode);
