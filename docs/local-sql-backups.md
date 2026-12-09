# Respaldo y restauración de SQL Server en desarrollo

Desde la raíz del proyecto, en Windows con Docker Desktop y SQL Server local disponibles:

- Registrar o actualizar la tarea diaria: `./scripts/register-local-backup.ps1`. Por defecto corre a las 20:00, hora local de Windows. Para otra hora, usa por ejemplo `./scripts/register-local-backup.ps1 -At '21:30'`.
- Ejecutar un respaldo inmediato: `py scripts/sql-backup.py backup`.
- Restaurar un archivo: `py scripts/sql-backup.py restore ".data/backups/NOMBRE.bak"`. El comando imprime el nombre de la copia después de comprobar su integridad.
- Consultar la última ejecución y la próxima: `Get-ScheduledTaskInfo -TaskName 'Coach Inmobiliario - Respaldo SQL local'`. El resultado 0 indica que la última ejecución terminó correctamente.

La tarea usa la sesión del usuario de Windows. Si se pierde una ejecución, Windows intenta iniciarla cuando sea posible. Ante un fallo reintenta hasta tres veces, cada 15 minutos. Docker Desktop y el servicio sqlserver deben estar disponibles. Los respaldos completos de tipo COPY_ONLY se comprimen y verifican con CHECKSUM y RESTORE VERIFYONLY. Solo al terminar la copia al disco local aparece el archivo .bak definitivo en .data/backups, fuera de Git. Los archivos se conservan hasta que el operador los retire; conviene revisar el espacio disponible.

La restauración utiliza un nombre nuevo EduLearning_Restore_* y archivos de datos y log propios. Ejecuta DBCC CHECKDB. La aplicación principal sigue usando EduLearning. El respaldo contiene los datos privados de la base, incluidos los PDF académicos emitidos. Los archivos de la biblioteca que viven fuera de SQL Server, las claves de protección de datos y la configuración privada requieren un respaldo separado para recuperar toda la plataforma en otro equipo.

## Ensayo con la cuenta demo

El 8 de diciembre de 2026 se ejecutó la tarea registrada en Windows y se restauró su .bak en EduLearning_Restore_d6d2a862d06e. Una API temporal en loopback, conectada únicamente a la copia, comprobó la compra pagada de 180 MXN, el acceso a Seguimiento de prospectos, sus dos lecciones completadas y la mejor nota de 80/100 en tres intentos. Antes de autenticar al alumno, la consulta pública ya reconocía como vigente el folio 3C1FB2DF64C7DA3F15631880. El PDF descargado desde la copia coincidió por SHA-256 con el original de la demo.

## Recuperación completa en el mismo equipo

Para un punto de recuperación coherente, toma la copia SQL y captura los archivos en una ventana sin ediciones de biblioteca, cambios de configuración ni rotación de claves. Desde la raíz del repositorio, con SQL Server local disponible:

1. Ejecuta `py scripts/sql-backup.py backup` y conserva la ruta del nuevo archivo.
2. Ejecuta `py scripts/local-recovery.py capture RUTA_DEL_BAK`. El ZIP privado incluye la base, los materiales locales, el directorio de claves de ASP.NET, la configuración de desarrollo y el archivo de variables de SQL. Contiene secretos y debe permanecer en almacenamiento privado. La tarea diaria existente genera el respaldo SQL; la captura completa se ejecuta por separado.
3. Ejecuta `py scripts/local-recovery.py restore RUTA_DEL_ZIP` con un respaldo propio. El comando crea una carpeta nueva en .data/recovery, comprueba los hashes SHA-256 contra el manifiesto y restaura SQL en una base nueva. El nombre de esa base queda en el archivo database-name.
4. Para la prueba del curso demo, usa la compilación correspondiente a la copia: ejecuta `dotnet build backend/src/EduLearning.API` y, desde frontend, `npm run build`. Copia la carpeta backend/src/EduLearning.API/bin/Debug/net10.0 a api dentro del entorno restaurado, y frontend/dist a site. Ejecuta `node scripts/test-recovered-demo.mjs RUTA_DEL_ENTORNO` desde la raíz con Edge y las dependencias del frontend instaladas. La prueba usa la cuenta de ensayo y el PDF original de .data/demo-alameda como referencias de validación. Sirve la copia en loopback, dirige el almacenamiento, el correo de desarrollo y las claves a la carpeta recuperada, y finaliza sus servicios temporales al terminar.

El ensayo del 9 de diciembre de 2026 restauró EduLearning_Restore_8544345ab69d y doce materiales locales. Las doce referencias SQL coincidieron en tamaño con los archivos recuperados. Edge reprodujo el MP4, abrió en otra pestaña el PDF de la lección y descargó el diploma del alumno. La consulta pública mostró vigente el mismo folio y el diploma coincidió por SHA-256 con el original. Este ensayo utilizó el mismo equipo, usuario de Windows e instancia SQL; la recuperación en otra máquina requeriría validar los permisos de las claves y el aprovisionamiento de los inicios de sesión SQL.
