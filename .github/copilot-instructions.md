# Copilot instructions

Read [AGENTS.md](../AGENTS.md) before changing code. It has the rules, the checks and the skill for each kind of task.

What is forgotten most often:

- Names are whole words, also in lambdas: `workItem => workItem.IsDone`, not `w => w.IsDone`.
- New behaviour comes with backend, frontend and end-to-end tests.
- The squad and the role come from the session, never from the request.
- Pass the `cancellationToken` on, and limit every query that can return many rows.
- Angular: signals, `inject()`, signal forms, `@if` and `@for`. C#: primary constructors, collection expressions, `Result<T>` for expected failures.
