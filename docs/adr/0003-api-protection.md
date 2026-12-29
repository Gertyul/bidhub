# 0003. API protection: rate limits, headers and validation

Date: 2026-12-23. Status: accepted.

## Decisions

**A shared `BidHub.Web` project.** Rate limits, request validation and the list of site origins are used by both Api and the modules, and modules cannot reference Api. Keeping this code out of `BidHub.Persistence` leaves HTTP concerns out of the storage project.

**Our own Redis limiter.** One short Lua script (GCRA) replaces a third-party package. The script uses the Redis clock, so clock differences between instances do not matter. The counter and its expiration are written by a single `SET … PX`, so a key can never stay without an expiration. The whole limit is available at once, then attempts return evenly.

| Rule | Counted by | Default |
| --- | --- | --- |
| Any `/api` request except photo views | IP | 300 per minute |
| Photo view | IP | 3,000 per minute |
| Registration | IP | 10 per hour |
| Login | IP | 20 per 5 minutes |
| Login, unknown device | IP and account | 5 per 15 minutes |
| Login, unknown device | account | 30 per 15 minutes |
| Login, known device | device and account | 10 per 15 minutes |

**An account cannot be blocked from one IP.** Login rules are checked in the order IP, IP and account, account, and the first refusal stops the check. A refused attempt therefore does not use up the account limit. Startup fails if the account limit is not looser than the limit for IP and account.

**A device cookie for the owner.** After a successful login the browser gets `bidhub_device`: a random id, an expiration date and an HMAC over both and the email. It belongs to one account, lasts 180 days and only selects a separate limit. The password is still required. The cookie is signed with `Identity:DeviceKey`, which must differ from the access token key, so a leak of one key does not expose the other.

**Every attempt counts, including successful ones.** Counting only failures would let simultaneous requests pass before the first failure is recorded.

**A 429 response does not reveal whether an account exists.** Account limits are checked before the database is queried, and known and unknown emails get the same limits and the same response.

**No plain emails in Redis or logs.** Keys contain an HMAC of the email. A plain hash could be matched against a list of known addresses.

**Without Redis, each instance counts by itself with the same limits.** A lost connection switches to local counters at once. If Redis hangs, a request waits for at most 250 ms, and then Redis is not called for 5 seconds. After that a single request tries it again, and success restores the shared limits without a restart. Refusing logins instead would turn a Redis outage into a full outage.

**A request with an unknown IP is still limited.** All such requests share one group. IPv6 addresses are grouped by /64, because one client usually owns the whole network.

**`X-Forwarded-For` is read only from `ReverseProxy:TrustedNetworks`.** The list is empty by default and the header is then ignored. The ASP.NET Core middleware trusts everyone when its own lists are empty, so it is enabled only when networks are configured. `ASPNETCORE_FORWARDEDHEADERS_ENABLED` has the same effect and prevents startup.

**At most 4 simultaneous Argon2id computations and 32 waiting, per instance.** Each one takes 19 MiB. When the queue is full, the response is 503 `server_busy` with `Retry-After`, because the overload is not caused by that client.

**One origin list, `Cors:AllowedOrigins`.** It serves both CORS and the `Origin` check on refresh and logout, so the two cannot diverge. CORS runs before the rate limits, otherwise a browser could not read a 429 response.

**Validation is attached to the whole `/api` group.** A module only registers a FluentValidation validator. If an endpoint accepts a JSON body without one, Api does not start. Unknown JSON fields are rejected everywhere.

**Request bodies are limited to 64 KB.** Only photo upload raises the limit, to 20 MB and for itself, see [0007](0007-lot-photos.md).

## Consequences

- During an attack from many IPs, the owner can log in from a known device but may get 429 on a new one while the attack continues.
- Without Redis, N instances together allow up to N times the limit, and counters start empty.
- Users behind one shared IP share its limits.
- Behind a reverse proxy, `ReverseProxy:TrustedNetworks` must be set. Otherwise all clients share the proxy's IP and its limits.
- Changing `Identity:DeviceKey` makes all device cookies invalid. Users stay signed in.
- The Content Security Policy here covers API responses only. The website needs its own.
