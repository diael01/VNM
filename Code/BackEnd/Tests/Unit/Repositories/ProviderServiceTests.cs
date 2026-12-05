using AutoMapper;
using Infrastructure.DTOs;
using Infrastructure.Exceptions;
using Microsoft.EntityFrameworkCore;
using Repositories.CRUD.Repositories;
using Repositories.Models;
using Services.Profiles;
using Services.Providers;
using Xunit;
using static BackEnd.Tests.Unit.Repositories.ProviderTestData;

namespace BackEnd.Tests.Unit.Repositories;

public class ProviderServiceTests
{
    private static readonly IMapper Mapper =
        new MapperConfiguration(cfg => cfg.AddProfile<ProviderProfile>()).CreateMapper();

    private VnmDbContext CreateContext(string dbName)
    {
        var options = new DbContextOptionsBuilder<VnmDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new VnmDbContext(options);
    }

    private static ProviderService CreateService(VnmDbContext context) =>
        new(new ProviderRepository(context), Mapper);

    private static ProviderDto NewDto(string code, string name = "Electrica Furnizare") => new()
    {
        Name = name,
        Code = code,
        Country = "RO",
        Currency = "RON",
        RatePerKwh = 0.8m,
        AcceptanceRate = 1m,
        SettlementMode = 1,
        ApiBaseUrl = "http://localhost:5090/providers",
        IsEnabled = true
    };

    [Fact]
    public void ProviderProfile_ConfigurationIsValid()
    {
        var config = new MapperConfiguration(cfg => cfg.AddProfile<ProviderProfile>());
        config.AssertConfigurationIsValid();
    }

    [Fact]
    public async Task Service_CRUD_Works()
    {
        using var context = CreateContext("ProviderService_CRUD");
        var service = CreateService(context);

        var created = await service.CreateAsync(NewDto("ELECTRICA"));
        Assert.True(created.Id > 0);
        Assert.NotEqual(default, created.CreatedAtUtc);

        var fetched = await service.GetByIdAsync(created.Id);
        Assert.NotNull(fetched);
        Assert.Equal("Electrica Furnizare", fetched!.Name);

        var update = NewDto("ELECTRICA");
        update.RatePerKwh = 0.95m;
        update.IsEnabled = false;
        var updated = await service.UpdateAsync(created.Id, update);
        Assert.Equal(0.95m, updated.RatePerKwh);
        Assert.False(updated.IsEnabled);
        Assert.NotNull(updated.UpdatedAtUtc);

        Assert.True(await service.DeleteAsync(created.Id));
        Assert.Null(await service.GetByIdAsync(created.Id));
    }

    [Fact]
    public async Task CreateAsync_IgnoresClientId_AndNormalizesFields()
    {
        using var context = CreateContext("ProviderService_Normalize");
        var service = CreateService(context);

        var dto = NewDto("  electrica-ro ", "  Electrica  ");
        dto.Id = 999;
        dto.Currency = " ron ";
        dto.Country = " RO ";
        dto.ApiBaseUrl = "   ";

        var created = await service.CreateAsync(dto);

        Assert.NotEqual(999, created.Id);
        Assert.Equal("ELECTRICA-RO", created.Code);
        Assert.Equal("Electrica", created.Name);
        Assert.Equal("RON", created.Currency);
        Assert.Equal("RO", created.Country);
        Assert.Null(created.ApiBaseUrl);
    }

    [Fact]
    public async Task CreateAsync_DuplicateCode_IgnoringCase_ThrowsConflict()
    {
        using var context = CreateContext("ProviderService_DuplicateCode");
        var service = CreateService(context);
        await service.CreateAsync(NewDto("ENEL"));

        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.CreateAsync(NewDto("enel")));
        Assert.Contains("ENEL", ex.Message);
    }

    [Fact]
    public async Task UpdateAsync_KeepingOwnCode_Works_ButTakingAnotherProvidersCode_ThrowsConflict()
    {
        using var context = CreateContext("ProviderService_UpdateCode");
        var service = CreateService(context);
        var electrica = await service.CreateAsync(NewDto("ELECTRICA"));
        await service.CreateAsync(NewDto("ENEL"));

        var sameCode = await service.UpdateAsync(electrica.Id, NewDto("electrica", "Renamed"));
        Assert.Equal("Renamed", sameCode.Name);

        await Assert.ThrowsAsync<ConflictException>(() => service.UpdateAsync(electrica.Id, NewDto("ENEL")));
    }

    [Fact]
    public async Task UpdateAsync_PreservesAuditCreationFields()
    {
        using var context = CreateContext("ProviderService_UpdateAudit");
        var service = CreateService(context);
        var created = await service.CreateAsync(NewDto("ELECTRICA"));

        var update = NewDto("ELECTRICA");
        update.CreatedAtUtc = new DateTime(2000, 1, 1);
        var updated = await service.UpdateAsync(created.Id, update);

        Assert.Equal(created.CreatedAtUtc, updated.CreatedAtUtc);
    }

    [Fact]
    public async Task UpdateAsync_MissingProvider_ThrowsKeyNotFound()
    {
        using var context = CreateContext("ProviderService_UpdateMissing");
        var service = CreateService(context);

        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.UpdateAsync(404, NewDto("X")));
    }

    [Fact]
    public async Task DeleteAsync_MissingProvider_ReturnsFalse()
    {
        using var context = CreateContext("ProviderService_DeleteMissing");
        var service = CreateService(context);

        Assert.False(await service.DeleteAsync(404));
    }

    [Fact]
    public async Task DeleteAsync_ProviderWithAccount_ThrowsConflict_AndKeepsProvider()
    {
        using var context = CreateContext("ProviderService_DeleteInUse");
        var service = CreateService(context);
        var provider = await service.CreateAsync(NewDto("ELECTRICA"));
        var address = await new AddressRepository(context).AddAsync(NewAddress());
        await new ProviderAccountRepository(context).AddAsync(NewAccount(provider.Id, address.Id, "ACC-1"));

        var ex = await Assert.ThrowsAsync<ConflictException>(() => service.DeleteAsync(provider.Id));

        Assert.Contains("Disable it instead", ex.Message);
        Assert.NotNull(await service.GetByIdAsync(provider.Id));
    }

    [Fact]
    public async Task DeleteAsync_ProviderWithSettlement_ThrowsConflict()
    {
        using var context = CreateContext("ProviderService_DeleteWithSettlement");
        var service = CreateService(context);
        var provider = await service.CreateAsync(NewDto("ELECTRICA"));
        context.ProviderSettlements.Add(NewSettlement(provider.Id, sourceAddressId: 1, destinationAddressId: 2));
        await context.SaveChangesAsync();

        await Assert.ThrowsAsync<ConflictException>(() => service.DeleteAsync(provider.Id));
    }

    [Fact]
    public async Task GetAllAsync_ReturnsProvidersOrderedByName()
    {
        using var context = CreateContext("ProviderService_GetAll");
        var service = CreateService(context);
        await service.CreateAsync(NewDto("Z", "Zeta"));
        await service.CreateAsync(NewDto("A", "Alpha"));

        var all = await service.GetAllAsync();

        Assert.Equal(new[] { "Alpha", "Zeta" }, all.Select(p => p.Name));
    }
}
