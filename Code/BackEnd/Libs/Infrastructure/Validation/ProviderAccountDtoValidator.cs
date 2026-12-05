using FluentValidation;
using Infrastructure.DTOs;

namespace Infrastructure.Validation;

public class ProviderAccountDtoValidator : CustomValidator<ProviderAccountDto>
{
    public ProviderAccountDtoValidator()
    {
        RuleFor(x => x.ProviderId).GreaterThan(0).WithMessage("Provider ID must be greater than 0.");
        RuleFor(x => x.AddressId).GreaterThan(0).WithMessage("Address ID must be greater than 0.");

        // Lengths match the column sizes of the ProviderAccounts table.
        RuleFor(x => x.AccountNumber).NotEmpty().MaximumLength(50);
        RuleFor(x => x.MeteringPointCode).MaximumLength(50);
    }
}
