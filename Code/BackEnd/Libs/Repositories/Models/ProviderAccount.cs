using System;
using System.Collections.Generic;

namespace Repositories.Models;

/// <summary>
/// The "Prosumer Account": links an Address to the Provider it is contracted with.
/// This is what lets the system answer "which provider serves this address?" and
/// therefore whether a source and destination share a common grid provider.
/// </summary>
public partial class ProviderAccount : AuditableEntity
{
    public int Id { get; set; }

    public int ProviderId { get; set; }

    public int AddressId { get; set; }

    public string AccountNumber { get; set; } = null!; //customer / contract number at the provider; unique per provider

    public string? MeteringPointCode { get; set; } //POD / metering point identifier the provider uses for injections

    public bool IsEnabled { get; set; }

    public virtual Provider Provider { get; set; } = null!;

    public virtual Address Address { get; set; } = null!;
}

//IsEnabled meaning:
/* ProviderAccount.IsEnabled

Is this the address's current, active contract?

An address can have only ONE enabled account at a time
(filtered unique index IX_ProviderAccounts_AddressId_Enabled).

Switching provider = disable the old account, then enable/create the new one.
Old accounts are kept for history. */
