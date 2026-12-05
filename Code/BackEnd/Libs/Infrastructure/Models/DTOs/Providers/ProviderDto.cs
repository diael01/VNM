namespace Infrastructure.DTOs;

/// <summary>
/// Grid / energy provider. Used for reads and writes; Id and audit fields are ignored on write.
/// </summary>
public class ProviderDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;         // stored upper-case, unique
    public string Country { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;     // ISO 4217, stored upper-case
    public decimal RatePerKwh { get; set; }
    public decimal AcceptanceRate { get; set; }              // 0..1
    public int SettlementMode { get; set; }                  // Infrastructure.Enums.ProviderSettlementMode
    public string? ApiBaseUrl { get; set; }
    public bool IsEnabled { get; set; }

    // Read-only (set by the server)
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
}
