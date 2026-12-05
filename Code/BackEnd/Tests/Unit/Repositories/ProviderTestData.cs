using Infrastructure.Enums;
using Repositories.Models;

namespace BackEnd.Tests.Unit.Repositories;

/// <summary>Builders shared by the provider repository / schema tests.</summary>
internal static class ProviderTestData
{
    public static Provider NewProvider(string code, string? name = null, bool isEnabled = true) => new()
    {
        Name = name ?? $"Provider {code}",
        Code = code,
        Country = "RO",
        Currency = "RON",
        RatePerKwh = 0.8m,
        AcceptanceRate = 1.0m,
        SettlementModeEnum = ProviderSettlementMode.Monetary,
        ApiBaseUrl = "http://localhost:5090/providers",
        IsEnabled = isEnabled
    };

    public static Address NewAddress(string city = "Cluj-Napoca") => new()
    {
        Country = "RO",
        County = "Cluj",
        City = city,
        Street = "Main St",
        StreetNumber = "1",
        PostalCode = "400000"
    };

    public static ProviderAccount NewAccount(int providerId, int addressId, string accountNumber, bool isEnabled = true) => new()
    {
        ProviderId = providerId,
        AddressId = addressId,
        AccountNumber = accountNumber,
        MeteringPointCode = $"POD-{accountNumber}",
        IsEnabled = isEnabled
    };

    public static ProviderSettlement NewSettlement(int providerId, int sourceAddressId, int destinationAddressId) => new()
    {
        ProviderId = providerId,
        SourceAddressId = sourceAddressId,
        DestinationAddressId = destinationAddressId,
        Day = new DateTime(2026, 5, 1),
        SubmittedKwh = 10m,
        SettledKwh = 10m,
        RatePerKwh = 0.8m,
        MonetaryCredit = 8m,
        SettlementModeEnum = ProviderSettlementMode.Monetary
    };
}
