using AutoMapper;
using Infrastructure.DTOs;
using Infrastructure.Exceptions;
using Repositories.CRUD.Repositories;
using Repositories.Models;

namespace Services.Providers;

public interface IProviderAccountService
{
    /// <summary>All accounts, optionally filtered by provider and/or address.</summary>
    Task<List<ProviderAccountDto>> GetAllAsync(int? providerId = null, int? addressId = null, CancellationToken cancellationToken = default);
    Task<ProviderAccountDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <exception cref="InvalidOperationException">Provider/address missing, or provider disabled.</exception>
    /// <exception cref="ConflictException">Duplicate account number, or the address already has an active account.</exception>
    Task<ProviderAccountDto> CreateAsync(ProviderAccountDto dto, CancellationToken cancellationToken = default);

    /// <exception cref="KeyNotFoundException">Account does not exist.</exception>
    /// <exception cref="InvalidOperationException">Attempt to change provider/address, or to activate at a disabled provider.</exception>
    /// <exception cref="ConflictException">Duplicate account number, or the address already has an active account.</exception>
    Task<ProviderAccountDto> UpdateAsync(int id, ProviderAccountDto dto, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default);
}

public sealed class ProviderAccountService : IProviderAccountService
{
    private readonly IProviderAccountRepository _accountRepository;
    private readonly IProviderRepository _providerRepository;
    private readonly IAddressRepository _addressRepository;
    private readonly IMapper _mapper;

    public ProviderAccountService(
        IProviderAccountRepository accountRepository,
        IProviderRepository providerRepository,
        IAddressRepository addressRepository,
        IMapper mapper)
    {
        _accountRepository = accountRepository;
        _providerRepository = providerRepository;
        _addressRepository = addressRepository;
        _mapper = mapper;
    }

    public async Task<List<ProviderAccountDto>> GetAllAsync(int? providerId = null, int? addressId = null, CancellationToken cancellationToken = default)
    {
        IEnumerable<ProviderAccount> accounts = (providerId, addressId) switch
        {
            (int p, int a) => await _accountRepository.FindAsync(x => x.ProviderId == p && x.AddressId == a, cancellationToken),
            (int p, null) => await _accountRepository.GetByProviderIdAsync(p, cancellationToken),
            (null, int a) => await _accountRepository.GetByAddressIdAsync(a, cancellationToken),
            _ => await _accountRepository.GetAllAsync(cancellationToken)
        };

        return _mapper.Map<List<ProviderAccountDto>>(accounts.OrderBy(x => x.Id));
    }

    public async Task<ProviderAccountDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var account = await _accountRepository.GetByIdAsync(id, cancellationToken);
        return account is null ? null : _mapper.Map<ProviderAccountDto>(account);
    }

    public async Task<ProviderAccountDto> CreateAsync(ProviderAccountDto dto, CancellationToken cancellationToken = default)
    {
        var provider = await _providerRepository.GetByIdAsync(dto.ProviderId, cancellationToken)
            ?? throw new InvalidOperationException($"Provider {dto.ProviderId} does not exist.");

        if (!provider.IsEnabled)
            throw new InvalidOperationException($"Provider '{provider.Code}' is disabled and cannot take new accounts.");

        if (!await _addressRepository.ExistsAsync(a => a.Id == dto.AddressId, cancellationToken))
            throw new InvalidOperationException($"Address {dto.AddressId} does not exist.");

        var entity = _mapper.Map<ProviderAccount>(dto);
        entity.Id = 0;
        Normalize(entity);

        await EnsureAccountNumberIsFreeAsync(entity.ProviderId, entity.AccountNumber, currentId: null, cancellationToken);

        if (entity.IsEnabled)
            await EnsureNoOtherActiveAccountAsync(entity.AddressId, currentId: null, cancellationToken);

        var created = await _accountRepository.AddAsync(entity, cancellationToken);
        return _mapper.Map<ProviderAccountDto>(created);
    }

    public async Task<ProviderAccountDto> UpdateAsync(int id, ProviderAccountDto dto, CancellationToken cancellationToken = default)
    {
        var existing = await _accountRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new KeyNotFoundException($"Provider account {id} was not found.");

        // An account is a contract between one address and one provider: switching means a new account.
        if (dto.ProviderId != existing.ProviderId || dto.AddressId != existing.AddressId)
            throw new InvalidOperationException(
                "ProviderId and AddressId of an account cannot be changed. Disable this account and create a new one instead.");

        var isBeingActivated = dto.IsEnabled && !existing.IsEnabled;
        if (isBeingActivated)
        {
            var provider = await _providerRepository.GetByIdAsync(existing.ProviderId, cancellationToken);
            if (provider is { IsEnabled: false })
                throw new InvalidOperationException($"Provider '{provider.Code}' is disabled; its accounts cannot be activated.");

            await EnsureNoOtherActiveAccountAsync(existing.AddressId, currentId: id, cancellationToken);
        }

        existing.AccountNumber = dto.AccountNumber;
        existing.MeteringPointCode = dto.MeteringPointCode;
        existing.IsEnabled = dto.IsEnabled;
        Normalize(existing);

        await EnsureAccountNumberIsFreeAsync(existing.ProviderId, existing.AccountNumber, currentId: id, cancellationToken);

        var updated = await _accountRepository.UpdateAsync(existing, cancellationToken);
        return _mapper.Map<ProviderAccountDto>(updated);
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _accountRepository.DeleteAsync(id, cancellationToken);
    }

    private async Task EnsureAccountNumberIsFreeAsync(int providerId, string accountNumber, int? currentId, CancellationToken cancellationToken)
    {
        var taken = await _accountRepository.ExistsAsync(
            a => a.ProviderId == providerId && a.AccountNumber == accountNumber && a.Id != currentId,
            cancellationToken);

        if (taken)
            throw new ConflictException($"Account number '{accountNumber}' already exists at this provider.");
    }

    private async Task EnsureNoOtherActiveAccountAsync(int addressId, int? currentId, CancellationToken cancellationToken)
    {
        var active = await _accountRepository.GetEnabledForAddressAsync(addressId, cancellationToken);
        if (active is not null && active.Id != currentId)
        {
            throw new ConflictException(
                $"Address {addressId} already has an active account ('{active.AccountNumber}' at '{active.Provider.Code}'). " +
                "Disable it before activating another one.");
        }
    }

    private static void Normalize(ProviderAccount account)
    {
        account.AccountNumber = account.AccountNumber.Trim();
        account.MeteringPointCode = string.IsNullOrWhiteSpace(account.MeteringPointCode) ? null : account.MeteringPointCode.Trim();
    }
}
