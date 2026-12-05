using System;
using System.Collections.Generic;

namespace Repositories.Models;

/// <summary>
/// A grid / energy provider (distribution operator or supplier) through which
/// surplus energy is injected, validated and settled.
/// Replaces the hard-coded DefaultRatePerKwh / DefaultAcceptanceRate constants
/// in ProviderSettlementService with per-provider contract terms.
/// </summary>
public partial class Provider : AuditableEntity
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string Code { get; set; } = null!; //short unique identifier, e.g. "ELECTRICA" - used by simulators/adapters to route requests

    public string Country { get; set; } = null!;

    public string Currency { get; set; } = null!; //ISO 4217 code of MonetaryCredit, e.g. "RON", "EUR"

    public decimal RatePerKwh { get; set; } //price the provider pays/credits per settled kWh

    public decimal AcceptanceRate { get; set; } //fraction 0..1 of submitted kWh the provider accepts (SettledKwh = SubmittedKwh * AcceptanceRate)

    public int SettlementMode { get; set; } //ProviderSettlementMode: how this provider settles (EnergyCredit, Monetary, ...)

    public string? ApiBaseUrl { get; set; } //provider API or simulator endpoint; null = no integration yet

    public bool IsEnabled { get; set; }

    public virtual ICollection<ProviderAccount> ProviderAccounts { get; set; } = new List<ProviderAccount>();

    public virtual ICollection<ProviderSettlement> ProviderSettlements { get; set; } = new List<ProviderSettlement>();
}

//IsEnabled meaning:
/* Provider.IsEnabled

Is this provider available for new accounts and new settlements?

If false:
existing accounts and historical settlements are kept (they are audit data)
no new settlements should be submitted to this provider

Prefer disabling over deleting: a provider that has accounts or settlements
cannot be deleted (FKs are Restrict). */
