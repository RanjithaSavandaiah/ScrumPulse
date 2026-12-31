---
name: write-tests
description: Use for every new or changed behaviour in ScrumPulse, and for every bug fix. Explains which backend (xUnit), frontend (Jasmine) and end-to-end (Playwright) tests are needed, how to write them, and how to check coverage.
---

# Tests

A change is finished when its tests are. CI refuses less than 99% of lines, and a button or field that no end-to-end test uses.

## Which tests

| Change | Backend | Frontend | End-to-end |
|---|---|---|---|
| Rule, handler or service | Yes, each outcome | - | When a user can see it |
| Endpoint | Yes, with who may not call it | The service that calls it | Through the screen |
| Component or form | - | Yes | Each control, and one failure |
| Bug | The level where it went wrong, failing without the fix | | |

Ask of every change: what if it is empty, too long, refused, done twice, done by somebody else, or fails halfway?

## In general

- Name the behaviour, so a failing test explains itself: `Import_StoresNothingReadableUnlessTheSquadAllowsIt`.
- One behaviour per test. Use a `[Theory]` or a loop for the same behaviour with other values.
- Compare with the exact result. `NotNull` alone proves little.
- Test what goes in and what comes out. Don't test private methods, or how often something was called.
- Don't test the framework, constants or simple properties to reach a number.
- Names follow the same rules as other code. Data is made up: `example.com`, Anna, Bob, Eve.
- No waiting for a fixed time, and no order between tests.

## Backend

xUnit in `tests/ScrumPulse.Tests`, in the folder of the layer.

- Handlers and services: EF Core in memory, or SQLite in memory when SQL, constraints or indexes matter.
- Permissions, status codes, cookies and limits: `ApiFactory`, which starts the real application.
- Data of a squad: also test that another squad doesn't get it.
- Time: pass a `TimeProvider`.
- Models: `ScriptedAgentProvider`. No test calls a provider.

## Frontend

Jasmine, next to the file it tests.

- `SquadHarness` in `src/app/testing` renders a component with the real store. Set data with `load()`, answer requests with `http`.
- Work through the page: click the button, read the text.
- Answer requests also with an error, and check what the user is told.
- A calculation in `core/utils` is tested directly.

## End-to-end

Playwright in `src/ScrumPulse.UI/e2e`.

- Import `test` from `./test`, not from Playwright. It records which controls were used.
- `createSquad(page)` gives each test its own squad, so tests don't get in each other's way.
- Find elements by role, label or `data-testid`, not by their position.
- Break a request with `page.route` to see what a failure looks like.
- A new screen or dialog is added to `theme-contrast.spec.ts`.

README.md shows how to run them with the list of controls that no test used.

## Check that the test works

Undo the change for a moment, or break it on purpose. The test has to fail for the right reason.
