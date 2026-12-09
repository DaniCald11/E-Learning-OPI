import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { createHash } from "node:crypto";
import { readFile } from "node:fs/promises";
import { createRequire } from "node:module";
import { createServer } from "node:net";
import { basename, dirname, join, resolve } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";
import { setTimeout as wait } from "node:timers/promises";

const root = dirname(dirname(fileURLToPath(import.meta.url)));
const tools = createRequire(join(root, "frontend/package.json"));
const { chromium } = tools("playwright");
const { preview } = await import(pathToFileURL(tools.resolve("vite")));
const clone = resolve(process.argv[2]);
assert.equal(dirname(clone), join(root, ".data", "recovery"));
const read = (file) => readFile(join(clone, file), "utf8");
const database = (await read("database-name")).trim();
assert.match(database, /^EduLearning_Restore_[0-9a-f]{12}$/);
const config = JSON.parse((await read("development.json")).trim());
const sqlPort =
  (await read(".env")).match(/^MSSQL_PORT=(\d+)\s*$/m)?.[1] ?? "1433";
const probe = createServer();
await new Promise((ok) => probe.listen(0, "127.0.0.1", ok));
const apiPort = probe.address().port;
await new Promise((ok) => probe.close(ok));
const apiUrl = "http://127.0.0.1:" + apiPort;
const site = await preview({
  configFile: false,
  root: join(clone, "site"),
  build: { outDir: "." },
  preview: { host: "127.0.0.1", port: 0, proxy: { "/api": apiUrl } },
  logLevel: "silent",
});
const siteUrl = "http://127.0.0.1:" + site.httpServer.address().port;
const env = Object.fromEntries(
  Object.entries(process.env).filter(([key]) =>
    /^(path|systemroot|windir|temp|tmp|userprofile|localappdata|appdata|programfiles.*|dotnet_root)$/i.test(
      key,
    ),
  ),
);
const password = config.AppDatabasePassword.replaceAll('"', '""');
Object.assign(env, {
  ASPNETCORE_ENVIRONMENT: "Development",
  ASPNETCORE_URLS: apiUrl,
  App__PublicUrl: siteUrl,
  ConnectionStrings__DefaultConnection:
    "Server=127.0.0.1," +
    sqlPort +
    ";Database=" +
    database +
    ';User Id=EduLearningApp;Password="' +
    password +
    '";Encrypt=True;TrustServerCertificate=True',
  Media__Provider: "Local",
  Media__Path: join(clone, "media"),
  DataProtection__Path: join(clone, "keys"),
  Email__Provider: "Development",
  Email__OutboxPath: join(clone, "mail"),
});
const api = spawn("dotnet", ["EduLearning.API.dll"], {
  cwd: join(clone, "api"),
  env,
  windowsHide: true,
  stdio: "ignore",
});
let browser;
try {
  const folio = "3C1FB2DF64C7DA3F15631880";
  for (let i = 0; i < 90; i++) {
    if (api.exitCode !== null)
      throw Error("La API restaurada terminó antes de estar lista.");
    try {
      if ((await fetch(apiUrl + "/api/v1/certificates/verify/" + folio)).ok)
        break;
    } catch {}
    await wait(500);
  }
  browser = await chromium.launch({ channel: "msedge" });
  const page = await browser.newPage({ baseURL: siteUrl });
  await page.goto("/verificar-certificado/" + folio);
  await page.getByText("Documento vigente", { exact: true }).waitFor();
  await page
    .getByText("Demo · Seguimiento de prospectos", { exact: true })
    .waitFor();
  const req = page.request;
  const student = JSON.parse(
    (
      await readFile(join(root, ".data/demo-alameda/alumno.json"), "utf8")
    ).trim(),
  );
  const token = (await (await req.get("/api/v1/auth/csrf")).json()).token;
  assert.ok(
    (
      await req.post("/api/v1/auth/login", {
        data: student,
        headers: { "X-CSRF-TOKEN": token },
      })
    ).ok(),
  );
  await page.goto("/alumno/mis-formaciones");
  await page
    .getByRole("link", {
      name: "Demo · Seguimiento de prospectos",
      exact: true,
    })
    .first()
    .click();
  await page.getByText(/Mejor calificación: 80\/100/).waitFor();
  const hash = (bytes) => createHash("sha256").update(bytes).digest("hex");
  async function compareRestoredFile(url) {
    const id = new URL(url, siteUrl).pathname.match(
      /\/media\/([a-f0-9-]+)\/access$/i,
    )[1];
    const response = await req.get(url);
    assert.ok(response.ok());
    const bytes = await response.body();
    assert.equal(
      hash(bytes),
      hash(await readFile(join(clone, "media", id.replaceAll("-", "")))),
    );
    return bytes;
  }
  const video = page.locator("video");
  await video.waitFor();
  await compareRestoredFile(await video.getAttribute("src"));
  await video.evaluate(async (el) => {
    el.muted = true;
    await el.play();
  });
  await page.waitForFunction(
    () => document.querySelector("video")?.currentTime > 1,
  );
  const duration = await video.evaluate((el) => {
    el.pause();
    return el.duration;
  });
  assert.ok(duration > 1);
  await page.getByRole("button", { name: /Ficha práctica/ }).click();
  const link = page.getByRole("link", { name: /Abrir .*pdf/i });
  const pdf = await compareRestoredFile(await link.getAttribute("href"));
  assert.equal(pdf.subarray(0, 5).toString(), "%PDF-");
  const tab = page.waitForEvent("popup");
  await link.click();
  const popup = await tab;
  await popup.waitForLoadState("domcontentloaded");
  await popup.close();
  await page.goto("/alumno/documentos");
  const card = page.locator("article").filter({ hasText: folio });
  const download = page.waitForEvent("download");
  await card.getByRole("link", { name: "Descargar PDF" }).click();
  const artifact = await download;
  const bytes = await readFile(await artifact.path());
  assert.equal(
    hash(bytes),
    hash(
      await readFile(join(root, ".data/demo-alameda/diploma-seguimiento.pdf")),
    ),
  );
  console.log(
    JSON.stringify({
      database,
      environment: basename(clone),
      videoSeconds: duration,
      lessonPdfBytes: pdf.length,
      folio,
      diplomaMatchesOriginal: true,
    }),
  );
} finally {
  try {
    await browser?.close();
  } finally {
    api.kill();
    await site.close();
  }
}
