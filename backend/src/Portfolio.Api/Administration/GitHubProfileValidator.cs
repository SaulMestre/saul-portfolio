using System.Text.Json;

namespace Portfolio.Api.Administration;

public sealed record AdminGitHubIdentity(long UserId, string Login);

public sealed record GitHubProfileValidationResult(
    AdminGitHubIdentity? Identity,
    string? ErrorCode)
{
    public bool IsValid => Identity is not null && ErrorCode is null;
}

public static class GitHubProfileValidator
{
    private const string RequiredScope = "read:user";

    public static GitHubProfileValidationResult Validate(
        JsonElement profile,
        long configuredOwnerId,
        string? grantedScope)
    {
        if (!string.Equals(grantedScope?.Trim(), RequiredScope, StringComparison.Ordinal))
        {
            return new GitHubProfileValidationResult(null, "scope_rejected");
        }

        if (profile.ValueKind != JsonValueKind.Object ||
            !profile.TryGetProperty("id", out var idElement) ||
            idElement.ValueKind != JsonValueKind.Number ||
            !idElement.TryGetInt64(out var userId) ||
            userId <= 0 ||
            !profile.TryGetProperty("login", out var loginElement) ||
            loginElement.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(loginElement.GetString()) ||
            !profile.TryGetProperty("two_factor_authentication", out var twoFactorElement) ||
            twoFactorElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            return new GitHubProfileValidationResult(null, "profile_rejected");
        }

        if (userId != configuredOwnerId)
        {
            return new GitHubProfileValidationResult(null, "owner_only");
        }

        if (!twoFactorElement.GetBoolean())
        {
            return new GitHubProfileValidationResult(null, "two_factor_required");
        }

        return new GitHubProfileValidationResult(
            new AdminGitHubIdentity(userId, loginElement.GetString()!),
            null);
    }
}
