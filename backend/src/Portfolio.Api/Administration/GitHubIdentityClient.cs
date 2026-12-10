using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Portfolio.Api.Administration;

public sealed record GitHubIdentityResult(AdminGitHubIdentity? Identity, string? ErrorCode)
{
    public bool IsValid => Identity is not null && ErrorCode is null;
}

public sealed class GitHubIdentityClient
{
    private const int MaximumProfileBytes = 64 * 1024;
    private static readonly TimeSpan RevocationTimeout = TimeSpan.FromSeconds(5);

    public async Task<GitHubIdentityResult> VerifyAndRevokeAsync(
        HttpClient backchannel,
        string accessToken,
        string? grantedScope,
        AdminOptions adminOptions,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(backchannel);
        ArgumentNullException.ThrowIfNull(adminOptions);

        GitHubProfileValidationResult? validation = null;
        string? providerFailureCode = null;
        var tokenRevoked = false;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/user");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            request.Headers.UserAgent.ParseAdd("SaulPortfolio-Admin");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");
            using var response = await backchannel.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            if (!response.IsSuccessStatusCode ||
                response.Content.Headers.ContentLength > MaximumProfileBytes)
            {
                providerFailureCode = "profile_rejected";
            }
            else
            {
                var bytes = await ReadBoundedAsync(response.Content, cancellationToken);
                using var profile = JsonDocument.Parse(bytes);
                validation = GitHubProfileValidator.Validate(
                    profile.RootElement,
                    long.Parse(
                        adminOptions.GitHub.OwnerUserId!,
                        System.Globalization.CultureInfo.InvariantCulture),
                    grantedScope);
            }
        }
        catch (HttpRequestException)
        {
            providerFailureCode = "identity_provider_unavailable";
        }
        catch (OperationCanceledException)
        {
            providerFailureCode = "identity_provider_unavailable";
        }
        catch (JsonException)
        {
            providerFailureCode = "profile_rejected";
        }
        catch (InvalidDataException)
        {
            providerFailureCode = "profile_rejected";
        }
        finally
        {
            tokenRevoked = await RevokeAccessTokenAsync(backchannel, accessToken, adminOptions);
        }

        if (!tokenRevoked)
        {
            return new GitHubIdentityResult(null, "token_revocation_failed");
        }

        if (providerFailureCode is not null)
        {
            return new GitHubIdentityResult(null, providerFailureCode);
        }

        return validation is { IsValid: true, Identity: not null }
            ? new GitHubIdentityResult(validation.Identity, null)
            : new GitHubIdentityResult(null, validation?.ErrorCode ?? "profile_rejected");
    }

    private static async Task<bool> RevokeAccessTokenAsync(
        HttpClient backchannel,
        string accessToken,
        AdminOptions adminOptions)
    {
        using var timeout = new CancellationTokenSource(RevocationTimeout);
        using var request = new HttpRequestMessage(
            HttpMethod.Delete,
            $"https://api.github.com/applications/{Uri.EscapeDataString(adminOptions.GitHub.ClientId!)}/token")
        {
            Content = System.Net.Http.Json.JsonContent.Create(new { access_token = accessToken })
        };
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes(
            $"{adminOptions.GitHub.ClientId}:{adminOptions.GitHub.ClientSecret}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        request.Headers.UserAgent.ParseAdd("SaulPortfolio-Admin");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.Add("X-GitHub-Api-Version", "2022-11-28");

        try
        {
            using var response = await backchannel.SendAsync(request, timeout.Token);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
        catch (TaskCanceledException)
        {
            return false;
        }
    }

    private static async Task<byte[]> ReadBoundedAsync(
        HttpContent content,
        CancellationToken cancellationToken)
    {
        await using var input = await content.ReadAsStreamAsync(cancellationToken);
        using var output = new MemoryStream();
        var buffer = new byte[8192];
        while (true)
        {
            var read = await input.ReadAsync(buffer, cancellationToken);
            if (read == 0)
            {
                return output.ToArray();
            }

            if (output.Length + read > MaximumProfileBytes)
            {
                throw new InvalidDataException("The identity provider response exceeded its limit.");
            }

            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }
    }
}
