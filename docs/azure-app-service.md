# Backend listo para Angular en Azure App Service

Objetivo: publicar Angular y ASP.NET Core juntos en **un App Service Linux B1,
modalidad Code, .NET 10**, sin Docker. Los repos permanecen separados. El paquete
se construye con `main` de ambos repos cuando los cambios de `dev` hayan sido
revisados e integrados. No es necesario cambiar de rama para preparar el código.

## Desarrollo local

- Mantener `ASPNETCORE_ENVIRONMENT=Development` mediante el perfil habitual.
- Angular sigue ejecutándose desde `front/` con `npm start` y su proxy local.
- El backend conserva sus User Secrets y Swagger en `/swagger`.
- El backend no sirve archivos de Angular ni su fallback en Development.
- `GET /health` responde `200 Healthy` sin consultar servicios externos.

## Paquete de producción

El workflow de publicación debe obtener ambos repos, compilar el frontend y copiar
**el contenido** de `front/dist/front/browser/` dentro de `wwwroot/` del backend
publicado. No se versionan los compilados. El ZIP debe contener:

```text
BotanIA.Api.dll
appsettings.json
appsettings.Production.json
... dependencias ...
wwwroot/
  index.html
  ... bundles y recursos de Angular ...
```

En el runner Linux, con los checkouts en `backend/` y `frontend/`:

```bash
cd frontend/front
npm ci
npm run build -- --configuration production
cd ../..
dotnet test backend/BotanIA.slnx --configuration Release
dotnet publish backend/src/BotanIA.Api/BotanIA.Api.csproj \
  --configuration Release --output publish
mkdir -p publish/wwwroot
cp -a frontend/front/dist/front/browser/. publish/wwwroot/
cd publish
zip -qr ../botania.zip .
```

Fuera de Development, el backend sirve los archivos de `wwwroot` y resuelve
navegaciones GET/HEAD como `/plantas` con `index.html`. El índice exige
revalidación (`Cache-Control: no-cache`) para que el navegador descubra los
bundles nuevos. Los assets inexistentes y las rutas reservadas `/api`, `/hubs`,
`/health` y `/swagger` no reciben el HTML de Angular. Los controladores y SignalR
conservan su autenticación.

`/health` es una prueba de vida del proceso, **no** confirma la conexión a
PostgreSQL, MQTT, LM Studio ni otras integraciones.

## Configuración inicial de App Service

1. Crear Web App con **Code / Linux / .NET 10 / Basic B1**, una instancia.
2. Activar **Always On** y **HTTPS Only**. Mantener el login propio de BotanIA:
   no exigir autenticación de Entra para toda la Web App.
3. Startup Command: `dotnet BotanIA.Api.dll`.
4. En **Settings > Environment variables > App settings**, cargar las variables
   de la tabla siguiente. Aplicar los cambios reinicia el proceso.
5. Configurar Health check a `/health` después de desplegar esta versión.
6. Habilitar Log stream y probar API, sesión, rutas recargadas y SignalR.

### HTTPS y el proxy de Azure Linux

Configurar `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` **solamente en App Service**.
ASP.NET Core instala su middleware de forwarded headers antes del pipeline para
reconocer el HTTPS que termina en el proxy de Azure. No agregar otra ejecución
manual del middleware ni activar esa variable por defecto en el repositorio.

La opción de hosting confía en los encabezados de los proxies; se usa aquí porque
Kestrel queda detrás del ingreso administrado de App Service. No reutilizarla en
un servidor con Kestrel expuesto directamente a internet. Para otro hosting,
configurar los proxies/redes de confianza concretos antes de aceptar esos
encabezados. Verificar HTTPS, IP de cliente/rate limiting y ausencia de bucles de
redirección en la prueba real de Azure.

Referencia: [ASP.NET Core detrás de proxies](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/proxy-load-balancer?view=aspnetcore-10.0).

## Variables de producción

Los nombres usan `__` en lugar de `:`. No incluyen comillas JSON externas. Los
valores secretos no van en Angular, Git, YAML ni el paquete publicado. El origen
de CORS queda vacío por defecto fuera de Development: las llamadas desde el mismo
origen funcionan sin CORS. Si se define uno, debe ser explícito, nunca `*` con
credenciales.

| Variable | Valor o propósito |
| --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | `true`, sólo en el hosting Azure descrito arriba |
| `SCM_DO_BUILD_DURING_DEPLOYMENT` | `false`; el workflow publica el build completo |
| `ConnectionStrings__BotanIA` | Conexión PostgreSQL de producción, con su TLS correcto |
| `JwtSettings__SecretKey` | Clave robusta de firma de producción |
| `Cors__Origins__0` | Opcional: URL pública HTTPS de BotanIA, sin barra final |
| `Cloudinary__CloudName` | Cuenta de imágenes |
| `Cloudinary__ApiKey` | Credencial de Cloudinary |
| `Cloudinary__ApiSecret` | Secreto de Cloudinary |
| `OpenWeather__ApiKey` | Clave de clima |
| `PlantNet__ApiKey` | Clave de identificación |
| `Mqtt__Enabled` | `true` sólo con el broker configurado |
| `Mqtt__Host`, `Mqtt__Port` | Host sin esquema y puerto del broker |
| `Mqtt__Username`, `Mqtt__Password` | Credenciales del broker |
| `Mqtt__ClientId` | Identificador exclusivo de producción |
| `Mqtt__TopicPrefix` | Prefijo usado por los dispositivos |
| `LmStudio__BaseUrl` | URL HTTPS de Funnel, por ejemplo `https://HOST/v1/` |
| `LmStudio__ApiKey` | Token de LM Studio, sin el prefijo `Bearer` |
| `LmStudio__LocalBaseUrl` | URL real del respaldo, también accesible desde Azure |
| `LmStudio__LocalApiKey` | Token del respaldo si es distinto; ver reglas debajo |
| `LmStudio__PrimaryModelId` | ID exacto del modelo principal instalado |
| `LmStudio__FallbackModelId` | ID exacto del modelo de respaldo instalado |
| `LmStudio__TimeoutSeconds` | `180` por defecto; no modifica límites del proxy |
| `Telegram__Enabled` | Habilitar sólo si se configura el bot |
| `Telegram__BotToken`, `Telegram__BotUsername` | Credenciales/usuario del bot |
| `Telegram__UsePolling` | Activar si se mantiene polling; no duplicar el consumidor |
| `Telegram__FrontendBaseUrl` | URL pública HTTPS de BotanIA |
| `Telegram__WebhookSecret` | Si se usa el mecanismo webhook del bot |
| `Vapid__PublicKey`, `Vapid__PrivateKey` | Par de claves de push |
| `Vapid__Subject` | Contacto VAPID |
| `Frontend__BaseUrl` | URL HTTPS pública sin barra final; retornos de Mercado Pago |
| `Backend__BaseUrl` | La misma URL pública sin barra final; webhook de Mercado Pago |
| `MercadoPago__AccessToken` | Credencial del entorno de pagos elegido |
| `MercadoPago__AutoReturn` | Según el flujo aprobado; actualmente `true` por defecto |

Cada nombre separado por coma es una variable diferente. Confirmar también los
valores de Shipping que el grupo quiera publicar; no son secretos, pero deben
representar el origen, distancias y tarifas reales acordados.

### LM Studio: credenciales y respaldo

- Sin `ApiKey`, el cliente principal no envía `Authorization`: el uso local sin
  autenticación sigue funcionando.
- Si `LocalApiKey` está ausente y ambas URLs tienen el mismo esquema, host y
  puerto, el respaldo reutiliza `ApiKey`. Esto permite usar una sola clave cuando
  los dos modelos están detrás del mismo Funnel.
- Si la URL de respaldo apunta a otro servidor, no recibe automáticamente la
  clave del principal. Configurar `LocalApiKey` cuando ese servidor lo requiera.
- Un `LocalApiKey` explícitamente vacío desactiva el token del respaldo, incluso
  si el origen coincide. No se cambian los secretos locales del equipo.
- En Azure, `localhost:1234` significa Azure, no una computadora del grupo.
- Funnel debe reenviar la raíz del servidor: el analizador usa `/api/v1/models`,
  `/api/v1/models/load` y `/api/v1/chat`, además de su URL base configurada.
- Activar Require Authentication y revisar permisos del token en LM Studio. La
  PC, Funnel y el servidor tienen que estar disponibles.

## Antes del PR y del primer despliegue

- Verificar build y tests. Probar `/`, una ruta profunda, un asset, un asset
  inexistente, una API inexistente, login, logout y el hub autenticado.
- Conservar la cookie HttpOnly, Secure y SameSite=Strict en producción. Front y
  API comparten origen; no hace falta relajar SameSite.
- Revisar migraciones de PostgreSQL sin recrear ni borrar la base compartida.
  No se agregaron migraciones automáticas al arranque.
- Evitar workers locales y de Azure que procesen lo mismo en paralelo. En
  particular, no duplicar polling del bot; usar ClientId MQTT diferentes.
- Integrar los cambios revisados de dev a main. Recién entonces habilitar el
  workflow que publique ambos main. No se agregan workflows automáticos en esta
  preparación del backend.
- Validar HTTPS y SignalR dentro de Azure: las pruebas locales no comprueban las
  redes, credenciales, disponibilidad de Funnel ni configuración del portal.
