using System.Net;
using System.Net.Http.Json;
using Infrastructure.DTOs;
using Infrastructure.Utils;
using Services.Redirect;

namespace EnergyManagementWeb.IntegrationTests;

/// <summary>
/// Tests the BFF endpoints the React UI uses (api/v1/dashboard/providers):
/// auth, validation, forwarding, and pass-through of EnergyManagement 4xx errors.
/// EnergyManagement itself is replaced by <see cref="FakeDashboardProviderRedirectService"/>.
/// </summary>
public class DashboardProviderControllerIntegrationTests : IClassFixture<DashboardBffCustomWebApplicationFactory>
{
    private const string Url = "api/v1/dashboard/providers";
    private readonly DashboardBffCustomWebApplicationFactory _factory;

    public DashboardProviderControllerIntegrationTests(DashboardBffCustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    private static ProviderDto ValidProvider(string code) => new()
    {
        Name = $"Provider {code}",
        Code = code,
        Country = "RO",
        Currency = "RON",
        RatePerKwh = 0.8m,
        AcceptanceRate = 1m,
        SettlementMode = 1,
        IsEnabled = true
    };

    [Fact]
    public async Task GetProviders_ReturnsProviders_AndForwardsAccessToken()
    {
        var client = _factory.CreateClient();

        var providers = await client.GetFromJsonAsync<List<ProviderDto>>(Url);

        Assert.Contains(providers!, p => p.Code == "ELECTRICA");
        Assert.Equal("integration-access-token", _factory.ProviderRedirectService.LastAccessToken);
    }

    [Fact]
    public async Task GetProviderById_Existing_Returns200_Unknown_Returns404()
    {
        var client = _factory.CreateClient();

        var existing = await client.GetFromJsonAsync<ProviderDto>($"{Url}/1");
        var unknown = await client.GetAsync($"{Url}/999");

        Assert.Equal("ELECTRICA", existing!.Code);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task CreateProvider_InvalidPayload_Returns400_WithoutCallingEnergyManagement()
    {
        var client = _factory.CreateClient();
        var callsBefore = _factory.ProviderRedirectService.CreateCalls;
        var dto = ValidProvider("bad code!");
        dto.AcceptanceRate = 2m;

        var resp = await client.PostAsJsonAsync(Url, dto);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        var body = await resp.Content.ReadAsStringAsync();
        Assert.Contains("AcceptanceRate", body);
        Assert.Contains("Code", body);
        Assert.Equal(callsBefore, _factory.ProviderRedirectService.CreateCalls);
    }

    [Fact]
    public async Task CreateProvider_Valid_Returns201_WithCreatedProvider()
    {
        var client = _factory.CreateClient();

        var resp = await client.PostAsJsonAsync(Url, ValidProvider("HIDRO"));

        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        var created = await resp.Content.ReadFromJsonAsync<ProviderDto>();
        Assert.True(created!.Id > 0);
        Assert.Equal("HIDRO", created.Code);
        Assert.NotNull(resp.Headers.Location);
    }

    [Fact]
    public async Task UpdateProvider_ForwardsIdAndPayload()
    {
        var client = _factory.CreateClient();
        var dto = ValidProvider("ELECTRICA");
        dto.RatePerKwh = 0.99m;

        var resp = await client.PutAsJsonAsync($"{Url}/1", dto);

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        Assert.Equal(1, _factory.ProviderRedirectService.LastUpdatedId);
        Assert.Equal(0.99m, _factory.ProviderRedirectService.LastUpdated!.RatePerKwh);
    }

    [Fact]
    public async Task DeleteProvider_WhenEnergyManagementReturns409_PassesThroughStatusAndMessage()
    {
        var client = _factory.CreateClient();
        const string body = "{\"message\":\"Provider 'ELECTRICA' has accounts or settlements and cannot be deleted. Disable it instead.\"}";
        _factory.ProviderRedirectService.NextError = new EnergyManagementApiException(409, body);

        var resp = await client.DeleteAsync($"{Url}/1");

        Assert.Equal(HttpStatusCode.Conflict, resp.StatusCode);
        var error = await resp.Content.ReadFromJsonAsync<MessageBody>();
        Assert.Contains("Disable it instead", error!.Message);
    }

    [Fact]
    public async Task DeleteProvider_Unknown_Returns404()
    {
        var client = _factory.CreateClient();

        var resp = await client.DeleteAsync($"{Url}/999");

        Assert.Equal(HttpStatusCode.NotFound, resp.StatusCode);
    }

    private sealed record MessageBody(string Message);
}

/// <summary>In-memory stand-in for EnergyManagement's provider API, used by the BFF tests.</summary>
public sealed class FakeDashboardProviderRedirectService : IDashboardProviderRedirectService
{
    private readonly List<ProviderDto> _providers = new()
    {
        new ProviderDto
        {
            Id = 1, Name = "Electrica Furnizare", Code = "ELECTRICA", Country = "RO", Currency = "RON",
            RatePerKwh = 0.8m, AcceptanceRate = 1m, SettlementMode = 1, IsEnabled = true
        }
    };
    private readonly object _sync = new();

    public string? LastAccessToken { get; private set; }
    public int CreateCalls { get; private set; }
    public int? LastUpdatedId { get; private set; }
    public ProviderDto? LastUpdated { get; private set; }

    /// <summary>If set, the next call throws it (simulates an EnergyManagement error response).</summary>
    public EnergyManagementApiException? NextError { get; set; }

    public Task<List<ProviderDto>> GetProvidersAsync(string accessToken, CancellationToken cancellationToken = default)
    {
        Track(accessToken);
        lock (_sync) return Task.FromResult(_providers.ToList());
    }

    public Task<ProviderDto?> GetProviderByIdAsync(string accessToken, int id, CancellationToken cancellationToken = default)
    {
        Track(accessToken);
        lock (_sync) return Task.FromResult(_providers.FirstOrDefault(p => p.Id == id));
    }

    public Task<ProviderDto> CreateProviderAsync(string accessToken, ProviderDto dto, CancellationToken cancellationToken = default)
    {
        Track(accessToken);
        lock (_sync)
        {
            CreateCalls++;
            dto.Id = _providers.Max(p => p.Id) + 1;
            _providers.Add(dto);
            return Task.FromResult(dto);
        }
    }

    public Task<ProviderDto> UpdateProviderAsync(string accessToken, int id, ProviderDto dto, CancellationToken cancellationToken = default)
    {
        Track(accessToken);
        LastUpdatedId = id;
        LastUpdated = dto;
        dto.Id = id;
        return Task.FromResult(dto);
    }

    public Task<bool> DeleteProviderAsync(string accessToken, int id, CancellationToken cancellationToken = default)
    {
        Track(accessToken);
        lock (_sync) return Task.FromResult(_providers.Any(p => p.Id == id));
    }

    private void Track(string accessToken)
    {
        LastAccessToken = accessToken;
        var error = NextError;
        if (error is not null)
        {
            NextError = null;
            throw error;
        }
    }
}
