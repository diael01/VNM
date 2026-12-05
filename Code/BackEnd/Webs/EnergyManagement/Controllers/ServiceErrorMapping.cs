using Infrastructure.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EnergyManagement.Controllers;

/// <summary>
/// Maps service exceptions to HTTP results with a consistent { message } body.
/// Without it, KeyNotFoundException would surface as 500 through the global ExceptionMiddleWare.
/// </summary>
internal static class ServiceErrorMapping
{
    public static async Task<IActionResult> ExecuteAsync(this ControllerBase controller, Func<Task<IActionResult>> action)
    {
        try
        {
            return await action();
        }
        catch (KeyNotFoundException ex)
        {
            return controller.NotFound(new { message = ex.Message });
        }
        catch (ConflictException ex)
        {
            return controller.Conflict(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return controller.BadRequest(new { message = ex.Message });
        }
        catch (DbUpdateException)
        {
            // Safety net for races: a unique index / FK rejected the change after the service checks passed.
            return controller.Conflict(new { message = "The change conflicts with existing data (duplicate value or record still in use). Reload and try again." });
        }
    }
}
