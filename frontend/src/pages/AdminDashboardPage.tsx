import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { Alert, CircularProgress } from "@mui/material";
import { api, errorMessage } from "../services/api";
import "./reports.css";
import { Link as RouterLink } from "react-router-dom";
import { Icon } from "../components/Icon";
type Overview = {
  newStudents: number;
  activeStudents: number;
  documentsIssued: number;
  orders: number;
  net: number;
};

function DashboardMetrics() {
  const [period, setPeriod] = useState("month");
  const now = new Date();
  const month = now.getUTCMonth() - (period === "previous" ? 1 : 0);
  const date = (monthOffset: number, day: number) =>
    new Date(Date.UTC(now.getUTCFullYear(), month + monthOffset, day))
      .toISOString()
      .slice(0, 10);
  const params = period === "all" ? {} : { from: date(0, 1), to: date(1, 0) };
  const metrics = useQuery({
    queryKey: ["admin-dashboard", params],
    queryFn: async () =>
      (await api.get<Overview>("/admin/reports/overview", { params })).data,
  });
  const data = metrics.data;
  return (
    <section aria-labelledby="activity-heading">
      <h2 id="activity-heading">Actividad de la plataforma</h2>
      <label>
        Periodo (UTC){" "}
        <select value={period} onChange={(e) => setPeriod(e.target.value)}>
          <option value="month">Este mes</option>
          <option value="previous">Mes anterior</option>
          <option value="all">Todo el historial</option>
        </select>
      </label>
      {metrics.isError ? (
        <Alert severity="error">{errorMessage(metrics.error)}</Alert>
      ) : !data ? (
        <CircularProgress aria-label="Cargando indicadores" />
      ) : (
        <dl className="report-totals">
          <div>
            <dt>Alumnos registrados</dt>
            <dd>{data.newStudents}</dd>
          </div>
          <div>
            <dt>Alumnos con actividad académica</dt>
            <dd>{data.activeStudents}</dd>
          </div>
          <div>
            <dt>Órdenes cobradas</dt>
            <dd>{data.orders}</dd>
          </div>
          <div>
            <dt>Ventas netas (MXN)</dt>
            <dd>
              {data.net.toLocaleString("es-MX", {
                style: "currency",
                currency: "MXN",
              })}
            </dd>
          </div>
          <div>
            <dt>Diplomas y certificados emitidos</dt>
            <dd>{data.documentsIssued}</dd>
          </div>
        </dl>
      )}
      <p>
        La actividad académica cuenta una vez a cada alumno que completó un
        recurso o envió un cuestionario en el periodo.
      </p>
    </section>
  );
}
export function AdminDashboardPage() {
  const steps = [
    {
      to: "/admin/reportes/ventas",
      icon: "book" as const,
      title: "Reportes",
      text: "Consulta ventas por periodo y avance de los alumnos.",
    },
    {
      to: "/admin/documentos",
      icon: "book" as const,
      title: "Documentos académicos",
      text: "Configura plantillas y consulta los diplomas y certificados emitidos.",
    },
    {
      to: "/admin/biblioteca",
      icon: "folder" as const,
      title: "Biblioteca",
      text: "Carga y organiza videos, documentos y portadas en carpetas.",
    },
    {
      to: "/admin/cursos",
      icon: "book" as const,
      title: "Cursos",
      text: "Prepara temas, módulos, lecciones y cuestionarios con tus materiales.",
    },
    {
      to: "/admin/formaciones",
      icon: "building" as const,
      title: "Formaciones y talleres",
      text: "Selecciona cursos, define el precio y publica tu oferta en el catálogo.",
    },
    {
      to: "/admin/ventas",
      icon: "book" as const,
      title: "Ventas",
      text: "Consulta pedidos, transacciones y reembolsos.",
    },
  ];
  return (
    <section className="admin-page">
      <h1>Panel administrativo</h1>
      <DashboardMetrics />
      <nav
        className="management-links"
        aria-label="Herramientas administrativas"
      >
        {steps.map((step) => (
          <RouterLink to={step.to} key={step.to}>
            <Icon name={step.icon} size={24} />
            <div>
              <h2>{step.title}</h2>
              <p>{step.text}</p>
            </div>
            <Icon name="diagonal" size={18} />
          </RouterLink>
        ))}
      </nav>
    </section>
  );
}
