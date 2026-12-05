import type { Provider, ProviderPayload } from "../types/provider";

/**
 * Form state for the Grid Owner dialog. Numbers are kept as text while editing
 * (so "0." or "0,8" can be typed) and converted by toProviderPayload.
 */
export type ProviderFormValues = {
  name: string;
  code: string;
  country: string;
  currency: string;
  ratePerKwh: string;
  acceptanceRate: string;
  settlementMode: number;
  apiBaseUrl: string;
  isEnabled: boolean;
};

export type ProviderFormErrors = Partial<Record<keyof ProviderFormValues, string>>;

export const emptyProviderForm: ProviderFormValues = {
  name: "",
  code: "",
  country: "",
  currency: "",
  ratePerKwh: "",
  acceptanceRate: "1",
  settlementMode: 1, // Monetary - same default as the backend SettlementModeResolver
  apiBaseUrl: "",
  isEnabled: true,
};

export function toProviderForm(provider: Provider): ProviderFormValues {
  return {
    name: provider.name,
    code: provider.code,
    country: provider.country,
    currency: provider.currency,
    ratePerKwh: String(provider.ratePerKwh),
    acceptanceRate: String(provider.acceptanceRate),
    settlementMode: provider.settlementMode,
    apiBaseUrl: provider.apiBaseUrl ?? "",
    isEnabled: provider.isEnabled,
  };
}

/** Parses "0.8" or "0,8"; returns NaN for empty / invalid input. */
export function parseDecimal(value: string): number {
  const normalized = value.trim().replace(",", ".");
  if (!/^-?\d+(\.\d+)?$|^-?\.\d+$|^-?\d+\.$/.test(normalized)) return Number.NaN;
  return Number(normalized);
}

function isHttpUrl(value: string): boolean {
  try {
    const url = new URL(value);
    return url.protocol === "http:" || url.protocol === "https:";
  } catch {
    return false;
  }
}

/** Same rules as the backend ProviderDtoValidator, so most errors are caught before saving. */
export function validateProviderForm(values: ProviderFormValues): ProviderFormErrors {
  const errors: ProviderFormErrors = {};
  const name = values.name.trim();
  const code = values.code.trim();
  const country = values.country.trim();
  const currency = values.currency.trim();
  const apiBaseUrl = values.apiBaseUrl.trim();

  if (!name) errors.name = "Name is required.";
  else if (name.length > 100) errors.name = "Name must be at most 100 characters.";

  if (!code) errors.code = "Code is required.";
  else if (code.length > 50) errors.code = "Code must be at most 50 characters.";
  else if (!/^[A-Za-z0-9_-]+$/.test(code)) errors.code = "Code may contain only letters, digits, '-' and '_'.";

  if (!country) errors.country = "Country is required.";
  else if (country.length > 50) errors.country = "Country must be at most 50 characters.";

  if (!/^[A-Za-z]{3}$/.test(currency)) errors.currency = "Currency must be a 3-letter ISO code, e.g. RON or EUR.";

  const rate = parseDecimal(values.ratePerKwh);
  if (Number.isNaN(rate)) errors.ratePerKwh = "Rate per kWh must be a number.";
  else if (rate < 0) errors.ratePerKwh = "Rate per kWh must be >= 0.";

  const acceptance = parseDecimal(values.acceptanceRate);
  if (Number.isNaN(acceptance)) errors.acceptanceRate = "Acceptance rate must be a number.";
  else if (acceptance < 0 || acceptance > 1) errors.acceptanceRate = "Acceptance rate must be between 0 and 1.";

  if (apiBaseUrl) {
    if (apiBaseUrl.length > 255) errors.apiBaseUrl = "API base URL must be at most 255 characters.";
    else if (!isHttpUrl(apiBaseUrl)) errors.apiBaseUrl = "API base URL must be an absolute http(s) URL.";
  }

  return errors;
}

/** Normalizes the form the same way the backend stores it (trimmed, code/currency upper-case). */
export function toProviderPayload(values: ProviderFormValues): ProviderPayload {
  const apiBaseUrl = values.apiBaseUrl.trim();
  return {
    name: values.name.trim(),
    code: values.code.trim().toUpperCase(),
    country: values.country.trim(),
    currency: values.currency.trim().toUpperCase(),
    ratePerKwh: parseDecimal(values.ratePerKwh),
    acceptanceRate: parseDecimal(values.acceptanceRate),
    settlementMode: values.settlementMode,
    apiBaseUrl: apiBaseUrl ? apiBaseUrl : null,
    isEnabled: values.isEnabled,
  };
}
