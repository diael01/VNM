using Infrastructure.DTOs;
using Infrastructure.Validation;
using Microsoft.AspNetCore.Mvc;
using Services.Providers;

namespace EnergyManagement.Controllers;

/// <summary>
/// CRUD for grid / energy providers.
/// (Not to be confused with ProvidersController at api/providers, which handles settlements.)
/// </summary>
[ApiController]
[Route("api/v1/[controller]")]
public class ProviderController : ControllerBase
{
    private readonly IProviderService _providerService;

    public ProviderController(IProviderService providerService)
    {
        _providerService = providerService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        return Ok(await _providerService.GetAllAsync(cancellationToken));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var provider = await _providerService.GetByIdAsync(id, cancellationToken);
        if (provider is null) return NotFound();
        return Ok(provider);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] ProviderDto dto, CancellationToken cancellationToken)
    {
        var validation = new ProviderDtoValidator().Validate(dto);
        if (!validation.IsValid)
            return BadRequest(validation.Errors.Select(e => new { e.PropertyName, e.ErrorMessage }));

        return await this.ExecuteAsync(async () =>
        {
            var created = await _providerService.CreateAsync(dto, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        });
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, [FromBody] ProviderDto dto, CancellationToken cancellationToken)
    {
        var validation = new ProviderDtoValidator().Validate(dto);
        if (!validation.IsValid)
            return BadRequest(validation.Errors.Select(e => new { e.PropertyName, e.ErrorMessage }));

        return await this.ExecuteAsync(async () => Ok(await _providerService.UpdateAsync(id, dto, cancellationToken)));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        return await this.ExecuteAsync(async () =>
        {
            var deleted = await _providerService.DeleteAsync(id, cancellationToken);
            return deleted ? NoContent() : NotFound();
        });
    }
}
