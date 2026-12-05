using Infrastructure.Enums;
using Microsoft.EntityFrameworkCore;
using Repositories.CRUD.Repositories;
using Repositories.Models;
using Xunit;
using static BackEnd.Tests.Unit.Repositories.ProviderTestData;

namespace BackEnd.Tests.Unit.Repositories;

public class ProviderRepositoryTests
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
        using var context = CreateContext("Provider_AddAndGetById");
        var repository = new ProviderRepository(context);

        var created = await repository.AddAsync(NewProvider("ELECTRICA", "Electrica Furnizare"));
        Assert.NotNull(created);
        Assert.True(created.Id > 0);

        var fetched = await repository.GetByIdAsync(created.Id);
        Assert.NotNull(fetched);
        Assert.Equal(created.Id, fetched!.Id);
        Assert.Equal("Electrica Furnizare", fetched.Name);
        Assert.Equal(0.8m, fetched.RatePerKwh);
        Assert.Equal(ProviderSettlementMode.Monetary, fetched.SettlementModeEnum);
    }

    [Fact]
    public async Task AddAsync_SetsAuditFields()
    {
        using var context = CreateContext("Provider_AuditFields");
        var repository = new ProviderRepository(context);

        var created = await repository.AddAsync(NewProvider("ENEL"));

        Assert.NotEqual(default, created.CreatedAtUtc);
        Assert.Equal("system", created.CreatedBy);
        Assert.Null(created.UpdatedAtUtc);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsAllProviders()
    {
        using var context = CreateContext("Provider_GetAll");
        var repository = new ProviderRepository(context);

        await repository.AddAsync(NewProvider("ELECTRICA"));
        await repository.AddAsync(NewProvider("ENEL", isEnabled: false));

        var all = (await repository.GetAllAsync()).ToList();

        Assert.Equal(2, all.Count);
    }

    [Fact]
    public async Task UpdateAsync_PersistsChanges_AndSetsUpdatedAudit()
    {
        using var context = CreateContext("Provider_Update");
        var repository = new ProviderRepository(context);

        var provider = await repository.AddAsync(NewProvider("EON"));

        provider.RatePerKwh = 0.95m;
        provider.IsEnabled = false;
        await repository.UpdateAsync(provider);

        var fetched = await repository.GetByIdAsync(provider.Id);
        Assert.NotNull(fetched);
        Assert.Equal(0.95m, fetched!.RatePerKwh);
        Assert.False(fetched.IsEnabled);
        Assert.NotNull(fetched.UpdatedAtUtc);
        Assert.Equal("system", fetched.UpdatedBy);
    }

    [Fact]
    public async Task DeleteAsync_RemovesProvider()
    {
        using var context = CreateContext("Provider_Delete");
        var repository = new ProviderRepository(context);

        var provider = await repository.AddAsync(NewProvider("HIDROELECTRICA"));

        var deleted = await repository.DeleteAsync(provider.Id);

        Assert.True(deleted);
        Assert.Null(await repository.GetByIdAsync(provider.Id));
    }

    [Fact]
    public async Task DeleteAsync_ReturnsFalse_WhenProviderDoesNotExist()
    {
        using var context = CreateContext("Provider_DeleteMissing");
        var repository = new ProviderRepository(context);

        var deleted = await repository.DeleteAsync(12345);

        Assert.False(deleted);
    }

    [Fact]
    public async Task GetByCodeAsync_ReturnsProvider_WhenCodeExists()
    {
        using var context = CreateContext("Provider_GetByCode");
        var repository = new ProviderRepository(context);

        await repository.AddAsync(NewProvider("ELECTRICA"));
        var enel = await repository.AddAsync(NewProvider("ENEL"));

        var fetched = await repository.GetByCodeAsync("ENEL");

        Assert.NotNull(fetched);
        Assert.Equal(enel.Id, fetched!.Id);
    }

    [Fact]
    public async Task GetByCodeAsync_ReturnsNull_WhenCodeDoesNotExist()
    {
        using var context = CreateContext("Provider_GetByCodeMissing");
        var repository = new ProviderRepository(context);

        await repository.AddAsync(NewProvider("ELECTRICA"));

        Assert.Null(await repository.GetByCodeAsync("UNKNOWN"));
    }

    [Fact]
    public async Task GetEnabledAsync_ReturnsOnlyEnabled_OrderedByName()
    {
        using var context = CreateContext("Provider_GetEnabled");
        var repository = new ProviderRepository(context);

        await repository.AddAsync(NewProvider("P1", "Zeta Energy"));
        await repository.AddAsync(NewProvider("P2", "Alpha Energy"));
        await repository.AddAsync(NewProvider("P3", "Beta Energy", isEnabled: false));

        var enabled = (await repository.GetEnabledAsync()).ToList();

        Assert.Equal(new[] { "Alpha Energy", "Zeta Energy" }, enabled.Select(p => p.Name));
    }

    [Fact]
    public async Task IsInUseAsync_ReturnsFalse_WhenNothingReferencesProvider()
    {
        using var context = CreateContext("Provider_IsInUse_None");
        var repository = new ProviderRepository(context);

        var provider = await repository.AddAsync(NewProvider("ELECTRICA"));

        Assert.False(await repository.IsInUseAsync(provider.Id));
    }

    [Fact]
    public async Task IsInUseAsync_ReturnsTrue_WhenAccountReferencesProvider()
    {
        using var context = CreateContext("Provider_IsInUse_Account");
        var repository = new ProviderRepository(context);
        var accountRepository = new ProviderAccountRepository(context);

        var provider = await repository.AddAsync(NewProvider("ELECTRICA"));
        var other = await repository.AddAsync(NewProvider("ENEL"));
        var address = await new AddressRepository(context).AddAsync(NewAddress());
        await accountRepository.AddAsync(NewAccount(provider.Id, address.Id, "ACC-1", isEnabled: false));

        Assert.True(await repository.IsInUseAsync(provider.Id));
        Assert.False(await repository.IsInUseAsync(other.Id));
    }

    [Fact]
    public async Task IsInUseAsync_ReturnsTrue_WhenSettlementReferencesProvider()
    {
        using var context = CreateContext("Provider_IsInUse_Settlement");
        var repository = new ProviderRepository(context);

        var provider = await repository.AddAsync(NewProvider("ELECTRICA"));
        context.ProviderSettlements.Add(NewSettlement(provider.Id, sourceAddressId: 1, destinationAddressId: 2));
        await context.SaveChangesAsync();

        Assert.True(await repository.IsInUseAsync(provider.Id));
    }
}
