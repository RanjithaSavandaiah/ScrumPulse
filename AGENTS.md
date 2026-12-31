# Working on ScrumPulse

For AI assistants, and for people who want the short version. Read this before changing code, then load the skill for the task.

ScrumPulse is an ASP.NET Core API on .NET 11 with an Angular 22 app, deployed as one container. [ARCHITECTURE.md](ARCHITECTURE.md) explains how it fits together. Read the part you are about to change.

| Task | Skill |
|---|---|
| Endpoint, command, query, entity, migration, background work | [backend-feature](.github/skills/backend-feature/SKILL.md) |
| Screen, component, form, state, styling | [frontend-feature](.github/skills/frontend-feature/SKILL.md) |
| Any new or changed behaviour | [write-tests](.github/skills/write-tests/SKILL.md) |
| Something that must scale, be cached, retried, run in the background or call another service | [design-decisions](.github/skills/design-decisions/SKILL.md) |
| Anything that asks a model: agent, tool, prompt, workflow | [ai-feature](.github/skills/ai-feature/SKILL.md) |
| New version of .NET, Angular or a package | [upgrade-frameworks](.github/skills/upgrade-frameworks/SKILL.md) |

## Before writing code

1. Find the nearest feature that does something similar and follow it. If it differs from these rules, the rules win.
2. Look for an existing helper, component or service. Add to it rather than writing a second one.
3. Decide who may do this, how much data there can be, and what happens when it fails halfway or runs twice.
4. Choose the simplest design that answers those questions.

## Rules

**Names** say what a thing holds, also in lambdas, loops, tests and templates: `workItems.Where(workItem => workItem.IsDone)`, never `w => w.IsDone`. No initials and no abbreviations such as `ctx`, `req`, `dto` or `msg`. Only real words may be short: `id`, `to`, `by`, `x`, `y`.

**Comments** explain why, when the code cannot. Don't describe what the next line does, and don't write about the change or its history.

**Current language features.** Use what the installed versions of C# and Angular offer, and don't bring back what they replaced. The skills list both.

**Patterns** are there to solve a problem in front of you. Don't add an interface with one implementation, a layer that only passes calls on, or a setting nobody asked for.

**Security**
- The squad and the role come from the session, never from a header, a query or the body.
- Validate on the server, even when the screen does it too.
- No secrets, real names or client data in code, tests, logs or commit messages.
- Personal data is never sent to an AI provider. The one exception is the transcript of a voice standup, which goes to an approved provider after the squad was told.

**AI** suggests and people decide. A model doesn't save anything, doesn't rate people and doesn't guess how they feel. Its figures are checked, and the screen says what it wrote. [Responsible AI](wiki/Responsible-AI.md) is a promise to the users: change it only together with the code.

**Tests** are part of the change: backend, frontend and end-to-end.

**The demo** shows every feature. A new one needs sample data in `CheckoutSquad.cs` and a situation in `demo-scenarios.ts`. Anything that leaves the server needs a stand-in there. [Demo](wiki/Demo.md)

**Texts** on screen are short, in plain English and in sentence case.

## What checks this

| Rule | Checked by |
|---|---|
| Every address in the API reference exists | `ApiReferenceTests` |
| No names to a model that may not get them, nothing asked or answered in telemetry | `PersonalDataBoundaryTests`, `AiTelemetryTests` |
| What a model looks up, makes up or gives away | `AgentEvaluationTests` |
| The demo never reaches real data, and shows what its tour promises | `DemoApiTests`, `demo.spec.ts` |
| The diagram of the AI workflow | `InsightWorkflowDiagramTests` |
| Names in C#, direction of dependencies, endpoints that can be cancelled | `CodingRulesTests` |
| Performance and security mistakes in C# | Analyzers in `.editorconfig`, as build errors in CI |
| Current C# style | `dotnet format style` |
| Names, signals, control flow and unsafe HTML in Angular | `npm run lint` |
| A migration for both databases | `DatabaseMigratorTests` |
| Coverage: 99% of lines in the backend and the frontend | CI |
| Every button and field is used by an end-to-end test | `scripts/e2e-coverage.mjs` |
| Contrast in the light and the dark theme | `theme-contrast.spec.ts` |
| Nothing that the content security policy refuses | `e2e/test.ts`, in every end-to-end test |
| Injection and other security mistakes in our code | CodeQL |

Never weaken a check to get a change through. If a rule is wrong for a case, make the exception as narrow as possible and give the reason next to it.

## Before you say it is done

```powershell
dotnet build ScrumPulse.slnx -c Release /warnaserror
dotnet test ScrumPulse.slnx -c Release --no-build
dotnet format style ScrumPulse.slnx --no-restore --severity info --verify-no-changes

cd src/ScrumPulse.UI
npm run lint
npm run build
npm run test:ci
npx playwright test
```

Run what the change can affect, and say which of these you didn't run. Look at a changed screen in both themes and at the width of a phone.

Don't commit or push unless you are asked to.
