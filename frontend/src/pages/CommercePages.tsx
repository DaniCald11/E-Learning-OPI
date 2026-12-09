import { orderLabels as labels } from "../features/commerce/status";
import { Alert, Button, CircularProgress } from "@mui/material";
import { useMutation, useQuery } from "@tanstack/react-query";
import { Link, NavLink, useParams, useSearchParams } from "react-router-dom";
import { useState } from "react";
import { api, mutate, errorMessage } from "../services/api";
import { useSession } from "../features/auth/session";
import type { PublishedProduct } from "../features/catalog/types";

const links = [
  ["/alumno/compras", "Mis compras"],
  ["/alumno/mis-formaciones", "Mis formaciones"],
  ["/alumno/mis-cursos", "Mis cursos"],
  ["/alumno/documentos", "Mis diplomas y certificados"],
];

type ProductProgress = {
  courses: {
    courseId: string;
    title: string;
    canStart: boolean;
    completed: boolean;
    score: number | null;
  }[];
  finalAverage: number | null;
};

function FormationCard({ product }: { product: PublishedProduct }) {
  const progress = useQuery({
    queryKey: ["formation-progress", product.productVersionId],
    queryFn: async () =>
      (
        await api.get<ProductProgress>(
          "/student/products/" + product.id + "/progress",
          {
            params: { version: product.productVersionId },
          },
        )
      ).data,
  });
  return (
    <article>
      <h2>{product.title}</h2>
      {progress.isError && (
        <Alert severity="error">{errorMessage(progress.error)}</Alert>
      )}
      <ol>
        {product.courses.map((course) => {
          const state = progress.data?.courses.find(
            (c) => c.courseId === course.courseId,
          );
          return (
            <li key={course.courseId}>
              {state?.canStart ? (
                <Link
                  to={
                    "/alumno/cursos/" +
                    course.courseId +
                    "?version=" +
                    course.courseVersionId
                  }
                >
                  {course.title}
                </Link>
              ) : (
                course.title
              )}
              {state && !state.canStart && " · Completa el curso anterior"}
              {state?.completed && " · Completado"}
            </li>
          );
        })}
      </ol>
      {progress.data?.finalAverage != null && (
        <p>
          Promedio final: {progress.data.finalAverage.toLocaleString("es-MX")}
          /100
        </p>
      )}
    </article>
  );
}
type Purchase = {
  id: string;
  status: string;
  total: number;
  currency: string;
  items: { id: string; productTitleSnapshot: string }[];
};
type Course = { courseId: string; title: string; canStart: boolean };

export function PurchaseButton({
  productId,
  orderId,
}: {
  productId?: string;
  orderId?: string;
}) {
  const session = useSession();
  const { slug } = useParams();
  const [pendingOrder, setPendingOrder] = useState(orderId);
  const pay = useMutation({
    mutationFn: async () => {
      let id = pendingOrder;
      if (!id) {
        id = (await mutate("/orders", { productIds: [productId] })).data
          .id as string;
        setPendingOrder(id);
      }
      const { data } = await mutate("/payments/checkout", { orderId: id });
      window.location.assign(data.url);
    },
  });
  if (session.isPending)
    return <CircularProgress aria-label="Cargando sesión" />;
  if (!session.data)
    return (
      <Button
        component={Link}
        to={slug ? "/login?formacion=" + encodeURIComponent(slug) : "/login"}
      >
        Iniciar sesión para comprar
      </Button>
    );
  if (!session.data.roles.includes("Student")) return null;
  return (
    <>
      <Button
        variant="contained"
        disabled={pay.isPending}
        onClick={() => pay.mutate()}
      >
        {orderId ? "Continuar pago" : "Comprar con Mercado Pago"}
      </Button>
      {pay.isError && <Alert severity="error">{errorMessage(pay.error)}</Alert>}
    </>
  );
}

export function CommercePage({
  view,
}: {
  view: "orders" | "products" | "courses" | "result";
}) {
  const [page, setPage] = useState(1);
  const [params] = useSearchParams();
  const result = view === "result";
  const orderId = params.get("orden");
  const orders = useQuery({
    queryKey: ["orders", page, result ? orderId : null],
    enabled: view === "orders" || (result && !!orderId),
    queryFn: async () =>
      (
        await api.get<{ items: Purchase[]; total: number }>("/orders/mine", {
          params: {
            page,
            pageSize: 20,
            ...(result && orderId ? { orderId } : {}),
          },
        })
      ).data,
  });
  const products = useQuery({
    queryKey: ["acquired-products"],
    enabled: view === "products",
    queryFn: async () =>
      (await api.get<PublishedProduct[]>("/student/products")).data,
  });
  const courses = useQuery({
    queryKey: ["acquired-courses"],
    enabled: view === "courses",
    queryFn: async () => (await api.get<Course[]>("/student/courses")).data,
  });
  const query =
    view === "products" ? products : view === "courses" ? courses : orders;
  return (
    <section className="catalog-page student-panel">
      <nav aria-label="Área del alumno">
        {links.map(([to, label]) => (
          <Button key={to} component={NavLink} to={to}>
            {label}
          </Button>
        ))}
      </nav>
      <h1>
        {
          {
            orders: "Mis compras",
            products: "Mis formaciones",
            courses: "Mis cursos",
            result: "Resultado del pago",
          }[view]
        }
      </h1>
      {result && !orderId && (
        <p>Consulta Mis compras para revisar el estado de tu orden.</p>
      )}
      {query.isPending && (!result || orderId) && (
        <CircularProgress aria-label="Cargando" />
      )}
      {query.isError && (
        <Alert severity="error">{errorMessage(query.error)}</Alert>
      )}
      {(result || view === "orders") && orders.data && (
        <>
          {orders.data.items.length === 0 && (
            <p>
              {result ? "Orden no encontrada." : "Todavía no tienes compras."}
            </p>
          )}
          {orders.data.items
            .filter((o) => !result || o.id === orderId)
            .map((o) => (
              <article key={o.id}>
                <h2>{o.items.map((i) => i.productTitleSnapshot).join(", ")}</h2>
                <p>
                  {o.total.toLocaleString("es-MX", {
                    style: "currency",
                    currency: o.currency,
                  })}{" "}
                  {o.currency} · {labels[o.status]}
                </p>
                {o.status === "Pending" &&
                  (result ? (
                    <Button onClick={() => orders.refetch()}>
                      Actualizar estado
                    </Button>
                  ) : (
                    <PurchaseButton orderId={o.id} />
                  ))}
              </article>
            ))}
          {!result && (
            <>
              <Button disabled={page === 1} onClick={() => setPage(page - 1)}>
                Anterior
              </Button>
              <Button
                disabled={page * 20 >= orders.data.total}
                onClick={() => setPage(page + 1)}
              >
                Siguiente
              </Button>
            </>
          )}
        </>
      )}
      {view === "products" && products.data && (
        <>
          {!products.data.length && (
            <div className="learning-empty">
              <h2>Tu primera formación te espera</h2>
              <p>Explora los cursos y talleres disponibles en el catálogo.</p>
              <Button component={Link} to="/catalogo" variant="contained">
                Empieza a aprender
              </Button>
            </div>
          )}
          {products.data.map((p) => (
            <FormationCard key={p.productVersionId} product={p} />
          ))}{" "}
        </>
      )}
      {view === "courses" && courses.data && (
        <>
          {!courses.data.length && <p>Todavía no tienes cursos adquiridos.</p>}
          {courses.data.map((c) => (
            <article key={c.courseId}>
              <h2>{c.title}</h2>
              {c.canStart ? (
                <Button component={Link} to={"/alumno/cursos/" + c.courseId}>
                  Entrar al curso
                </Button>
              ) : (
                <p>Completa el curso anterior del taller para continuar.</p>
              )}
            </article>
          ))}
        </>
      )}
    </section>
  );
}
