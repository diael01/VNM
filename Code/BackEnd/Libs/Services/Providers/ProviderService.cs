using AutoMapper;
using Infrastructure.DTOs;
using Infrastructure.Exceptions;
using Repositories.CRUD.Repositories;
using Repositories.Models;

namespace Services.Providers;

public interface IProviderService
{
    Task<List<ProviderDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<ProviderDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <exception cref="ConflictException">A provider with the same Code already exists.</exception>
    Task<ProviderDto> CreateAsync(ProviderDto dto, CancellationToken cancellationToken = default);

    /// <exception cref="KeyNotFoundException">Provider does not exist.</exception>
    /// <exception cref="ConflictException">Another provider already uses the Code.</exception>
    Task<ProviderDto> UpdateAsync(int id, ProviderDto dto, CancellationToken cancellationToken = default);

    /// <returns>false if the provider does not exist.</returns>
    /// <exception cref="ConflictException">Provider still has accounts or settlements.</exception>
    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);
}

public sealed class ProviderService : IProviderService
{
    private readonly IProviderRepository _providerRepository;
    private readonly IMapper _mapper;

    public ProviderService(IProviderRepository providerRepository, IMapper mapper)
    {
        _providerRepository = providerRepository;
        _mapper = mapper;
    }

    public async Task<List<ProviderDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var providers = await _providerRepository.GetAllAsync(cancellationToken);
        return _mapper.Map<List<ProviderDto>>(providers.OrderBy(p => p.Name).ThenBy(p => p.Id));
    }

    public async Task<ProviderDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var provider = await _providerRepository.GetByIdAsync(id, cancellationToken);
        return provider is null ? null : _mapper.Map<ProviderDto>(provider);
    }

    public async Task<ProviderDto> CreateAsync(ProviderDto dto, CancellationToken cancellationToken = default)
    {
        var entity = _mapper.Map<Provider>(dto);
        entity.Id = 0;
        Normalize(entity);

        await EnsureCodeIsFreeAsync(entity.Code, currentId: null, cancellationToken);

        var created = await _providerRepository.AddAsync(entity, cancellationToken);
        return _mapper.Map<ProviderDto>(created);
    }

    public async Task<ProviderDto> UpdateAsync(int id, ProviderDto dto, CancellationToken cancellationToken = default)
    {
        var existing = await _providerRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"Provider {id} was not found.");

        // Update only mutable business fields; audit fields and relationships are preserved.
        existing.Name = dto.Name;
        existing.Code = dto.Code;
        existing.Country = dto.Country;
        existing.Currency = dto.Currency;
        existing.RatePerKwh = dto.RatePerKwh;
        existing.AcceptanceRate = dto.AcceptanceRate;
        existing.SettlementMode = dto.SettlementMode;
        existing.ApiBaseUrl = dto.ApiBaseUrl;
        existing.IsEnabled = dto.IsEnabled;
        Normalize(existing);

        await EnsureCodeIsFreeAsync(existing.Code, currentId: id, cancellationToken);

        var updated = await _providerRepository.UpdateAsync(existing, cancellationToken);
        return _mapper.Map<ProviderDto>(updated);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var existing = await _providerRepository.GetByIdAsync(id, cancellationToken);
        if (existing is null) return false;

        if (await _providerRepository.IsInUseAsync(id, cancellationToken))
        {
            throw new ConflictException(
                $"Provider '{existing.Code}' has accounts or settlements and cannot be deleted. Disable it instead.");
        }

        return await _providerRepository.DeleteAsync(id, cancellationToken);
    }

    private async Task EnsureCodeIsFreeAsync(string code, int? currentId, CancellationToken cancellationToken)
    {
        var sameCode = await _providerRepository.GetByCodeAsync(code, cancellationToken);
        if (sameCode is not null && sameCode.Id != currentId)
        {
            throw new ConflictException($"A provider with code '{code}' already exists.");
        }
    }

    /// <summary>
    /// Codes/currencies are stored upper-case so uniqueness behaves the same on SQL Server
    /// (case-insensitive collation) and on case-sensitive stores (tests, other databases).
    /// </summary>
    private static void Normalize(Provider provider)
    {
        provider.Name = provider.Name.Trim();
        provider.Code = provider.Code.Trim().ToUpperInvariant();
        provider.Country = provider.Country.Trim();
        provider.Currency = provider.Currency.Trim().ToUpperInvariant();
        provider.ApiBaseUrl = string.IsNullOrWhiteSpace(provider.ApiBaseUrl) ? null : provider.ApiBaseUrl.Trim();
    }
}
