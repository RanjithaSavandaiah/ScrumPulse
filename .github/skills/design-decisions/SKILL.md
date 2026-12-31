---
name: design-decisions
description: Use when a change in ScrumPulse raises a question of design - caching, retries, concurrency, background work, calls to another service, large amounts of data, several instances, or which design pattern to use. Helps to choose the simplest design that holds under load and failure.
---

# Design decisions

Start with the question, not with the pattern. Write down in a sentence what goes wrong without it. If nothing does, leave it out.

## What is already there

| Problem | Used here | Example |
|---|---|---|
| Controllers would contain the rules | Command and query handlers behind a mediator | `CQRS/Leaves` |
| A failure has to undo earlier steps | Saga | `WorkItemCompletionSaga` |
| The same filter in several places | Specification | `DomainSpecifications` |
| Choosing an algorithm at run time | Strategy | `IInsightGenerator` |
| A provider is down or has reached its limit | Fallback chain, ending in rules without AI | `MicrosoftAgentService` |
| The same request arrives twice | Idempotency key | `BlockersController` |
| Two people save at once | Concurrency check with a repeated change | `SaveWithRetryAsync` |
| The same expensive answer for a squad | Output cache per squad and role | `TenantOutputCachePolicy` |
| Data of another squad must never leak | Global query filter | `AppDbContext` |
| An outside system has its own model | Adapter that translates at the edge | `AzureDevOpsSyncClient` |

Use these before adding something new.

## Questions to answer

**Load.** How many rows are there after two years? How many requests at the start of a working day? Work per request must not grow with the total.

**Several instances.** Would it still work with two? State in memory, timers and files are different on each. Settings such as `MultipleInstances` exist for this.

**Failure.** What does the user see when it is slow or down? Give every call to the outside a timeout. Repeat only what is safe to repeat, a few times, with growing pauses. Don't let an extra feature take the main one down.

**Repetition.** Can it run twice without doing harm?

**Caching.** What is the key? It needs the squad, the role and everything else the answer depends on. When does it become wrong, and who removes it then? Measure first; a better query often makes the cache unnecessary.

**Background work.** Does it survive a restart? If losing it is not acceptable, store the work in the database first.

**Security.** Who could misuse it, and what would they get? Ask for the least access, store the least data, and refuse when in doubt.

**Cost.** The app runs on a small free server with little memory. Stream large files, and don't hold whole tables.

## Record it

When a decision isn't obvious from the code, add a few sentences to ARCHITECTURE.md: the problem, the choice, and what it costs.
