import { afterEach, describe, expect, it, vi } from "vitest";
import { appConfig } from "../config/appConfig";
import type { ProviderPayload } from "../types/provider";
import { ApiError, createProvider, deleteProvider, getAllProviders, updateProvider } from "./providerApi";

const payload: ProviderPayload = {
  name: "Electrica Furnizare",
  code: "ELECTRICA",
  country: "RO",
  currency: "RON",
  ratePerKwh: 0.8,
  acceptanceRate: 1,
  settlementMode: 1,
  apiBaseUrl: null,
  isEnabled: true,
};

function jsonResponse(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } });
}

function mockFetch(response: Response) {
  return vi.spyOn(globalThis, "fetch").mockResolvedValue(response);
}

afterEach(() => {
  vi.restoreAllMocks();
});

describe("providerApi", () => {
  it("gets all providers from the BFF providers endpoint with credentials", async () => {
    const fetchSpy = mockFetch(jsonResponse(200, [{ id: 1, ...payload }]));

    const providers = await getAllProviders();

    expect(providers).toHaveLength(1);
    expect(fetchSpy).toHaveBeenCalledWith(appConfig.urls.providers, { credentials: "include" });
    expect(appConfig.urls.providers.endsWith("/api/v1/dashboard/providers")).toBe(true);
  });

  it("creates a provider with a JSON POST", async () => {
    const fetchSpy = mockFetch(jsonResponse(201, { id: 5, ...payload }));

    const created = await createProvider(payload);

    expect(created.id).toBe(5);
    const [url, init] = fetchSpy.mock.calls[0] as [string, RequestInit];
    expect(url).toBe(appConfig.urls.providers);
    expect(init.method).toBe("POST");
    expect(init.credentials).toBe("include");
    expect(JSON.parse(init.body as string)).toEqual(payload);
  });

  it("updates a provider with a PUT to its id", async () => {
    const fetchSpy = mockFetch(jsonResponse(200, { id: 5, ...payload, name: "Renamed" }));

    const updated = await updateProvider(5, { ...payload, name: "Renamed" });

    expect(updated.name).toBe("Renamed");
    const [url, init] = fetchSpy.mock.calls[0] as [string, RequestInit];
    expect(url).toBe(`${appConfig.urls.providers}/5`);
    expect(init.method).toBe("PUT");
    expect(JSON.parse(init.body as string)).toMatchObject({ id: 5, name: "Renamed" });
  });

  it("deletes a provider by id", async () => {
    const fetchSpy = mockFetch(new Response(null, { status: 204 }));

    await deleteProvider(5);

    const [url, init] = fetchSpy.mock.calls[0] as [string, RequestInit];
    expect(url).toBe(`${appConfig.urls.providers}/5`);
    expect(init.method).toBe("DELETE");
  });

  it("turns a 409 { message } into an ApiError with the server message", async () => {
    mockFetch(jsonResponse(409, { message: "Provider 'ELECTRICA' has provider accounts or settlements and cannot be deleted. Disable it instead." }));

    const error = await deleteProvider(1).catch(e => e);

    expect(error).toBeInstanceOf(ApiError);
    expect(error.status).toBe(409);
    expect(error.message).toMatch(/Disable it instead/);
  });

  it("maps FluentValidation errors [{ propertyName, errorMessage }] to camelCase fields", async () => {
    mockFetch(jsonResponse(400, [
      { propertyName: "Code", errorMessage: "Code may contain only letters, digits, '-' and '_'." },
      { propertyName: "AcceptanceRate", errorMessage: "Acceptance rate must be between 0 and 1." },
    ]));

    const error = await createProvider(payload).catch(e => e);

    expect(error).toBeInstanceOf(ApiError);
    expect(error.status).toBe(400);
    expect(error.fieldErrors).toEqual({
      code: "Code may contain only letters, digits, '-' and '_'.",
      acceptanceRate: "Acceptance rate must be between 0 and 1.",
    });
    expect(error.message).toBe("Please correct the highlighted fields.");
  });

  it("maps ASP.NET validation problem details { errors } to fields", async () => {
    mockFetch(jsonResponse(400, { title: "One or more validation errors occurred.", errors: { Name: ["The Name field is required."] } }));

    const error = await createProvider(payload).catch(e => e);

    expect(error.fieldErrors).toEqual({ name: "The Name field is required." });
  });

  it("falls back to a generic message when the body is empty or not JSON", async () => {
    mockFetch(new Response("<html>boom</html>", { status: 500 }));

    const error = await getAllProviders().catch(e => e);

    expect(error).toBeInstanceOf(ApiError);
    expect(error.status).toBe(500);
    expect(error.message).toBe("Failed to fetch grid owners");
  });

  it("uses the global exception middleware { msg } when present", async () => {
    mockFetch(jsonResponse(400, { statusCode: 400, msg: "EnergyManagement API returned status code 500." }));

    const error = await updateProvider(1, payload).catch(e => e);

    expect(error.message).toBe("EnergyManagement API returned status code 500.");
  });
});
