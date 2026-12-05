/** Grid owner / energy provider, as returned by the BFF (api/v1/dashboard/providers). */
export type Provider = {
  id: number;
  name: string;
  code: string;            // unique, stored upper-case by the backend
  country: string;
  currency: string;        // ISO 4217, e.g. "RON"
  ratePerKwh: number;
  acceptanceRate: number;  // fraction 0..1 of submitted kWh the provider accepts
  settlementMode: number;  // see SETTLEMENT_MODES
  apiBaseUrl: string | null;
  isEnabled: boolean;
  createdAtUtc?: string;
  updatedAtUtc?: string | null;
};

/** Body sent on create / update (id comes from the URL, audit fields are server-side). */
export type ProviderPayload = Omit<Provider, "id" | "createdAtUtc" | "updatedAtUtc">;

/** Mirrors Infrastructure.Enums.ProviderSettlementMode. */
export const SETTLEMENT_MODES: ReadonlyArray<{ value: number; label: string }> = [
  { value: 0, label: "Energy credit" },
  { value: 1, label: "Monetary" },
  { value: 2, label: "Simulated grid" },
  { value: 3, label: "Manual adjustment" },
];

export function settlementModeLabel(value: number): string {
  return SETTLEMENT_MODES.find(m => m.value === value)?.label ?? `Unknown (${value})`;
}
