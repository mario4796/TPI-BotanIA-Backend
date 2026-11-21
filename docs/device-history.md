# Intervalo del historial

`Mqtt:HistoryIntervalSeconds` controla el guardado del historial en el backend. El valor por defecto es **30 segundos**, aunque el ESP32 publique cada segundo.

Se guarda el primer mensaje y despues el primero recibido al cumplirse el intervalo desde el ultimo guardado, con una lectura por canal presente y habilitado. No se promedian las muestras. Si no llegan mensajes, no se inventan mediciones ni se completan intervalos vacios. El intervalo es por dispositivo, no global.

SignalR sigue notificando cada mensaje aceptado. Las consultas del dispositivo combinan los metadatos persistidos con su ultima telemetria en memoria; el historial consulta solamente las muestras guardadas en PostgreSQL. La cache no conserva los mensajes completos ni crece con cada lectura. Al reiniciar la API se recupera con el siguiente mensaje MQTT.

La fila de conectividad del dispositivo sigue actualizandose con cada mensaje, para detectar desconexiones correctamente incluso si se aumenta mucho el intervalo del historial. Los registros de mensajes historicos y lecturas de sensores se insertan solamente cuando corresponde guardar una muestra.

Para aumentar el intervalo a cinco minutos en desarrollo:

```powershell
dotnet user-secrets set "Mqtt:HistoryIntervalSeconds" "300" --project src/BotanIA.Api/BotanIA.Api.csproj
```

Reiniciar el backend despues de cambiarlo. Se permiten valores entre 1 y 86400 segundos. No requiere modificar el esquema SQL, el frontend ni el sketch. `publishMs` en el ESP32 sigue controlando la frecuencia de envio; no depende de este ajuste. Los registros historicos existentes se conservan.

## Conexion en vivo

Cada cliente del broker necesita un `Mqtt:ClientId` exclusivo: no reutilizar el del ESP32 ni compartirlo entre dos backends o clientes de prueba. En esta PC se configura en User Secrets. El worker registra el ID al suscribirse y el motivo si se desconecta. Una conexion que se reinicia cada 5 segundos puede producir saltos en los datos en vivo aunque la placa publique correctamente. El reintento de conexion no es el intervalo de actualizacion normal.

## Fuente única

El contrato actual usa una sola publicación `telemetry` con `version: 2` para
lecturas en vivo e historial. Se conserva el sensor histórico de la planta con
riego y su identidad; se obtiene el canal indicado por `config.pumpPlant`.
Ver `device-protocol.md` para la actualización coordinada.
