# Architecture

ScrumPulse is an ASP.NET Core API and an Angular single-page app, deployed together as one container.

## Projects

| Project | Contains | Depends on |
|---|---|---|
| `ScrumPulse.Domain` | Entities, enums, validation and working-hours rules | Nothing |
| `ScrumPulse.Application` | Commands, queries, DTOs, service interfaces, board import rules | Domain |
| `ScrumPulse.Infrastructure` | EF Core, metrics, exports, token signing, Azure DevOps client | Application, Domain |
| `ScrumPulse.AI` | Agents, workflow, model providers, prompts, tools, checks of the answers, rule-based fallback | Application, Domain |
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

## AI

Built with the Microsoft Agent Framework, in `ScrumPulse.AI`. What it may and may not do is described in [Responsible AI](wiki/Responsible-AI.md).

**Providers.** Groq is asked first, then Gemini. `AgentFactory` puts every agent together in one place, with its limits, the form of its answer, the tools it may use and telemetry. `BudgetedChatClient` sits in front of each model and counts every request against the daily budget, also the extra ones an agent makes to use a tool. When a budget is used up or the provider says so, the next one is tried.

**Analysis of a sprint or of trends: a workflow.** `InsightWorkflow` writes an analysis, reviews it, and publishes it only when it passes:

```mermaid
flowchart TD
  write_1_Groq["write 1 Groq (Start)"];
  review_1_Groq["review 1 Groq"];
  publish["publish"];
  write_2_Gemini["write 2 Gemini"];
  review_2_Gemini["review 2 Gemini"];
  rules["rules"];
  write_1_Groq --> review_1_Groq;
  review_1_Groq -. conditional .-> publish;
  review_1_Groq -. conditional .-> write_2_Gemini;
  write_2_Gemini --> review_2_Gemini;
  review_2_Gemini -. conditional .-> publish;
  review_2_Gemini -. conditional .-> rules;
```

The review is code and not another model. It rejects an answer that isn't valid, quotes a figure that isn't in the source data, or is too vague. The analysis of one person has no writers in its workflow, so it is always rule-based.

**Chat: an agent with the harness.** `DeliveryAssistant` uses the harness of the framework, which runs the tools and limits how often. The tools only read, and only squad-level figures. An answer with a figure that no tool returned isn't shown.

- **Skills** explain how a score is calculated. They are the sections of the [Features](wiki/Features.md) page, built into the program, so the chat and the wiki say the same. The model sees their names and loads a text when somebody asks.
- **An allow-list** decides which tools reach the model. A tool that an update of the harness adds isn't used until somebody puts it there.
- **A function middleware** removes names from everything a tool returns, also from tools that are added later.

**Voice standup.** The model suggests who said what. Nothing is saved until the Scrum Master has checked it: `StandupTranscriptService` can't write, and `SaveReviewedStandupsCommand` doesn't know the model.

**Form of an answer.** An agent that writes gets the JSON schema of its answer from the C# type, so the model can't leave out a field. The answer is still checked, because a schema doesn't say whether it is true.

**Evaluation.** `AgentEvaluationTests` asks questions with a known result, with the evaluation of the framework. In CI against scripted models, and every week against the real ones.

### Which parts of the framework are used

| Part | Used | Why |
|---|---|---|
| Agents, tools, structured output | Yes | |
| Harness | For the chat | It limits and runs the tools |
| Skills | For the chat | Long explanations are only sent when they are needed |
| Workflow, conditional steps, diagram | For the analysis | The order is known beforehand. A test compares the diagram above with the code |
| Middleware, OpenTelemetry, evaluation | Yes | |
| Retrieval (RAG) | With tools instead of a vector search | The source is figures in a database. A query finds them exactly |
| Conversations that are saved, memory | No | Questions would be stored. Each stands on its own |
| Approval of tools | No | The tools only read. What is saved goes through a screen where a person checks it |
| Checkpoints | No | A run takes seconds, and a checkpoint would store a transcript |
| Several agents at once, handoff, group chat, Magentic | No | One question has one source. More agents mean more requests from a free plan, not better answers |
| MCP, web search, files, code interpreter, computer use | No | Nothing needs them, and each lets a hidden instruction reach further |
| Background responses | No | Needs an API that Groq and Gemini don't offer in the same way |
| Declarative agents, agent loop | No | Not finished yet in C# |
| Agent hooks, FIDES | No | Only for Python. The allow-list and the middleware do the part that is needed here |

## Demo

`/demo` gives each visitor a private copy of the sample squads. `DemoMiddleware` reads the id from the header `X-Demo` and puts the sandbox into `DemoContext`. From there on the request is handled like any other, so the demo shows the real rules. What differs is chosen in one place, where services are registered: `AppDbContext` gets the database in memory, and the model, the transcription and the board get a stand-in.

Building a copy takes the small server seconds, so `DemoSandboxes` always has the next one ready, from the start of the application on. It keeps at most 30, and removes one after three hours without use. They live in one instance. With several, a request that reaches another one gets `410 Gone`, and the app starts a new demo. What the visitor sees is described in the [wiki](wiki/Demo.md).

## Observability

Set `OTEL_EXPORTER_OTLP_ENDPOINT`, and traces, metrics and logs go to any tool that understands OpenTelemetry. A trace shows a request with its database queries, the steps of the workflow, each call of a model and each tool, with duration and tokens. Prompts and answers aren't recorded.

The counter `scrumpulse.ai.answers` says for each feature and provider how many answers were used and why others weren't: `accepted`, `unusable`, `invented_figure`, `low_score`, `failed` or `over_limit`. An alert on `failed` tells you when a provider has switched off a model. Without a tool, look for "failed for" in the log.

## Frontend

Standalone components without zone.js: a component redraws when a signal it reads changes, so anything set after a response or a timer has to be a signal. Shared data lives in NgRx, behind `ScrumStateService`; screen-specific state uses signals. Forms are signal forms: a model, and next to it the rules with their messages, most of them from `core/forms/rules.ts`. What is sent to the API is typed in `core/models/requests.ts`. Public pages are at the root, and the app itself is under `/app`. Scripts can't read the session cookie, so `loadSquad()` asks the server whether somebody is signed in before anything is loaded. A page that loads data of its own waits for `isSignedIn`, and shows `app-join-squad` otherwise. The open tab is built again when the squad changes, so a screen that loads its own figures never shows those of the squad before.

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
