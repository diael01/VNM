using Infrastructure.DTOs;
using Infrastructure.Utils;
using Infrastructure.Validation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Infrastructure.Exceptions;
using Services.Redirect;

namespace DashboardBFF.Controllers;

/// <summary>
/// Provider CRUD for the React UI. Forwards to EnergyManagement api/v1/Provider.
/// 4xx errors from EnergyManagement (validation, not found, conflict) are passed through
/// with their original status code and body so the UI can show the reason.
/// </summary>
[ApiController]
[Route("api/v1/dashboard/providers")]
public class DashboardProviderController : ControllerBase
{
    private readonly IDashboardProviderRedirectService _service;

    public DashboardProviderController(IDashboardProviderRedirectService service)
    {
        _service = service;
    }

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> GetProviders(CancellationToken cancellationToken)
    {
        var accessToken = await HttpContextAccessTokenHelper.GetAccessTokenOrThrowAsync(HttpContext, cancellationToken);
        return await ForwardAsync(async () => Ok(await _service.GetProvidersAsync(accessToken, cancellationToken)));
    }

    [HttpGet("{id}")]
    [Authorize]
    public async Task<IActionResult> GetProviderById(int id, CancellationToken cancellationToken)
    {
        var accessToken = await HttpContextAccessTokenHelper.GetAccessTokenOrThrowAsync(HttpContext, cancellationToken);
        return await ForwardAsync(async () =>
        {
            var provider = await _service.GetProviderByIdAsync(accessToken, id, cancellationToken);
            return provider is null ? NotFound() : Ok(provider);
        });
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> CreateProvider([FromBody] ProviderDto dto, CancellationToken cancellationToken)
    {
        var validation = new ProviderDtoValidator().Validate(dto);
        if (!validation.IsValid)
            return BadRequest(validation.Errors.Select(e => new { e.PropertyName, e.ErrorMessage }));

        var accessToken = await HttpContextAccessTokenHelper.GetAccessTokenOrThrowAsync(HttpContext, cancellationToken);
        return await ForwardAsync(async () =>
        {
            var created = await _service.CreateProviderAsync(accessToken, dto, cancellationToken);
            return CreatedAtAction(nameof(GetProviderById), new { id = created.Id }, created);
        });
    }

    [HttpPut("{id}")]
    [Authorize]
    public async Task<IActionResult> UpdateProvider(int id, [FromBody] ProviderDto dto, CancellationToken cancellationToken)
    {
        var validation = new ProviderDtoValidator().Validate(dto);
        if (!validation.IsValid)
            return BadRequest(validation.Errors.Select(e => new { e.PropertyName, e.ErrorMessage }));

        var accessToken = await HttpContextAccessTokenHelper.GetAccessTokenOrThrowAsync(HttpContext, cancellationToken);
        return await ForwardAsync(async () => Ok(await _service.UpdateProviderAsync(accessToken, id, dto, cancellationToken)));
    }

    [HttpDelete("{id}")]
    [Authorize]
    public async Task<IActionResult> DeleteProvider(int id, CancellationToken cancellationToken)
    {
        var accessToken = await HttpContextAccessTokenHelper.GetAccessTokenOrThrowAsync(HttpContext, cancellationToken);
        return await ForwardAsync(async () =>
            await _service.DeleteProviderAsync(accessToken, id, cancellationToken) ? NoContent() : NotFound());
    }

    private async Task<IActionResult> ForwardAsync(Func<Task<IActionResult>> action)
    {
        try
        {
            return await action();
        }
        catch (EnergyManagementApiException ex) when (ex.StatusCode is >= 400 and < 500)
        {
            if (string.IsNullOrWhiteSpace(ex.ResponseBody))
                return StatusCode(ex.StatusCode, new { message = ex.Message });

            return new ContentResult
            {
                StatusCode = ex.StatusCode,
                Content = ex.ResponseBody,
                ContentType = "application/json"
            };
        }
    }
}
