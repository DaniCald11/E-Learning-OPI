import { useState, type FormEvent } from "react";
import { Link } from "react-router-dom";
import { Alert, Button, CircularProgress } from "@mui/material";
import { useQuery } from "@tanstack/react-query";
import { api, errorMessage } from "../services/api";
import { AdminNav } from "./AdminCatalogPages";
import "./reports.css";

type Totals = { orders: number; gross: number; refunds: number; net: number };
type Sales = Totals & { months: (Totals & { year: number; month: number })[] };
type Course = {
  courseId: string;
  version: number;
  title: string;
  done: number;
  lessons: number;
  best: number | null;
  attempts: number;
  finished: boolean;
};
type Registration = {
  userId: string;
  versionId: string;
  fullName: string;
  email: string;
  title: string;
  version: number;
  finished: boolean | null;
  courses: Course[];
};
const money = new Intl.NumberFormat("es-MX", {
  style: "currency",
  currency: "MXN",
});
const monthName = new Intl.DateTimeFormat("es-MX", {
  month: "long",
  year: "numeric",
  timeZone: "UTC",
});

function SalesReport() {
  const [from, setFrom] = useState(""),
    [to, setTo] = useState("");
  const [period, setPeriod] = useState({ from: "", to: "" });
  const sales = useQuery({
    queryKey: ["sales-report", period],
    queryFn: async () =>
      (
        await api.get<Sales>("/admin/reports/overview", {
          params: {
            from: period.from || undefined,
            to: period.to || undefined,
          },
        })
      ).data,
  });
  return (
    <>
      <form
        className="report-filters"
        onSubmit={(e) => {
          e.preventDefault();
          setPeriod({ from, to });
        }}
      >
        <label>
          Desde
          <input
            type="date"
            value={from}
            max={to || undefined}
            onChange={(e) => setFrom(e.target.value)}
          />
        </label>
        <label>
          Hasta
          <input
            type="date"
            value={to}
            min={from || undefined}
            onChange={(e) => setTo(e.target.value)}
          />
        </label>
        <Button type="submit" variant="contained">
          Aplicar periodo
        </Button>
      </form>
      <p>
        Importes en MXN, agrupados por fecha del pago original (UTC). Los
        reembolsos y contracargos se descuentan de ese mismo periodo.
      </p>
      {sales.isPending ? (
        <CircularProgress />
      ) : sales.isError ? (
        <Alert severity="error">{errorMessage(sales.error)}</Alert>
      ) : (
        <>
          <dl className="report-totals">
            {[
              ["Órdenes cobradas", sales.data.orders],
              ["Ventas brutas", money.format(sales.data.gross)],
              ["Importe devuelto", money.format(sales.data.refunds)],
              ["Ventas netas", money.format(sales.data.net)],
            ].map(([label, value]) => (
              <div key={label}>
                <dt>{label}</dt>
                <dd>{value}</dd>
              </div>
            ))}
          </dl>
          {sales.data.months.length === 0 ? (
            <p>No hay cobros en este periodo.</p>
          ) : (
            <div className="report-table">
              <table>
                <caption>Ventas por mes</caption>
                <thead>
                  <tr>
                    {["Mes", "Órdenes", "Bruto", "Devuelto", "Neto"].map(
                      (x) => (
                        <th key={x} scope="col">
                          {x}
                        </th>
                      ),
                    )}
                  </tr>
                </thead>
                <tbody>
                  {sales.data.months.map((m) => (
                    <tr key={m.year + "-" + m.month}>
                      <th scope="row">
                        {monthName.format(Date.UTC(m.year, m.month - 1, 1))}
                      </th>
                      <td>{m.orders}</td>
                      <td>{money.format(m.gross)}</td>
                      <td>{money.format(m.refunds)}</td>
                      <td>{money.format(m.net)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </>
      )}
    </>
  );
}

function ProgressReport() {
  const [student, setStudent] = useState(""),
    [formation, setFormation] = useState("");
  const [filter, setFilter] = useState({ student: "", formation: "", page: 1 });
  const report = useQuery({
    queryKey: ["progress-report", filter],
    queryFn: async () =>
      (
        await api.get<{
          items: Registration[];
          total: number;
          pageSize: number;
        }>("/admin/reports/progress", { params: filter })
      ).data,
  });
  function apply(e: FormEvent) {
    e.preventDefault();
    setFilter({ student, formation, page: 1 });
  }
  return (
    <>
      <form className="report-filters" onSubmit={apply}>
        <label>
          Nombre o correo del alumno
          <input
            value={student}
            maxLength={256}
            onChange={(e) => setStudent(e.target.value)}
          />
        </label>
        <label>
          Formación
          <input
            value={formation}
            maxLength={200}
            onChange={(e) => setFormation(e.target.value)}
          />
        </label>
        <Button type="submit" variant="contained">
          Buscar
        </Button>
      </form>
      {report.isPending ? (
        <CircularProgress />
      ) : report.isError ? (
        <Alert severity="error">{errorMessage(report.error)}</Alert>
      ) : (
        <>
          <p>Inscripciones con acceso vigente: {report.data.total}</p>
          {report.data.items.length === 0 && (
            <p>No hay alumnos con esos filtros.</p>
          )}
          {report.data.items.map((r) => (
            <article key={r.userId + r.versionId}>
              <h2>{r.fullName}</h2>
              <p>{r.email}</p>
              <h3>
                {r.title} · Versión {r.version}
              </h3>
              <p>
                {r.finished === null
                  ? "Finalización del programa pendiente de definición"
                  : r.finished
                    ? "Formación completada"
                    : "Formación en curso"}
              </p>
              <div className="report-table">
                <table>
                  <thead>
                    <tr>
                      {[
                        "Curso",
                        "Lecciones obligatorias",
                        "Avance",
                        "Mejor nota",
                        "Intentos",
                      ].map((x) => (
                        <th key={x} scope="col">
                          {x}
                        </th>
                      ))}
                    </tr>
                  </thead>
                  <tbody>
                    {r.courses.map((c) => (
                      <tr key={c.courseId}>
                        <th scope="row">{c.title}</th>
                        <td>
                          {c.done} de {c.lessons}
                        </td>
                        <td>
                          {c.lessons
                            ? Math.floor((100 * c.done) / c.lessons)
                            : 0}
                          %
                        </td>
                        <td>{c.best === null ? "—" : c.best + "/100"}</td>
                        <td>{c.attempts}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </article>
          ))}
          {report.data.total > report.data.pageSize && (
            <div>
              <Button
                disabled={filter.page === 1}
                onClick={() => setFilter({ ...filter, page: filter.page - 1 })}
              >
                Anterior
              </Button>{" "}
              Página {filter.page}{" "}
              <Button
                disabled={
                  filter.page * report.data.pageSize >= report.data.total
                }
                onClick={() => setFilter({ ...filter, page: filter.page + 1 })}
              >
                Siguiente
              </Button>
            </div>
          )}
        </>
      )}
    </>
  );
}
export function AdminReportsPage({ progress = false }: { progress?: boolean }) {
  return (
    <section className="admin-page report-page">
      <AdminNav />
      <h1>{progress ? "Avance de alumnos" : "Reporte de ventas"}</h1>
      <nav aria-label="Reportes">
        <Link to="/admin/reportes/ventas">Ventas</Link>
        <Link to="/admin/progreso">Avance de alumnos</Link>
      </nav>
      {progress ? <ProgressReport /> : <SalesReport />}
    </section>
  );
}
