# Scripts de base de datos para producción

Todos los cambios de base de datos que necesita la app están aquí. Ejecútalos
**en orden** en la base de producción **antes** de publicar la versión que los
usa. Cada script se puede volver a ejecutar sin dañar datos: si el cambio ya
está aplicado, no hace nada.

| Orden | Script | Para qué | Lo necesita |
|---|---|---|---|
| 1 | `001_Observaciones8000.sql` | Amplía las observaciones del técnico a 8000 caracteres y la bitácora y la descripción de movimientos a `VARCHAR(MAX)`. Actualiza `TicketDetail_AddOrEdit` y `Security_LogbookAdd`. | Observaciones de hasta 8000 caracteres (commit `1c30b1c`). Sin él, el texto se corta en 1500. |
| 2 | `002_WorkSchedule.sql` | Crea la tabla `WorkSchedule` (lunes a viernes, 8:00 a 17:00), los procedimientos `WorkSchedule_Get` y `WorkSchedule_Update`, y el módulo "Horario laboral" si no existe. | Ajustes > Horario laboral y el reporte de tiempos de resolución. |
| 3 | `003_EmployeeHireDateLogin.sql` | Agrega la columna `HireDate` (fecha de ingreso) a `Employee`, y crea la tabla `EmployeeLogin` y los procedimientos `EmployeeLogin_*`. | Entrar al portal de solicitudes con cédula y fecha de ingreso. **Sin él, y sin cargar las fechas, ningún empleado puede entrar.** |
| 4 | `004_AppSession.sql` | Crea la tabla `AppSession`. | Que nadie pierda la sesión cuando se reinicia IIS. Sin él, la app funciona, pero guarda las sesiones en memoria. |

## Después de ejecutarlos

- Asigna el módulo **"Horario laboral"** a los grupos que deban configurar el
  horario, en Ajustes > Agregar módulo a grupo. Los administradores siempre
  tienen acceso.
- **Carga la fecha de ingreso** de cada empleado en `Employee.HireDate`, desde el
  sistema de Recursos Humanos. Si la carga de `Employee` borra y vuelve a crear
  las filas, debe incluir también esta columna. Para saber cuántos faltan (las
  fechas anteriores a 1950 se toman como no cargadas):

  ```sql
  SELECT COUNT(*) FROM Employee WHERE HireDate IS NULL OR HireDate < '19500101';
  ```
- Reinicia la aplicación después de `004_AppSession.sql`, para que empiece a usar
  la tabla. Configura también `DataProtection:KeysFolder` en `appsettings.json` con
  una carpeta fuera de la publicada, donde el pool de IIS pueda escribir (por
  ejemplo `D:\\AppData\\CallCenterPlus\\Keys`; en JSON las barras van dobles).

## Al agregar un script nuevo

Usa el siguiente número (`005_...sql`), hazlo re-ejecutable y agrégalo a la
tabla de arriba.
