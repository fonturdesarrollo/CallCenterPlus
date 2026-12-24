# Scripts de base de datos para producción

Todos los cambios de base de datos que necesita la app están aquí. Ejecútalos
**en orden** en la base de producción **antes** de publicar la versión que los
usa. Cada script se puede volver a ejecutar sin dañar datos: si el cambio ya
está aplicado, no hace nada.

| Orden | Script | Para qué | Lo necesita |
|---|---|---|---|
| 1 | `001_Observaciones8000.sql` | Amplía las observaciones del técnico a 8000 caracteres y la bitácora y la descripción de movimientos a `VARCHAR(MAX)`. Actualiza `TicketDetail_AddOrEdit` y `Security_LogbookAdd`. | Observaciones de hasta 8000 caracteres (commit `1c30b1c`). Sin él, el texto se corta en 1500. |
| 2 | `002_WorkSchedule.sql` | Crea la tabla `WorkSchedule` (lunes a viernes, 8:00 a 17:00), los procedimientos `WorkSchedule_Get` y `WorkSchedule_Update`, y el módulo "Horario laboral" si no existe. | Ajustes > Horario laboral y el reporte de tiempos de resolución. |

## Después de ejecutarlos

- Asigna el módulo **"Horario laboral"** a los grupos que deban configurar el
  horario, en Ajustes > Agregar módulo a grupo. Los administradores siempre
  tienen acceso.

## Al agregar un script nuevo

Usa el siguiente número (`003_...sql`), hazlo re-ejecutable y agrégalo a la
tabla de arriba.
