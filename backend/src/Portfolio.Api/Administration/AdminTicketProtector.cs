using Microsoft.AspNetCore.DataProtection;
using Portfolio.Application.Administration;

namespace Portfolio.Api.Administration;

public sealed class AdminTicketProtector : IAdminTicketProtector
{
    private readonly IDataProtector _protector;

    public AdminTicketProtector(IDataProtectionProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        _protector = provider.CreateProtector("Portfolio.Administration.Ticket.v1");
    }

    public byte[] Protect(byte[] ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        return _protector.Protect(ticket);
    }

    public byte[] Unprotect(byte[] protectedTicket)
    {
        ArgumentNullException.ThrowIfNull(protectedTicket);
        return _protector.Unprotect(protectedTicket);
    }
}
