# Architecture

ScrumPulse is an ASP.NET Core API and an Angular single-page app, deployed together as one container.

## Projects

| Project | Contains | Depends on |
|---|---|---|
| `ScrumPulse.Domain` | Entities, enums, validation and working-hours rules | Nothing |
| `ScrumPulse.Application` | Commands, queries, DTOs, service interfaces, board import rules | Domain |
| `ScrumPulse.Infrastructure` | EF Core, metrics, exports, token signing, Azure DevOps client | Application, Domain |
| `ScrumPulse.AI` | Model providers, prompts, retrieval tools, output checks, rule-based fallback | Application, Domain |
| `ScrumPulse.Api` | Controllers, middleware, rate limits, static file hosting | All of the above |
| `ScrumPulse.UI` | Angular app | API over HTTP |

## Request pipeline

Each concern is set up in its own file under `Startup`. The order in `Program.cs` matters:

1. Exception handler, which returns problem details
2. Security headers and request logging
3. Authentication, from a signed token in an `HttpOnly` cookie
4. Rate limiting, after authentication so the AI limit can apply per squad
5. Authorization, which requires a session unless an endpoint opts out
6. Session context, which passes the squad to the data layer
7. Output cache, keyed by squad and privilege

## Squad isolation

Every entity except `Team` has a `TeamId`. A global query filter in `AppDbContext` limits reads to the squad in the session, and inserts are stamped with that squad whatever the request says. Code that needs to cross squads has to call `IgnoreQueryFilters()`.

Caches sit in front of the database, so the filter can't protect them. Anything cached must include the squad in its key, and the privilege level too if the content depends on it.

## Commands and queries

Newer features use small command and query handlers, found by `CqrsHandlerScanner` at startup. Simple CRUD controllers use `IAppDbContext` directly. Completing a work item runs as a saga, because it updates several records and has to undo them if a step fails.

A handler that can be refused returns `Result<T>`, a union of the value and a `Failure`. `Failure` is a closed record with three kinds (`Invalid`, `Missing` and `AlreadyExists`), and `BaseApiController` turns each into its HTTP status in one place.

## AI coach

1. Read squad-level figures from the database.
2. Ask Groq, then Gemini if Groq fails or has used its daily budget.
3. Reject the reply if it isn't valid, quotes a figure that isn't in the source data, or scores too low.
4. If nothing passes, use the rule-based analysis.

The UI labels which kind of analysis is shown. Insights about one person are always rule-based and never leave the application. See [Security](wiki/Security-Architecture.md) for what is sent to providers.

## Frontend

Standalone components without zone.js: a component redraws when a signal it reads changes, so anything set after a response or a timer has to be a signal. Shared data lives in NgRx, behind `ScrumStateService`; screen-specific state uses signals. Forms are signal forms: a model, and next to it the rules with their messages, most of them from `core/forms/rules.ts`. What is sent to the API is typed in `core/models/requests.ts`. Public pages are at the root, and the app itself is under `/app`.

## Database

SQLite for development and PostgreSQL in production, each with its own EF Core migrations in `ScrumPulse.Migrations.Sqlite` and `ScrumPulse.Migrations.PostgreSql`. They run when the application starts, one instance at a time.

After changing an entity or its configuration, add a migration for both. A test fails when one is missing.

```bash
dotnet tool restore
dotnet ef migrations add NameOfTheChange --project src/ScrumPulse.Migrations.PostgreSql --startup-project src/ScrumPulse.Migrations.PostgreSql
dotnet ef migrations add NameOfTheChange --project src/ScrumPulse.Migrations.Sqlite --startup-project src/ScrumPulse.Migrations.Sqlite
```

Databases from before migrations are recognised by the missing list of migrations. `DatabaseMigrator` brings them to the state of the first migration once, with `SchemaUpdater`. If that isn't possible, the application doesn't start and says what is missing. Both classes can shrink when no such database is left.

## Several people, several instances

Values that build on the stored one, such as votes, sprint points and item numbers, are saved with `SaveWithRetryAsync`: when somebody else saved first, the change is repeated on the new value. Sessions need no shared state. With more than one instance, set `MultipleInstances`, because each keeps its own response cache.
