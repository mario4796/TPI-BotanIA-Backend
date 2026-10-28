# BotanIA Backend

Clean Architecture en cuatro proyectos bajo `src/`.

- Domain no referencia proyectos ni paquetes. Ahí viven entidades y reglas.
- Application solo referencia Domain. Ahí viven comandos, consultas, DTOs y puertos.
- Infrastructure implementa esos puertos: EF Core con PostgreSQL, MQTT, almacenamiento y APIs externas.
- Api referencia Infrastructure solo para registrar servicios en `Program.cs`. Un controlador no instancia `BotanIADbContext` ni un cliente MQTT.
- Los tests de integración usan contenedores, no una base compartida de desarrollo.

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
- MQTT, SignalR y el contrato definitivo del ESP32 siguen pendientes de integracion en el producto.
- La recuperacion de contraseña todavia no tiene endpoint implementado.

## Control de luces del prototipo

- PUT /api/devices/{id}/lighting autoriza al propietario y valida brillo entero de 15 a 50 %. Solo informa exito tras ACK correlacionado del ESP32.
- Topics lighting/set y lighting/ack bajo el prefijo y externalId del dispositivo; comandos no retenidos con vencimiento. Revisar ACL del broker para habilitar esas operaciones y clientId botania-light-*.
- Firmware 1.2.0 agrega ledBrightness opcional a telemetria y conserva el brillo en Preferences. Backend mantiene compatibilidad con telemetria anterior.

## Baja y reactivacion de dispositivos

- La baja conserva el historial y cierra la asignacion a planta. El propietario puede volver a registrar el mismo ID para reactivarlo, con nombre y ubicacion nuevos.
- No transferir un ID a otra cuenta desde el alta: lookup y registro siguen verificando propiedad. Reactivar reutiliza la misma fila y sensores y espera telemetria nueva, sin duplicar historial.
