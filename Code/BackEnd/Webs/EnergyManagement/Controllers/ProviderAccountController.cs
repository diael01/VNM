using Infrastructure.DTOs;
using Infrastructure.Validation;
using Microsoft.AspNetCore.Mvc;
using Services.Providers;

namespace EnergyManagement.Controllers;

/// <summary>
/// CRUD for prosumer accounts (Address -> Provider contracts).
/// GET supports ?providerId= and/or ?addressId= filters.
/// </summary>
[ApiController]
[Route("api/v1/[controller]")]
public class ProviderAccountController : ControllerBase
{
    private readonly IProviderAccountService _accountService;

    public ProviderAccountController(IProviderAccountService accountService)
    {
        _accountService = accountService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] int? providerId, [FromQuery] int? addressId, CancellationToken cancellationToken)
    {
        return Ok(await _accountService.GetAllAsync(providerId, addressId, cancellationToken));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var account = await _accountService.GetByIdAsync(id, cancellationToken);
        if (account is null) return NotFound();
        return Ok(account);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] ProviderAccountDto dto, CancellationToken cancellationToken)
    {
        var validation = new ProviderAccountDtoValidator().Validate(dto);
        if (!validation.IsValid)
            return BadRequest(validation.Errors.Select(e => new { e.PropertyName, e.ErrorMessage }));

        return await this.ExecuteAsync(async () =>
        {
            var created = await _accountService.CreateAsync(dto, cancellationToken);
            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        });
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, [FromBody] ProviderAccountDto dto, CancellationToken cancellationToken)
    {
        var validation = new ProviderAccountDtoValidator().Validate(dto);
        if (!validation.IsValid)
            return BadRequest(validation.Errors.Select(e => new { e.PropertyName, e.ErrorMessage }));

        return await this.ExecuteAsync(async () => Ok(await _accountService.UpdateAsync(id, dto, cancellationToken)));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        return await this.ExecuteAsync(async () =>
        {
            var deleted = await _accountService.DeleteAsync(id, cancellationToken);
            return deleted ? NoContent() : NotFound();
        });
    }
}
