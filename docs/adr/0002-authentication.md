# 0002. Authentication and refresh token rotation

Date: 2026-12-23. Status: accepted.

## Decisions

**One project per module.** `BidHub.Identity` contains the `Domain`, `Application`, `Infrastructure` and `Endpoints` folders. Its tables live in the `identity` PostgreSQL schema with a separate migrations history table, so modules can evolve independently.

**A short access token and a rotating refresh token.** The access token is an HS256 JWT that lives for 15 minutes and is returned in the response body. The refresh token is 32 random bytes in an `HttpOnly`, `Secure`, `SameSite=Strict` cookie limited to `/api/auth`. The database stores only its SHA-256 hash. A fast hash is enough because the token is random and cannot be guessed from a dictionary.

**A separate `sessions` table.** A session is closed by updating one row, and that row is locked with `FOR UPDATE` during rotation. A refresh token lives for 14 days, a session for at most 30.

**Reuse of an old refresh token closes the session.** The exception is a short window for two requests sent at the same time, for example from two tabs. It is set by `Identity:RefreshReuseWindow`, 10 seconds by default, and zero disables it. The window covers only the most recently replaced token: once its successor has been used as well, reuse closes the session even inside the window. A request inside the window gets 409 `refresh_already_rotated` and never receives a token.

**Argon2id through NSec.** .NET has no built-in Argon2id. NSec wraps libsodium and is actively maintained. The parameters are 19 MiB, 2 passes and 1 lane. They are stored with each hash, so they can be raised later without breaking existing passwords.

**The same work for an unknown email and a wrong password.** When the account does not exist, the password is checked against a decoy hash with the same parameters, and the response is the same. Tests count hash checks instead of measuring time, because timing assertions fail at random.

**An exact `Origin` check on refresh and logout.** These endpoints use the cookie. A missing header is rejected too. The allowed origins are listed in `Cors:AllowedOrigins`.

**Registration always creates a buyer.** Unknown JSON fields are rejected, so a role cannot be passed in the request.

**Migrations run as a separate step.** `BidHub.Api migrate` applies them and exits. In Compose, the `migrate` service runs before `api`. Several Api instances therefore do not compete at startup, and a deployment can run the same step.

**The `dotnet-ef` version is pinned in `.config/dotnet-tools.json`.** Migrations are generated the same way on every machine.

**Transitive package versions are pinned centrally.** JwtBearer brings `Microsoft.Bcl.Cryptography` 10.0.2, which is affected by CVE-2026-128145, so it is raised to 10.0.16. EF Core is aligned with the version of its design package.

## Client behavior after 409

When `POST /api/auth/refresh` returns 409 `refresh_already_rotated`, another request has just refreshed the session. The client must:

1. Keep the user signed in.
2. Repeat the refresh once. The browser attaches the updated cookie by itself.
3. Sign the user out only after a 401 response.

The client should also run one refresh at a time across all tabs. With three simultaneous requests, the last one can arrive with the original token after the second rotation, and the session will be closed.

## Local secrets

The signing key, the device key and the demo account passwords in `appsettings.Development.json` are for local use only. The file is not loaded in other environments, and the code has no fallback key. Without its own `Identity:SigningKey` and `Identity:DeviceKey` of at least 32 bytes each, Api does not start. Demo accounts are created only in Development, by the `migrate` command.

`docker-compose.yml` sets the Development environment and is therefore local only as well.

## Consequences

- An issued access token stays valid for up to 15 minutes after logout or after the session is closed.
- Role changes take effect after the next refresh.
- Registration reveals whether an email is taken. Hiding this requires email confirmation.
- Password guessing and Argon2id load are limited as described in [0003](0003-api-protection.md).
- `Secure` cookies work on `http://localhost` in Chrome and Firefox, but Safari may reject them.
