# Protocolo único del dispositivo

Desde el firmware `3.0.0-idf-rc5`, ESP32, backend y frontend usan un único
contrato MQTT, identificado por `version: 2`. No existen un camino alternativo
para firmware anterior ni un endpoint específico de brillo.

## Mensajes vigentes

Con el prefijo configurado (por defecto `botania/{externalId}`):

| Topic | Contenido |
|---|---|
| `telemetry` | Cuatro suelos, ambiente, luz, depósito, configuración y diagnóstico; secuencia, fecha UTC y RSSI en el mismo documento. |
| `status` | online/offline y LWT, con versión 2 e identidad de arranque. |
| `config/state` / `config/ack` | Configuración completa y confirmación de persistencia de su revisión exacta. |
| `command/set` / `command/ack` | Ajustes y confirmación correlacionada. |

El contrato del emisor está en el repositorio ESP32, `docs/PROTOCOL.md`.
`tests/Fixtures/device-telemetry.json` es un ejemplo sintético ejecutado en las
pruebas de contrato e historial. El parser exige identidad, formato vigente,
cuatro canales únicos, fecha UTC, secuencia, firmware y RSSI válidos. Los campos
nulos o las muestras vencidas no generan lecturas actuales.

Cada publicación se valida e ingresa una sola vez: actualiza una única caché,
conectividad, configuración y, cuando corresponde por intervalo, historial.
Los DTOs públicos usan `DeviceDto.state` (opcional solo mientras un equipo no
haya reportado configuración), con tipos `DeviceState` y `DeviceSettings`.
Temperatura, humedad ambiente, luminosidad y señal Wi-Fi provienen de la misma
publicación que las cuatro humedades y el depósito.

## Historial y configuración guardados

No se borran ni reinterpretan los registros históricos. Se mantienen los IDs de
sensores, páginas e intervalos de muestreo. El sensor histórico `soil_moisture`
sigue representando la planta conectada a la bomba: se extrae exclusivamente el
canal `config.pumpPlant` del documento actual, nunca otra maceta como reemplazo.
La asociación de cuatro plantas y el historial por canal están implementados;
ver `device-plant-channels.md`, incluida su actualización de base de datos.

El documento completo de configuración se conserva en JSONB antes de enviar
`config/ack`; incluye las calibraciones locales que no se editan desde HTTP.
No se duplican configuraciones en el navegador ni se reconstruyen mediciones
actuales a partir de registros anteriores al reinicio de la API.

`PUT /api/devices/{id}/settings` es el único endpoint de ajustes del equipo.
Verifica propiedad, estado reciente, bootId, epoch y revisión. Solo permite
brillo de indicadores/logo 0–50 %, pantalla 5–100 %, color RGB, efecto, buzzer y
reposo 10–3600 segundos. No permite editar armado ni calibración del hardware.
Espera un `command/ack` correlacionado antes de devolver éxito. Un conflicto
requiere recargar los valores actuales; no fuerza reintentos sobre otra revisión.
Un timeout informa incertidumbre y consulta el estado, porque la orden puede
haberse aplicado aunque se pierda su confirmación.

Los cambios LCD → web siguen publicándose por SignalR al propietario. El
formulario conserva borradores y bloquea conflictos hasta que el usuario recarga.
La asignación por canal y los nombres del LCD se sincronizan según
`device-plant-channels.md`. Los perfiles y el riego remoto en la web son una
etapa posterior.

## Actualización coordinada

1. Si se recrea la base desde cero, ejecutar `scripts/01-create-schema.sql`
   (también disponible como copia sincronizada en `ScriptBDD.txt`) sobre una
   base vacía. Ya incluye `reported_configuration` y
   `configuration_received_at`; no ejecutar después el ALTER incremental.
   Para actualizar una base existente conservando datos, usar la migración
   `20261121194043_DeviceReportedConfiguration` si todavía está pendiente:
   `docs/sql/device-reported-configuration.sql`. Agrega las dos columnas y
   registra la migración; no es idempotente.
2. El snapshot de EF tiene diferencias previas de otras funcionalidades. No
   generar/aplicar una migración general sin revisar su contenido; usar el SQL
   específico con el procedimiento habitual de la base correspondiente.
3. Las ACL del cliente de ingreso deben permitir leer `botania/+/telemetry`,
   `botania/+/status`, `botania/+/config/state` y escribir `botania/+/config/ack`.
   Los clientes `botania-settings-*` escriben `command/set` y leen `command/ack`
   para el equipo autorizado. El ESP32 publica/recibe los lados opuestos.
4. Actualizar juntos backend, frontend y firmware rc5. Ya no se publica ni se
   consume `telemetry/v2`, `lighting/set` o `lighting/ack`; `/lighting` devuelve
   404. Retirar los permisos de esos recorridos al completar el despliegue.
   Los equipos anteriores no son compatibles con este backend.
5. Mantener credenciales y CA fuera del repositorio/navegador. La estructura de
   configuración NVS y las protecciones de bomba se conservan.
6. Probar con el equipo real telemetría, historial, LCD → web, web → LCD,
   servicio local, reinicio y dos sesiones con cambios simultáneos.

## Validación

Se ejecutan pruebas aisladas de contrato, campos completos, versiones rechazadas,
fechas, datos nulos/vencidos, muestreo, caché, orden de mensajes, reinicio,
autorización y confirmaciones. También se compilan backend, Angular de producción
y ESP-IDF. No se aplica SQL a la base compartida ni se flashea el equipo en esta
sesión; la verificación conectada a PostgreSQL/broker/ESP32 queda pendiente.

Resultados de esta limpieza: 448 pruebas .NET aprobadas (223 de aplicación,
179 de integración aislada y 46 de infraestructura), 155 pruebas Angular y seis
comprobaciones de firmware. Builds de producción Angular y ESP-IDF rc5 correctos;
la batería .NET compila también la API completa. Logs locales en
`../tmp/backend-protocol-tests.log`, `../tmp/frontend-protocol-tests.log`,
`../tmp/frontend-protocol-build.log` y `../tmp/idf-check/build-single-protocol.log`.

## Activación de plantas para firmware rc10

La sincronización interna envía `names` y `enabled` (cuatro booleanos) de forma
atómica, derivados de las asignaciones persistidas. Quitar una asignación
deshabilita únicamente esa posición. `namesSync.pending` exige coincidencia de
nombres y activación reportados, incluso cuando el nombre es Planta N.
El PATCH HTTP público de ajustes no acepta ninguno de esos dos campos.

Los canales deshabilitados no aportan muestras al historial ni porcentajes en
el estado actual. Suelo y luz usan valores predeterminados orientativos; solo
el depósito requiere calibración. Actualizar firmware, backend y frontend juntos.
No hace falta migración SQL adicional: la asignación y el documento reportado
ya están contemplados por el esquema vigente.

El AHT20 (temperatura/humedad ambiente) y la luminosidad son mediciones comunes
del dispositivo, no configurables por planta. Los perfiles del firmware solo
aceptan parámetros de suelo y riego; no envían límites ambientales por especie.
