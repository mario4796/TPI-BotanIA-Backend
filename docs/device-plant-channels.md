# Plantas por posición del ESP32

Configuración permite elegir Planta 1, 2, 3 o 4 y asignar o desvincular solo esa
posición. Corresponden a los sensores de humedad 1..4. La API usa `channel` 0..3:

```json
{"plantId":"00000000-0000-0000-0000-000000000001","channel":2}
```

Enviar a `PUT /api/devices/{id}/plant`. `plantId: null` libera la posición elegida.
`DeviceDto.assignments` devuelve `channel`, `plantId` y `plantName`; el campo
`plantId` resume la primera posición. Alta con una planta la asigna a la primera.

Cada posición admite una planta y una planta no puede ocupar otra posición o
dispositivo simultáneamente. Se exige propiedad, cuenta activa y mismo domicilio.
Un equipo sin sector específico admite todos los sectores del domicilio; uno con
sector exige coincidencia. La lista de la web filtra ubicaciones incompatibles y
deshabilita plantas ocupadas. Los errores de validación son HTTP 400/409 con un
mensaje accionable; Visual Studio puede detenerse al lanzar `DeviceException`
antes de que el filtro HTTP la maneje.

El backend deriva `soil_moisture_1`..`soil_moisture_4` de la telemetría existente.
El historial de cada planta y las evaluaciones usan su canal e intervalo de
asignación. El resumen histórico anterior `soil_moisture` se conserva en el
historial del dispositivo y sigue el canal de la bomba; no se convierte en
mediciones históricas inventadas de los otros canales. Los nuevos historiales
individuales empiezan con las lecturas por canal recibidas después de actualizar.

La asignación no modifica `pumpPlant`, los perfiles o el riego. La web muestra el
nombre completo asignado en la tarjeta del sensor. Los nombres se sincronizan
con el LCD respetando la misma numeración física. No requiere otro cambio de
firmware: rc6 ya acepta `patch.names` y actualiza las etiquetas LVGL.

## Sincronización de nombres

`DeviceDto.namesSync` devuelve `pending` y `lcdNames` (cuatro nombres). La web
distingue la asignación guardada de los nombres confirmados por el equipo. Los
nombres largos se abrevian al límite de 24 bytes UTF-8 conservando grafemas;
no se modifica el nombre completo de la planta. Las posiciones vacías vuelven
a `Planta 1`..`Planta 4`.

Un worker revisa los equipos conectados cada cinco segundos. Solo envía un
`patch.names` si los nombres reportados difieren de las asignaciones actuales;
usa el mismo comando, revisión, vencimiento y ACK que los ajustes existentes.
No acepta nombres arbitrarios en el endpoint público de ajustes. Si está
desconectado, en servicio o sin telemetría reciente, espera. Un conflicto o timeout
se reintenta más adelante con una lectura nueva de las asignaciones y la revisión.
Se limita la concurrencia a cuatro equipos y se espera al menos quince segundos
después de un intento antes de enviar otro al mismo equipo. No hay comandos
retenidos en el broker.

Los nombres deseados se reconstruyen desde la base: sobreviven al reinicio de
la API y contemplan renombrar plantas o cambiar asignaciones durante una caída.
Solo un `config/state` o telemetría persistidos confirman los nombres; no se
fabrica una configuración reportada a partir del ACK. Los cambios concurrentes
de brillo/sonido conservan su protección de revisión.

Esta sincronización no agrega tablas ni columnas: alcanza con la actualización
de asignaciones indicada abajo y reiniciar la API. Se verificó mediante pruebas
aisladas de aplicación y frontend; la confirmación visual del LCD físico sigue
pendiente en la instalación del usuario.

## Actualización de base de datos

* Base existente: ejecutar una vez `docs/sql/device-plant-channels.sql` sobre la
  base elegida y reiniciar la API. La migración EF
  `20261122050000_DevicePlantChannels` deja la misma operación revisable en código;
  no ejecutar ambas vías. Para esta rama se recomienda el SQL: el snapshot global
  ya tiene diferencias pendientes de otras funciones, ajenas a las asignaciones.
  La prueba de coherencia verifica específicamente la tabla de asignaciones.
* Base nueva: `scripts/01-create-schema.sql` o su copia `ScriptBDD.txt` ya incluyen
  la columna y los índices; no ejecutar encima el ALTER incremental.
* Las asignaciones anteriores quedan en posición 1. No se borran plantas,
  asignaciones cerradas, sensores ni lecturas. El rollback automático está
  bloqueado porque fusionar posiciones requiere una decisión explícita sobre datos.

Validado con pruebas de aplicación, API, Angular y PostgreSQL 18 temporal aislado:
base nueva y actualización desde el esquema anterior, cuatro posiciones, sectores,
propiedad, duplicados, liberación individual, retiro de todas las posiciones e
historial de humedad independiente de `pumpPlant`. No se modificó la base de
desarrollo ni se probaron comandos contra el ESP32 para esta funcionalidad.
