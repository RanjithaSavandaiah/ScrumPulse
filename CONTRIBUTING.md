# Contributing

## Before you open a pull request

```powershell
dotnet build ScrumPulse.slnx -c Release /warnaserror
dotnet test ScrumPulse.slnx -c Release

cd src/ScrumPulse.UI
npm run lint
npm run build
npm run test:ci
```

Run `npx playwright test` as well if you changed behaviour a user can see.

## Conventions

[AGENTS.md](AGENTS.md) has the rules in short, and what checks them. AI assistants follow it too. The skills in `.github/skills` go into detail for the backend, the frontend, AI, tests, design and upgrades.

**Names** are whole words, also in lambdas and tests. Tests and the linter refuse initials.

**Backend**
- Dependencies point inwards, as described in [ARCHITECTURE.md](ARCHITECTURE.md).
- Put business rules in handlers, services or the domain, not in controllers.
- Return `Result<T>` for expected failures. It is a union of the value and a `Failure`, so handle it with a `switch` and leave out the default branch: the compiler then reports a kind you forgot. Keep exceptions for the unexpected.
- Run `dotnet format style --severity info` before you push. CI fails on old-style code.
- Pass a `CancellationToken` through async calls, and use `AsNoTracking()` for reads.
- Never read the squad or role from a request header. Use the session.

**Frontend**
- Standalone components, with signals for local state and NgRx for shared state.
- Load routed pages lazily.

**Tests**
- New behaviour needs backend, frontend and end-to-end tests. CI refuses less than 99% of lines, and controls that no end-to-end test uses.
- Backend tests are named after the behaviour, such as `Import_UpdatesWithoutLosingAMergeDate`.
- Component specs sit next to the component. End-to-end tests are in `src/ScrumPulse.UI/e2e`. Import `test` from `./test`, not from Playwright, so CI knows which controls are covered.
- A bug fix should come with a test that fails without it.

**Comments** explain why, when the code can't.

## Review checklist

- Does a new endpoint need `[RequireScrumMaster]`?
- If a response is cached, does the key include everything the content depends on?
- Does anything new send personal data to an AI provider, or let a model decide something about a person?
- Is what a model wrote checked, labelled, and saved only after a person has seen it?
- Are there secrets, or real names and data, in the change?
