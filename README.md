# ScrumPulse

Sprint tracking for Scrum teams. ScrumPulse records standups, work items, pull request reviews, blockers and leave, and turns them into cycle times, capacity figures and a sprint health score. It can read work item history from Azure DevOps, so the team doesn't have to enter it twice.

**Live site:** <https://scrumpulse.onrender.com>. It runs on a free tier, so the first request can take a minute.

**Built with:** .NET 11, EF Core, PostgreSQL or SQLite, Angular 22, NgRx, Microsoft Agent Framework.

## What it does

- **Overview** with the sprint as a route on a map, when it arrives, what is stuck, and patterns that keep coming back
- **Standups** with a two-minute speaker timer and optional voice capture
- **Work items** through seven stages, from backlog to done, with a timestamp at each stage
- **Pull request and blocker tracking**, including time waiting and SLA breaches
- **Leave and capacity**, with a recommended commitment for the sprint
- **1:1 reviews**, visible only to the squad's leads and the person concerned
- **Retrospectives, kudos, technical debt and tech talks**
- **Developer report** for Scrum Masters, with the context to read it fairly and every item that was counted
- **Sprint health score**, team grade, velocity trends, and export to Excel, PDF, CSV and JSON
- **AI coach** for sprint risk and trends, with a rule-based fallback

The [wiki](wiki/Home.md) describes each feature, the API and the security model. [ARCHITECTURE.md](ARCHITECTURE.md) explains how the code is organised.

## Run it locally

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) and [Node.js 22](https://nodejs.org/).

```powershell
# API on http://localhost:8080, with sample data and a Scrum Master PIN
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

Open <http://localhost:4200/app>, choose **Join Squad with Code** in the squad menu, and enter the code you chose. It is used when the sample squad is created, so delete `ScrumPulse.db` to choose another one.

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
| `GROQ_API_KEY` | none | AI coach and voice standup. Optional |
| `GEMINI_API_KEY` | none | Used when Groq is unavailable. Optional |
| `SeedDemoData` | `false` | Adds sample data on startup |
| `DemoJoinCode` | random | Join code of the sample squad. A random one is written to the log |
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

- Public holidays aren't modelled, so they overstate capacity.
- Request budgets and cached insights are held in memory and reset when the app restarts.
- Personal sign-in uses a code issued by the Scrum Master. There is no company single sign-on yet.

## Contributing and security

See [CONTRIBUTING.md](CONTRIBUTING.md). Report vulnerabilities as described in [SECURITY.md](.github/SECURITY.md), not in a public issue.

Maintained by [Ranjitha Savandaiah](https://github.com/RanjithaSavandaiah) ([LinkedIn](https://www.linkedin.com/in/ranjitha-savandaiah)).
