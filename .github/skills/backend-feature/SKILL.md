---
name: backend-feature
description: Use when adding or changing server code in ScrumPulse - endpoints, controllers, commands, queries, handlers, services, entities, EF Core queries, migrations or background work. Covers where code belongs, current C# and ASP.NET Core patterns, security, performance and concurrency.
---

# Backend feature

## Where code belongs

| What | Where |
|---|---|
| Rule about one entity | The entity in `ScrumPulse.Domain` |
| Use case | Command or query with its handler in `ScrumPulse.Application/CQRS/<Feature>` |
| Query with filters that is used more than once | `Specifications` |
| EF Core, HTTP clients, files | `ScrumPulse.Infrastructure`, behind an interface in Application |
| Translating HTTP to a use case | Controller, which inherits from `BaseApiController` and contains no rules |

`LeavesController` with `CQRS/Leaves` is a good example to follow. `CqrsHandlerScanner` registers handlers, so don't register them by hand.

## C#

| Use | Instead of |
|---|---|
| Primary constructors | Constructors that only assign fields |
| Collection expressions `[]`, `[.. items]` | `new List<T>()`, `.ToList()` on the way to another type |
| `record` for commands, queries and DTOs | Classes with only properties |
| `Result<T>` with a `switch` and no default branch | Exceptions or `null` for an expected refusal |
| Pattern matching, `is { } value` | Chains of null checks |
| `TimeProvider` | `DateTime.UtcNow` in code that a test has to control |
| Raw string literals | Escaped quotes |
| File-scoped namespaces, usings inside | Block namespaces |

## Endpoints

- Every session can call an endpoint unless it says otherwise. Changing data of others needs `[RequireScrumMaster]`.
- `[EnableRateLimiting("ai")]` for anything that calls a paid or slow service, `"auth"` for anything where someone can guess. The rest is covered by `BaseApiController`.
- Return `Answer(result)` for a `Result<T>`, so each failure becomes the same status everywhere.
- Declare every status with `[ProducesResponseType]`.
- Every text in a request has a `[StringLength]`, every number a `[Range]` and every link a `[WebLink]`.
- A client may repeat a request. For one that creates something, use `IIdempotencyStore` as in `BlockersController`.

## Data

- Reads use `AsNoTracking()` and select only what is needed into a DTO.
- One query per list. Never query inside a loop, and never lazy-load.
- A list that can grow has a limit or pages.
- Filter, sort and count in the database, not after `ToListAsync`.
- Columns that are filtered or sorted on have an index.
- The global filter limits reads to the squad. `IgnoreQueryFilters()` needs a comment with the reason.
- Values that build on the stored one are saved with `SaveWithRetryAsync`.
- SQL is parameterised. A name of a table or column comes from the model.
- After changing an entity or its configuration, add a migration for **both** databases. The commands are in ARCHITECTURE.md. A migration must work while the previous version is still running: add first, remove in a later release.

## Asynchronous code

- Everything that waits is `async` up to the controller. No `.Result` or `.Wait()`.
- Pass `cancellationToken` on. Use `CancellationToken.None` only for work that has to finish after the caller has gone, and say why.
- Clients are registered with `AddHttpClient`, with a timeout.

## Logging

Log what someone needs to find a problem, with placeholders: `logger.LogWarning("Import of {Count} rows failed", count)`. No names, titles, tokens or addresses.

Every line carries the correlation id of the request by itself. `Error` is for what we have to repair, `Warning` for what went wrong but was handled, `Information` for what happened, `Debug` for the rest. Log an exception once, where it is handled.

Then add the tests, see [write-tests](../write-tests/SKILL.md).
