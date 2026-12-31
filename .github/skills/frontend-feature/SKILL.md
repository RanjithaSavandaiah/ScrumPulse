---
name: frontend-feature
description: Use when adding or changing anything in the Angular app of ScrumPulse (src/ScrumPulse.UI) - components, templates, forms, signals, NgRx state, routes, styling or themes. Covers current Angular patterns, performance, accessibility and security in the browser.
---

# Frontend feature

The app runs without zone.js. A component redraws when a signal it reads changes, so everything a template shows is a signal, an input or a constant.

## Where code belongs

| What | Where |
|---|---|
| Screen | `features/<name>`, loaded lazily |
| Part of one screen | `features/<name>/components` |
| Used by several screens | `core/components`, `core/pipes`, `core/directives` |
| Calculation without Angular | A function in `core/utils` or next to the feature, with its own test |
| Data several screens share | NgRx in `core/state`, read through `ScrumStateService` |
| Data of one screen | `rxResource` or `resource` in the component |
| State of one screen | `signal`, `computed`, `linkedSignal` |

## Angular

| Use | Instead of |
|---|---|
| `input()`, `output()`, `model()`, `viewChild()` | `@Input`, `@Output`, `@ViewChild` |
| `inject()` | Constructor parameters |
| `computed()` for everything that can be derived | A signal that an `effect` keeps up to date |
| `rxResource`, `resource` | `subscribe` in a component to load data |
| Signal forms with the rules of `core/forms/rules.ts` | `FormGroup`, `ngModel` |
| `@if`, `@for`, `@switch`, `@let`, `@defer` | `*ngIf`, `*ngFor`, `CommonModule` |
| `[class.active]`, `[style.width.%]` | `ngClass`, `ngStyle` |
| `takeUntilDestroyed()` for a subscription that is needed | `ngOnDestroy` with a subject |
| `readonly` for signals, `protected` for what only the template uses | Public fields |

An `effect` is for the world outside Angular: storage, the document, a library.

## Performance

- `track` by the id, not by the index or the object.
- No calls in a template except to signals and pipes. Put work in a `computed`.
- Large libraries are imported when they are needed: `await import('jspdf')`.
- Use `@defer` for what is below the first screen and expensive.
- Set the size of images, so the page doesn't jump.
- A list that can be long shows the first part and a button for the rest.

## Security

- No `innerHTML` and no `bypassSecurityTrust...`. The exceptions are the articles in this repository and the report in its sandboxed frame.
- The content security policy refuses scripts, fonts and requests from other sites. Add what you need to the build instead of loosening it. End-to-end tests fail when something is refused.
- A link that somebody enters uses the `webLink` rule.
- The session is in a cookie that scripts cannot read. Never store tokens or personal data that belongs to the server.
- Hiding a button is a courtesy. The server decides.
- A file somebody chooses is masked before it is sent, see `MaskedUploadComponent`.

## Looks and accessibility

- Colours come from the variables in `src/styles`: text and icons from `--*-text`, white text only on `--*-fill`, panels from `--bg-*`. Never a fixed colour.
- Check both themes and a width of 390 pixels.
- Buttons are `<button type="button">`, links are `<a>`. A control without text has an `aria-label`.
- Every field has a label, and a mistake is explained next to the field.
- Every request shows that it is loading, that it failed and that there is nothing.
- Give controls that tests need a `data-testid`.

Then add the tests, see [write-tests](../write-tests/SKILL.md).
