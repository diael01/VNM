namespace Infrastructure.DTOs;

/// <summary>
/// Prosumer account: links an Address to the Provider it is contracted with.
/// ProviderId and AddressId are fixed after creation (create a new account to switch provider).
/// </summary>
public class ProviderAccountDto
{
    public int Id { get; set; }
    public int ProviderId { get; set; }
    public int AddressId { get; set; }
    public string AccountNumber { get; set; } = string.Empty;
    public string? MeteringPointCode { get; set; }
    public bool IsEnabled { get; set; }

    // Read-only (set by the server)
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? UpdatedAtUtc { get; set; }
}
