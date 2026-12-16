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
    public bool HostedMode { get; init; }
    public AdminGitHubOptions GitHub { get; init; } = new();
    public AdminMfaOptions Mfa { get; init; } = new();
    public string? FrontendOrigin { get; init; }
    public string? ProxySharedSecret { get; init; }
    public string? DatabaseConnection { get; init; }
    internal bool HasInvalidEnabledSetting { get; init; }
    internal bool HasInvalidHostedModeSetting { get; init; }

    public static AdminOptions Bind(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        var enabledValue = section["Enabled"];
        var enabledIsValid = bool.TryParse(enabledValue, out var enabled);
        var hostedValue = section["HostedMode"];
        var hosted = false;
        var hostedIsValid = hostedValue is null || bool.TryParse(hostedValue, out hosted);
        var versionIsValid = int.TryParse(
            section["Mfa:CredentialVersion"],
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var credentialVersion);

        return new AdminOptions
        {
            Enabled = enabledIsValid && enabled,
            AuditRetentionEnabled = bool.TryParse(section["AuditRetentionEnabled"], out var retentionEnabled) && retentionEnabled,
            HostedMode = hostedIsValid && hostedValue is not null && hosted,
            GitHub = new AdminGitHubOptions
            {
                ClientId = section["GitHub:ClientId"],
                ClientSecret = section["GitHub:ClientSecret"],
                OwnerUserId = section["GitHub:OwnerUserId"],
                CallbackUrl = section["GitHub:CallbackUrl"]
            },
            Mfa = new AdminMfaOptions
            {
                Secret = section["Mfa:Secret"],
                CredentialVersion = versionIsValid ? credentialVersion : 0
            },
            FrontendOrigin = section["FrontendOrigin"],
            ProxySharedSecret = section["ProxySharedSecret"],
            DatabaseConnection = section["DatabaseConnection"],
            HasInvalidEnabledSetting = enabledValue is not null && !enabledIsValid,
            HasInvalidHostedModeSetting = !hostedIsValid
        };
    }

    public AdminAvailability GetAvailability()
    {
        if (!Enabled && !HasInvalidEnabledSetting)
        {
            return new AdminAvailability(false, DisabledReasonCode);
        }

        if (HasInvalidEnabledSetting || HasInvalidHostedModeSetting || !HasCompleteConfiguration())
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
        HasValidMfaConfiguration() &&
        HasValidTransportConfiguration() &&
        IsValidDatabaseConnection(DatabaseConnection);

    private bool HasValidMfaConfiguration() =>
        Mfa.CredentialVersion > 0 &&
        Mfa.Secret is { Length: >= 32 and <= 128 } &&
        Mfa.Secret.All(character => character is >= 'A' and <= 'Z' or >= '2' and <= '7');

    private bool HasValidTransportConfiguration()
    {
        if (!HostedMode)
        {
            return IsLoopbackUrl(GitHub.CallbackUrl, "/signin-github") &&
                IsLoopbackOrigin(FrontendOrigin);
        }

        return TryGetHttpsOrigin(FrontendOrigin, out var frontendOrigin) &&
            Uri.TryCreate(GitHub.CallbackUrl, UriKind.Absolute, out var callback) &&
            callback.Scheme == Uri.UriSchemeHttps &&
            string.IsNullOrEmpty(callback.UserInfo) &&
            string.Equals(callback.AbsolutePath, "/signin-github", StringComparison.Ordinal) &&
            string.IsNullOrEmpty(callback.Query) &&
            string.IsNullOrEmpty(callback.Fragment) &&
            string.Equals(
                callback.GetLeftPart(UriPartial.Authority),
                frontendOrigin,
                StringComparison.Ordinal) &&
            ProxySharedSecret is { Length: >= 32 };
    }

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

    private static bool TryGetHttpsOrigin(string? value, out string? origin)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
            uri.Scheme == Uri.UriSchemeHttps &&
            string.IsNullOrEmpty(uri.UserInfo) &&
            uri.AbsolutePath == "/" &&
            string.IsNullOrEmpty(uri.Query) &&
            string.IsNullOrEmpty(uri.Fragment) &&
            string.Equals(value, uri.GetLeftPart(UriPartial.Authority), StringComparison.Ordinal))
        {
            origin = value;
            return true;
        }

        origin = null;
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

public sealed record AdminMfaOptions
{
    public string? Secret { get; init; }
    public int CredentialVersion { get; init; }
}

public sealed record AdminAvailability(bool IsAvailable, string? ReasonCode);
