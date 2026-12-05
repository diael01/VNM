/* namespace Infrastructure.Exceptions;

/// <summary>
/// Non-success response from the EnergyManagement API, keeping the status code and body so the
/// BFF can forward meaningful errors (400 validation, 404, 409 conflict) to the UI.
/// Derives from InvalidOperationException to stay compatible with the existing error handling.
/// </summary>
public class EnergyManagementApiException : InvalidOperationException
{
    public int StatusCode { get; }
    public string? ResponseBody { get; }

    public EnergyManagementApiException(int statusCode, string? responseBody)
        : base(string.IsNullOrWhiteSpace(responseBody)
            ? $"EnergyManagement API returned {statusCode}."
            : $"EnergyManagement API returned {statusCode}. {responseBody}")
    {
        StatusCode = statusCode;
        ResponseBody = responseBody;
    }
}
 */
namespace Infrastructure.Exceptions;

/// <summary>
/// Non-success response from the EnergyManagement API, keeping its status code and body so
/// the BFF can pass 400 / 409 responses (validation errors, conflicts) through to the UI.
/// Derives from InvalidOperationException so existing handling (global middleware -> 400) still applies.
/// </summary>
public sealed class EnergyManagementApiException : InvalidOperationException
{
    public int StatusCode { get; }
    public string ResponseBody { get; }

    public EnergyManagementApiException(int statusCode, string responseBody)
        : base($"EnergyManagement API returned status code {statusCode}. {responseBody}".TrimEnd())
    {
        StatusCode = statusCode;
        ResponseBody = responseBody;
    }

    public static async Task<EnergyManagementApiException> FromResponseAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken = default)
    {
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        return new EnergyManagementApiException((int)response.StatusCode, body);
    }
}
