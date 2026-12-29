using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.WebUtilities;
using Portfolio.Application.Administration;

namespace Portfolio.Api.Administration;

public sealed class AdminTicketStoreAdapter(IAdminTicketStore store) : ITicketStore
{
    private static readonly TimeSpan IdleLifetime = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan AbsoluteLifetime = TimeSpan.FromHours(8);

    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        var issuedAt = ticket.Properties.IssuedUtc ?? DateTimeOffset.UtcNow;
        ticket.Properties.IssuedUtc = issuedAt;
        ticket.Properties.ExpiresUtc = issuedAt.Add(IdleLifetime);
        ticket.Properties.IsPersistent = false;

        var sessionKey = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var sessionKeyHash = HashSessionKey(sessionKey);
        var session = new AdminTicketSession(
            sessionKeyHash,
            TicketSerializer.Default.Serialize(ticket),
            issuedAt,
            issuedAt,
            issuedAt.Add(IdleLifetime),
            issuedAt.Add(AbsoluteLifetime));
        await store.StoreAsync(session, CancellationToken.None);
        return sessionKey;
    }

    public async Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        var now = DateTimeOffset.UtcNow;
        var sessionKeyHash = HashSessionKey(key);
        var current = await store.GetAsync(sessionKeyHash, now, CancellationToken.None);
        if (current is null)
        {
            return;
        }

        var idleExpiresAt = Min(now.Add(IdleLifetime), current.AbsoluteExpiresAt);
        ticket.Properties.IssuedUtc = current.IssuedAt;
        ticket.Properties.ExpiresUtc = idleExpiresAt;
        ticket.Properties.IsPersistent = false;

        var renewed = await store.RenewAsync(
            sessionKeyHash,
            TicketSerializer.Default.Serialize(ticket),
            now,
            idleExpiresAt,
            CancellationToken.None);
        if (!renewed)
        {
            throw new InvalidOperationException("The administrator session could not be renewed.");
        }
    }

    public async Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        var session = await store.GetAsync(HashSessionKey(key), DateTimeOffset.UtcNow, CancellationToken.None);
        return session is null
            ? null
            : TicketSerializer.Default.Deserialize(session.Ticket);
    }

    public async Task RemoveAsync(string key) =>
        await store.RemoveAsync(HashSessionKey(key), CancellationToken.None);

    private static string HashSessionKey(string sessionKey) =>
        Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(sessionKey))).ToLowerInvariant();

    private static DateTimeOffset Min(DateTimeOffset left, DateTimeOffset right) =>
        left < right ? left : right;
}
