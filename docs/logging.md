# Logs del backend

Serilog recibe los eventos de los `ILogger<T>` existentes y registra automaticamente
cada solicitud HTTP con metodo, ruta, estado, duracion, RequestId y TraceId.
El registro HTTP no incluye query strings, cuerpos, cookies ni cabeceras.
Los loggers manuales tampoco deben registrar contrasenas, tokens, claves o datos sensibles.

## Uso

Ejecutar desde la raiz del backend:

```powershell
dotnet run --project src/BotanIA.Api
```

Probar un endpoint desde Angular o Swagger y consultar la terminal o `logs/botania-AAAAMMDD.log`.
La ruta del archivo es relativa al directorio de trabajo del proceso.
Para seguir el archivo actual desde PowerShell:

```powershell
Get-Content (Get-ChildItem ./logs/botania-*.log | Sort-Object LastWriteTime | Select-Object -Last 1).FullName -Wait -Tail 30
```

Los archivos rotan diariamente y al alcanzar 10 MB. Se conservan hasta 14 archivos
(no necesariamente 14 dias si hay rotacion por tamano). `logs/` ya esta excluido de Git.
En un despliegue con almacenamiento efimero, usar un volumen persistente o recolectar la consola.

## Configuracion

`src/BotanIA.Api/appsettings.json`, seccion `Serilog`, define niveles, formatos y destinos.
El nivel general es Information. ASP.NET Core, EF Core y HttpClient parten de Warning
para reducir ruido y evitar registrar URLs de servicios externos con claves en la query.
Para investigar una clase, agregar su nombre completo a `Serilog:MinimumLevel:Override`
en `appsettings.Development.json` con valor `Debug`.
Tambien se puede configurar por variables de entorno, por ejemplo
`Serilog__MinimumLevel__Default=Debug` o `Serilog__WriteTo__1__Args__path=/var/log/botania/botania-.log`.

## Escribir eventos

Inyectar `ILogger<MiClase>` por constructor. No agregar referencias a Serilog a Domain
o Application. Mantener las plantillas y pasar los valores como argumentos:

```csharp
logger.LogInformation("Dispositivo {DeviceId} asociado a planta {PlantId}", deviceId, plantId);
logger.LogWarning("Dispositivo {DeviceId} sin conexion", deviceId);
logger.LogError(exception, "No se pudo procesar el dispositivo {DeviceId}", deviceId);
```

Usar Debug para diagnostico, Information para eventos relevantes, Warning para problemas
recuperables, Error para operaciones fallidas y Critical para fallos graves.
Evitar interpolacion (`$"..."`) para conservar las propiedades estructuradas.
Serilog no agrega una pantalla web; los destinos iniciales son consola y archivos de texto.

El arranque dispone de un logger de consola independiente para registrar fallos anteriores
a la creacion del host. El host administra y libera el logger principal al apagarse,
vaciando los destinos. No se comparte un logger estatico entre hosts de pruebas.
