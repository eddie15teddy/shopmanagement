import {
  Dialog,
  DialogContent,
  DialogTitle,
  FormControlLabel,
  Stack,
  Switch,
  TextField,
} from "@mui/material";
import type { WorkOrder, UpdateInvoiceDataRequest } from "../types";
import { makeRequest } from "../apiClient";
import { useEffect, useState } from "react";
import ActionButtons from "./ActionButtons";
import { DatePicker, LocalizationProvider } from "@mui/x-date-pickers";
import { AdapterDayjs } from "@mui/x-date-pickers/AdapterDayjs";
import dayjs from "dayjs";
import { useStore } from "../store";

interface props {
  workOrder: WorkOrder;
  isOpen: boolean;
  onClose: () => void;
}

interface form {
  invoiceDate: dayjs.Dayjs;
  invoiceNotes: string;
  estimate: boolean;
}

const formSx = {
  display: "flex",
  flexDirection: "column",
  gap: "1rem",
};

export default function PrintModal({ workOrder, isOpen, onClose }: props) {
  const updateWorkOrderInStore = useStore((state) => state.updateWorkOrder);

  const [printButtonLoading, setPrintButtonLoading] = useState(false);
  const path = "/work_orders/" + workOrder.workOrderId + "/invoice";

  function getInitialInvoiceData(): form {
    return {
      invoiceDate: workOrder.invoiceDate
        ? dayjs(workOrder.invoiceDate)
        : dayjs().startOf("day"),
      invoiceNotes: workOrder.invoiceNotes,
      estimate: false,
    };
  }
  const [formData, setFormData] = useState(getInitialInvoiceData);
  useEffect(() => {
    if (!isOpen) return;

    function resetInvoiceData() {
      setFormData(getInitialInvoiceData());
    }

    resetInvoiceData();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [isOpen]);

  async function downloadInvoice() {
    const url = path + "?estimate=" + formData.estimate;
    const blob = await makeRequest<Blob>("GET", url, undefined, "blob");

    if (blob === null) return null;

    const pdfUrl = URL.createObjectURL(blob);
    window.open(pdfUrl, "_blank");
  }

  async function updateInvoiceData() {
    const body: UpdateInvoiceDataRequest = {
      invoiceDate: formData.invoiceDate.format("YYYY-MM-DD"),
      invoiceNotes: formData.invoiceNotes,
    };

    const newWorkOrder = await makeRequest<WorkOrder>(
      "PUT",
      path,
      body,
      "json",
    );
    if (!newWorkOrder) return false;

    updateWorkOrderInStore(newWorkOrder);

    return true;
  }

  async function handlePrintButtonClick() {
    setPrintButtonLoading(true);

    if (await updateInvoiceData()) {
      await downloadInvoice();
    }

    setPrintButtonLoading(false);

    onClose();
  }

  function updateField<K extends keyof form>(fieldName: K, value: form[K]) {
    setFormData((prev) => ({
      ...prev,
      [fieldName]: value,
    }));
  }

  return (
    <Dialog open={isOpen} fullWidth>
      <DialogTitle>Print {formData.estimate ? "Estimate" : "Invoice"}</DialogTitle>
      <DialogContent>
        <Stack sx={formSx}>
          <FormControlLabel
            label="Estimate"
            control={
              <Switch
                onChange={(e) => updateField("estimate", e.target.checked)}
              />
            }
          />

          <LocalizationProvider dateAdapter={AdapterDayjs}>
            <DatePicker
              label="Date"
              value={formData.invoiceDate}
              onChange={(date) => updateField("invoiceDate", dayjs(date))}
            />
          </LocalizationProvider>

          <TextField
            variant="filled"
            label="Notes"
            multiline
            minRows={3}
            maxRows={6}
            value={formData.invoiceNotes}
            onChange={(e) => updateField("invoiceNotes", e.target.value)}
          ></TextField>

          <ActionButtons
            positiveText="Print"
            negativeText="Cancel"
            onPositiveClick={handlePrintButtonClick}
            onNegativeClick={onClose}
            positiveLoading={printButtonLoading}
          />
        </Stack>
      </DialogContent>
    </Dialog>
  );
}
