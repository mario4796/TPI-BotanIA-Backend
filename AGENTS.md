# BotanIA Backend

Clean Architecture en cuatro proyectos bajo `src/`.

- Domain no referencia proyectos ni paquetes. Ahí viven entidades y reglas.
- Application solo referencia Domain. Ahí viven comandos, consultas, DTOs y puertos.
- Infrastructure implementa esos puertos: EF Core con PostgreSQL, MQTT, almacenamiento y APIs externas.
- Api referencia Infrastructure solo para registrar servicios en `Program.cs`. Un controlador no instancia `BotanIADbContext` ni un cliente MQTT.
- Los tests de integración usan contenedores, no una base compartida de desarrollo.

Features en Application: `Users`, `Auth`, `Locations`, `Plants`, `Devices`, `SensorReadings`, `Climate`, `Nurseries`, `Products`.
