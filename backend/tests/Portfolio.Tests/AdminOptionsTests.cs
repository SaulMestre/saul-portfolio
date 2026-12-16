using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Portfolio.Api.Administration;
using Xunit;

namespace Portfolio.Tests;

public sealed class AdminOptionsTests
{
    [Fact]
    public void AdministrationIsDisabledByDefault()
    {
        var availability = new AdminOptions().GetAvailability();

        Assert.False(availability.IsAvailable);
        Assert.Equal("admin_disabled", availability.ReasonCode);
    }

    [Fact]
    public void IncompleteEnabledConfigurationFailsClosedWithASanitizedReason()
    {
        var options = new AdminOptions
        {
            Enabled = true,
            GitHub = new AdminGitHubOptions
            {
                ClientId = "synthetic-client",
                ClientSecret = "synthetic-secret"
            }
        };

        var availability = options.GetAvailability();

        Assert.False(availability.IsAvailable);
        Assert.Equal("admin_configuration_incomplete", availability.ReasonCode);
        Assert.DoesNotContain(
            "synthetic-secret",
            availability.ReasonCode ?? string.Empty,
            StringComparison.Ordinal);
    }

    [Fact]
    public void CompleteLoopbackConfigurationEnablesAdministration()
    {
        var options = new AdminOptions
        {
            Enabled = true,
            GitHub = new AdminGitHubOptions
            {
                ClientId = "synthetic-client",
                ClientSecret = "synthetic-secret",
                OwnerUserId = "123456",
                CallbackUrl = "http://127.0.0.1:5080/signin-github"
            },
            Mfa = SyntheticMfaOptions(),
            FrontendOrigin = "http://127.0.0.1:3000",
            DatabaseConnection = "Host=127.0.0.1;Database=portfolio_test;Username=test;Password=test"
        };

        var availability = options.GetAvailability();

        Assert.True(availability.IsAvailable);
        Assert.Null(availability.ReasonCode);
    }

    [Theory]
    [InlineData("https://example.com/signin-github", "http://127.0.0.1:3000")]
    [InlineData("http://127.0.0.1:5080/signin-github", "https://example.com")]
    [InlineData("http://127.0.0.1:5080/other", "http://127.0.0.1:3000")]
    public void NonLoopbackOrUnexpectedCallbackConfigurationFailsClosed(
        string callbackUrl,
        string frontendOrigin)
    {
        var completeOptions = CreateCompleteOptions();
        var options = completeOptions with
        {
            GitHub = completeOptions.GitHub with { CallbackUrl = callbackUrl },
            FrontendOrigin = frontendOrigin
        };

        Assert.False(options.GetAvailability().IsAvailable);
    }

    [Fact]
    public void InvalidDatabaseConnectionStringDisablesOnlyAdministration()
    {
        var options = CreateCompleteOptions() with
        {
            DatabaseConnection = "not a valid connection string"
        };

        var availability = options.GetAvailability();

        Assert.False(availability.IsAvailable);
        Assert.Equal("admin_configuration_incomplete", availability.ReasonCode);
    }

    [Fact]
    public void MissingMfaConfigurationFailsClosed()
    {
        var options = CreateCompleteOptions() with { Mfa = new AdminMfaOptions() };

        Assert.False(options.GetAvailability().IsAvailable);
    }

    [Fact]
    public void ExactHttpsSameOriginHostedConfigurationCanBeEnabled()
    {
        var options = CreateCompleteOptions() with
        {
            HostedMode = true,
            GitHub = CreateCompleteOptions().GitHub with
            {
                CallbackUrl = "https://portfolio.example/signin-github"
            },
            FrontendOrigin = "https://portfolio.example",
            ProxySharedSecret = new string('s', 32)
        };

        Assert.True(options.GetAvailability().IsAvailable);
        Assert.False((options with
        {
            GitHub = options.GitHub with { CallbackUrl = "https://api.example/signin-github" }
        }).GetAvailability().IsAvailable);
        Assert.False((options with { ProxySharedSecret = "short" }).GetAvailability().IsAvailable);
    }

    [Fact]
    public async Task IncompleteAdminConfigurationDoesNotBlockPublicStartup()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Admin:Enabled", "true");
            builder.UseSetting("Admin:GitHub:ClientSecret", "synthetic-secret");
        });
        using var client = factory.CreateClient();

        var availability = factory.Services.GetRequiredService<AdminAvailability>();
        Assert.False(availability.IsAvailable);
        Assert.Equal("admin_configuration_incomplete", availability.ReasonCode);

        using var healthResponse = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, healthResponse.StatusCode);

        using var projectsResponse = await client.GetAsync("/api/portfolio/projects?locale=en");
        Assert.Equal(HttpStatusCode.OK, projectsResponse.StatusCode);

        using var verifyResponse = await client.PostAsync("/api/admin/auth/mfa/verify", null);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, verifyResponse.StatusCode);

        using var logoutResponse = await client.PostAsync("/api/admin/auth/logout", null);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, logoutResponse.StatusCode);
    }

    private static AdminOptions CreateCompleteOptions() => new()
    {
        Enabled = true,
        GitHub = new AdminGitHubOptions
        {
            ClientId = "synthetic-client",
            ClientSecret = "synthetic-secret",
            OwnerUserId = "123456",
            CallbackUrl = "http://127.0.0.1:5080/signin-github"
        },
        Mfa = SyntheticMfaOptions(),
        FrontendOrigin = "http://127.0.0.1:3000",
        DatabaseConnection = "Host=127.0.0.1;Database=portfolio_test;Username=test;Password=test"
    };

    private static AdminMfaOptions SyntheticMfaOptions() => new()
    {
        Secret = "JBSWY3DPEHPK3PXPJBSWY3DPEHPK3PXP",
        CredentialVersion = 1
    };
}
