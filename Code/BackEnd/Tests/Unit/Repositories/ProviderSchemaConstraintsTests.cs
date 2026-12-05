using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Repositories.CRUD.Repositories;
using Repositories.Models;
using Xunit;
using static BackEnd.Tests.Unit.Repositories.ProviderTestData;

namespace BackEnd.Tests.Unit.Repositories;

/// <summary>
/// Verifies the database rules of the Providers model (AddProviders migration) through the repositories.
/// Uses SQLite because EF InMemory does not enforce unique / filtered indexes or foreign keys.
/// Every step uses a fresh DbContext so failures come from the database, not from the change tracker.
/// </summary>
public class ProviderSchemaConstraintsTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<VnmDbContext> _options;

    public ProviderSchemaConstraintsTests()
    {
        _connection = new SqliteConnection("Filename=:memory:;Foreign Keys=True");
        _connection.Open();

        _options = new DbContextOptionsBuilder<VnmDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    public void Dispose() => _connection.Dispose();

    private VnmDbContext CreateContext() => new(_options);

    private async Task<Provider> SeedProviderAsync(string code)
    {
        using var context = CreateContext();
        return await new ProviderRepository(context).AddAsync(NewProvider(code));
    }

    private async Task<Address> SeedAddressAsync(string city = "Cluj-Napoca")
    {
        using var context = CreateContext();
        return await new AddressRepository(context).AddAsync(NewAddress(city));
    }

    private async Task<ProviderAccount> SeedAccountAsync(int providerId, int addressId, string accountNumber, bool isEnabled = true)
    {
        using var context = CreateContext();
        return await new ProviderAccountRepository(context).AddAsync(NewAccount(providerId, addressId, accountNumber, isEnabled));
    }

    // ---- Providers.Code is unique (IX_Providers_Code) ----

    [Fact]
    public async Task AddProvider_WithDuplicateCode_Throws()
    {
        await SeedProviderAsync("ELECTRICA");

        using var context = CreateContext();
        var repository = new ProviderRepository(context);

        await Assert.ThrowsAsync<DbUpdateException>(() => repository.AddAsync(NewProvider("ELECTRICA")));
    }

    // ---- one enabled account per address (IX_ProviderAccounts_AddressId_Enabled, filtered) ----

    [Fact]
    public async Task AddAccount_SecondEnabledAccountForSameAddress_Throws()
    {
        var electrica = await SeedProviderAsync("ELECTRICA");
        var enel = await SeedProviderAsync("ENEL");
        var home = await SeedAddressAsync();
        await SeedAccountAsync(electrica.Id, home.Id, "E-1");

        using var context = CreateContext();
        var repository = new ProviderAccountRepository(context);

        await Assert.ThrowsAsync<DbUpdateException>(() => repository.AddAsync(NewAccount(enel.Id, home.Id, "N-1")));
    }

    [Fact]
    public async Task AddAccount_DisabledAccountsForSameAddress_AreAllowed()
    {
        var electrica = await SeedProviderAsync("ELECTRICA");
        var enel = await SeedProviderAsync("ENEL");
        var eon = await SeedProviderAsync("EON");
        var home = await SeedAddressAsync();

        // provider switch history: two disabled + one current account
        await SeedAccountAsync(electrica.Id, home.Id, "E-1", isEnabled: false);
        await SeedAccountAsync(enel.Id, home.Id, "N-1", isEnabled: false);
        await SeedAccountAsync(eon.Id, home.Id, "O-1");

        using var context = CreateContext();
        var repository = new ProviderAccountRepository(context);

        Assert.Equal(3, (await repository.GetByAddressIdAsync(home.Id)).Count());
        Assert.Equal("O-1", (await repository.GetEnabledForAddressAsync(home.Id))!.AccountNumber);
    }

    [Fact]
    public async Task UpdateAccount_SwitchingProvider_DisableOldThenEnableNew_Works()
    {
        var electrica = await SeedProviderAsync("ELECTRICA");
        var enel = await SeedProviderAsync("ENEL");
        var home = await SeedAddressAsync();
        var oldAccount = await SeedAccountAsync(electrica.Id, home.Id, "E-1");
        var newAccount = await SeedAccountAsync(enel.Id, home.Id, "N-1", isEnabled: false);

        using (var context = CreateContext())
        {
            var repository = new ProviderAccountRepository(context);
            oldAccount.IsEnabled = false;
            await repository.UpdateAsync(oldAccount);
            newAccount.IsEnabled = true;
            await repository.UpdateAsync(newAccount);
        }

        using var readContext = CreateContext();
        var current = await new ProviderAccountRepository(readContext).GetEnabledForAddressAsync(home.Id);
        Assert.NotNull(current);
        Assert.Equal(enel.Id, current!.ProviderId);
        Assert.Equal("ENEL", current.Provider.Code);
    }

    // ---- account number unique per provider (IX_ProviderAccounts_ProviderId_AccountNumber) ----

    [Fact]
    public async Task AddAccount_DuplicateAccountNumberAtSameProvider_Throws()
    {
        var electrica = await SeedProviderAsync("ELECTRICA");
        var home = await SeedAddressAsync("Cluj-Napoca");
        var office = await SeedAddressAsync("Bucuresti");
        await SeedAccountAsync(electrica.Id, home.Id, "ACC-1");

        using var context = CreateContext();
        var repository = new ProviderAccountRepository(context);

        await Assert.ThrowsAsync<DbUpdateException>(() => repository.AddAsync(NewAccount(electrica.Id, office.Id, "ACC-1")));
    }

    [Fact]
    public async Task AddAccount_SameAccountNumberAtDifferentProviders_IsAllowed()
    {
        var electrica = await SeedProviderAsync("ELECTRICA");
        var enel = await SeedProviderAsync("ENEL");
        var home = await SeedAddressAsync("Cluj-Napoca");
        var office = await SeedAddressAsync("Bucuresti");

        await SeedAccountAsync(electrica.Id, home.Id, "ACC-1");
        var second = await SeedAccountAsync(enel.Id, office.Id, "ACC-1");

        Assert.True(second.Id > 0);
    }

    // ---- foreign keys ----

    [Fact]
    public async Task AddAccount_ForNonExistingProvider_Throws()
    {
        var home = await SeedAddressAsync();

        using var context = CreateContext();
        var repository = new ProviderAccountRepository(context);

        await Assert.ThrowsAsync<DbUpdateException>(() => repository.AddAsync(NewAccount(providerId: 999, home.Id, "ACC-1")));
    }

    [Fact]
    public async Task DeleteProvider_WithAccounts_IsRestricted()
    {
        var electrica = await SeedProviderAsync("ELECTRICA");
        var home = await SeedAddressAsync();
        await SeedAccountAsync(electrica.Id, home.Id, "E-1", isEnabled: false);

        using (var context = CreateContext())
        {
            var repository = new ProviderRepository(context);
            Assert.True(await repository.IsInUseAsync(electrica.Id));
            await Assert.ThrowsAsync<DbUpdateException>(() => repository.DeleteAsync(electrica.Id));
        }

        using var readContext = CreateContext();
        Assert.NotNull(await new ProviderRepository(readContext).GetByIdAsync(electrica.Id));
    }

    [Fact]
    public async Task DeleteProvider_WithSettlements_IsRestricted()
    {
        var electrica = await SeedProviderAsync("ELECTRICA");
        using (var seed = CreateContext())
        {
            seed.ProviderSettlements.Add(NewSettlement(electrica.Id, sourceAddressId: 1, destinationAddressId: 2));
            await seed.SaveChangesAsync();
        }

        using var context = CreateContext();
        var repository = new ProviderRepository(context);

        Assert.True(await repository.IsInUseAsync(electrica.Id));
        await Assert.ThrowsAsync<DbUpdateException>(() => repository.DeleteAsync(electrica.Id));
    }

    [Fact]
    public async Task DeleteProvider_NotInUse_Works()
    {
        var electrica = await SeedProviderAsync("ELECTRICA");

        using var context = CreateContext();
        var repository = new ProviderRepository(context);

        Assert.False(await repository.IsInUseAsync(electrica.Id));
        Assert.True(await repository.DeleteAsync(electrica.Id));
    }

    [Fact]
    public async Task DeleteAddress_CascadesToItsProviderAccounts()
    {
        var electrica = await SeedProviderAsync("ELECTRICA");
        var home = await SeedAddressAsync("Cluj-Napoca");
        var office = await SeedAddressAsync("Bucuresti");
        await SeedAccountAsync(electrica.Id, home.Id, "HOME");
        await SeedAccountAsync(electrica.Id, office.Id, "OFFICE");

        using (var context = CreateContext())
        {
            Assert.True(await new AddressRepository(context).DeleteAsync(home.Id));
        }

        using var readContext = CreateContext();
        var remaining = (await new ProviderAccountRepository(readContext).GetByProviderIdAsync(electrica.Id)).ToList();
        Assert.Equal(new[] { "OFFICE" }, remaining.Select(a => a.AccountNumber));
    }

    [Fact]
    public async Task Settlement_WithoutProvider_IsStillAllowed()
    {
        // ProviderSettlements.ProviderId is nullable: settlements created before providers existed stay valid.
        using var context = CreateContext();
        var settlement = NewSettlement(providerId: 0, sourceAddressId: 1, destinationAddressId: 2);
        settlement.ProviderId = null;
        context.ProviderSettlements.Add(settlement);

        await context.SaveChangesAsync();

        Assert.True(settlement.Id > 0);
    }
}
