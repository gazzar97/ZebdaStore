using Microsoft.EntityFrameworkCore;
using Zebda.Application.Identity.Abstractions;
using Zebda.Domain.Identity;
using Zebda.Infrastructure.Persistence;

namespace Zebda.Infrastructure.Identity.Persistence;

internal sealed class CustomerRepository(ZebdaDbContext dbContext) : ICustomerRepository
{
    public void Add(Customer customer) => dbContext.Customers.Add(customer);

    public Task<Customer?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Customers.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<string?> GetPhoneAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Customers.AsNoTracking().Where(c => c.Id == id).Select(c => (string?)c.PhoneE164).FirstOrDefaultAsync(cancellationToken);

    public Task<Customer?> GetByPhoneWithDevicesAsync(string phoneE164, CancellationToken cancellationToken) =>
        dbContext.Customers.Include(c => c.Devices).FirstOrDefaultAsync(c => c.PhoneE164 == phoneE164, cancellationToken);

    public Task<Customer?> GetWithDevicesAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Customers.Include(c => c.Devices).FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<Customer?> GetWithDevicesForUpdateAsync(Guid id, CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlAsync($"SELECT 1 FROM identity.customers WHERE id = {id} FOR UPDATE", cancellationToken);
        return await dbContext.Customers.Include(c => c.Devices).FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
    }

    public Task<Customer?> GetWithAddressesAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Customers.AsNoTracking().Include(c => c.Addresses).FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public async Task<Customer?> GetWithAddressesForUpdateAsync(Guid id, CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlAsync($"SELECT 1 FROM identity.customers WHERE id = {id} FOR UPDATE", cancellationToken);
        return await dbContext.Customers.Include(c => c.Addresses).FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
    }

    public async Task<Customer?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlAsync($"SELECT 1 FROM identity.customers WHERE id = {id} FOR UPDATE", cancellationToken);
        return await dbContext.Customers.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
    }

    public async Task<Customer?> GetByPhoneWithDevicesForUpdateAsync(string phoneE164, CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlAsync($"SELECT 1 FROM identity.customers WHERE phone_e164 = {phoneE164} FOR UPDATE", cancellationToken);
        return await dbContext.Customers.Include(c => c.Devices).FirstOrDefaultAsync(c => c.PhoneE164 == phoneE164, cancellationToken);
    }

    public Task<bool> HasPasswordByPhoneAsync(string phoneE164, CancellationToken cancellationToken) =>
        dbContext.Customers.AsNoTracking().AnyAsync(c => c.PhoneE164 == phoneE164 && c.PasswordHash != null, cancellationToken);

    public async Task<CustomerAccess?> GetAccessAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await dbContext.Customers.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new { c.Status, c.FullName })
            .FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : new CustomerAccess(row.Status, !string.IsNullOrWhiteSpace(row.FullName));
    }

    public Task ClearDefaultAddressAsync(Guid customerId, CancellationToken cancellationToken) =>
        dbContext.CustomerAddresses
            .Where(a => a.CustomerId == customerId && a.IsDefault)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsDefault, false), cancellationToken);

    public Task ClearFcmTokenOfOtherCustomersAsync(string fcmToken, Guid customerId, CancellationToken cancellationToken) =>
        dbContext.CustomerDevices
            .Where(d => d.FcmToken == fcmToken && d.CustomerId != customerId)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.FcmToken, (string?)null), cancellationToken);

    public Task ClearFcmTokenOfDeviceAsync(Guid customerId, byte[] deviceIdHash, CancellationToken cancellationToken) =>
        dbContext.CustomerDevices
            .Where(d => d.CustomerId == customerId && d.DeviceIdHash == deviceIdHash && d.FcmToken != null)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.FcmToken, (string?)null), cancellationToken);

    public Task SetFirstDeliveredOrderAtAsync(Guid customerId, DateTimeOffset deliveredAt, CancellationToken cancellationToken) =>
        dbContext.Customers
            .Where(c => c.Id == customerId && c.FirstDeliveredOrderAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.FirstDeliveredOrderAt, deliveredAt), cancellationToken);
}

internal sealed class OtpChallengeRepository(ZebdaDbContext dbContext) : IOtpChallengeRepository
{
    public void Add(OtpChallenge challenge) => dbContext.OtpChallenges.Add(challenge);

    public async Task<OtpChallenge?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlAsync($"SELECT 1 FROM identity.otp_challenges WHERE id = {id} FOR UPDATE", cancellationToken);
        return await dbContext.OtpChallenges.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<DateTimeOffset>> GetCreatedSinceAsync(string phoneE164, DateTimeOffset since, CancellationToken cancellationToken) =>
        await dbContext.OtpChallenges.AsNoTracking()
            .Where(c => c.PhoneE164 == phoneE164 && c.CreatedAt > since)
            .OrderBy(c => c.CreatedAt)
            .Select(c => c.CreatedAt)
            .ToListAsync(cancellationToken);
}

internal sealed class RefreshTokenRepository(ZebdaDbContext dbContext) : IRefreshTokenRepository
{
    public void Add(RefreshToken token) => dbContext.RefreshTokens.Add(token);

    public async Task<RefreshToken?> GetByHashForUpdateAsync(byte[] tokenHash, CancellationToken cancellationToken)
    {
        await dbContext.Database.ExecuteSqlAsync($"SELECT 1 FROM identity.refresh_tokens WHERE token_hash = {tokenHash} FOR UPDATE", cancellationToken);
        return await dbContext.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);
    }

    public Task RevokeFamilyAsync(Guid customerId, Guid familyId, DateTimeOffset now, CancellationToken cancellationToken) =>
        dbContext.RefreshTokens
            .Where(t => t.CustomerId == customerId && t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);

    public Task<string?> GetFamilyDeviceIdAsync(Guid customerId, Guid familyId, CancellationToken cancellationToken) =>
        dbContext.RefreshTokens.AsNoTracking()
            .Where(t => t.CustomerId == customerId && t.FamilyId == familyId)
            .Select(t => (string?)t.DeviceId)
            .FirstOrDefaultAsync(cancellationToken);

    public Task RevokeAllAsync(Guid customerId, DateTimeOffset now, CancellationToken cancellationToken) =>
        dbContext.RefreshTokens
            .Where(t => t.CustomerId == customerId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);

    public Task RevokeOthersAsync(Guid customerId, Guid keepFamilyId, DateTimeOffset now, CancellationToken cancellationToken) =>
        dbContext.RefreshTokens
            .Where(t => t.CustomerId == customerId && t.FamilyId != keepFamilyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);
}
