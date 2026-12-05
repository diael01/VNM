using AutoMapper;
using Infrastructure.DTOs;
using Infrastructure.Exceptions;
using Microsoft.EntityFrameworkCore;
using Repositories.CRUD.Repositories;
using Repositories.Models;
using Services.Profiles;
using Services.Providers;
using Xunit;
using static BackEnd.Tests.Unit.Repositories.ProviderTestData;

namespace BackEnd.Tests.Unit.Repositories;

public class ProviderAccountServiceTests
{
    private static readonly IMapper Mapper =
        new MapperConfiguration(cfg => cfg.AddProfile<ProviderProfile>()).CreateMapper();

    private VnmDbContext CreateContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<VnmDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new VnmDbContext(options);
    }

    private static ProviderAccountService CreateService(VnmDbContext context) =>
        new(new ProviderAccountRepository(context), new ProviderRepository(context), new AddressRepository(context), Mapper);

    private static ProviderAccountDto Dto(int providerId, int addressId, string accountNumber, bool isEnabled = true) => new()
    {
        ProviderId = providerId,
        AddressId = addressId,
        AccountNumber = accountNumber,
        MeteringPointCode = $"POD-{accountNumber}",
        IsEnabled = isEnabled
    };

    private static async Task<(Provider electrica, Provider enel, Address home)> SeedAsync(VnmDbContext context)
    {
        var providers = new ProviderRepository(context);
        var electrica = await providers.AddAsync(NewProvider("ELECTRICA"));
        var enel = await providers.AddAsync(NewProvider("ENEL"));
        var home = await new AddressRepository(context).AddAsync(NewAddress());
        return (electrica, enel, home);
    }

    [Fact]
    public async Task Service_CRUD_Works()
    {
        using var context = CreateContext("ProviderAccountService_CRUD");
        var (electrica, _, home) = await SeedAsync(context);
        var service = CreateService(context);

        var created = await service.CreateAsync(Dto(electrica.Id, home.Id, "  ACC-1  "));
        Assert.True(created.Id > 0);
        Assert.Equal("ACC-1", created.AccountNumber);

        var fetched = await service.GetByIdAsync(created.Id);
        Assert.NotNull(fetched);

        var update = Dto(electrica.Id, home.Id, "ACC-1");
        update.MeteringPointCode = "  ";
        var updated = await service.UpdateAsync(created.Id, update);
        Assert.Null(updated.MeteringPointCode);

        Assert.True(await service.DeleteAsync(created.Id));
        Assert.Null(await service.GetByIdAsync(created.Id));
        Assert.False(await service.DeleteAsync(created.Id));
    }

    [Fact]
    public async Task GetAllAsync_FiltersByProviderAndAddress()
    {
        using var context = CreateContext("ProviderAccountService_GetAll");
        var (electrica, enel, home) = await SeedAsync(context);
        var office = await new AddressRepository(context).AddAsync(NewAddress("Bucuresti"));
        var service = CreateService(context);

        await service.CreateAsync(Dto(electrica.Id, home.Id, "E-HOME", isEnabled: false));
        await service.CreateAsync(Dto(enel.Id, home.Id, "N-HOME"));
        await service.CreateAsync(Dto(electrica.Id, office.Id, "E-OFFICE"));

        Assert.Equal(3, (await service.GetAllAsync()).Count);
        Assert.Equal(new[] { "E-HOME", "E-OFFICE" }, (await service.GetAllAsync(providerId: electrica.Id)).Select(a => a.AccountNumber));
        Assert.Equal(new[] { "E-HOME", "N-HOME" }, (await service.GetAllAsync(addressId: home.Id)).Select(a => a.AccountNumber));
        Assert.Equal(new[] { "E-HOME" }, (await service.GetAllAsync(electrica.Id, home.Id)).Select(a => a.AccountNumber));
    }

    [Fact]
    public async Task CreateAsync_UnknownProvider_ThrowsInvalidOperation()
    {
        using var context = CreateContext("ProviderAccountService_UnknownProvider");
        var (_, _, home) = await SeedAsync(context);
        var service = CreateService(context);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(Dto(999, home.Id, "ACC-1")));
        Assert.Contains("Provider 999", ex.Message);
    }

    [Fact]
    public async Task CreateAsync_UnknownAddress_ThrowsInvalidOperation()
    {
        using var context = CreateContext("ProviderAccountService_UnknownAddress");
        var (electrica, _, _) = await SeedAsync(context);
        var service = CreateService(context);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(Dto(electrica.Id, 999, "ACC-1")));
        Assert.Contains("Address 999", ex.Message);
    }

    [Fact]
    public async Task CreateAsync_AtDisabledProvider_ThrowsInvalidOperation()
    {
        using var context = CreateContext("ProviderAccountService_DisabledProvider");
        var home = await new AddressRepository(context).AddAsync(NewAddress());
        var disabled = await new ProviderRepository(context).AddAsync(NewProvider("OLD", isEnabled: false));
        var service = CreateService(context);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(Dto(disabled.Id, home.Id, "ACC-1")));
        Assert.Contains("disabled", ex.Message);
    }

    [Fact]
    public async Task CreateAsync_DuplicateAccountNumberAtSameProvider_ThrowsConflict()
    {
        using var context = CreateContext("ProviderAccountService_DuplicateNumber");
        var (electrica, enel, home) = await SeedAsync(context);
        var office = await new AddressRepository(context).AddAsync(NewAddress("Bucuresti"));
        var service = CreateService(context);
        await service.CreateAsync(Dto(electrica.Id, home.Id, "ACC-1"));

        await Assert.ThrowsAsync<ConflictException>(() => service.CreateAsync(Dto(electrica.Id, office.Id, " ACC-1 ")));

        // same number at another provider is fine
        var other = await service.CreateAsync(Dto(enel.Id, office.Id, "ACC-1"));
        Assert.True(other.Id > 0);
    }

    [Fact]
    public async Task CreateAsync_SecondActiveAccountForAddress_ThrowsConflict_ButDisabledIsAllowed()
    {
        using var context = CreateContext("ProviderAccountService_SecondActive");
        var (electrica, enel, home) = await SeedAsync(context);
        var service = CreateService(context);
        await service.CreateAsync(Dto(electrica.Id, home.Id, "E-1"));

        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.CreateAsync(Dto(enel.Id, home.Id, "N-1")));
        Assert.Contains("E-1", ex.Message);
        Assert.Contains("ELECTRICA", ex.Message);

        var inactive = await service.CreateAsync(Dto(enel.Id, home.Id, "N-1", isEnabled: false));
        Assert.False(inactive.IsEnabled);
    }

    [Fact]
    public async Task UpdateAsync_SwitchProvider_DisableOldThenActivateNew_Works()
    {
        using var context = CreateContext("ProviderAccountService_Switch");
        var (electrica, enel, home) = await SeedAsync(context);
        var service = CreateService(context);
        var oldAccount = await service.CreateAsync(Dto(electrica.Id, home.Id, "E-1"));
        var newAccount = await service.CreateAsync(Dto(enel.Id, home.Id, "N-1", isEnabled: false));

        // activating the new one first is rejected
        await Assert.ThrowsAsync<ConflictException>(() => service.UpdateAsync(newAccount.Id, Dto(enel.Id, home.Id, "N-1")));

        await service.UpdateAsync(oldAccount.Id, Dto(electrica.Id, home.Id, "E-1", isEnabled: false));
        var activated = await service.UpdateAsync(newAccount.Id, Dto(enel.Id, home.Id, "N-1"));

        Assert.True(activated.IsEnabled);
        var current = await new ProviderAccountRepository(context).GetEnabledForAddressAsync(home.Id);
        Assert.Equal(newAccount.Id, current!.Id);
    }

    [Fact]
    public async Task UpdateAsync_KeepingActiveAccountActive_DoesNotConflictWithItself()
    {
        using var context = CreateContext("ProviderAccountService_UpdateActive");
        var (electrica, _, home) = await SeedAsync(context);
        var service = CreateService(context);
        var account = await service.CreateAsync(Dto(electrica.Id, home.Id, "E-1"));

        var updated = await service.UpdateAsync(account.Id, Dto(electrica.Id, home.Id, "E-1-RENAMED"));

        Assert.Equal("E-1-RENAMED", updated.AccountNumber);
        Assert.True(updated.IsEnabled);
    }

    [Fact]
    public async Task UpdateAsync_ChangingProviderOrAddress_ThrowsInvalidOperation()
    {
        using var context = CreateContext("ProviderAccountService_ChangeKeys");
        var (electrica, enel, home) = await SeedAsync(context);
        var office = await new AddressRepository(context).AddAsync(NewAddress("Bucuresti"));
        var service = CreateService(context);
        var account = await service.CreateAsync(Dto(electrica.Id, home.Id, "E-1"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateAsync(account.Id, Dto(enel.Id, home.Id, "E-1")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateAsync(account.Id, Dto(electrica.Id, office.Id, "E-1")));
    }

    [Fact]
    public async Task UpdateAsync_ActivatingAccountAtDisabledProvider_ThrowsInvalidOperation()
    {
        using var context = CreateContext("ProviderAccountService_ActivateAtDisabled");
        var (electrica, _, home) = await SeedAsync(context);
        var service = CreateService(context);
        var account = await service.CreateAsync(Dto(electrica.Id, home.Id, "E-1", isEnabled: false));

        var provider = await new ProviderRepository(context).GetByIdAsync(electrica.Id);
        provider!.IsEnabled = false;
        await context.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateAsync(account.Id, Dto(electrica.Id, home.Id, "E-1")));
    }

    [Fact]
    public async Task UpdateAsync_ToAccountNumberUsedAtSameProvider_ThrowsConflict()
    {
        using var context = CreateContext("ProviderAccountService_UpdateDuplicateNumber");
        var (electrica, _, home) = await SeedAsync(context);
        var office = await new AddressRepository(context).AddAsync(NewAddress("Bucuresti"));
        var service = CreateService(context);
        await service.CreateAsync(Dto(electrica.Id, home.Id, "E-1"));
        var second = await service.CreateAsync(Dto(electrica.Id, office.Id, "E-2"));

        await Assert.ThrowsAsync<ConflictException>(() => service.UpdateAsync(second.Id, Dto(electrica.Id, office.Id, "E-1")));
    }

    [Fact]
    public async Task UpdateAsync_MissingAccount_ThrowsKeyNotFound()
    {
        using var context = CreateContext("ProviderAccountService_UpdateMissing");
        var service = CreateService(context);

        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.UpdateAsync(404, Dto(1, 1, "X")));
    }
}
