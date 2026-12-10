namespace Portfolio.Application.Administration;

public sealed record AdminTicketSession(
    string SessionKeyHash,
    byte[] Ticket,
    DateTimeOffset IssuedAt,
    DateTimeOffset LastActivityAt,
    DateTimeOffset IdleExpiresAt,
    DateTimeOffset AbsoluteExpiresAt);

public interface IAdminTicketProtector
{
    byte[] Protect(byte[] ticket);

    byte[] Unprotect(byte[] protectedTicket);
}

public interface IAdminTicketStore
{
    Task<AdminTicketSession?> GetAsync(
        string sessionKeyHash,
        DateTimeOffset now,
        CancellationToken cancellationToken);

    Task StoreAsync(AdminTicketSession session, CancellationToken cancellationToken);

    Task<bool> RenewAsync(
        string sessionKeyHash,
        byte[] ticket,
        DateTimeOffset lastActivityAt,
        DateTimeOffset idleExpiresAt,
        CancellationToken cancellationToken);

    Task<bool> RemoveAsync(string sessionKeyHash, CancellationToken cancellationToken);

    Task<int> PruneExpiredAsync(
        DateTimeOffset now,
        int batchSize,
        CancellationToken cancellationToken);
}
