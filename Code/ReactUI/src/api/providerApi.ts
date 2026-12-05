import { appConfig } from "../config/appConfig";
import type { Provider, ProviderPayload } from "../types/provider";

const API_URL = appConfig.urls.providers || `${appConfig.apiBaseUrl}/api/v1/dashboard/providers`;

/**
 * Error from the providers API, with the server's explanation when it sent one:
 * - 400 validation: [{ propertyName, errorMessage }] (FluentValidation)
 *                   or { errors: { Code: ["..."] } } (ASP.NET automatic validation)
 * - 409 conflict:   { message } (duplicate code, provider still in use)
 * fieldErrors keys are camelCase form fields, e.g. "code", "acceptanceRate".
 */
export class ApiError extends Error {
  readonly status: number;
  readonly fieldErrors: Record<string, string>;

  constructor(status: number, message: string, fieldErrors: Record<string, string> = {}) {
    super(message);
    this.name = "ApiError";
    this.status = status;
    this.fieldErrors = fieldErrors;
  }
}

function toFieldName(propertyName: string): string {
  const name = propertyName.replace(/^\$\./, "");
  return name.charAt(0).toLowerCase() + name.slice(1);
}

async function toApiError(resp: Response, fallbackMessage: string): Promise<ApiError> {
  let body: unknown = null;
  try {
    const text = await resp.text();
    body = text ? JSON.parse(text) : null;
  } catch {
    body = null;
  }

  const fieldErrors: Record<string, string> = {};

  if (Array.isArray(body)) {
    for (const item of body as Array<Record<string, unknown>>) {
      const property = String(item.propertyName ?? item.PropertyName ?? "");
      const message = String(item.errorMessage ?? item.ErrorMessage ?? "");
      if (property && message && !(toFieldName(property) in fieldErrors)) fieldErrors[toFieldName(property)] = message;
    }
  } else if (body && typeof body === "object") {
    const obj = body as Record<string, unknown>;
    if (obj.errors && typeof obj.errors === "object") {
      for (const [property, messages] of Object.entries(obj.errors as Record<string, unknown>)) {
        const first = Array.isArray(messages) ? messages[0] : messages;
        if (first) fieldErrors[toFieldName(property)] = String(first);
      }
    }
    const message = obj.message ?? obj.msg;
    if (typeof message === "string" && message.trim()) {
      return new ApiError(resp.status, message, fieldErrors);
    }
  }

  const message = Object.keys(fieldErrors).length > 0 ? "Please correct the highlighted fields." : fallbackMessage;
  return new ApiError(resp.status, message, fieldErrors);
}

export async function getAllProviders(): Promise<Provider[]> {
  const resp = await fetch(API_URL, { credentials: "include" });
  if (!resp.ok) throw await toApiError(resp, "Failed to fetch grid owners");
  return resp.json();
}

export async function createProvider(provider: ProviderPayload): Promise<Provider> {
  const resp = await fetch(API_URL, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(provider),
    credentials: "include",
  });
  if (!resp.ok) throw await toApiError(resp, "Failed to create grid owner");
  return resp.json();
}

export async function updateProvider(id: number, provider: ProviderPayload): Promise<Provider> {
  const resp = await fetch(`${API_URL}/${id}`, {
    method: "PUT",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ ...provider, id }),
    credentials: "include",
  });
  if (!resp.ok) throw await toApiError(resp, "Failed to update grid owner");
  return resp.json();
}

export async function deleteProvider(id: number): Promise<void> {
  const resp = await fetch(`${API_URL}/${id}`, { method: "DELETE", credentials: "include" });
  if (!resp.ok) throw await toApiError(resp, "Failed to delete grid owner");
}
