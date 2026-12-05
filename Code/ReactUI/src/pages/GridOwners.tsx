import { useState } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { DataGrid, GridActionsCellItem } from "@mui/x-data-grid";
import type { GridColDef } from "@mui/x-data-grid";
import {
  Alert,
  Box,
  Button,
  Checkbox,
  Chip,
  Dialog,
  DialogActions,
  DialogContent,
  DialogContentText,
  DialogTitle,
  FormControlLabel,
  MenuItem,
  TextField,
} from "@mui/material";
import AddIcon from "@mui/icons-material/Add";
import DeleteIcon from "@mui/icons-material/Delete";
import EditIcon from "@mui/icons-material/Edit";
import { ApiError, createProvider, deleteProvider, getAllProviders, updateProvider } from "../api/providerApi";
import { SETTLEMENT_MODES, settlementModeLabel } from "../types/provider";
import type { Provider, ProviderPayload } from "../types/provider";
import {
  emptyProviderForm,
  toProviderForm,
  toProviderPayload,
  validateProviderForm,
} from "./providerForm";
import type { ProviderFormErrors, ProviderFormValues } from "./providerForm";

const PROVIDERS_QUERY_KEY = ["providers"];

function errorMessage(error: unknown, fallback: string): string {
  return error instanceof Error && error.message ? error.message : fallback;
}

// ---------------------------------------------------------------------------
// Add / Edit dialog
// ---------------------------------------------------------------------------

type ProviderFormDialogProps = {
  open: boolean;
  title: string;
  submitLabel: string;
  initialValues: ProviderFormValues;
  saving: boolean;
  serverError: ApiError | Error | null;
  onCancel: () => void;
  onSubmit: (payload: ProviderPayload) => void;
};

function ProviderFormDialog({
  open,
  title,
  submitLabel,
  initialValues,
  saving,
  serverError,
  onCancel,
  onSubmit,
}: ProviderFormDialogProps) {
  const [values, setValues] = useState<ProviderFormValues>(initialValues);
  const [errors, setErrors] = useState<ProviderFormErrors>({});

  // Field errors returned by the server (400) are shown next to the matching field.
  const serverFieldErrors = serverError instanceof ApiError ? serverError.fieldErrors : {};
  const fieldError = (field: keyof ProviderFormValues) => errors[field] ?? serverFieldErrors[field];

  const setField = <K extends keyof ProviderFormValues>(field: K, value: ProviderFormValues[K]) => {
    setValues(v => ({ ...v, [field]: value }));
    setErrors(e => ({ ...e, [field]: undefined }));
  };

  const handleSubmit = () => {
    const validation = validateProviderForm(values);
    setErrors(validation);
    if (Object.keys(validation).length === 0) onSubmit(toProviderPayload(values));
  };

  const textField = (field: Exclude<keyof ProviderFormValues, "settlementMode" | "isEnabled">, label: string, extra: object = {}) => (
    <TextField
      label={label}
      value={values[field]}
      onChange={e => setField(field, e.target.value)}
      error={!!fieldError(field)}
      helperText={fieldError(field)}
      fullWidth
      {...extra}
    />
  );

  return (
    <Dialog open={open} onClose={saving ? undefined : onCancel} maxWidth="sm" fullWidth>
      <DialogTitle>{title}</DialogTitle>
      <DialogContent>
        <Box sx={{ display: "flex", flexDirection: "column", gap: 2, mt: 1 }}>
          {serverError && <Alert severity="error">{serverError.message}</Alert>}
          {textField("name", "Name", { required: true, autoFocus: true })}
          {textField("code", "Code", { required: true, placeholder: "e.g. ELECTRICA" })}
          {textField("country", "Country", { required: true })}
          {textField("currency", "Currency", { required: true, placeholder: "e.g. RON" })}
          {textField("ratePerKwh", "Rate per kWh", { required: true, inputProps: { inputMode: "decimal" } })}
          {textField("acceptanceRate", "Acceptance rate (0 - 1)", { required: true, inputProps: { inputMode: "decimal" } })}
          <TextField
            select
            label="Settlement mode"
            value={values.settlementMode}
            onChange={e => setField("settlementMode", Number(e.target.value))}
            fullWidth
          >
            {SETTLEMENT_MODES.map(mode => (
              <MenuItem key={mode.value} value={mode.value}>{mode.label}</MenuItem>
            ))}
          </TextField>
          {textField("apiBaseUrl", "API base URL (optional)", { placeholder: "https://..." })}
          <FormControlLabel
            control={<Checkbox checked={values.isEnabled} onChange={e => setField("isEnabled", e.target.checked)} />}
            label="Enabled"
          />
        </Box>
      </DialogContent>
      <DialogActions>
        <Button onClick={onCancel} disabled={saving}>Cancel</Button>
        <Button onClick={handleSubmit} variant="contained" disabled={saving}>{submitLabel}</Button>
      </DialogActions>
    </Dialog>
  );
}

// ---------------------------------------------------------------------------
// Page
// ---------------------------------------------------------------------------

type FormState = { mode: "add" } | { mode: "edit"; provider: Provider } | null;

export default function GridOwners() {
  const queryClient = useQueryClient();
  const [formState, setFormState] = useState<FormState>(null);
  const [pendingDelete, setPendingDelete] = useState<Provider | null>(null);

  const { data: rows = [], isLoading, error } = useQuery({
    queryKey: PROVIDERS_QUERY_KEY,
    queryFn: getAllProviders,
  });

  const saveMutation = useMutation({
    mutationFn: (payload: ProviderPayload) =>
      formState?.mode === "edit" ? updateProvider(formState.provider.id, payload) : createProvider(payload),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: PROVIDERS_QUERY_KEY });
      setFormState(null);
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (id: number) => deleteProvider(id),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: PROVIDERS_QUERY_KEY });
      setPendingDelete(null);
    },
  });

  const openForm = (state: FormState) => {
    saveMutation.reset();
    setFormState(state);
  };

  const openDelete = (provider: Provider) => {
    deleteMutation.reset();
    setPendingDelete(provider);
  };

  const columns: GridColDef<Provider>[] = [
    { field: "id", headerName: "ID", width: 70 },
    { field: "name", headerName: "Name", flex: 1, minWidth: 180 },
    { field: "code", headerName: "Code", width: 140 },
    { field: "country", headerName: "Country", width: 110 },
    { field: "currency", headerName: "Currency", width: 100 },
    { field: "ratePerKwh", headerName: "Rate / kWh", type: "number", width: 110 },
    { field: "acceptanceRate", headerName: "Acceptance (0-1)", type: "number", width: 140 },
    {
      field: "settlementMode",
      headerName: "Settlement mode",
      width: 160,
      valueFormatter: (value: number) => settlementModeLabel(value),
    },
    { field: "apiBaseUrl", headerName: "API base URL", flex: 1, minWidth: 200 },
    {
      field: "isEnabled",
      headerName: "Status",
      width: 110,
      renderCell: params => (
        <Chip size="small" label={params.value ? "Enabled" : "Disabled"} color={params.value ? "success" : "default"} />
      ),
    },
    {
      field: "actions",
      type: "actions",
      width: 100,
      getActions: params => [
        <GridActionsCellItem
          key="edit"
          icon={<EditIcon />}
          label={`Edit ${params.row.code}`}
          onClick={() => openForm({ mode: "edit", provider: params.row })}
        />,
        <GridActionsCellItem
          key="delete"
          icon={<DeleteIcon />}
          label={`Delete ${params.row.code}`}
          onClick={() => openDelete(params.row)}
        />,
      ],
    },
  ];

  return (
    <Box sx={{ p: 3, width: "100%", maxWidth: "100%", boxSizing: "border-box", overflowX: "hidden" }}>
      <Box sx={{ display: "flex", justifyContent: "flex-end", mb: 1 }}>
        <Button startIcon={<AddIcon />} variant="contained" onClick={() => openForm({ mode: "add" })}>
          Add Grid Owner
        </Button>
      </Box>

      {error && <Alert severity="error" sx={{ mb: 1 }}>{errorMessage(error, "Failed to load grid owners")}</Alert>}

      <Box sx={{ width: "100%", maxWidth: "100%", overflowX: "auto" }}>
        <DataGrid
          autoHeight
          rows={rows}
          columns={columns}
          getRowId={row => row.id}
          loading={isLoading}
          disableRowSelectionOnClick
          // Short list: render every row/column (also makes the grid testable in jsdom).
          disableVirtualization
          sx={{ minWidth: 1200 }}
          slots={{
            noRowsOverlay: () => <Box sx={{ p: 2 }}>No grid owners found.</Box>,
          }}
        />
      </Box>

      {formState && (
        <ProviderFormDialog
          open
          // Remount per provider so the form starts from that provider's values.
          key={formState.mode === "edit" ? `edit-${formState.provider.id}` : "add"}
          title={formState.mode === "edit" ? `Edit Grid Owner: ${formState.provider.name}` : "Add Grid Owner"}
          submitLabel={formState.mode === "edit" ? "Save" : "Add"}
          initialValues={formState.mode === "edit" ? toProviderForm(formState.provider) : emptyProviderForm}
          saving={saveMutation.isPending}
          serverError={saveMutation.error}
          onCancel={() => setFormState(null)}
          onSubmit={payload => saveMutation.mutate(payload)}
        />
      )}

      <Dialog open={!!pendingDelete} onClose={deleteMutation.isPending ? undefined : () => setPendingDelete(null)} maxWidth="xs" fullWidth>
        <DialogTitle>Delete Grid Owner</DialogTitle>
        <DialogContent>
          {deleteMutation.error && (
            <Alert severity="error" sx={{ mb: 2 }}>{errorMessage(deleteMutation.error, "Failed to delete grid owner")}</Alert>
          )}
          <DialogContentText>
            Delete grid owner "{pendingDelete?.name}" ({pendingDelete?.code})? This cannot be undone.
          </DialogContentText>
        </DialogContent>
        <DialogActions>
          <Button onClick={() => setPendingDelete(null)} disabled={deleteMutation.isPending}>Cancel</Button>
          <Button
            color="error"
            variant="contained"
            onClick={() => pendingDelete && deleteMutation.mutate(pendingDelete.id)}
            disabled={deleteMutation.isPending}
          >
            Delete
          </Button>
        </DialogActions>
      </Dialog>
    </Box>
  );
}
