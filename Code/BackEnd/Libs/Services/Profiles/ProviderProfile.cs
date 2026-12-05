using AutoMapper;
using Infrastructure.DTOs;
using Repositories.Models;

namespace Services.Profiles
{
    public class ProviderProfile : Profile
    {
        public ProviderProfile()
        {
            // Entity -> DTO (API responses)
            CreateMap<Provider, ProviderDto>();
            CreateMap<ProviderAccount, ProviderAccountDto>();

            // DTO -> Entity (create). Server-controlled fields and navigations are never taken from the client.
            CreateMap<ProviderDto, Provider>()
                .ForMember(dest => dest.SettlementModeEnum, opt => opt.Ignore())
                .ForMember(dest => dest.ProviderAccounts, opt => opt.Ignore())
                .ForMember(dest => dest.ProviderSettlements, opt => opt.Ignore())
                .ForMember(dest => dest.CreatedAtUtc, opt => opt.Ignore())
                .ForMember(dest => dest.CreatedBy, opt => opt.Ignore())
                .ForMember(dest => dest.UpdatedAtUtc, opt => opt.Ignore())
                .ForMember(dest => dest.UpdatedBy, opt => opt.Ignore());

            CreateMap<ProviderAccountDto, ProviderAccount>()
                .ForMember(dest => dest.Provider, opt => opt.Ignore())
                .ForMember(dest => dest.Address, opt => opt.Ignore())
                .ForMember(dest => dest.CreatedAtUtc, opt => opt.Ignore())
                .ForMember(dest => dest.CreatedBy, opt => opt.Ignore())
                .ForMember(dest => dest.UpdatedAtUtc, opt => opt.Ignore())
                .ForMember(dest => dest.UpdatedBy, opt => opt.Ignore());
        }
    }
}
