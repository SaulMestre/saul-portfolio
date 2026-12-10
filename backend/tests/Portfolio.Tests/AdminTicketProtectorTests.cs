using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Portfolio.Api.Administration;
using Xunit;

namespace Portfolio.Tests;

public sealed class AdminTicketProtectorTests
{
    [Fact]
    public void ProtectsTicketBytesAndRejectsTampering()
    {
        var keyDirectory = Path.Combine(Path.GetTempPath(), $"admin-ticket-{Guid.NewGuid():N}");
        Directory.CreateDirectory(keyDirectory);

        try
        {
            var protector = new AdminTicketProtector(
                DataProtectionProvider.Create(new DirectoryInfo(keyDirectory)));
            var ticket = Encoding.UTF8.GetBytes("synthetic-admin-ticket");
            var protectedTicket = protector.Protect(ticket);

            Assert.NotEqual(Convert.ToHexString(ticket), Convert.ToHexString(protectedTicket));
            Assert.Equal(ticket, protector.Unprotect(protectedTicket));
            protectedTicket[^1] ^= 0x01;
            Assert.Throws<CryptographicException>(() => protector.Unprotect(protectedTicket));
        }
        finally
        {
            Directory.Delete(keyDirectory, recursive: true);
        }
    }
}
