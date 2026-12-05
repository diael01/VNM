using Microsoft.EntityFrameworkCore;
using Repositories.CRUD.Interfaces;
using Repositories.Models;

namespace Repositories.CRUD.Repositories;

public interface IProviderAccountRepository : IRepository<ProviderAccount>
{
    /// <summary>All accounts (enabled and disabled) held at a provider.</summary>
    Task<IEnumerable<ProviderAccount>> GetByProviderIdAsync(int providerId, CancellationToken cancellationToken = default);

    /// <summary>All accounts of an address, including disabled (historical) ones.</summary>
    Task<IEnumerable<ProviderAccount>> GetByAddressIdAsync(int addressId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The address's current account, with its Provider loaded, or null.
    /// Answers "which provider serves this address?" - at most one exists
    /// (filtered unique index IX_ProviderAccounts_AddressId_Enabled).
    /// </summary>
    Task<ProviderAccount?> GetEnabledForAddressAsync(int addressId, CancellationToken cancellationToken = default);
}

public class ProviderAccountRepository : Repository<ProviderAccount>, IProviderAccountRepository
{
    private readonly VnmDbContext _context;

    public ProviderAccountRepository(VnmDbContext context)
        : base(context)
    {
        _context = context;
    }

    public async Task<IEnumerable<ProviderAccount>> GetByProviderIdAsync(int providerId, CancellationToken cancellationToken = default)
    {
        return await _context.ProviderAccounts
            .AsNoTracking()
            .Where(a => a.ProviderId == providerId)
            .OrderBy(a => a.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<ProviderAccount>> GetByAddressIdAsync(int addressId, CancellationToken cancellationToken = default)
    {
        return await _context.ProviderAccounts
            .AsNoTracking()
            .Where(a => a.AddressId == addressId)
            .OrderBy(a => a.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<ProviderAccount?> GetEnabledForAddressAsync(int addressId, CancellationToken cancellationToken = default)
    {
        return await _context.ProviderAccounts
            .AsNoTracking()
            .Include(a => a.Provider)
            .FirstOrDefaultAsync(a => a.AddressId == addressId && a.IsEnabled, cancellationToken);
    }
}
