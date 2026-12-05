using Microsoft.EntityFrameworkCore;
using Repositories.CRUD.Repositories;
using Repositories.Models;
using Xunit;
using static BackEnd.Tests.Unit.Repositories.ProviderTestData;

namespace BackEnd.Tests.Unit.Repositories;

public class ProviderAccountRepositoryTests
{
    private VnmDbContext CreateContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<VnmDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new VnmDbContext(options);
    }

    [Fact]
    public async Task AddAndGetByIdAsync_Works()
    {
        using var context = CreateContext("ProviderAccount_AddAndGetById");
        var provider = await new ProviderRepository(context).AddAsync(NewProvider("ELECTRICA"));
        var address = await new AddressRepository(context).AddAsync(NewAddress());
        var repository = new ProviderAccountRepository(context);

        var created = await repository.AddAsync(NewAccount(provider.Id, address.Id, "ACC-1"));
        Assert.NotNull(created);
        Assert.True(created.Id > 0);

        var fetched = await repository.GetByIdAsync(created.Id);
        Assert.NotNull(fetched);
        Assert.Equal(created.Id, fetched!.Id);
        Assert.Equal("ACC-1", fetched.AccountNumber);
        Assert.Equal("POD-ACC-1", fetched.MeteringPointCode);
        Assert.Equal(provider.Id, fetched.ProviderId);
        Assert.Equal(address.Id, fetched.AddressId);
    }

    [Fact]
    public async Task UpdateAsync_PersistsChanges()
    {
        using var context = CreateContext("ProviderAccount_Update");
        var provider = await new ProviderRepository(context).AddAsync(NewProvider("ELECTRICA"));
        var address = await new AddressRepository(context).AddAsync(NewAddress());
        var repository = new ProviderAccountRepository(context);

        var account = await repository.AddAsync(NewAccount(provider.Id, address.Id, "ACC-1"));

        account.IsEnabled = false;
        account.MeteringPointCode = "POD-NEW";
        await repository.UpdateAsync(account);

        var fetched = await repository.GetByIdAsync(account.Id);
        Assert.NotNull(fetched);
        Assert.False(fetched!.IsEnabled);
        Assert.Equal("POD-NEW", fetched.MeteringPointCode);
        Assert.NotNull(fetched.UpdatedAtUtc);
    }

    [Fact]
    public async Task DeleteAsync_RemovesAccount()
    {
        using var context = CreateContext("ProviderAccount_Delete");
        var provider = await new ProviderRepository(context).AddAsync(NewProvider("ELECTRICA"));
        var address = await new AddressRepository(context).AddAsync(NewAddress());
        var repository = new ProviderAccountRepository(context);

        var account = await repository.AddAsync(NewAccount(provider.Id, address.Id, "ACC-1"));

        Assert.True(await repository.DeleteAsync(account.Id));
        Assert.Null(await repository.GetByIdAsync(account.Id));
        Assert.False(await repository.DeleteAsync(account.Id));
    }

    [Fact]
    public async Task GetByProviderIdAsync_ReturnsOnlyThatProvidersAccounts()
    {
        using var context = CreateContext("ProviderAccount_GetByProvider");
        var providers = new ProviderRepository(context);
        var electrica = await providers.AddAsync(NewProvider("ELECTRICA"));
        var enel = await providers.AddAsync(NewProvider("ENEL"));
        var addresses = new AddressRepository(context);
        var a1 = await addresses.AddAsync(NewAddress("Cluj-Napoca"));
        var a2 = await addresses.AddAsync(NewAddress("Bucuresti"));
        var repository = new ProviderAccountRepository(context);

        await repository.AddAsync(NewAccount(electrica.Id, a1.Id, "E-1"));
        await repository.AddAsync(NewAccount(electrica.Id, a2.Id, "E-2", isEnabled: false));
        await repository.AddAsync(NewAccount(enel.Id, a2.Id, "N-1"));

        var accounts = (await repository.GetByProviderIdAsync(electrica.Id)).ToList();

        Assert.Equal(new[] { "E-1", "E-2" }, accounts.Select(a => a.AccountNumber));
    }

    [Fact]
    public async Task GetByAddressIdAsync_ReturnsAllAccountsOfAddress_IncludingDisabled()
    {
        using var context = CreateContext("ProviderAccount_GetByAddress");
        var providers = new ProviderRepository(context);
        var electrica = await providers.AddAsync(NewProvider("ELECTRICA"));
        var enel = await providers.AddAsync(NewProvider("ENEL"));
        var addresses = new AddressRepository(context);
        var home = await addresses.AddAsync(NewAddress("Cluj-Napoca"));
        var other = await addresses.AddAsync(NewAddress("Bucuresti"));
        var repository = new ProviderAccountRepository(context);

        // home switched from Electrica to Enel: old account kept as history
        await repository.AddAsync(NewAccount(electrica.Id, home.Id, "OLD", isEnabled: false));
        await repository.AddAsync(NewAccount(enel.Id, home.Id, "CURRENT"));
        await repository.AddAsync(NewAccount(enel.Id, other.Id, "OTHER"));

        var accounts = (await repository.GetByAddressIdAsync(home.Id)).ToList();

        Assert.Equal(new[] { "OLD", "CURRENT" }, accounts.Select(a => a.AccountNumber));
    }

    [Fact]
    public async Task GetEnabledForAddressAsync_ReturnsEnabledAccount_WithProviderLoaded()
    {
        using var context = CreateContext("ProviderAccount_GetEnabledForAddress");
        var providers = new ProviderRepository(context);
        var electrica = await providers.AddAsync(NewProvider("ELECTRICA"));
        var enel = await providers.AddAsync(NewProvider("ENEL", "Enel Energie"));
        var home = await new AddressRepository(context).AddAsync(NewAddress());
        var repository = new ProviderAccountRepository(context);

        await repository.AddAsync(NewAccount(electrica.Id, home.Id, "OLD", isEnabled: false));
        await repository.AddAsync(NewAccount(enel.Id, home.Id, "CURRENT"));

        // Fresh context: proves Provider comes from Include(), not from the change tracker.
        using var readContext = CreateContext("ProviderAccount_GetEnabledForAddress");
        var current = await new ProviderAccountRepository(readContext).GetEnabledForAddressAsync(home.Id);

        Assert.NotNull(current);
        Assert.Equal("CURRENT", current!.AccountNumber);
        Assert.NotNull(current.Provider);
        Assert.Equal("Enel Energie", current.Provider.Name);
    }

    [Fact]
    public async Task GetEnabledForAddressAsync_ReturnsNull_WhenAddressHasOnlyDisabledAccounts()
    {
        using var context = CreateContext("ProviderAccount_GetEnabledForAddress_None");
        var provider = await new ProviderRepository(context).AddAsync(NewProvider("ELECTRICA"));
        var home = await new AddressRepository(context).AddAsync(NewAddress());
        var repository = new ProviderAccountRepository(context);

        await repository.AddAsync(NewAccount(provider.Id, home.Id, "OLD", isEnabled: false));

        Assert.Null(await repository.GetEnabledForAddressAsync(home.Id));
    }
}
