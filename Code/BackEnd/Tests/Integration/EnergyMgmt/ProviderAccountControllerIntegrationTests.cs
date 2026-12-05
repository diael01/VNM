using System.Net;
using System.Net.Http.Json;
using Infrastructure.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Repositories.Models;
using Xunit;

namespace EnergyManagementWeb.IntegrationTests;

/// <summary>
/// End-to-end tests of api/v1/ProviderAccount against a real SQL Server database
/// (a fresh, fully migrated VNM_TEST_&lt;guid&gt; per test).
/// </summary>
public class ProviderAccountControllerIntegrationTests : IntegrationTestBase
{
    private const string Url = "api/v1/ProviderAccount";

    public ProviderAccountControllerIntegrationTests() : base(new CustomWebApplicationFactory()) { }

    [Fact]
    public async Task ProviderAccountController_CRUD_Works()
    {
        var client = Factory.CreateClient();
        var provider = await ProviderApi.CreateProviderAsync(client, "ELECTRICA");
        var address = await ProviderApi.CreateAddressAsync(client);

        // Create (account number is trimmed)
        var createResp = await client.PostAsJsonAsync(Url, ProviderApi.NewAccount(provider.Id, address.Id, "  ACC-1  "));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        var created = await createResp.Content.ReadFromJsonAsync<ProviderAccountDto>();
        Assert.True(created!.Id > 0);
        Assert.Equal("ACC-1", created.AccountNumber);
        Assert.True(created.IsEnabled);

        // GetById + filtered lists
        var fetched = await client.GetFromJsonAsync<ProviderAccountDto>($"{Url}/{created.Id}");
        Assert.Equal(provider.Id, fetched!.ProviderId);
        Assert.Single((await client.GetFromJsonAsync<List<ProviderAccountDto>>($"{Url}?addressId={address.Id}"))!);
        Assert.Single((await client.GetFromJsonAsync<List<ProviderAccountDto>>($"{Url}?providerId={provider.Id}"))!);
        Assert.Empty((await client.GetFromJsonAsync<List<ProviderAccountDto>>($"{Url}?providerId={provider.Id + 1000}"))!);

        // Update
        fetched.MeteringPointCode = "RO005E000000001";
        var updateResp = await client.PutAsJsonAsync($"{Url}/{created.Id}", fetched);
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var updated = await updateResp.Content.ReadFromJsonAsync<ProviderAccountDto>();
        Assert.Equal("RO005E000000001", updated!.MeteringPointCode);
        Assert.NotNull(updated.UpdatedAtUtc);

        // Delete
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{Url}/{created.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{Url}/{created.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"{Url}/{created.Id}")).StatusCode);
    }

    [Fact]
    public async Task SwitchingProvider_RequiresDisablingTheActiveAccountFirst()
    {
        var client = Factory.CreateClient();
        var electrica = await ProviderApi.CreateProviderAsync(client, "ELECTRICA");
        var enel = await ProviderApi.CreateProviderAsync(client, "ENEL");
        var home = await ProviderApi.CreateAddressAsync(client);
        var oldAccount = await ProviderApi.CreateAccountAsync(client, electrica.Id, home.Id, "E-1");

        // a second ACTIVE account for the same address is rejected ...
        var secondActive = await client.PostAsJsonAsync(Url, ProviderApi.NewAccount(enel.Id, home.Id, "N-1"));
        Assert.Equal(HttpStatusCode.Conflict, secondActive.StatusCode);
        var error = await secondActive.Content.ReadFromJsonAsync<ProviderApi.ErrorBody>();
        Assert.Contains("already has an active account", error!.Message);

        // ... but it can be created inactive, then activated once the old one is disabled
        var newAccount = await ProviderApi.CreateAccountAsync(client, enel.Id, home.Id, "N-1", isEnabled: false);

        newAccount.IsEnabled = true;
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"{Url}/{newAccount.Id}", newAccount)).StatusCode);

        oldAccount.IsEnabled = false;
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"{Url}/{oldAccount.Id}", oldAccount)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"{Url}/{newAccount.Id}", newAccount)).StatusCode);

        var accounts = await client.GetFromJsonAsync<List<ProviderAccountDto>>($"{Url}?addressId={home.Id}");
        Assert.Equal(2, accounts!.Count);
        Assert.Equal(new[] { "N-1" }, accounts.Where(a => a.IsEnabled).Select(a => a.AccountNumber));
    }

    [Fact]
    public async Task Create_DuplicateAccountNumberAtSameProvider_Returns409()
    {
        var client = Factory.CreateClient();
        var electrica = await ProviderApi.CreateProviderAsync(client, "ELECTRICA");
        var home = await ProviderApi.CreateAddressAsync(client, "Cluj-Napoca");
        var office = await ProviderApi.CreateAddressAsync(client, "Bucuresti");
        await ProviderApi.CreateAccountAsync(client, electrica.Id, home.Id, "ACC-1");

        var resp = await client.PostAsJsonAsync(Url, ProviderApi.NewAccount(electrica.Id, office.Id, "ACC-1"));

        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
    }

    [Fact]
    public async Task Create_WithUnknownProviderOrAddress_Returns400()
    {
        var client = Factory.CreateClient();
        var provider = await ProviderApi.CreateProviderAsync(client, "ELECTRICA");
        var address = await ProviderApi.CreateAddressAsync(client);

        var unknownProvider = await client.PostAsJsonAsync(Url, ProviderApi.NewAccount(provider.Id + 1000, address.Id, "ACC-1"));
        var unknownAddress = await client.PostAsJsonAsync(Url, ProviderApi.NewAccount(provider.Id, address.Id + 1000, "ACC-2"));

        Assert.Equal(HttpStatusCode.BadRequest, unknownProvider.StatusCode);
        Assert.Contains("does not exist", (await unknownProvider.Content.ReadFromJsonAsync<ProviderApi.ErrorBody>())!.Message);
        Assert.Equal(HttpStatusCode.BadRequest, unknownAddress.StatusCode);
    }

    [Fact]
    public async Task Create_AtDisabledProvider_Returns400()
    {
        var client = Factory.CreateClient();
        var disabled = await ProviderApi.CreateProviderAsync(client, "OLD", isEnabled: false);
        var address = await ProviderApi.CreateAddressAsync(client);

        var resp = await client.PostAsJsonAsync(Url, ProviderApi.NewAccount(disabled.Id, address.Id, "ACC-1"));

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task Create_InvalidPayload_Returns400_WithFieldErrors()
    {
        var client = Factory.CreateClient();

        var resp = await client.PostAsJsonAsync(Url, new ProviderAccountDto { ProviderId = 0, AddressId = 0, AccountNumber = "" });

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        var fields = (await resp.Content.ReadFromJsonAsync<List<ProviderApi.FieldError>>())!.Select(e => e.PropertyName).ToList();
        Assert.Contains(nameof(ProviderAccountDto.ProviderId), fields);
        Assert.Contains(nameof(ProviderAccountDto.AddressId), fields);
        Assert.Contains(nameof(ProviderAccountDto.AccountNumber), fields);
    }

    [Fact]
    public async Task Update_ChangingProvider_Returns400()
    {
        var client = Factory.CreateClient();
        var electrica = await ProviderApi.CreateProviderAsync(client, "ELECTRICA");
        var enel = await ProviderApi.CreateProviderAsync(client, "ENEL");
        var address = await ProviderApi.CreateAddressAsync(client);
        var account = await ProviderApi.CreateAccountAsync(client, electrica.Id, address.Id, "ACC-1");

        account.ProviderId = enel.Id;
        var resp = await client.PutAsJsonAsync($"{Url}/{account.Id}", account);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task DeletingAddress_CascadesToItsAccounts_AndFreesTheProvider()
    {
        var client = Factory.CreateClient();
        var provider = await ProviderApi.CreateProviderAsync(client, "ELECTRICA");
        var address = await ProviderApi.CreateAddressAsync(client);
        await ProviderApi.CreateAccountAsync(client, provider.Id, address.Id, "ACC-1");

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"api/v1/address/{address.Id}")).StatusCode);

        Assert.Empty((await client.GetFromJsonAsync<List<ProviderAccountDto>>($"{Url}?providerId={provider.Id}"))!);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"api/v1/Provider/{provider.Id}")).StatusCode);
    }

    [Fact]
    public async Task Database_FilteredUniqueIndex_RejectsSecondEnabledAccountForAddress()
    {
        // Bypasses the service on purpose: proves the migration created IX_ProviderAccounts_AddressId_Enabled on SQL Server.
        var client = Factory.CreateClient();
        var electrica = await ProviderApi.CreateProviderAsync(client, "ELECTRICA");
        var enel = await ProviderApi.CreateProviderAsync(client, "ENEL");
        var address = await ProviderApi.CreateAddressAsync(client);
        await ProviderApi.CreateAccountAsync(client, electrica.Id, address.Id, "E-1");

        using var scope = Factory.Services.CreateScope();
        var dbFactory = scope.ServiceProvider.GetRequiredService<IDbContextFactory<VnmDbContext>>();

        await using (var db = await dbFactory.CreateDbContextAsync())
        {
            // a disabled second account is fine (index is filtered on IsEnabled = 1)
            db.ProviderAccounts.Add(new ProviderAccount { ProviderId = enel.Id, AddressId = address.Id, AccountNumber = "N-OLD", IsEnabled = false });
            await db.SaveChangesAsync();
        }

        await using (var db = await dbFactory.CreateDbContextAsync())
        {
            db.ProviderAccounts.Add(new ProviderAccount { ProviderId = enel.Id, AddressId = address.Id, AccountNumber = "N-1", IsEnabled = true });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }
}
