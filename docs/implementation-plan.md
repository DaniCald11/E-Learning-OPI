# Plan de implementación por fases

Fases 0, 1 y 2 autorizadas; fases 0 y 1 cerradas. Cada fase se entrega con evidencia y revisión; la siguiente
requiere autorización expresa del usuario.

| Fase | Entregables | Criterio de salida |
|---|---|---|
| 0 Preparación | Análisis completo, ADRs, convenciones, CI, Compose y guía local | Configuración validada y SQL probado; pendientes y limitaciones explícitos |
| 1 Fundamentos | Solución por capas, React+TS, EF/Identity, migraciones, registro/login, roles, un administrador seguro | Build, lint, tests de auth/CSRF/autorización y restricciones del administrador |
| 2 Catálogo y contenido | Productos/cursos/jerarquía, publicación versionada, CRUD admin, cuestionarios, biblioteca privada | Reutilizar cursos sin duplicar; snapshot inmutable; publicación inválida rechazada |
| 3 Comercio | Mercado Pago sandbox, órdenes/items, webhook, entitlements, grants, matrículas, reembolsos | Duplicados/concurrencia/fuera de orden no duplican acceso; reembolso conserva otros grants |
| 4 Aprendizaje | Reproductor, documentos, progreso compartido, intentos, calificación y recorrido secuencial | 79 bloquea, 80 aprueba, mejor nota no baja, videos incompletos bloquean, seek permitido |
| 5 Documentos | Plantillas, PDF, folios, snapshots, verificación y revocación auditada | Taller emite un certificado, diploma solo por compra individual; emisión concurrente idempotente |
| 6 Operación | Métricas reales, correos, seguridad, accesibilidad, rendimiento, backup/restauración, despliegue | Flujos críticos E2E, restauración y despliegue reproducibles |

Correcciones al plan heredado: los cuestionarios se administran en Fase 2 y se
califican en Fase 4; en Fase 5 un taller NO produce cuatro documentos. Las
certificaciones esperan definición de requisitos antes de habilitar su finalización.

Dependencias: Fase 1 necesita resolver aprovisionamiento seguro del administrador;
Fase 2 política de versiones/venta individual; Fase 3 credenciales sandbox y webhook
HTTPS; Fase 4 equivalencias de progreso y recorridos; Fase 5 plantillas y motor PDF;
Fase 6 marca/legal, proveedores y despliegue. Se solicitan secretos en configuración
segura cuando correspondan; nunca en chat o repositorio.

El texto de Fase 0 pide solución ejecutable, pero Fase 1 introduce solución y React.
Se entrega infraestructura de desarrollo ejecutable en Fase 0 y se reserva el
esqueleto de aplicación para Fase 1 para respetar el límite solicitado.

Fuera de alcance: Drip, Multi-Tenant, instructores y demás funciones posteriores.

## Decisiones recibidas durante Fase 0

- Cursos de taller excluidos de venta individual, validado al publicar desde ambas
  operaciones; no duplicar contenido para eludirlo. Resolver por separado compras
  individuales históricas antes de permitir una transición de modalidad.
- Proveedores seleccionados por delegación: Cloudflare Stream/R2 (Fase 2) y Amazon
  SES (flujos de correo de Fase 1). Preparar adaptadores Development cuando falten
  credenciales, sin usarlos en producción. La selección no autoriza avanzar de fase.

## Cierre de Fase 0

SQL Server descargado, consultas y persistencia tras recrear el contenedor
validadas. Véase phase0-validation.md. Fase 1 entregada. El usuario autorizó Fase 2 y confirmó conservación de versiones y todos los cursos obligatorios en talleres.

## Entrega de Fase 1

Identidad, persistencia y frontend implementados; véase phase1-validation.md para
los archivos, pruebas y limitaciones. Fase 2 implementada y entregada para revisión;
la siguiente fase requiere nueva autorización.

## Confirmaciones de Fase 2

Versiones anteriores conservadas, sin traslado automático de progreso; todos los
cursos de taller obligatorios. Se añade el rediseño solicitado. Consulte ADR 0004
y phase2-validation.md. Fase 3 espera revisión y autorización.

## Entrega de Fase 2 y rediseño

Catálogo, editor y biblioteca local validados; consulte phase2-validation.md.
Adaptadores externos implementados, verificación real pendiente de configuración.
Fase 3 no iniciada y requiere autorización tras revisar esta entrega.

La revisión de experiencia de Fase 2 añade navegación administrativa independiente,
perfil con foto/descripción, carpetas vacías y movimiento de archivos, continuidad
de borradores al navegar/recargar, selección clara de varios materiales por lección,
precio y portada corregidos y publicación con guardado integrado. La paleta se
conserva y las animaciones son sobrias. Véase phase2-checklist.md para el alcance
funcional revisable; no se adelantó comercio, progreso ni emisión de documentos.

## Fase 3 · Comercio y acceso

Implementación local autorizada. Consulta [la guía de Fase 3](phase3-validation.md) para las reglas de compra, acceso y reembolso. La validación contra Mercado Pago sandbox depende de credenciales de prueba y un webhook HTTPS alcanzable.

## Fase 4 · Aprendizaje

El aula abre los materiales de la versión adquirida, guarda la posición y el fin de cada video y permite marcar documentos consultados. El progreso se comparte entre compras de la misma versión académica. El servidor habilita el cuestionario al terminar los videos obligatorios y califica cada intento. En talleres, la mejor nota de al menos 80/100 permite avanzar al siguiente curso. Los criterios de certificaciones independientes siguen pendientes de definición.

## Fase 5 · Documentos académicos

El alumno descarga sus PDF desde Mis diplomas y certificados. La emisión conserva el nombre, título, versión académica, emisor, plantilla, fecha, promedio aplicable y PDF original. Los cursos comprados individualmente generan un diploma por versión académica. El taller genera un certificado final por versión del taller cuando se completan los videos obligatorios y se aprueba cada cuestionario requerido. Las certificaciones independientes esperan la definición de sus reglas.

El panel administrativo permite crear y editar plantillas, previsualizar el PDF y revocar un documento con motivo, fecha y responsable. La consulta pública por folio muestra el estado vigente o revocado. La descarga requiere una sesión del titular y un documento vigente.

## Fase 6 · Primeros reportes administrativos

El reporte de ventas cuenta una vez cada orden de MXN con fecha de pago. El periodo usa días UTC inclusivos. Bruto es la suma de totales cobrados. Cada devolución total o contracargo descuenta el total de su orden; una devolución parcial descuenta el importe reembolsado de la transacción aprobada que conserva el acceso. El neto es bruto menos devoluciones y se atribuye al mes del cobro original. Esta vista operativa usa los saldos actuales, por lo que una devolución posterior actualiza el mes del cobro original.

Avance muestra una inscripción por alumno y versión de formación con acceso vigente. Una recompra de la misma versión no duplica la inscripción. El porcentaje por curso es el número de lecciones obligatorias completadas dividido entre las obligatorias publicadas en la versión adquirida. La mejor nota y los intentos enviados se comparten por matrícula y versión de curso. El taller exige los videos obligatorios y una nota de al menos 80 en cada curso obligatorio; en las certificaciones independientes el criterio de finalización sigue pendiente.

### Panel de indicadores

El inicio administrativo permite consultar el mes UTC actual, el anterior o todo el historial. Registros cuenta cuentas con rol de alumno creadas en el periodo. Actividad académica cuenta alumnos distintos con al menos una finalización de recurso o envío de cuestionario en el periodo. Documentos emitidos cuenta las emisiones por fecha original, incluidas las que se revocaron después. Órdenes y ventas netas usan el mismo cálculo que el reporte de ventas.

Para cerrar la fase falta validar la medición de visitas y popularidad con su política de privacidad, la cobertura de correos y auditoría, los controles de seguridad, accesibilidad y rendimiento, los respaldos automatizados con restauración ensayada, el monitoreo y las alertas, y el procedimiento reproducible de lanzamiento. El ensayo extremo a extremo del pago con Mercado Pago sigue pendiente de la resolución del proveedor.

El respaldo SQL diario y la restauración en una base separada quedaron probados en desarrollo. El [procedimiento de respaldo local](local-sql-backups.md) describe el alcance, la tarea de Windows y las comprobaciones realizadas con la compra, el avance y el diploma demo.
