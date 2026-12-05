using System.Net;
using System.Net.Http.Json;
using Infrastructure.DTOs;
using Infrastructure.Utils;
using Services.Redirect;
using Xunit;

namespace Tests.Redirect;

public class DashboardProviderRedirectServiceTests
{
    [Fact]
    public async Task GetProvidersAsync_CallsProviderEndpoint_WithBearerToken()
    {
        var requests = new List<HttpRequestMessage>();
        var service = CreateService(_ => JsonResponse(HttpStatusCode.OK, new List<ProviderDto> { new() { Id = 1, Code = "ELECTRICA" } }), requests);

        var providers = await service.GetProvidersAsync("token-1");

        Assert.Single(providers);
        Assert.Equal("ELECTRICA", providers[0].Code);
        Assert.Equal(HttpMethod.Get, requests[0].Method);
        Assert.Equal("/api/v1/Provider", requests[0].RequestUri!.AbsolutePath);
        Assert.Equal("Bearer token-1", requests[0].Headers.Authorization?.ToString());
    }

    [Fact]
    public async Task GetProvidersAsync_NullBody_ReturnsEmptyList()
    {
        var service = CreateService(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("null") });

        Assert.Empty(await service.GetProvidersAsync("token"));
    }

    [Fact]
    public async Task GetByIdAndDelete_NotFound_ReturnNullAndFalse()
    {
        var service = CreateService(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        Assert.Null(await service.GetProviderByIdAsync("token", 42));
        Assert.False(await service.DeleteProviderAsync("token", 42));
    }

    [Fact]
    public async Task CreateUpdateDelete_UseExpectedVerbsAndUrls()
    {
        var requests = new List<HttpRequestMessage>();
        var responses = new Queue<HttpResponseMessage>(new[]
        {
            JsonResponse(HttpStatusCode.Created, new ProviderDto { Id = 7, Code = "ENEL" }),
            JsonResponse(HttpStatusCode.OK, new ProviderDto { Id = 7, Code = "ENEL", IsEnabled = false }),
            new HttpResponseMessage(HttpStatusCode.NoContent)
        });
        var service = CreateService(_ => responses.Dequeue(), requests);

        var createDto = new ProviderDto { Id = 99, Code = "ENEL" };
        var created = await service.CreateProviderAsync("token", createDto);
        var updated = await service.UpdateProviderAsync("token", 7, new ProviderDto { Id = 123, Code = "ENEL" });
        var deleted = await service.DeleteProviderAsync("token", 7);

        Assert.Equal(7, created.Id);
        Assert.Equal(0, createDto.Id); // client-supplied id is never forwarded on create
        Assert.False(updated.IsEnabled);
        Assert.True(deleted);

        Assert.Equal(HttpMethod.Post, requests[0].Method);
        Assert.Equal("/api/v1/Provider", requests[0].RequestUri!.AbsolutePath);
        Assert.Equal(HttpMethod.Put, requests[1].Method);
        Assert.Equal("/api/v1/Provider/7", requests[1].RequestUri!.AbsolutePath);
        Assert.Equal(HttpMethod.Delete, requests[2].Method);
        Assert.Equal("/api/v1/Provider/7", requests[2].RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task DeleteProviderAsync_Conflict_ThrowsWithStatusCodeAndBody()
    {
        const string body = "{\"message\":\"Provider 'ENEL' has accounts or settlements and cannot be deleted. Disable it instead.\"}";
        var service = CreateService(_ => new HttpResponseMessage(HttpStatusCode.Conflict) { Content = new StringContent(body) });

        var ex = await Assert.ThrowsAsync<EnergyManagementApiException>(() => service.DeleteProviderAsync("token", 7));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal(body, ex.ResponseBody);
        Assert.Contains("EnergyManagement API returned 409", ex.Message);
    }

    [Fact]
    public async Task CreateProviderAsync_ServerError_ThrowsWithStatusCode()
    {
        var service = CreateService(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("boom") });

        var ex = await Assert.ThrowsAsync<EnergyManagementApiException>(() => service.CreateProviderAsync("token", new ProviderDto { Code = "X" }));

        Assert.Equal(500, ex.StatusCode);
        Assert.Contains("boom", ex.Message);
    }

    private static IDashboardProviderRedirectService CreateService(Func<HttpRequestMessage, HttpResponseMessage> responder, List<HttpRequestMessage>? requests = null)
        => new DashboardProviderRedirectService(new FakeHttpClientFactory(new FakeHttpMessageHandler(responder, requests)));

    private static HttpResponseMessage JsonResponse<T>(HttpStatusCode statusCode, T value)
        => new(statusCode) { Content = JsonContent.Create(value) };

    private sealed class FakeHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpMessageHandler _handler;

        public FakeHttpClientFactory(HttpMessageHandler handler) => _handler = handler;

        // A new HttpClient per call (like the real factory), sharing the handler.
        public HttpClient CreateClient(string name) =>
            new(_handler, disposeHandler: false) { BaseAddress = new Uri("https://example.test/") };
    }

    private sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
        private readonly List<HttpRequestMessage>? _requests;

        public FakeHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder, List<HttpRequestMessage>? requests = null)
        {
            _responder = responder;
            _requests = requests;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            _requests?.Add(request);
            return Task.FromResult(_responder(request));
        }
    }
}
