---
name: upgrade-frameworks
description: Use when a new version of .NET, C#, Angular, TypeScript, Node.js or a package should be adopted in ScrumPulse, when an issue or a Dependabot pull request about a new version is handled, or when asked whether everything is up to date. Includes adopting the new language features.
---

# Upgrading

Dependabot opens pull requests for small updates every week. The workflow `new-versions.yml` opens an issue when there is a new major version of .NET or Angular, or when an AI model is gone ([ai-feature](../ai-feature/SKILL.md)). Use final releases only, no previews.

One framework at a time, each in its own pull request. Everything must be green before you start.

## .NET

1. Read the breaking changes for ASP.NET Core, EF Core and C#.
2. Change the version in `global.json`, `TargetFramework` in `Directory.Build.props`, both images in `Dockerfile`, and `dotnet-ef` in `.config/dotnet-tools.json`.
3. Update the packages: `dotnet list package --outdated`. Those of Microsoft have the same major version as .NET.
4. Build with `/warnaserror`. Fix the cause of a new warning, don't turn it off.
5. Run the tests. `DatabaseMigratorTests` shows whether EF Core sees the model differently. If so, look at the new migration before adding it.
6. Replace the old version in README.md, AGENTS.md and the skills. Search for it, also in the steps of `ci.yml`.

## Angular

1. Read the [update guide](https://angular.dev/update-guide).
2. `npx ng update @angular/core @angular/cli`, then `npx ng update @ngrx/store`. This also changes the code. One major version at a time.
3. Update `angular-eslint` to the same major version.
4. TypeScript: the version Angular supports, not the newest one.
5. Check whether the `overrides` in `package.json` are still needed.
6. `npm ci`, `npm audit`, then lint, build and all tests.

## Adopting what is new

An upgrade is finished when the code uses it:

1. Read what is new in the language and the framework.
2. For each feature that makes this code shorter, faster or safer, change **all** places. Two styles side by side are worse than the old one.
3. Use the official migration when there is one: `ng generate @angular/core:...`, `dotnet format`.
4. Add the new way, and what it replaces, to the tables in the skills [backend-feature](../backend-feature/SKILL.md) and [frontend-feature](../frontend-feature/SKILL.md).
5. If an analyzer or lint rule can enforce it, turn it on.

Leave out features that are experimental or that don't help here.

## Pull requests of Dependabot

Merge one only when its checks are green. When they fail, find out whether the update or `main` is the reason.

## If a package holds it back

Look for an update of the package that brings the old one in before using an override. If there is none, write down in the pull request what is waiting for what.
