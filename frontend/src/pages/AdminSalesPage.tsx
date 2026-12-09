import { Link } from "react-router-dom";
import { AdminNav } from "./AdminCatalogPages";
import { useState } from "react";
import { Alert, Button, CircularProgress } from "@mui/material";
import { useQuery } from "@tanstack/react-query";
import { api, mutate, errorMessage } from "../services/api";
import { orderLabels } from "../features/commerce/status";

type Order = {
  buyerEmail: string;
  id: string;
  status: string;
  total: number;
  currency: string;
  items: { id: string; productTitleSnapshot: string }[];
};
type Payment = {
  providerPaymentId: string;
  status: string;
  amount: number;
  refunded: number;
  currency: string;
};

export function AdminSalesPage() {
  const [status, setStatus] = useState("");
  const [page, setPage] = useState(1);
  const [reason, setReason] = useState("");
  const [line, setLine] = useState("");
  const [feedback, setFeedback] = useState("");
  const [saving, setSaving] = useState(false);
  const [selected, setSelected] = useState("");
  const [paymentPage, setPaymentPage] = useState(1);
  const orders = useQuery({
    queryKey: ["admin-orders", status, page],
    queryFn: async () =>
      (
        await api.get<{ items: Order[]; total: number }>("/admin/orders", {
          params: { page, status: status || undefined },
        })
      ).data,
  });
  const payments = useQuery({
    queryKey: ["admin-payments", selected, paymentPage],
    enabled: !!selected,
    queryFn: async () =>
      (
        await api.get<{ items: Payment[]; total: number }>("/admin/payments", {
          params: { orderId: selected, page: paymentPage },
        })
      ).data,
  });
  return (
    <section className="admin-page sales-panel">
      <AdminNav />
      <h1>Ventas</h1><Link to="/admin/reportes/ventas">Ver reporte de ventas</Link>
      <label>
        Estado del pedido{" "}
        <select
          value={status}
          onChange={(e) => {
            setStatus(e.target.value);
            setPage(1);
            setSelected("");
          }}
        >
          <option value="">Todos</option>
          {Object.entries(orderLabels).map(([k, v]) => (
            <option key={k} value={k}>
              {v}
            </option>
          ))}
        </select>
      </label>
      {orders.isPending && <CircularProgress aria-label="Cargando pedidos" />}
      {orders.isError && (
        <Alert severity="error">{errorMessage(orders.error)}</Alert>
      )}
      {orders.data && (
        <>
          {!orders.data.total && <p>No hay pedidos con ese estado.</p>}
          {orders.data.items.map((o) => (
            <article key={o.id}>
              <h2>{o.items.map((i) => i.productTitleSnapshot).join(", ")}</h2>
              <p>
                {o.buyerEmail} · {orderLabels[o.status]} · {o.total}{" "}
                {o.currency}
              </p>
              <Button
                onClick={() => {
                  setSelected(o.id);
                  setPaymentPage(1);
                  setReason("");
                  setLine("");
                  setFeedback("");
                }}
              >
                Ver transacciones
              </Button>
            </article>
          ))}
          <Button
            disabled={page === 1}
            onClick={() => {
              setSelected("");
              setPage(page - 1);
            }}
          >
            Anterior
          </Button>
          <Button
            disabled={page * 20 >= orders.data.total}
            onClick={() => {
              setSelected("");
              setPage(page + 1);
            }}
          >
            Siguiente
          </Button>
        </>
      )}
      {selected &&
        orders.data?.items
          .filter(
            (o) =>
              o.id === selected &&
              ["Paid", "PartiallyRefunded"].includes(o.status),
          )
          .map((o) => (
            <form
              key={o.id}
              onSubmit={async (e) => {
                e.preventDefault();
                setSaving(true);
                try {
                  await mutate("/admin/order-items/" + line + "/revoke", {
                    reason,
                  });
                  setFeedback("Acceso revocado.");
                  setReason("");
                  setLine("");
                } catch (err) {
                  setFeedback(errorMessage(err));
                } finally {
                  setSaving(false);
                }
              }}
            >
              <h2>Revocar acceso de una compra</h2>
              <label>
                Partida{" "}
                <select
                  required
                  value={line}
                  onChange={(e) => setLine(e.target.value)}
                >
                  <option value="">Selecciona la formación</option>
                  {o.items.map((i) => (
                    <option key={i.id} value={i.id}>
                      {i.productTitleSnapshot}
                    </option>
                  ))}
                </select>
              </label>
              <label>
                Motivo{" "}
                <input
                  required
                  maxLength={500}
                  value={reason}
                  onChange={(e) => setReason(e.target.value)}
                />
              </label>
              <Button
                type="submit"
                disabled={saving || !line || !reason.trim()}
              >
                Revocar acceso
              </Button>
              <p role="status">{feedback}</p>
            </form>
          ))}
      {selected && (
        <section>
          <h2>
            Transacciones de{" "}
            {orders.data?.items.find((o) => o.id === selected)?.buyerEmail}
          </h2>
          {payments.isPending && <CircularProgress />}
          {payments.isError && (
            <Alert severity="error">{errorMessage(payments.error)}</Alert>
          )}
          {payments.data && (
            <>
              {!payments.data.total && <p>Sin pagos registrados.</p>}
              {payments.data.items.map((p) => (
                <p key={p.providerPaymentId}>
                  {p.status} · {p.amount} {p.currency} · Reembolsado{" "}
                  {p.refunded} {p.currency}
                </p>
              ))}
              {payments.data.total > 20 && (
                <>
                  <Button
                    disabled={paymentPage === 1}
                    onClick={() => setPaymentPage(paymentPage - 1)}
                  >
                    Anterior
                  </Button>
                  <Button
                    disabled={paymentPage * 20 >= payments.data.total}
                    onClick={() => setPaymentPage(paymentPage + 1)}
                  >
                    Siguiente
                  </Button>
                </>
              )}
            </>
          )}
        </section>
      )}
    </section>
  );
}
