import { describe, expect, it } from "vitest";
import type { Provider } from "../types/provider";
import {
  emptyProviderForm,
  parseDecimal,
  toProviderForm,
  toProviderPayload,
  validateProviderForm,
} from "./providerForm";
import type { ProviderFormValues } from "./providerForm";

const validForm: ProviderFormValues = {
  name: "Electrica Furnizare",
  code: "ELECTRICA",
  country: "RO",
  currency: "RON",
  ratePerKwh: "0.8",
  acceptanceRate: "1",
  settlementMode: 1,
  apiBaseUrl: "",
  isEnabled: true,
};

describe("parseDecimal", () => {
  it("accepts dot and comma decimals", () => {
    expect(parseDecimal("0.8")).toBe(0.8);
    expect(parseDecimal("0,8")).toBe(0.8);
    expect(parseDecimal(" 12 ")).toBe(12);
    expect(parseDecimal(".5")).toBe(0.5);
  });

  it("returns NaN for empty or non-numeric input", () => {
    expect(parseDecimal("")).toBeNaN();
    expect(parseDecimal("abc")).toBeNaN();
    expect(parseDecimal("1.2.3")).toBeNaN();
    expect(parseDecimal("1e3")).toBeNaN();
  });
});

describe("validateProviderForm", () => {
  it("accepts a valid form", () => {
    expect(validateProviderForm(validForm)).toEqual({});
  });

  it("requires name, code, country, currency and numbers on an empty form", () => {
    const errors = validateProviderForm({ ...emptyProviderForm, acceptanceRate: "" });

    expect(Object.keys(errors).sort()).toEqual(
      ["acceptanceRate", "code", "country", "currency", "name", "ratePerKwh"].sort(),
    );
  });

  it("rejects codes with spaces or symbols but allows - and _", () => {
    expect(validateProviderForm({ ...validForm, code: "BAD CODE" }).code).toBeDefined();
    expect(validateProviderForm({ ...validForm, code: "BAD!" }).code).toBeDefined();
    expect(validateProviderForm({ ...validForm, code: "e-on_2" }).code).toBeUndefined();
    expect(validateProviderForm({ ...validForm, code: "  ELECTRICA  " }).code).toBeUndefined();
  });

  it("enforces the database length limits", () => {
    expect(validateProviderForm({ ...validForm, name: "a".repeat(101) }).name).toMatch(/100/);
    expect(validateProviderForm({ ...validForm, code: "A".repeat(51) }).code).toMatch(/50/);
    expect(validateProviderForm({ ...validForm, country: "a".repeat(51) }).country).toMatch(/50/);
  });

  it("requires a 3-letter currency", () => {
    expect(validateProviderForm({ ...validForm, currency: "RO" }).currency).toBeDefined();
    expect(validateProviderForm({ ...validForm, currency: "EURO" }).currency).toBeDefined();
    expect(validateProviderForm({ ...validForm, currency: "eur" }).currency).toBeUndefined();
  });

  it("rejects a negative rate and an acceptance rate outside 0..1", () => {
    expect(validateProviderForm({ ...validForm, ratePerKwh: "-0.1" }).ratePerKwh).toMatch(/>= 0/);
    expect(validateProviderForm({ ...validForm, acceptanceRate: "1.5" }).acceptanceRate).toMatch(/between 0 and 1/);
    expect(validateProviderForm({ ...validForm, acceptanceRate: "0" }).acceptanceRate).toBeUndefined();
  });

  it("accepts an empty or http(s) API URL only", () => {
    expect(validateProviderForm({ ...validForm, apiBaseUrl: "" }).apiBaseUrl).toBeUndefined();
    expect(validateProviderForm({ ...validForm, apiBaseUrl: "https://api.example/v1" }).apiBaseUrl).toBeUndefined();
    expect(validateProviderForm({ ...validForm, apiBaseUrl: "not a url" }).apiBaseUrl).toBeDefined();
    expect(validateProviderForm({ ...validForm, apiBaseUrl: "ftp://files.example" }).apiBaseUrl).toBeDefined();
  });
});

describe("toProviderPayload", () => {
  it("trims, upper-cases code/currency, parses numbers and maps an empty URL to null", () => {
    const payload = toProviderPayload({
      ...validForm,
      name: "  Enel Energie ",
      code: " enel-ro ",
      currency: "eur",
      ratePerKwh: "0,75",
      acceptanceRate: "0.95",
      apiBaseUrl: "   ",
      settlementMode: 0,
      isEnabled: false,
    });

    expect(payload).toEqual({
      name: "Enel Energie",
      code: "ENEL-RO",
      country: "RO",
      currency: "EUR",
      ratePerKwh: 0.75,
      acceptanceRate: 0.95,
      settlementMode: 0,
      apiBaseUrl: null,
      isEnabled: false,
    });
  });
});

describe("toProviderForm", () => {
  it("round-trips an existing provider into form values", () => {
    const provider: Provider = {
      id: 7,
      name: "Electrica",
      code: "ELECTRICA",
      country: "RO",
      currency: "RON",
      ratePerKwh: 0.8,
      acceptanceRate: 0.95,
      settlementMode: 2,
      apiBaseUrl: null,
      isEnabled: false,
    };

    const form = toProviderForm(provider);

    expect(form.ratePerKwh).toBe("0.8");
    expect(form.apiBaseUrl).toBe("");
    const { id, ...expected } = provider;
    expect(id).toBe(7);
    expect(toProviderPayload(form)).toEqual(expected);
  });
});
