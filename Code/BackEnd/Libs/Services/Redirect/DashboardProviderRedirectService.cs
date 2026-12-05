using Infrastructure.DTOs;
using Infrastructure.Exceptions;
using Infrastructure.Utils;
using System.Net;
using System.Net.Http.Json;

namespace Services.Redirect;

public interface IDashboardProviderRedirectService
{
    Task<List<ProviderDto>> GetProvidersAsync(string accessToken, CancellationToken cancellationToken = default);
    Task<ProviderDto?> GetProviderByIdAsync(string accessToken, int id, CancellationToken cancellationToken = default);
    Task<ProviderDto> CreateProviderAsync(string accessToken, ProviderDto dto, CancellationToken cancellationToken = default);

    /// <returns>Null when the provider does not exist.</returns>
    Task<ProviderDto?> UpdateProviderAsync(string accessToken, int id, ProviderDto dto, CancellationToken cancellationToken = default);

    /// <returns>False when the provider does not exist.</returns>
    Task<bool> DeleteProviderAsync(string accessToken, int id, CancellationToken cancellationToken = default);
}

/// <summary>
/// BFF -> EnergyManagement api/v1/Provider. Any other non-success status is raised as
/// EnergyManagementApiException (status + body), e.g. 400 validation errors or 409 conflicts.
/// </summary>
public sealed class DashboardProviderRedirectService : IDashboardProviderRedirectService
{
    private const string Base = "api/v1/Provider";
    private readonly IHttpClientFactory _httpClientFactory;

    public DashboardProviderRedirectService(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory;
    }

    public async Task<List<ProviderDto>> GetProvidersAsync(string accessToken, CancellationToken cancellationToken = default)
    {
        var client = EnergyManagementApiClientHelper.CreateAuthorizedMeterClient(_httpClientFactory, accessToken);
        var response = await client.GetAsync(Base, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw await EnergyManagementApiException.FromResponseAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<List<ProviderDto>>(cancellationToken: cancellationToken) ?? new();
    }

    public async Task<ProviderDto?> GetProviderByIdAsync(string accessToken, int id, CancellationToken cancellationToken = default)
    {
        var client = EnergyManagementApiClientHelper.CreateAuthorizedMeterClient(_httpClientFactory, accessToken);
        var response = await client.GetAsync($"{Base}/{id}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        if (!response.IsSuccessStatusCode)
            throw await EnergyManagementApiException.FromResponseAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<ProviderDto>(cancellationToken: cancellationToken);
    }

    public async Task<ProviderDto> CreateProviderAsync(string accessToken, ProviderDto dto, CancellationToken cancellationToken = default)
    {
        dto.Id = 0;
        var client = EnergyManagementApiClientHelper.CreateAuthorizedMeterClient(_httpClientFactory, accessToken);
        var response = await client.PostAsJsonAsync(Base, dto, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw await EnergyManagementApiException.FromResponseAsync(response, cancellationToken);
        return (await response.Content.ReadFromJsonAsync<ProviderDto>(cancellationToken: cancellationToken))!;
    }

    public async Task<ProviderDto?> UpdateProviderAsync(string accessToken, int id, ProviderDto dto, CancellationToken cancellationToken = default)
    {
        dto.Id = id;
        var client = EnergyManagementApiClientHelper.CreateAuthorizedMeterClient(_httpClientFactory, accessToken);
        var response = await client.PutAsJsonAsync($"{Base}/{id}", dto, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        if (!response.IsSuccessStatusCode)
            throw await EnergyManagementApiException.FromResponseAsync(response, cancellationToken);
        return await response.Content.ReadFromJsonAsync<ProviderDto>(cancellationToken: cancellationToken);
    }

    public async Task<bool> DeleteProviderAsync(string accessToken, int id, CancellationToken cancellationToken = default)
    {
        var client = EnergyManagementApiClientHelper.CreateAuthorizedMeterClient(_httpClientFactory, accessToken);
        var response = await client.DeleteAsync($"{Base}/{id}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound) return false;
        if (!response.IsSuccessStatusCode)
            throw await EnergyManagementApiException.FromResponseAsync(response, cancellationToken);
        return true;
    }
}
