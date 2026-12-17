-- Creates the `keycloak` database the first time Postgres starts, if it
-- does not exist yet. Mounted as 00-create-keycloak-db.sql so it runs
-- before the app schema (01-schema.sql). Init scripts only run on an
-- empty data volume; on existing volumes the database already exists and
-- this is a no-op.
--
-- CREATE DATABASE cannot run inside a DO block, so the idempotent check
-- builds the statement and \gexec executes it (psql meta-command — this
-- file is executed by psql from /docker-entrypoint-initdb.d).
SELECT 'CREATE DATABASE keycloak'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'keycloak')\gexec
