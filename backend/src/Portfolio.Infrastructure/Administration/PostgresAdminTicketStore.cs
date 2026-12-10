using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pgvector.EntityFrameworkCore;
using Portfolio.Application.Administration;
using Portfolio.Infrastructure.Administration.Persistence;
using Portfolio.Infrastructure.Knowledge.Persistence;

namespace Portfolio.Infrastructure.Administration;

public sealed class PostgresAdminTicketStore(
    NpgsqlDataSource dataSource,
    IAdminTicketProtector ticketProtector) : IAdminTicketStore
{
    private PortfolioDbContext CreateContext() => new(
        new DbContextOptionsBuilder<PortfolioDbContext>()
            .UseNpgsql(dataSource, options => options.UseVector())
            .Options);

    public async Task<AdminTicketSession?> GetAsync(
        string sessionKeyHash,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var context = CreateContext();
        var row = await context.AdministratorSessions.AsNoTracking()
            .SingleOrDefaultAsync(
                session => session.SessionKeyHash == sessionKeyHash &&
                    session.IdleExpiresAt > now &&
                    session.AbsoluteExpiresAt > now,
                cancellationToken);
        return row is null
            ? null
            : new AdminTicketSession(
                row.SessionKeyHash,
                ticketProtector.Unprotect(row.ProtectedTicket),
                row.IssuedAt,
                row.LastActivityAt,
                row.IdleExpiresAt,
                row.AbsoluteExpiresAt);
    }

    public async Task StoreAsync(AdminTicketSession session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);
        await using var context = CreateContext();
        context.AdministratorSessions.Add(new AdministratorSessionRow
        {
            SessionKeyHash = session.SessionKeyHash,
            ProtectedTicket = ticketProtector.Protect(session.Ticket),
            IssuedAt = session.IssuedAt,
            LastActivityAt = session.LastActivityAt,
            IdleExpiresAt = session.IdleExpiresAt,
            AbsoluteExpiresAt = session.AbsoluteExpiresAt
        });
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task<bool> RenewAsync(
        string sessionKeyHash,
        byte[] ticket,
        DateTimeOffset lastActivityAt,
        DateTimeOffset idleExpiresAt,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        if (idleExpiresAt <= lastActivityAt ||
            idleExpiresAt > lastActivityAt.AddMinutes(30))
        {
            throw new ArgumentException("The administrative ticket lifetime is invalid.", nameof(idleExpiresAt));
        }

        await using var context = CreateContext();
        var protectedBytes = ticketProtector.Protect(ticket);
        var updated = await context.AdministratorSessions
            .Where(session =>
                session.SessionKeyHash == sessionKeyHash &&
                session.LastActivityAt <= lastActivityAt &&
                session.IdleExpiresAt > lastActivityAt &&
                session.AbsoluteExpiresAt > lastActivityAt &&
                idleExpiresAt <= session.AbsoluteExpiresAt)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(session => session.ProtectedTicket, protectedBytes)
                .SetProperty(session => session.LastActivityAt, lastActivityAt)
                .SetProperty(session => session.IdleExpiresAt, idleExpiresAt),
                cancellationToken);
        return updated == 1;
    }

    public async Task<bool> RemoveAsync(string sessionKeyHash, CancellationToken cancellationToken)
    {
        await using var context = CreateContext();
        return await context.AdministratorSessions
            .Where(session => session.SessionKeyHash == sessionKeyHash)
            .ExecuteDeleteAsync(cancellationToken) == 1;
    }

    public async Task<int> PruneExpiredAsync(
        DateTimeOffset now,
        int batchSize,
        CancellationToken cancellationToken)
    {
        if (batchSize is < 1 or > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(batchSize));
        }

        await using var context = CreateContext();
        return await context.Database.ExecuteSqlAsync($"""
            WITH expired AS (
                SELECT session_key_hash
                FROM administration.admin_sessions
                WHERE idle_expires_at <= {now} OR absolute_expires_at <= {now}
                ORDER BY LEAST(idle_expires_at, absolute_expires_at)
                LIMIT {batchSize}
                FOR UPDATE SKIP LOCKED
            )
            DELETE FROM administration.admin_sessions AS sessions
            USING expired
            WHERE sessions.session_key_hash = expired.session_key_hash
            """, cancellationToken);
    }
}
