import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { afterEach, beforeAll, describe, expect, it, vi } from "vitest";
import { appConfig } from "../config/appConfig";
import type { Provider } from "../types/provider";
import GridOwners from "./GridOwners";

// ---------------------------------------------------------------------------
// Fake BFF behind fetch: keeps an in-memory provider list and records requests.
// failNext() makes the next write (POST/PUT/DELETE) answer with the given error.
// ---------------------------------------------------------------------------

type RecordedRequest = { method: string; url: string; body: unknown };

const electrica: Provider = {
  id: 1,
  name: "Electrica Furnizare",
  code: "ELECTRICA",
  country: "RO",
  currency: "RON",
  ratePerKwh: 0.8,
  acceptanceRate: 1,
  settlementMode: 1,
  apiBaseUrl: "http://localhost:5090/providers",
  isEnabled: true,
};

const enel: Provider = {
  id: 2,
  name: "Enel Energie",
  code: "ENEL",
  country: "RO",
  currency: "RON",
  ratePerKwh: 0.75,
  acceptanceRate: 0.95,
  settlementMode: 0,
  apiBaseUrl: null,
  isEnabled: false,
};

function json(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } });
}

function installFakeBackend(initial: Provider[], options: { failList?: boolean } = {}) {
  let providers = initial.map(p => ({ ...p }));
  let nextId = 100;
  let nextWriteError: Response | null = null;
  const requests: RecordedRequest[] = [];
  const base = appConfig.urls.providers;

  vi.spyOn(globalThis, "fetch").mockImplementation(async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = String(input);
    const method = (init?.method ?? "GET").toUpperCase();
    const body = init?.body ? JSON.parse(String(init.body)) : undefined;
    requests.push({ method, url, body });

    if (method === "GET" && url === base) {
      return options.failList ? json(500, { statusCode: 500, msg: "Backend is down" }) : json(200, providers);
    }

    if (nextWriteError) {
      const error = nextWriteError;
      nextWriteError = null;
      return error;
    }

    const id = Number(url.slice(base.length + 1));
    if (method === "POST" && url === base) {
      const created = { ...body, id: nextId++ } as Provider;
      providers.push(created);
      return json(201, created);
    }
    if (method === "PUT") {
      providers = providers.map(p => (p.id === id ? { ...body, id } : p));
      return json(200, { ...body, id });
    }
    if (method === "DELETE") {
      providers = providers.filter(p => p.id !== id);
      return new Response(null, { status: 204 });
    }
    return json(404, {});
  });

  return {
    requests,
    writes: () => requests.filter(r => r.method !== "GET"),
    failNext: (response: Response) => {
      nextWriteError = response;
    },
  };
}

function renderPage() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } });
  return render(
    <QueryClientProvider client={queryClient}>
      <GridOwners />
    </QueryClientProvider>,
  );
}

async function openAddDialog() {
  fireEvent.click(screen.getByRole("button", { name: /add grid owner/i }));
  return await screen.findByRole("dialog");
}

// MUI X v8 renders row action buttons as role="menuitem" inside the actions cell.
function rowAction(name: string) {
  return screen.getByRole("menuitem", { name });
}

function fill(dialog: HTMLElement, label: RegExp, value: string) {
  fireEvent.change(within(dialog).getByLabelText(label), { target: { value } });
}

beforeAll(() => {
  // jsdom has no ResizeObserver; MUI X DataGrid only needs it to exist.
  if (!("ResizeObserver" in globalThis)) {
    globalThis.ResizeObserver = class {
      observe() {}
      unobserve() {}
      disconnect() {}
    } as unknown as typeof ResizeObserver;
  }
});

afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

describe("GridOwners page", () => {
  it("lists grid owners with settlement mode label and status", async () => {
    installFakeBackend([electrica, enel]);
    renderPage();

    expect(await screen.findByText("Electrica Furnizare")).toBeInTheDocument();
    expect(screen.getByText("Enel Energie")).toBeInTheDocument();
    expect(screen.getByText("Monetary")).toBeInTheDocument();
    expect(screen.getByText("Energy credit")).toBeInTheDocument();
    expect(screen.getByText("Enabled")).toBeInTheDocument();
    expect(screen.getByText("Disabled")).toBeInTheDocument();
  });

  it("shows an empty message when there are no grid owners", async () => {
    installFakeBackend([]);
    renderPage();

    expect(await screen.findByText("No grid owners found.")).toBeInTheDocument();
  });

  it("shows the server error when loading fails", async () => {
    installFakeBackend([], { failList: true });
    renderPage();

    expect(await screen.findByText("Backend is down")).toBeInTheDocument();
  });

  it("adds a grid owner: posts the normalized payload, closes the dialog and shows the new row", async () => {
    const backend = installFakeBackend([electrica]);
    renderPage();
    await screen.findByText("Electrica Furnizare");

    const dialog = await openAddDialog();
    expect(within(dialog).getByText("Add Grid Owner")).toBeInTheDocument();
    fill(dialog, /^Name/, "  Hidroelectrica  ");
    fill(dialog, /^Code/, "hidro-ro");
    fill(dialog, /^Country/, "RO");
    fill(dialog, /^Currency/, "ron");
    fill(dialog, /^Rate per kWh/, "0,65");
    fill(dialog, /^Acceptance rate/, "0.9");

    // Settlement mode select
    fireEvent.mouseDown(within(dialog).getByRole("combobox", { name: /settlement mode/i }));
    fireEvent.click(await screen.findByRole("option", { name: "Energy credit" }));

    fireEvent.click(within(dialog).getByRole("button", { name: "Add" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(await screen.findByText("Hidroelectrica")).toBeInTheDocument();

    expect(backend.writes()).toEqual([
      {
        method: "POST",
        url: appConfig.urls.providers,
        body: {
          name: "Hidroelectrica",
          code: "HIDRO-RO",
          country: "RO",
          currency: "RON",
          ratePerKwh: 0.65,
          acceptanceRate: 0.9,
          settlementMode: 0,
          apiBaseUrl: null,
          isEnabled: true,
        },
      },
    ]);
  });

  it("does not call the API when the form is invalid and shows field errors", async () => {
    const backend = installFakeBackend([]);
    renderPage();
    await screen.findByText("No grid owners found.");

    const dialog = await openAddDialog();
    fill(dialog, /^Code/, "BAD CODE");
    fill(dialog, /^Acceptance rate/, "2");
    fireEvent.click(within(dialog).getByRole("button", { name: "Add" }));

    expect(await within(dialog).findByText("Name is required.")).toBeInTheDocument();
    expect(within(dialog).getByText("Code may contain only letters, digits, '-' and '_'.")).toBeInTheDocument();
    expect(within(dialog).getByText("Acceptance rate must be between 0 and 1.")).toBeInTheDocument();
    expect(backend.writes()).toHaveLength(0);
  });

  it("keeps the dialog open and shows the message when the code already exists (409)", async () => {
    const backend = installFakeBackend([electrica]);
    renderPage();
    await screen.findByText("Electrica Furnizare");
    backend.failNext(json(409, { message: "A provider with code 'ELECTRICA' already exists." }));

    const dialog = await openAddDialog();
    fill(dialog, /^Name/, "Electrica again");
    fill(dialog, /^Code/, "electrica");
    fill(dialog, /^Country/, "RO");
    fill(dialog, /^Currency/, "RON");
    fill(dialog, /^Rate per kWh/, "0.8");
    fireEvent.click(within(dialog).getByRole("button", { name: "Add" }));

    expect(await within(dialog).findByText("A provider with code 'ELECTRICA' already exists.")).toBeInTheDocument();
    expect(screen.getByRole("dialog")).toBeInTheDocument();
  });

  it("shows server-side field errors (400) next to the matching field", async () => {
    const backend = installFakeBackend([]);
    renderPage();
    await screen.findByText("No grid owners found.");
    backend.failNext(json(400, [{ propertyName: "ApiBaseUrl", errorMessage: "API base URL must be an absolute http(s) URL." }]));

    const dialog = await openAddDialog();
    fill(dialog, /^Name/, "Enel");
    fill(dialog, /^Code/, "ENEL");
    fill(dialog, /^Country/, "RO");
    fill(dialog, /^Currency/, "RON");
    fill(dialog, /^Rate per kWh/, "0.7");
    fireEvent.click(within(dialog).getByRole("button", { name: "Add" }));

    expect(await within(dialog).findByText("API base URL must be an absolute http(s) URL.")).toBeInTheDocument();
    expect(within(dialog).getByText("Please correct the highlighted fields.")).toBeInTheDocument();
  });

  it("edits a grid owner: the dialog is pre-filled and saving PUTs to its id", async () => {
    const backend = installFakeBackend([electrica, enel]);
    renderPage();
    await screen.findByText("Electrica Furnizare");

    fireEvent.click(rowAction("Edit ELECTRICA"));
    const dialog = await screen.findByRole("dialog");

    expect(within(dialog).getByText("Edit Grid Owner: Electrica Furnizare")).toBeInTheDocument();
    expect(within(dialog).getByLabelText(/^Code/)).toHaveValue("ELECTRICA");
    expect(within(dialog).getByLabelText(/^Rate per kWh/)).toHaveValue("0.8");
    expect(within(dialog).getByLabelText(/^API base URL/)).toHaveValue("http://localhost:5090/providers");
    expect(within(dialog).getByLabelText("Enabled")).toBeChecked();

    fill(dialog, /^Name/, "Electrica SA");
    fireEvent.click(within(dialog).getByLabelText("Enabled"));
    fireEvent.click(within(dialog).getByRole("button", { name: "Save" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(await screen.findByText("Electrica SA")).toBeInTheDocument();

    const [write] = backend.writes();
    expect(write.method).toBe("PUT");
    expect(write.url).toBe(`${appConfig.urls.providers}/1`);
    expect(write.body).toMatchObject({ id: 1, name: "Electrica SA", code: "ELECTRICA", isEnabled: false });
  });

  it("cancelling the edit dialog sends nothing", async () => {
    const backend = installFakeBackend([electrica]);
    renderPage();
    await screen.findByText("Electrica Furnizare");

    fireEvent.click(rowAction("Edit ELECTRICA"));
    const dialog = await screen.findByRole("dialog");
    fill(dialog, /^Name/, "Changed but cancelled");
    fireEvent.click(within(dialog).getByRole("button", { name: "Cancel" }));

    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(screen.getByText("Electrica Furnizare")).toBeInTheDocument();
    expect(backend.writes()).toHaveLength(0);
  });

  it("deletes a grid owner after confirmation", async () => {
    const backend = installFakeBackend([electrica, enel]);
    renderPage();
    await screen.findByText("Enel Energie");

    fireEvent.click(rowAction("Delete ENEL"));
    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText(/Delete grid owner "Enel Energie" \(ENEL\)\?/)).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole("button", { name: "Delete" }));

    await waitFor(() => expect(screen.queryByText("Enel Energie")).not.toBeInTheDocument());
    expect(screen.getByText("Electrica Furnizare")).toBeInTheDocument();
    expect(backend.writes()).toEqual([{ method: "DELETE", url: `${appConfig.urls.providers}/2`, body: undefined }]);
  });

  it("shows why a grid owner in use cannot be deleted (409) and keeps the row", async () => {
    const backend = installFakeBackend([electrica]);
    renderPage();
    await screen.findByText("Electrica Furnizare");
    backend.failNext(json(409, {
      message: "Provider 'ELECTRICA' has provider accounts or settlements and cannot be deleted. Disable it instead.",
    }));

    fireEvent.click(rowAction("Delete ELECTRICA"));
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "Delete" }));

    expect(await within(dialog).findByText(/Disable it instead/)).toBeInTheDocument();
    fireEvent.click(within(dialog).getByRole("button", { name: "Cancel" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(screen.getByText("Electrica Furnizare")).toBeInTheDocument();
  });
});
