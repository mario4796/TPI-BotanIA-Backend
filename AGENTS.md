# BotanIA Backend

Clean Architecture en cuatro proyectos bajo `src/`.

- Domain no referencia proyectos ni paquetes. Ahí viven entidades y reglas.
- Application solo referencia Domain. Ahí viven comandos, consultas, DTOs y puertos.
- Infrastructure implementa esos puertos: EF Core con PostgreSQL, MQTT, almacenamiento y APIs externas.
- Api referencia Infrastructure solo para registrar servicios en `Program.cs`. Un controlador no instancia `BotanIADbContext` ni un cliente MQTT.
- Los tests no dependen de Docker ni deben usar una base compartida de desarrollo.

Features en Application: `Users`, `Auth`, `Locations`, `Plants`, `Devices`, `SensorReadings`, `Climate`, `Nurseries`, `Products`.

## Autenticacion web vigente

- El login genera un JWT, pero no lo expone al JavaScript del frontend.
- `AuthController` entrega el JWT en la cookie `botania.auth` con `HttpOnly`, `Secure` e `IsEssential`.
- En desarrollo se usa `SameSite=None` porque Angular y la API pueden ejecutarse con origen o esquema distinto; fuera de desarrollo se usa `SameSite=Strict`.
- `RememberMe` decide si la cookie tiene duracion persistente o si es una cookie de sesion.
- JWT Bearer obtiene el token desde la cookie mediante `OnMessageReceived`.
- `POST /api/accounts/logout` elimina la cookie. Los endpoints protegidos deben devolver `401` para una sesion ausente o invalida y `403` para falta de permisos.
- CORS debe mantener origenes explicitos y `AllowCredentials`; nunca combinar credenciales con origenes abiertos.
- No volver a devolver el JWT en respuestas HTTP ni guardarlo en `localStorage` o `sessionStorage`.
- En produccion, revisar proteccion CSRF si algun despliegue necesita relajar `SameSite=Strict`.
- Swagger/OpenAPI se expone solamente en Development bajo `/swagger`; documenta la autenticacion mediante la cookie HttpOnly `botania.auth`.

## Estado de integraciones

- PostgreSQL y Entity Framework Core persisten usuarios, plantas y datos relacionados ya implementados.
- OpenWeather se consume desde Infrastructure y el backend aplica cache a las respuestas climaticas.
- Plantas expone catalogo, alta, fichas, semillas, fotos e identificacion; algunos recorridos visuales del frontend siguen siendo demo.
- MQTT recibe telemetria del ESP32 y SignalR publica cada medicion al propietario. El ultimo valor se conserva en cache para consultas y actualizaciones en vivo.
- El historial toma la primera muestra disponible y luego una cada `Mqtt:HistoryIntervalSeconds` (30 segundos por defecto), por dispositivo. El intervalo se calcula desde el ultimo guardado en la BDD y se conserva al reiniciar la API. No es un promedio ni modifica datos anteriores. La conectividad se actualiza con cada mensaje.
- La recuperacion de contraseña todavia no tiene endpoint implementado.

## Protocolo único del ESP32

- El esquema completo para crear una base vacía está en `scripts/01-create-schema.sql`; `ScriptBDD.txt` es su copia sincronizada. Ambos incluyen las columnas de configuración reportada del ESP32. Al recrear desde ese esquema no volver a aplicar el ALTER incremental de esas columnas.

- Firmware ESP-IDF rc5 y web usan únicamente el contrato `version: 2` sobre `telemetry`, `status`, `config/state`/`config/ack` y `command/set`/`command/ack`. No hay telemetría paralela ni endpoint `/lighting`.
- `DeviceDto.state` contiene configuración y estado del equipo. Una única ingestión/caché alimenta ambiente, cuatro suelos, depósito, conectividad e historial. El estado es null mientras el equipo no reporta configuración; no representa soporte a otro firmware.
- Se preservan los IDs y datos históricos. `soil_moisture` conserva el resumen de la planta conectada a la bomba mediante `config.pumpPlant`. `soil_moisture_1` a `_4` alimentan las cuatro asignaciones e historiales por posición física; no cambiar su significado cuando cambia la bomba. `DeviceDto.assignments` enumera posiciones 0..3; `plantId` resume solamente la posición 0.
- Una posición activa admite una planta y cada planta una sola asignación activa. El domicilio debe coincidir; si el dispositivo no tiene sector, admite plantas de todo ese domicilio; si lo tiene, exige ese sector. Liberar una posición conserva las otras, y retirar el equipo libera todas. Revisar `docs/sql/device-plant-channels.sql` para bases existentes o usar el esquema completo para bases nuevas.
- La configuración completa se persiste antes del ACK exacto. `PUT /api/devices/{id}/settings` verifica propiedad, frescura, bootId, epoch y revisión, y espera confirmación real. El formulario no sobrescribe conflictos automáticamente.
- Los nombres del LCD se derivan de las cuatro asignaciones, con `Planta N` en posiciones vacías y abreviación a 24 bytes UTF-8 sin cortar grafemas. `DeviceNameSyncWorker` reconcilia mediante `IDeviceNames` y comandos con revisión, solo con cuenta activa, telemetría fresca y fuera del servicio. La asignación se guarda aun desconectado; `DeviceDto.namesSync` queda pendiente hasta un reporte real del equipo. Un ACK no altera la configuración reportada. Desde rc10 también se sincroniza `enabled` (cuatro booleanos derivados de las asignaciones) en el mismo patch. Pendiente exige confirmar nombres y activación; canales vacíos no aportan muestras ni alertas de suelo. No aceptar `names` ni `enabled` en el PATCH público de ajustes ni mezclar perfiles/riego en esta sincronización. Suelo/luz usan valores predeterminados y solo el depósito requiere calibración.
- El LCD controla configuración local y servicio; no se usan pulsadores externos. MQTT se suspende en servicio y vuelve al salir.
- Desplegar firmware, backend y frontend coordinados. Revisar `docs/device-protocol.md`, migración y ACL; no se aplican automáticamente.

## Baja y reactivacion de dispositivos

- Una planta admite un solo dispositivo activo. Alta y reasignacion serializan la comprobacion por planta dentro de la transaccion; liberar una asignacion o retirar el equipo permite asociar otro sin borrar historial.

- Alta manual y QR aceptan IDs `esp32-botania-01` a `esp32-botania-99`, normalizados a minusculas. El prototipo fisico sigue siendo `esp32-botania-01`. Registrar otro ID lo deja en `provisioning`, sin lecturas, hasta recibir telemetria valida de ese ID; nunca copiar mediciones de otro equipo.

- La baja conserva el historial y cierra la asignacion a planta. El propietario puede volver a registrar el mismo ID para reactivarlo, con nombre y ubicacion nuevos.
- No transferir un ID a otra cuenta desde el alta: lookup y registro siguen verificando propiedad. Reactivar reutiliza la misma fila y sensores y espera telemetria nueva, sin duplicar historial.
- Lookup devuelve `alreadyRegistered` como resultado normal para IDs activos o pertenecientes a otra cuenta, sin exponer datos del propietario. El alta conserva el rechazo HTTP 409 para duplicados; para cambiar de planta se usa la configuracion o baja y reactivacion del propio equipo.

AHT20 y luminosidad: una lectura común por dispositivo para las cuatro plantas.
Los perfiles de planta no envían parámetros a esos sensores; solo afectan suelo
y riego. No duplicar sensores ambientales por cada asignación.

Firmware 3.1.0: LVGL 9.6.0~1, secuencia visual de 5 s y reposo de iluminación
sin suspender sensores/red/control. Servicio local con PIN 123456 y modales sin
animaciones. Riego: PUT /devices/{id}/watering y POST /watering/start|stop|retry,
propiedad y revisión obligatorias, ACK exacto y estado real por telemetría.
state.settings.watering y state.watering exponen configuración/resultado; no
mostrar agua entregada sin caudalímetro. Reintento explícito y de tiempo restante,
sin saltar bloqueos. Quitar la planta con bomba desarma ese canal. No hay SQL nuevo.

Firmware 3.2.0: pausa de riego mínima de 10 s (restMs >= 10000). El inicio manual
también se admite con automático seleccionado, sin cambiar el modo; se conservan
propiedad, revisión, armado, asignación y validaciones físicas en el ESP32.

MQTT local desde firmware 3.3.0: Mqtt:UseTls=true por defecto; false solo para
el broker TCP1883 de la red de demostración. Ingestión y comandos comparten
MqttConnectionOptions. El perfil del LCD no cambia automáticamente la API.
Credenciales locales separadas generadas en el repo ESP32, fuera de Git;
no copiar credenciales EMQX a Mosquitto ni omitir la caducidad de comandos.

Perfil local fijo: User Secrets de BotanIA.Api configura MQTT y opcionalmente
Mqtt:LocalTimeServerEnabled=true para servir hora en UDP123 a IPv4 locales.
El servidor se desactiva por defecto, exige MQTT habilitado sin TLS y fecha
válida. Un puerto ocupado impide iniciar con mensaje explícito. No usar junto
al reloj Python del launcher anterior. Ver docs MOSQUITTO_FIJO en el repo ESP32.

Mqtt:ActiveProfile selecciona EMQX o Mosquitto de Mqtt:Profiles, sin sobrescribir
el otro ni heredar sus credenciales. Sin selector sigue disponible Mqtt plano.
Para cambiar el backend, editar el selector y reiniciar; el LCD es independiente.
