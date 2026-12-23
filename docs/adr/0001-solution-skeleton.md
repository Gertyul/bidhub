# 0001. Solution skeleton and health checks

Date: 2026-12-23. Status: accepted.

## Decisions

**Custom health checks on the official drivers.** The project needs the PostgreSQL, MongoDB, Redis and RabbitMQ drivers anyway, while the ready-made `AspNetCore.HealthChecks.*` packages would add four more dependencies to save a few lines of code.

**Two endpoints: `/health/live` and `/health/ready`.** The first does not query the stores, so a store outage does not cause the process to be restarted. The second returns only the overall status, without addresses or error messages.

**Each process checks only the stores it uses.** Api: PostgreSQL, MongoDB, Redis. Realtime: Redis, RabbitMQ. Worker: PostgreSQL, MongoDB, RabbitMQ.

**A Redis outage makes Api `Degraded` with status code 200.** Redis only speeds up bidding, and bids must keep working through PostgreSQL without it. Realtime requires Redis as the SignalR backplane, so it responds with 503.

**Worker is a web application.** It needs HTTP only for health checks, but this way all three processes are checked the same way.

**PostgreSQL uses host port 55432.** Port 5432 is often taken by a local PostgreSQL. All Compose ports are bound to `127.0.0.1` only.

**The PostgreSQL 18 volume is mounted at `/var/lib/postgresql`.** Starting with version 18, the image stores data in a version-specific subdirectory.

**RabbitMQ has a fixed `hostname`.** The node name is part of the data path. With a random name, a recreated container would not find its queues in the volume.

**Npgsql 10.x.** It matches EF Core 10.

**Microsoft.Testing.Platform.** xunit.v3 4.x does not run through VSTest on the .NET 10 SDK, so the runner is enabled in `global.json`, and the `xunit.runner.visualstudio` and `Microsoft.NET.Test.Sdk` packages are not needed.

## Consequences

- The default passwords in `docker-compose.yml` and `appsettings.Development.json` are for local use only. On a server they are set through environment variables.
- Image versions are listed in both `docker-compose.yml` and `StoresFixture` and must be changed together.
- MongoDB and RabbitMQ passwords are inserted into URIs, so special characters in them must be percent-encoded.
