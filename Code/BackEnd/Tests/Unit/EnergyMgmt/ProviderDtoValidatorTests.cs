using Infrastructure.DTOs;
using Infrastructure.Validation;
using Xunit;

namespace Tests.Providers;

public class ProviderDtoValidatorTests
{
    private static ProviderDto ValidDto() => new()
    {
        Name = "Electrica Furnizare",
        Code = "ELECTRICA",
        Country = "RO",
        Currency = "RON",
        RatePerKwh = 0.8m,
        AcceptanceRate = 1m,
        SettlementMode = 1,
        ApiBaseUrl = "https://provider.example/api",
        IsEnabled = true
    };

    private static List<string> InvalidProperties(ProviderDto dto) =>
        new ProviderDtoValidator().Validate(dto).Errors.Select(e => e.PropertyName).ToList();

    [Fact]
    public void Validate_ValidDto_Passes()
    {
        Assert.True(new ProviderDtoValidator().Validate(ValidDto()).IsValid);
    }

    [Fact]
    public void Validate_NullApiBaseUrl_Passes()
    {
        var dto = ValidDto();
        dto.ApiBaseUrl = null;

        Assert.True(new ProviderDtoValidator().Validate(dto).IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("bad!")]
    public void Validate_InvalidCode_Fails(string code)
    {
        var dto = ValidDto();
        dto.Code = code;

        Assert.Equal(new[] { nameof(ProviderDto.Code) }, InvalidProperties(dto));
    }

    [Theory]
    [InlineData("")]
    [InlineData("EURO")]
    [InlineData("R1N")]
    public void Validate_InvalidCurrency_Fails(string currency)
    {
        var dto = ValidDto();
        dto.Currency = currency;

        Assert.Equal(new[] { nameof(ProviderDto.Currency) }, InvalidProperties(dto));
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    public void Validate_AcceptanceRateOutside0And1_Fails(double rate)
    {
        var dto = ValidDto();
        dto.AcceptanceRate = (decimal)rate;

        Assert.Contains(nameof(ProviderDto.AcceptanceRate), InvalidProperties(dto));
    }

    [Fact]
    public void Validate_NegativeRate_Fails()
    {
        var dto = ValidDto();
        dto.RatePerKwh = -1m;

        Assert.Contains(nameof(ProviderDto.RatePerKwh), InvalidProperties(dto));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void Validate_UnknownSettlementMode_Fails(int mode)
    {
        var dto = ValidDto();
        dto.SettlementMode = mode;

        Assert.Contains(nameof(ProviderDto.SettlementMode), InvalidProperties(dto));
    }

    [Theory]
    [InlineData("not-a-url")]
    [InlineData("ftp://provider.example")]
    public void Validate_InvalidApiBaseUrl_Fails(string url)
    {
        var dto = ValidDto();
        dto.ApiBaseUrl = url;

        Assert.Contains(nameof(ProviderDto.ApiBaseUrl), InvalidProperties(dto));
    }

    [Fact]
    public void Validate_TooLongName_Fails()
    {
        var dto = ValidDto();
        dto.Name = new string('x', 101);

        Assert.Contains(nameof(ProviderDto.Name), InvalidProperties(dto));
    }

    [Fact]
    public void ProviderAccountValidator_RequiresIdsAndAccountNumber()
    {
        var result = new ProviderAccountDtoValidator().Validate(new ProviderAccountDto
        {
            ProviderId = 0,
            AddressId = 0,
            AccountNumber = "",
            MeteringPointCode = new string('x', 51)
        });

        var props = result.Errors.Select(e => e.PropertyName).ToList();
        Assert.Contains(nameof(ProviderAccountDto.ProviderId), props);
        Assert.Contains(nameof(ProviderAccountDto.AddressId), props);
        Assert.Contains(nameof(ProviderAccountDto.AccountNumber), props);
        Assert.Contains(nameof(ProviderAccountDto.MeteringPointCode), props);
    }

    [Fact]
    public void ProviderAccountValidator_ValidDto_Passes()
    {
        var result = new ProviderAccountDtoValidator().Validate(new ProviderAccountDto
        {
            ProviderId = 1,
            AddressId = 2,
            AccountNumber = "ACC-1"
        });

        Assert.True(result.IsValid);
    }
}
