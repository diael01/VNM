using System.Net;
using System.Net.Http.Json;
using Infrastructure.DTOs;
using Xunit;

namespace EnergyManagementWeb.IntegrationTests;

/// <summary>
/// End-to-end tests of api/v1/Provider against a real SQL Server database
/// (a fresh, fully migrated VNM_TEST_&lt;guid&gt; per test).
/// </summary>
public class ProviderControllerIntegrationTests : IntegrationTestBase
{
    private const string Url = "api/v1/Provider";

    public ProviderControllerIntegrationTests() : base(new CustomWebApplicationFactory()) { }

    [Fact]
    public async Task ProviderController_CRUD_Works()
    {
        var client = Factory.CreateClient();

        // Create (code/currency are normalized to upper case)
        var createResp = await client.PostAsJsonAsync(Url, ProviderApi.NewProvider("electrica", "ron"));
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);
        Assert.NotNull(createResp.Headers.Location);
        var created = await createResp.Content.ReadFromJsonAsync<ProviderDto>();
        Assert.NotNull(created);
        Assert.True(created!.Id > 0);
        Assert.Equal("ELECTRICA", created.Code);
        Assert.Equal("RON", created.Currency);
        Assert.NotEqual(default, created.CreatedAtUtc);

        // GetById
        var fetched = await client.GetFromJsonAsync<ProviderDto>($"{Url}/{created.Id}");
        Assert.NotNull(fetched);
        Assert.Equal("Provider electrica", fetched!.Name);
        Assert.Equal(0.8m, fetched.RatePerKwh);

        // GetAll
        var all = await client.GetFromJsonAsync<List<ProviderDto>>(Url);
        Assert.Single(all!);

        // Update
        fetched.RatePerKwh = 0.95m;
        fetched.AcceptanceRate = 0.9m;
        fetched.IsEnabled = false;
        var updateResp = await client.PutAsJsonAsync($"{Url}/{created.Id}", fetched);
        Assert.Equal(HttpStatusCode.OK, updateResp.StatusCode);
        var updated = await updateResp.Content.ReadFromJsonAsync<ProviderDto>();
        Assert.Equal(0.95m, updated!.RatePerKwh);
        Assert.Equal(0.9m, updated.AcceptanceRate);
        Assert.False(updated.IsEnabled);
        Assert.NotNull(updated.UpdatedAtUtc);

        // Delete
        var deleteResp = await client.DeleteAsync($"{Url}/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResp.StatusCode);

        var notFound = await client.GetAsync($"{Url}/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
    }

    [Fact]
    public async Task Create_InvalidPayload_Returns400_WithFieldErrors()
    {
        var client = Factory.CreateClient();
        var dto = ProviderApi.NewProvider("bad code!", "EURO");
        dto.AcceptanceRate = 1.5m;
        dto.ApiBaseUrl = "not-a-url";

        var resp = await client.PostAsJsonAsync(Url, dto);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        var errors = await resp.Content.ReadFromJsonAsync<List<ProviderApi.FieldError>>();
        var fields = errors!.Select(e => e.PropertyName).ToList();
        Assert.Contains(nameof(ProviderDto.Code), fields);
        Assert.Contains(nameof(ProviderDto.Currency), fields);
        Assert.Contains(nameof(ProviderDto.AcceptanceRate), fields);
        Assert.Contains(nameof(ProviderDto.ApiBaseUrl), fields);

        Assert.Empty((await client.GetFromJsonAsync<List<ProviderDto>>(Url))!);
    }

    [Fact]
    public async Task Create_DuplicateCode_IgnoringCase_Returns409()
    {
        var client = Factory.CreateClient();
        await ProviderApi.CreateProviderAsync(client, "ENEL");

        var resp = await client.PostAsJsonAsync(Url, ProviderApi.NewProvider("enel"));

        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
        var error = await resp.Content.ReadFromJsonAsync<ProviderApi.ErrorBody>();
        Assert.Contains("already exists", error!.Message);
    }

    [Fact]
    public async Task Update_ToAnotherProvidersCode_Returns409()
    {
        var client = Factory.CreateClient();
        var electrica = await ProviderApi.CreateProviderAsync(client, "ELECTRICA");
        await ProviderApi.CreateProviderAsync(client, "ENEL");

        electrica.Code = "ENEL";
        var resp = await client.PutAsJsonAsync($"{Url}/{electrica.Id}", electrica);

        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
    }

    [Fact]
    public async Task Update_NonExistingProvider_Returns404()
    {
        var client = Factory.CreateClient();

        var resp = await client.PutAsJsonAsync($"{Url}/12345", ProviderApi.NewProvider("GHOST"));

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
        var error = await resp.Content.ReadFromJsonAsync<ProviderApi.ErrorBody>();
        Assert.Contains("12345", error!.Message);
    }

    [Fact]
    public async Task Delete_NonExistingProvider_Returns404()
    {
        var client = Factory.CreateClient();

        var resp = await client.DeleteAsync($"{Url}/12345");

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }

    [Fact]
    public async Task Delete_ProviderWithAccount_Returns409_AndProviderIsKept()
    {
        var client = Factory.CreateClient();
        var provider = await ProviderApi.CreateProviderAsync(client, "ELECTRICA");
        var address = await ProviderApi.CreateAddressAsync(client);
        await ProviderApi.CreateAccountAsync(client, provider.Id, address.Id, "ACC-1");

        var resp = await client.DeleteAsync($"{Url}/{provider.Id}");

        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
        var error = await resp.Content.ReadFromJsonAsync<ProviderApi.ErrorBody>();
        Assert.Contains("Disable it instead", error!.Message);

        var stillThere = await client.GetAsync($"{Url}/{provider.Id}");
        Assert.Equal(HttpStatusCode.OK, stillThere.StatusCode);
    }
}

/// <summary>Shared HTTP helpers for the provider integration tests.</summary>
internal static class ProviderApi
{
    public sealed record FieldError(string PropertyName, string ErrorMessage);
    public sealed record ErrorBody(string Message);

    public static ProviderDto NewProvider(string code, string currency = "RON", bool isEnabled = true) => new()
    {
        Name = $"Provider {code}",
        Code = code,
        Country = "RO",
        Currency = currency,
        RatePerKwh = 0.8m,
        AcceptanceRate = 1m,
        SettlementMode = 1,
        ApiBaseUrl = "http://localhost:5090/providers",
        IsEnabled = isEnabled
    };

    public static async Task<ProviderDto> CreateProviderAsync(HttpClient client, string code, bool isEnabled = true)
    {
        var resp = await client.PostAsJsonAsync("api/v1/Provider", NewProvider(code, isEnabled: isEnabled));
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<ProviderDto>())!;
    }

    public static async Task<AddressDto> CreateAddressAsync(HttpClient client, string city = "Cluj-Napoca")
    {
        var resp = await client.PostAsJsonAsync("api/v1/address", new AddressDto
        {
            Country = "RO",
            County = "Cluj",
            City = city,
            Street = "Main St",
            StreetNumber = "1",
            PostalCode = "400000",
            InverterId = 1
        });
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<AddressDto>())!;
    }

    public static ProviderAccountDto NewAccount(int providerId, int addressId, string accountNumber, bool isEnabled = true) => new()
    {
        ProviderId = providerId,
        AddressId = addressId,
        AccountNumber = accountNumber,
        MeteringPointCode = $"POD-{accountNumber}",
        IsEnabled = isEnabled
    };

    public static async Task<ProviderAccountDto> CreateAccountAsync(HttpClient client, int providerId, int addressId, string accountNumber, bool isEnabled = true)
    {
        var resp = await client.PostAsJsonAsync("api/v1/ProviderAccount", NewAccount(providerId, addressId, accountNumber, isEnabled));
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<ProviderAccountDto>())!;
    }
}
