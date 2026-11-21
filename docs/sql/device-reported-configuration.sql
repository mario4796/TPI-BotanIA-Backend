START TRANSACTION;
ALTER TABLE iot.device ADD reported_configuration jsonb;

ALTER TABLE iot.device ADD configuration_received_at timestamp with time zone;

INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
VALUES ('20261121194043_DeviceReportedConfiguration', '10.0.12');

COMMIT;

