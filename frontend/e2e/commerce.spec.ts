import { expect, test } from "@playwright/test";

test("checkout redirige al sandbox y el retorno muestra el estado del servidor", async ({
  page,
}) => {
  const orderId = "d712a6ed-a838-4272-ab02-95ed730a00ea";
  let paid = false;
  const product = {
    id: "p1",
    productVersionId: "v1",
    title: "Taller de prueba",
    slug: "taller",
    category: "Formación",
    type: "Workshop",
    description: "Descripción",
    summary: "Descripción",
    price: 1200,
    currency: "MXN",
    courses: [{ courseId: "c1", title: "Introducción", outline: [] }],
  };
  await page.route("**/api/v1/**", async (route) => {
    const path = new URL(route.request().url()).pathname;
    const responses: Record<string, unknown> = {
      "/api/v1/users/me": {
        id: "student",
        fullName: "Alumna",
        roles: ["Student"],
      },
      "/api/v1/products/taller": product,
      "/api/v1/auth/csrf": { token: "fixture" },
      "/api/v1/orders": { id: orderId },
      "/api/v1/payments/checkout": {
        url: "https://sandbox.mercadopago.com.mx/checkout/test",
      },
      "/api/v1/orders/mine": {
        total: 1,
        items: [
          {
            id: orderId,
            status: paid ? "Paid" : "Pending",
            total: 1200,
            currency: "MXN",
            items: [{ id: "1", productTitleSnapshot: product.title }],
          },
        ],
      },
      "/api/v1/student/products/p1/progress": {
        courses: [{ courseId: "c1", canStart: true, completed: false }],
        finalAverage: null,
      },
      "/api/v1/student/products": paid ? [product] : [],
      "/api/v1/student/courses": paid
        ? [{ courseId: "c1", title: "Introducción", canStart: true }]
        : [],
    };
    if (!(path in responses)) return route.fulfill({ status: 404 });
    if (path === "/api/v1/orders")
      expect(route.request().postDataJSON()).toEqual({ productIds: ["p1"] });
    if (path === "/api/v1/payments/checkout")
      expect(route.request().postDataJSON()).toEqual({ orderId });
    await route.fulfill({ json: responses[path] });
  });
  await page.route("https://sandbox.mercadopago.com.mx/**", (route) =>
    route.fulfill({ body: "Checkout de prueba" }),
  );
  await page.goto("/formacion/taller");
  await page.getByRole("button", { name: "Comprar con Mercado Pago" }).click();
  await expect(page).toHaveURL(
    "https://sandbox.mercadopago.com.mx/checkout/test",
  );
  await page.goto("/checkout/resultado?orden=" + orderId + "&status=approved");
  await expect(page.getByText(/MXN · Pendiente/)).toBeVisible();
  paid = true;
  await page.getByRole("button", { name: "Actualizar estado" }).click();
  await expect(page.getByText(/MXN · Pagada/)).toBeVisible();
  await page.getByRole("link", { name: "Mis formaciones" }).click();
  await expect(
    page.getByRole("heading", { name: product.title }),
  ).toBeVisible();
  await page.getByRole("link", { name: "Mis cursos" }).click();
  await expect(
    page.getByRole("link", { name: "Entrar al curso" }),
  ).toBeVisible();
});
