using FluentValidation;
using Infrastructure.DTOs;
using Infrastructure.Enums;

namespace Infrastructure.Validation;

public class ProviderDtoValidator : CustomValidator<ProviderDto>
{
    public ProviderDtoValidator()
    {
        // Lengths match the column sizes of the Providers table.
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);

        RuleFor(x => x.Code)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .MaximumLength(50)
            .Matches("^[A-Za-z0-9_-]+$")
            .WithMessage("Code may contain only letters, digits, '-' and '_'.");

        RuleFor(x => x.Country).NotEmpty().MaximumLength(50);

        RuleFor(x => x.Currency)
            .Cascade(CascadeMode.Stop)
            .NotEmpty()
            .Matches("^[A-Za-z]{3}$")
            .WithMessage("Currency must be a 3-letter ISO 4217 code, e.g. RON or EUR.");

        RuleFor(x => x.RatePerKwh)
            .GreaterThanOrEqualTo(0)
            .WithMessage("Rate per kWh cannot be negative.");

        RuleFor(x => x.AcceptanceRate)
            .InclusiveBetween(0m, 1m)
            .WithMessage("Acceptance rate must be between 0 and 1 (e.g. 0.95 = 95%).");

        RuleFor(x => x.SettlementMode)
            .Must(mode => Enum.IsDefined(typeof(ProviderSettlementMode), mode))
            .WithMessage("Settlement mode must be 0 (EnergyCredit), 1 (Monetary), 2 (SimulatedGrid) or 3 (ManualAdjustment).");

        RuleFor(x => x.ApiBaseUrl)
            .MaximumLength(255)
            .Must(BeAbsoluteHttpUrl)
            .WithMessage("API base URL must be an absolute http(s) URL.")
            .When(x => !string.IsNullOrWhiteSpace(x.ApiBaseUrl));
    }

    private static bool BeAbsoluteHttpUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
