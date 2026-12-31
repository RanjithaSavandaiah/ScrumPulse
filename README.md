# ScrumPulse

Sprint tracking for Scrum teams. ScrumPulse records standups, work items, pull request reviews, blockers and leave, and turns them into cycle times, capacity figures and a sprint health score. It can read work item history from Azure DevOps, so the team doesn't have to enter it twice.

**Live site:** <https://scrumpulse.onrender.com>. It runs on a free tier, so the first request can take a minute.

**Built with:** .NET 11, EF Core, PostgreSQL or SQLite, Angular 22, NgRx, Microsoft Agent Framework, OpenTelemetry.

## What it does

- **Overview** with the sprint as a route on a map, when it arrives, what is stuck, and patterns that keep coming back
- **Standups** with a two-minute speaker timer, and optional voice capture that you check before it is saved
- **Work items** through seven stages, from backlog to done, with a timestamp at each stage
- **Pull request and blocker tracking**, including time waiting and SLA breaches
- **Leave and capacity**, with a recommended commitment for the sprint
- **1:1 reviews**, visible only to the squad's leads and the person concerned
- **Retrospectives, kudos, technical debt and tech talks**
- **Developer report** for Scrum Masters, with the context to read it fairly and every item that was counted
- **Sprint health score**, team grade, velocity trends, and export to Excel, PDF, CSV and JSON
- **AI coach** for sprint risk and trends. Figures it makes up are not shown, and it never rates people. See [Responsible AI](wiki/Responsible-AI.md)

The [wiki](wiki/Home.md) describes each feature, the API and the security model. [ARCHITECTURE.md](ARCHITECTURE.md) explains how the code is organised.

## Try it

The [demo](https://scrumpulse.onrender.com/demo) has three sample squads and a tour of 21 situations. You can change anything, only you see it, and it starts afresh when you open it again. It works without AI and without Azure DevOps. [More about the demo](wiki/Demo.md)

## Run it locally

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) and [Node.js 22](https://nodejs.org/).

```powershell
# API on http://localhost:8080, with a first squad and a Scrum Master PIN
$env:SeedDemoData = "true"
$env:SM_PIN = "1234"
$env:DemoJoinCode = "<a code of your choice>"
dotnet run --project src/ScrumPulse.Api
```

```powershell
# UI on http://localhost:4200
cd src/ScrumPulse.UI
npm ci
npm start
```

To look around, <http://localhost:4200/demo> is enough and needs none of the variables. For a squad that stays, open <http://localhost:4200/app>, choose **Join Squad with Code** in the squad menu, and enter the code you chose. It is used when the sample squad is created, so delete `ScrumPulse.db` to choose another one.

The API creates a SQLite database on first run. Swagger is at `/swagger` in Development.

## Configuration

| Variable | Default | Purpose |
|---|---|---|
| `DatabaseProvider` | `Sqlite` | `Sqlite` or `PostgreSql` |
| `ConnectionStrings__DefaultConnection` | `Data Source=ScrumPulse.db` | Connection string, or a `postgres://` URI |
| `SESSION_SIGNING_KEY` | none | Signs session tokens and encrypts saved board tokens. Required outside Development, at least 32 characters |
| `ClientIpHeader` | none | Header in which a trusted proxy sends the visitor's address, `CF-Connecting-IP` on Render. Without it, all visitors behind the proxy share one rate limit |
| `MultipleInstances` | `false` | Set to `true` when more than one copy of the app runs. Turns off the response cache, which each copy would keep for itself |
| `SM_PIN` | none | Scrum Master PIN. Without it, nobody can switch to that role |
| `Sso__Authority`, `Sso__ClientId`, `Sso__ClientSecret` | none | Sign-in with company accounts, see [Company sign-in](wiki/Company-Sign-In.md). Off without them |
| `GROQ_API_KEY` | none | AI coach and voice standup. Optional |
| `GEMINI_API_KEY` | none | AI coach when Groq is unavailable. Not used for voice standup. Optional |
| `GROQ_MODEL`, `GEMINI_MODEL` | see `AgentConfiguration.cs` | Another model, for when a provider switches one off |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | none | Where to send traces, metrics and logs. Nothing is collected without it. The other [`OTEL_` variables](https://opentelemetry.io/docs/specs/otel/protocol/exporter/) work too |
| `SeedDemoData` | `false` | Adds a small squad that stays, for development. The demo doesn't need it |
| `DemoJoinCode` | random | Join code of that squad. A random one is written to the log |
| `PORT` | `8080` | Port the API listens on |

Without an AI key, the coach shows a rule-based analysis and voice standup is hidden.

## Tests

```powershell
dotnet test ScrumPulse.slnx

cd src/ScrumPulse.UI
npm run test:ci
npx playwright test
```

CI fails when line coverage drops below 99%. `npm run test:ci` prints the frontend figures. For the backend:

```powershell
dotnet test ScrumPulse.slnx --settings tests/ScrumPulse.Tests/coverage.runsettings --collect "XPlat Code Coverage"
```

The answers of the real models are only checked when you ask for it, because that uses the free requests:

```powershell
$env:EVALUATE_LIVE_MODELS = "true"
$env:GROQ_API_KEY = "<your key>"
dotnet test ScrumPulse.slnx --filter Category=LiveModel
```

Playwright needs the UI built and copied to `src/ScrumPulse.Api/wwwroot`, which `npm run build` does.

CI also fails when a button, field or form of the app isn't used by any end-to-end test. To see which ones are missing:

```powershell
cd src/ScrumPulse.UI
npm run build:e2e
$env:E2E_RECORDING = "handlers.txt"
npx playwright test
node scripts/e2e-coverage.mjs check dist/scrum-pulse.ui/browser handlers.txt
```

## Deployment

CI runs the backend, frontend and end-to-end tests on every pull request. A push to `main` that passes them triggers a deploy to Render, using the settings in [render.yaml](render.yaml).

Every week, a workflow looks for new major versions of .NET and Angular, and for AI models that a provider has switched off, and checks the answers of the models. For the models it needs `GROQ_API_KEY` and `GEMINI_API_KEY` as secrets of the repository.

To run the container yourself:

```powershell
docker build -t scrumpulse .
docker run -p 8080:8080 -e SESSION_SIGNING_KEY="<at least 32 random characters>" scrumpulse
```

## Public pages and ads

The articles, calculators and glossary are finished pages, so readers and search engines get them without waiting for the app. The app itself never loads ads or any other outside script.

- **Domain, AdSense publisher ID and ad unit** are in [site.config.json](src/ScrumPulse.UI/src/site.config.json). The build uses them for `ads.txt`, `robots.txt`, `sitemap.xml` and page addresses.
- **To add an article**, create a file in [posts](src/ScrumPulse.UI/src/app/marketing/blog/posts) and add it to [blog-posts.data.ts](src/ScrumPulse.UI/src/app/marketing/blog/blog-posts.data.ts).

## Known limitations

- Public holidays count for capacity, leave, forecasts and standups, but not for the time a work item spends in a stage.
- Request budgets, cached insights and open demos are held in memory and reset when the app restarts.
- Company sign-in is off by default, and has only been tested against a simulated sign-in server.

## Contributing and security

See [CONTRIBUTING.md](CONTRIBUTING.md). Report vulnerabilities as described in [SECURITY.md](.github/SECURITY.md), not in a public issue.

Maintained by [Ranjitha Savandaiah](https://github.com/RanjithaSavandaiah) ([LinkedIn](https://www.linkedin.com/in/ranjitha-savandaiah)).
