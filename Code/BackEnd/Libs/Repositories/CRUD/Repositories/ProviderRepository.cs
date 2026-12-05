using Microsoft.EntityFrameworkCore;
using Repositories.CRUD.Interfaces;
using Repositories.Models;

namespace Repositories.CRUD.Repositories;

public interface IProviderRepository : IRepository<Provider>
{
    /// <summary>Looks a provider up by its unique Code (e.g. "ELECTRICA").</summary>
    Task<Provider?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>Providers that can take new accounts / settlements, ordered by Name.</summary>
    Task<IEnumerable<Provider>> GetEnabledAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// True if any ProviderAccount or ProviderSettlement references the provider.
    /// Such a provider cannot be deleted (FKs are Restrict) - disable it instead.
    /// </summary>
    Task<bool> IsInUseAsync(int providerId, CancellationToken cancellationToken = default);
}

public class ProviderRepository : Repository<Provider>, IProviderRepository
{
    private readonly VnmDbContext _context;

    public ProviderRepository(VnmDbContext context)
        : base(context)
    {
        _context = context;
    }

    public async Task<Provider?> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
    {
        return await _context.Providers
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Code == code, cancellationToken);
    }

    public async Task<IEnumerable<Provider>> GetEnabledAsync(CancellationToken cancellationToken = default)
    {
        return await _context.Providers
            .AsNoTracking()
            .Where(p => p.IsEnabled)
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> IsInUseAsync(int providerId, CancellationToken cancellationToken = default)
    {
        return await _context.ProviderAccounts.AsNoTracking().AnyAsync(a => a.ProviderId == providerId, cancellationToken)
            || await _context.ProviderSettlements.AsNoTracking().AnyAsync(s => s.ProviderId == providerId, cancellationToken);
    }
}
