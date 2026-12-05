using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Repositories.CRUD.Repositories;
using Repositories.Models;
using Xunit;

namespace BackEnd.Tests.Unit.Repositories;

/// <summary>
/// The InMemory provider does not enforce unique indexes or foreign keys, so these tests
/// run the repositories against an in-memory SQLite database created from the real model
/// (EnsureCreated) to verify the constraints added by migration AddProviders.
/// Each test seeds with one context and acts with a fresh one, so EF's change tracker cannot
/// short-circuit the behaviour: the database itself has to accept or reject the command.
/// </summary>
public class ProviderRepositoryConstraintTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<VnmDbContext> _options;

    public ProviderRepositoryConstraintTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:;Foreign Keys=True");
        _connection.Open();

        _options = new DbContextOptionsBuilder<VnmDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _connection.Dispose();
    }

    private VnmDbContext CreateContext() => new VnmDbContext(_options);

    private static Provider NewProvider(string code)
    {
        return new Provider
        {
            Name = $"Provider {code}",
            Code = code,
            Country = "RO",
            Currency = "RON",
            RatePerKwh = 0.8m,
            AcceptanceRate = 1.0m,
            SettlementMode = 1,
            IsEnabled = true
        };
    }

    private static Address NewAddress()
    {
        return new Address
        {
            Country = "RO",
            County = "Cluj",
            City = "Cluj-Napoca",
            Street = "Main St",
            StreetNumber = "1",
            PostalCode = "400000"
        };
    }

    private async Task<(int ProviderId, int AddressId)> SeedProviderAndAddressAsync(string code)
    {
        using var context = CreateContext();
        var provider = await new ProviderRepository(context).AddAsync(NewProvider(code));
        var address = await new AddressRepository(context).AddAsync(NewAddress());
        return (provider.Id, address.Id);
    }

    private async Task AddAccountAsync(int providerId, int addressId, string accountNumber, bool isEnabled)
    {
        using var context = CreateContext();
        await new ProviderAccountRepository(context).AddAsync(new ProviderAccount
        {
            ProviderId = providerId,
            AddressId = addressId,
            AccountNumber = accountNumber,
            IsEnabled = isEnabled
        });
    }

    [Fact]
    public async Task AddAsync_DuplicateProviderCode_Throws()
    {
        await SeedProviderAndAddressAsync("ELECTRICA");

        using var context = CreateContext();
        var repository = new ProviderRepository(context);

        await Assert.ThrowsAsync<DbUpdateException>(() => repository.AddAsync(NewProvider("ELECTRICA")));
    }

    [Fact]
    public async Task AddAsync_DuplicateAccountNumberForSameProvider_Throws()
    {
        var (providerId, addressId) = await SeedProviderAndAddressAsync("ELECTRICA");
        await AddAccountAsync(providerId, addressId, "ACC-1", isEnabled: false);

        using var context = CreateContext();
        var repository = new ProviderAccountRepository(context);

        await Assert.ThrowsAsync<DbUpdateException>(() => repository.AddAsync(new ProviderAccount
        {
            ProviderId = providerId,
            AddressId = addressId,
            AccountNumber = "ACC-1",
            IsEnabled = false
        }));
    }

    [Fact]
    public async Task AddAsync_SameAccountNumberForDifferentProviders_IsAllowed()
    {
        var (electricaId, addressId) = await SeedProviderAndAddressAsync("ELECTRICA");
        var (enelId, _) = await SeedProviderAndAddressAsync("ENEL");

        await AddAccountAsync(electricaId, addressId, "ACC-1", isEnabled: false);
        await AddAccountAsync(enelId, addressId, "ACC-1", isEnabled: true);

        using var context = CreateContext();
        Assert.Equal(2, await context.ProviderAccounts.CountAsync(a => a.AccountNumber == "ACC-1"));
    }

    [Fact]
    public async Task AddAsync_SecondEnabledAccountForSameAddress_Throws()
    {
        var (electricaId, addressId) = await SeedProviderAndAddressAsync("ELECTRICA");
        var (enelId, _) = await SeedProviderAndAddressAsync("ENEL");
        await AddAccountAsync(electricaId, addressId, "ACC-1", isEnabled: true);

        using var context = CreateContext();
        var repository = new ProviderAccountRepository(context);

        await Assert.ThrowsAsync<DbUpdateException>(() => repository.AddAsync(new ProviderAccount
        {
            ProviderId = enelId,
            AddressId = addressId,
            AccountNumber = "ACC-2",
            IsEnabled = true
        }));
    }

    [Fact]
    public async Task AddAsync_DisabledAccountsForSameAddress_AreAllowed()
    {
        var (electricaId, addressId) = await SeedProviderAndAddressAsync("ELECTRICA");
        var (enelId, _) = await SeedProviderAndAddressAsync("ENEL");

        // Account history: several disabled accounts plus one enabled account.
        await AddAccountAsync(electricaId, addressId, "OLD-1", isEnabled: false);
        await AddAccountAsync(enelId, addressId, "OLD-2", isEnabled: false);
        await AddAccountAsync(enelId, addressId, "CURRENT", isEnabled: true);

        using var context = CreateContext();
        var current = await new ProviderAccountRepository(context).GetEnabledByAddressIdAsync(addressId);

        Assert.NotNull(current);
        Assert.Equal("CURRENT", current!.AccountNumber);
        Assert.Equal(3, await context.ProviderAccounts.CountAsync(a => a.AddressId == addressId));
    }

    [Fact]
    public async Task DeleteAsync_ProviderWithAccount_IsRejected()
    {
        var (providerId, addressId) = await SeedProviderAndAddressAsync("ELECTRICA");
        await AddAccountAsync(providerId, addressId, "ACC-1", isEnabled: true);

        using var context = CreateContext();
        var repository = new ProviderRepository(context);

        Assert.True(await repository.IsInUseAsync(providerId));
        await Assert.ThrowsAsync<DbUpdateException>(() => repository.DeleteAsync(providerId));
    }

    [Fact]
    public async Task DeleteAsync_ProviderWithSettlement_IsRejected()
    {
        var (providerId, _) = await SeedProviderAndAddressAsync("ELECTRICA");
        using (var seed = CreateContext())
        {
            seed.ProviderSettlements.Add(new ProviderSettlement
            {
                ProviderId = providerId,
                SourceAddressId = 1,
                DestinationAddressId = 2,
                Day = new DateTime(2026, 5, 1),
                SubmittedKwh = 10m,
                SettledKwh = 10m,
                RatePerKwh = 0.8m,
                MonetaryCredit = 8m,
                SettlementMode = 1
            });
            await seed.SaveChangesAsync();
        }

        using var context = CreateContext();
        var repository = new ProviderRepository(context);

        Assert.True(await repository.IsInUseAsync(providerId));
        await Assert.ThrowsAsync<DbUpdateException>(() => repository.DeleteAsync(providerId));
    }

    [Fact]
    public async Task DeleteAsync_UnusedProvider_Succeeds()
    {
        var (providerId, _) = await SeedProviderAndAddressAsync("UNUSED");

        using var context = CreateContext();
        var repository = new ProviderRepository(context);

        Assert.False(await repository.IsInUseAsync(providerId));
        Assert.True(await repository.DeleteAsync(providerId));
    }

    [Fact]
    public async Task DeletingAddress_CascadesToItsProviderAccounts()
    {
        var (providerId, addressId) = await SeedProviderAndAddressAsync("ELECTRICA");
        await AddAccountAsync(providerId, addressId, "ACC-1", isEnabled: true);

        using (var context = CreateContext())
        {
            Assert.True(await new AddressRepository(context).DeleteAsync(addressId));
        }

        using var verify = CreateContext();
        Assert.False(await verify.ProviderAccounts.AnyAsync(a => a.AddressId == addressId));
        Assert.NotNull(await verify.Providers.FindAsync(providerId));
    }
}
