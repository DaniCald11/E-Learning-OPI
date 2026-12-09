# Relevo de Coach Inmobiliario E-Learning

**Corte del 9 de diciembre de 2026.** La plataforma funciona en Windows, en `D:\E-Learning-OPI`, rama `develop`, con React/TypeScript, .NET 10 y SQL Server en Docker. La Fase 6 está en curso. Daniela autorizó subir el código y este relevo a origin/develop. El despliegue de la plataforma y los cobros reales siguen pendientes de autorización.

## Primeros diez minutos

1. Abre **la misma carpeta** en Codex con acceso al mismo usuario de Windows. Desde PowerShell, comprueba `git branch --show-current` y `git status --short --branch`. El trabajo de las fases 3 a 6 se entrega después del commit base `2d9e09d`. Una clonación del remoto recupera el código versionado; la base del alumno demo, los materiales, las claves y la configuración privada se recuperan por separado. Evita reset, clean, checkout forzado, reemplazos masivos y recrear datos demo.
2. Lee [specs.md](../specs.md) para los requisitos, [implementation-plan.md](implementation-plan.md) para las fases y este relevo para las decisiones y pruebas más recientes. Las casillas de la sección 16 de specs.md son criterios de aceptación; muchas funciones ya están implementadas. Si una nota histórica contradice una decisión posterior, consulta las reglas finales de specs.md y la evidencia local.
3. Mantén el volumen Docker `edulearning-dev_sqlserver-data`, la carpeta privada `.data` y el archivo `.env`. Conserva también el código sin commit, `.git` y las dependencias o lockfiles del proyecto. El respaldo completo reciente abarca **datos, materiales, claves y configuración**; el código fuente y los cambios de Git se conservan por separado. Si también se cambia de PC o usuario de Windows, hay que trasladar el proyecto y validar Docker, permisos y claves en ese entorno.
4. No imprimas, pegues en el chat ni subas a Git contraseñas, tokens, el contenido de la configuración privada, volcados SQL ni ZIP de recuperación. Las credenciales del administrador se consultan localmente en `.data/development.json`; las del alumno demo, en `.data/demo-alameda/alumno.json`. La tarea Windows de respaldo pertenece a la sesión del usuario que la registró.
5. Con Docker Desktop en marcha, ejecuta desde la raíz:

   ```powershell
   docker compose up -d --wait sqlserver
   py scripts/dev.py api
   ```

   En otra terminal, también desde la raíz:

   ```powershell
   py scripts/dev.py frontend
   ```

   Abre [la plataforma local](http://localhost:5173). SQL usa el puerto local **21433**; el lanzador y Vite leen el puerto de la API de `.data/api-port`. Ante un 502 en el login comprueba SQL, la API y el proxy antes de cambiar credenciales. Usa `py scripts/dev.py migrate` para migraciones pendientes después de revisar su contenido y el respaldo. El arranque cotidiano conserva la base existente.

## Estado comprobado

| Área | Evidencia y reglas que se deben conservar |
|---|---|
| Identidad y correo | Registro, confirmación, recuperación, perfil y roles implementados. Amazon SES en Ohio (`us-east-2`), remitente `notificaciones@coachinmobiliario.com.mx`. La usuaria confirmó entrega en Yahoo y confirmación desde Hotmail. El acceso de producción de SES fue aprobado. La regla vigente exige correo confirmado para entrar; el cliente pidió quitarla, pero quedó aplazada. |
| Catálogo y diseño | Marca visible Coach Inmobiliario E-Learning. Un administrador, biblioteca por carpetas, cursos reutilizables, productos publicados por versión, taller, certificación y curso demo con materiales. Revisar con el cliente el diseño y las plantillas finales. |
| Comercio | Checkout Pro México **vía Orders**. La API crea una orden de prueba y valida el webhook firmado; hay historial, ventas, reembolsos y derechos por compra. Una compra simulada local sí desbloqueó el curso. El checkout real de sandbox no logró registrar el pago. |
| Aprendizaje | El alumno demo abrió video y PDF; la posición y la finalización sobrevivieron a la recarga. Llegar al final del video habilita el cuestionario; se permite adelantar. Intentos ilimitados; cuenta la mejor nota. El taller avanza con videos obligatorios terminados y al menos 80/100 en cada cuestionario requerido. Las compras conservan la versión académica. |
| Documentos | Descarga del titular, verificación pública con datos mínimos, plantillas configurables y revocación auditada. Curso comprado individualmente: diploma de finalización. Taller: un solo certificado final con promedio; sus cursos internos no generan diplomas individuales. Reglas del programa de certificación aún por definir. |
| Fase 6 | Reportes administrativos de ventas y avance, filtros, dashboard con registros, actividad académica, órdenes, ventas netas y documentos emitidos. Periodos UTC. Reporte demo validado contra pedidos: 3 órdenes cobradas, $810 MXN brutos, $180 devueltos y $630 netos al corte. Última suite de integración reportada: 34 aprobadas; build y lint del frontend aprobados. Son evidencias previas, no una ejecución nueva en este relevo. |
| Recuperación | Respaldo SQL diario a las 20:00 locales. Ensayo completo exitoso el 9 de diciembre: SQL separado, 12 materiales, configuración y claves restaurados, reproducción del video en Edge, apertura del PDF y verificación y descarga de un diploma idéntico por SHA-256. La captura completa sigue siendo manual. |

## Datos para retomar las pruebas

- Alumno local: `alumno.alameda@example.test`. Curso **Demo · Seguimiento de prospectos**, ID `858ad39c-8ff0-4693-bc5b-e36500e95335`. Estado validado: 2 de 2 lecciones, tres intentos y mejor nota 80/100.
- Compra **simulada y pagada** por 180 MXN: `97cb546d-c2d7-43d0-68dc-08df54cd0559`. [Mis formaciones](http://localhost:5173/alumno/mis-formaciones) y [Mis diplomas](http://localhost:5173/alumno/documentos).
- Diploma vigente: `3C1FB2DF64C7DA3F15631880`. [Verificar folio](http://localhost:5173/verificar-certificado/3C1FB2DF64C7DA3F15631880). Usar una base aislada para pruebas de revocación.
- Orden **distinta**, reportada a Mercado Pago: orden local `478b9f7f-76ec-4364-9182-08df53c9005a`; orden del proveedor `ORDTST01M96ARKC9XZMT3KQKHSW96FPS`. Última consulta conocida: `created`, cero pagos. Soporte ya recibió el reporte; el número de caso no consta aquí. El checkout como invitada mostró el aviso de correo corporativo incluso con Hotmail y la tarjeta de prueba. Evita repetir ese diagnóstico o registrar la orden como pagada manualmente.
- Base normal: `EduLearning`. Ensayo SQL anterior: `EduLearning_Restore_d6d2a862d06e`. Ensayo completo: `EduLearning_Restore_8544345ab69d`; archivos en `.data/recovery/dff8b2635111`. Copia privada en `.data/backups/recovery-be0748ba02664bfd99f748c4d287ff38.zip`. La aplicación habitual debe seguir apuntando a la base normal. [Procedimiento reproducible](local-sql-backups.md).
- Comprobaciones: `py scripts/dev.py test` usa una base aislada. Desde `frontend`: `npm run build`, `npm run lint`, `npm test` y `npm run test:e2e` con los servicios y navegador preparados. Revisa [.github/workflows/ci.yml](../.github/workflows/ci.yml) para el flujo existente.

## Pendientes priorizados y criterios de cierre

1. **Preservar el trabajo local.** Antes de cambiar de equipo, borrar carpetas o preparar commits, hacer una copia privada de la carpeta de trabajo que incluya archivos sin seguimiento. Verificar que abre, que contiene las migraciones recientes y que distingue código de secretos. Acordar con Daniela cuándo versionar o subir el código.
2. **Cerrar el pago real de sandbox**, pendiente de soporte. Revalidar credenciales por presencia, vendedor de prueba, clave de firma y URL HTTPS temporal de pruebas para el evento Orders. El dominio del túnel rota; exponer únicamente el POST del webhook, nunca la API completa. Hacer compra como invitada conforme a la guía de Checkout Pro vía Orders. Verificar orden aprobada en el proveedor, webhook recibido, orden pagada en Ventas y curso habilitado en Mis formaciones. Revalidar rechazos, eventos repetidos, reembolsos, contracargos y derechos superpuestos antes de producción. [Guía local](phase3-validation.md).
3. **Automatizar el respaldo completo.** El programador cubre SQL; materiales, configuración y claves ya se recuperaron en conjunto de forma manual. Definir frecuencia, ventana consistente, retención, espacio, cifrado y ubicación privada fuera del equipo. Alertar si el respaldo falla o queda atrasado. Ensayar en otra máquina/usuario, incluidas claves protegidas por Windows e inicios de sesión de SQL. Esta copia externa requiere acordar destino y permisos.
4. **Cerrar decisiones del cliente.** Confirmación de correo para iniciar sesión; requisitos y evaluación de certificaciones independientes; identidad, firmas, logos, textos y aprobación de plantillas; dominio y datos legales; términos y privacidad; métodos de pago y política de devoluciones; CFDI/PAC desde lanzamiento o después; equivalencias de progreso al cambiar versiones académicas. Mantener las reglas confirmadas de talleres.
5. **Operación de Fase 6.** Revisar cobertura de correos transaccionales y probar entregas, enlaces, reintentos y fallos. Para publicación, configurar `App__PublicUrl` con la dirección definitiva. Completar auditoría de acciones sensibles (precios, roles y acceso administrativo, además de pagos y revocaciones). Definir registros, métricas, monitoreo y alertas sin secretos.
6. **Analítica y calidad.** Definir privacidad antes de medir visitas y popularidad. Mantener métricas basadas en eventos reales. Revisar el recorrido completo en móvil y escritorio, teclado, foco, contraste, etiquetas y subtítulos disponibles. Probar rendimiento con videos, PDFs, reportes y usuarios concurrentes. Validar acceso entre usuarios, permisos administrativos, CSRF, cookies, límites de solicitudes y URLs privadas.
7. **Preparar infraestructura y salida.** La demo de materiales probada usa almacenamiento local. Verificar por separado Cloudflare R2/Stream si se eligen para producción, incluyendo carga, reproducción y acceso firmado. Definir alojamiento, TLS, almacenamiento, licencias SQL apropiadas, secretos por entorno, dominio, SES y pagos. Revisar CI existente, migraciones y rollback; preparar runbook y checklist de lanzamiento. No ejecutar despliegue ni activar cobros reales sin autorización.
8. **Aceptación final.** Recorrer la sección 16 de specs.md con evidencia por requisito. Probar como visitante, alumno y administrador, con compra individual, taller y certificación según reglas aprobadas. Pedir al cliente revisión del registro, biblioteca, aprendizaje, ventas, documentos, contenido demo y textos. Registrar pendientes y aprobaciones antes de abrir al público.

**Próximo paso local sugerido:** comprobar primero que el nuevo chat ve el mismo checkout y el mismo folio. Si Mercado Pago sigue sin responder, continuar con la automatización y comprobación del respaldo completo. Hasta definir un destino externo autorizado, mantener los ensayos en local.
