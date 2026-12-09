import { useState, type FormEvent } from "react";
import { useQuery } from "@tanstack/react-query";
import { Alert, Button, CircularProgress, TextField } from "@mui/material";
import { Link, useNavigate, useParams } from "react-router-dom";
import { api, mutate, errorMessage } from "../services/api";

type Document = {
  id: string;
  code: string;
  title: string;
  kind: string;
  issuedAtUtc: string;
  revoked: boolean;
};
type PublicRecord = Pick<Document, "title" | "issuedAtUtc" | "revoked"> & {
  recipient: string;
};
type Template = {
  isActive: boolean;
  paper: string;
  ink: string;
  id: string;
  kind: string;
  issuer: string;
  heading: string;
  accent: string;
  note: string;
  version: number;
  logoId: string | null;
  signatureId: string | null;
};
type Asset = { id: string; originalFileName: string; contentType: string };
type AdminRecord = Document & {
  recipient: string;
  revokedAtUtc: string | null;
  revocationReason: string | null;
};
const date = (value: string) =>
  new Date(value.slice(0, 10) + "T12:00:00Z").toLocaleDateString("es-MX", {
    dateStyle: "long",
    timeZone: "UTC",
  });

function useList<T>(path: string) {
  return useQuery({
    queryKey: [path],
    queryFn: async () => (await api.get<T[]>(path)).data,
  });
}

export function StudentDocuments() {
  const list = useList<Document>("/student/documents");
  return (
    <section className="catalog-page student-panel">
      <Link to="/alumno/mis-formaciones">← Mis formaciones</Link>
      <h1>Mis diplomas y certificados</h1>
      {list.isPending ? (
        <CircularProgress />
      ) : list.isError ? (
        <Alert severity="error">{errorMessage(list.error)}</Alert>
      ) : list.data.length === 0 ? (
        <p>Aquí encontrarás tus documentos al completar una formación.</p>
      ) : (
        list.data.map((d) => (
          <article key={d.id}>
            <p>
              {d.kind === "WorkshopCertificate"
                ? "Certificado de taller"
                : "Diploma de finalización"}
            </p>
            <h2>{d.title}</h2>
            <p>
              {date(d.issuedAtUtc)} · {d.revoked ? "Revocado" : "Vigente"}
            </p>
            <p>
              Folio <code>{d.code}</code>
            </p>
            {!d.revoked && (
              <Button
                component="a"
                variant="contained"
                href={"/api/v1/student/documents/" + d.id + "/download"}
              >
                Descargar PDF
              </Button>
            )}
            <Button component={Link} to={"/verificar-certificado/" + d.code}>
              Verificar folio
            </Button>
          </article>
        ))
      )}
    </section>
  );
}

export function Verification() {
  const { code } = useParams();
  const [input, setInput] = useState(code ?? "");
  const navigate = useNavigate();
  const result = useQuery({
    queryKey: ["verification", code],
    enabled: !!code,
    retry: false,
    queryFn: async () => {
      const r = await api.get<PublicRecord>(
        "/certificates/verify/" + encodeURIComponent(code!),
        { validateStatus: (s) => s === 200 || s === 404 },
      );
      return r.status === 404 ? null : r.data;
    },
  });
  return (
    <section className="catalog-page student-panel">
      <h1>Verificar documento</h1>
      <form
        onSubmit={(e) => {
          e.preventDefault();
          navigate(
            "/verificar-certificado/" +
              encodeURIComponent(input.trim().toUpperCase()),
          );
        }}
      >
        <TextField
          label="Folio"
          value={input}
          required
          onChange={(e) => setInput(e.target.value)}
        />
        <Button type="submit">Verificar</Button>
      </form>
      {code &&
        (result.isPending ? (
          <CircularProgress />
        ) : result.isError ? (
          <Alert severity="error">{errorMessage(result.error)}</Alert>
        ) : result.data ? (
          <article>
            <Alert severity={result.data.revoked ? "warning" : "success"}>
              {result.data.revoked ? "Documento revocado" : "Documento vigente"}
            </Alert>
            <h2>{result.data.title}</h2>
            <p>Titular: {result.data.recipient}</p>
            <p>Emitido el {date(result.data.issuedAtUtc)}</p>
          </article>
        ) : (
          <Alert severity="info">
            No encontramos un documento con ese folio.
          </Alert>
        ))}
    </section>
  );
}

function EditTemplate({
  initial,
  assets,
  refresh,
}: {
  initial: Template;
  assets: Asset[];
  refresh: () => void;
}) {
  const [draft, setDraft] = useState(initial),
    [message, setMessage] = useState(""),
    [error, setError] = useState(""),
    [busy, setBusy] = useState(false);
  async function save(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    try {
      const r = await mutate(
        "/admin/document-templates/" + draft.id,
        draft,
        "put",
      );
      setDraft(r.data);
      setMessage("Plantilla guardada.");
      setError("");
      refresh();
    } catch (e) {
      setError(errorMessage(e));
    } finally {
      setBusy(false);
    }
  }
  return (
    <form onSubmit={save}>
      <h3>
        {initial.kind === "WorkshopCertificate"
          ? "Certificado de taller"
          : "Diploma de curso"}
      </h3>
      {(
        [
          ["issuer", "Emisor", 100],
          ["heading", "Título", 80],
          ["note", "Texto adicional", 180],
        ] as const
      ).map(([key, label, max]) => (
        <TextField
          key={key}
          label={label}
          required={key !== "note"}
          value={draft[key]}
          slotProps={{ htmlInput: { maxLength: max } }}
          onChange={(e) => setDraft({ ...draft, [key]: e.target.value })}
        />
      ))}
      {(
        [
          ["accent", "Acento"],
          ["ink", "Texto"],
          ["paper", "Fondo"],
        ] as const
      ).map(([key, label]) => (
        <label key={key}>
          {label}{" "}
          <input
            type="color"
            value={draft[key]}
            onChange={(e) => setDraft({ ...draft, [key]: e.target.value })}
          />
        </label>
      ))}
      {(["logoId", "signatureId"] as const).map((key) => (
        <label key={key}>
          {key === "logoId" ? "Logo" : "Firma"}{" "}
          <select
            value={draft[key] ?? ""}
            onChange={(e) =>
              setDraft({ ...draft, [key]: e.target.value || null })
            }
          >
            <option value="">Sin imagen</option>
            {assets.map((a) => (
              <option key={a.id} value={a.id}>
                {a.originalFileName}
              </option>
            ))}
          </select>
        </label>
      ))}
      <Button
        type="submit"
        disabled={busy || JSON.stringify(initial) === JSON.stringify(draft)}
      >
        Guardar plantilla
      </Button>
      <Button
        type="button"
        disabled={busy}
        onClick={async () => {
          const heading = window.prompt(
            "Título de la nueva plantilla activa",
            initial.heading,
          );
          if (!heading?.trim()) return;
          setBusy(true);
          try {
            await mutate("/admin/document-templates", {
              sourceId: initial.id,
              version: initial.version,
              heading,
            });
            refresh();
          } catch (e) {
            setError(errorMessage(e));
          } finally {
            setBusy(false);
          }
        }}
      >
        Crear plantilla a partir de esta
      </Button>
      <a
        href={"/api/v1/admin/document-templates/" + initial.id + "/preview"}
        target="_blank"
        rel="noreferrer"
      >
        Vista previa guardada
      </a>
      {error ? (
        <Alert severity="error">{error}</Alert>
      ) : (
        message && <p role="status">{message}</p>
      )}
    </form>
  );
}

export function AdminDocuments() {
  const templates = useList<Template>("/admin/document-templates"),
    files = useList<Asset>("/admin/media"),
    list = useList<AdminRecord>("/admin/issued-documents");
  const [selected, setSelected] = useState(""),
    [reason, setReason] = useState(""),
    [error, setError] = useState("");
  async function revoke(e: FormEvent) {
    e.preventDefault();
    try {
      await mutate("/admin/issued-documents/" + selected + "/revoke", {
        reasonText: reason,
      });
      setSelected("");
      setReason("");
      setError("");
      await list.refetch();
    } catch (e) {
      setError(errorMessage(e));
    }
  }
  return (
    <section className="admin-page academic-admin">
      <h1>Documentos académicos</h1>
      <h2>Plantillas</h2>
      {[templates.error, files.error, list.error]
        .filter(Boolean)
        .map((e, i) => (
          <Alert key={i} severity="error">
            {errorMessage(e)}
          </Alert>
        ))}
      {templates.data
        ?.filter((t) => t.isActive)
        .map((t) => (
          <EditTemplate
            key={t.id}
            initial={t}
            assets={
              files.data?.filter((a) =>
                ["image/png", "image/jpeg"].includes(a.contentType),
              ) ?? []
            }
            refresh={() => void templates.refetch()}
          />
        ))}
      <h2>Documentos emitidos</h2>
      {list.data?.length === 0 && <p>Aún no hay documentos emitidos.</p>}
      {list.data?.map((d) => (
        <article key={d.id}>
          <h3>{d.title}</h3>
          <p>
            {d.recipient} · {date(d.issuedAtUtc)}
          </p>
          <Link to={"/verificar-certificado/" + d.code}>{d.code}</Link>
          {d.revokedAtUtc ? (
            <p>Revocado · {d.revocationReason}</p>
          ) : selected !== d.id ? (
            <Button
              onClick={() => {
                setSelected(d.id);
                setReason("");
              }}
            >
              Revocar
            </Button>
          ) : (
            <form onSubmit={revoke}>
              <TextField
                label="Motivo de revocación"
                required
                value={reason}
                onChange={(e) => setReason(e.target.value)}
              />
              <Button type="submit" color="error">
                Confirmar revocación
              </Button>
              <Button onClick={() => setSelected("")}>Cancelar</Button>
            </form>
          )}
        </article>
      ))}
      {error && <Alert severity="error">{error}</Alert>}
    </section>
  );
}
