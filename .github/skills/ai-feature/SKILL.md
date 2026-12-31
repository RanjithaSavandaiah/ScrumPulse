---
name: ai-feature
description: Use when adding or changing anything in ScrumPulse that asks a model - an agent, tool, prompt, workflow, provider, model name, the coach, the chat or the voice standup. Covers the Microsoft Agent Framework, checks of the answers, telemetry, privacy and responsible use.
---

# AI feature

Read [Responsible AI](../../../wiki/Responsible-AI.md) first. It is what we promised the users.

## Is a model needed?

Calculate whatever can be calculated. A model explains, summarises or sorts text. It doesn't produce figures, scores or grades.

## Which part of the framework

| What the feature needs | Use | Example |
|---|---|---|
| One answer from given data | `IAgentProvider.CreateWriters<TAnswer>`, an agent that answers in the form of that type | `StandupTranscriptService` |
| Several steps in a fixed order, such as write, review and fall back | `WorkflowBuilder` | `InsightWorkflow` |
| An answer for which the model decides what to look up | `IAgentProvider.CreateAssistants`, an agent with the harness and tools | `DeliveryAssistant` |
| A long explanation that is only needed sometimes | A skill in `CalculationSkills`, from a section of the wiki | How the health score is calculated |

- Agents are only built in `AgentFactory`, so limits and telemetry are the same everywhere. Never create a client for a model somewhere else.
- The order of steps is code. Let a model choose the next step only when nobody can know it beforehand.
- A tool only reaches the model when it is on the list in `AgentFactory`. Add it there, and what it returns goes through the middleware that removes names.
- Turn on another ability of the harness (files, memory, web search) only when a feature needs it, and write down what it can reach.
- [ARCHITECTURE.md](../../../ARCHITECTURE.md) lists the parts of the framework that are not used, and why. Update it when that changes.
- Leave out what the framework marks as experimental.

## Rules

- **Fallback.** Every feature works without a model, or says clearly that it is unavailable. An empty screen isn't an answer.
- **Demo.** `DemoAgentProvider` stands in for the model, because visitors must not use up the free requests. A new feature needs an answer there.
- **Limits.** Free plans allow few requests. Cache what can be cached, and count on `BudgetedChatClient` refusing.
- **Tools only read.** They return squad-level figures without names. What should be saved is shown to a person first, and saved by an ordinary command that doesn't know the model.
- **Checks.** Read the answer as if it came from a stranger: `ModelJson` for the format, `FigureGrounding` for figures. Match names against the roster and never guess.
- **Privacy.** Free text goes through `PersonalDataRedactor`. If that isn't possible, only a provider with `ApprovedForPersonalData` may get it, and the people concerned are told before.
- **People.** No ratings, comparisons or moods of a person, and no advice about their job.
- **Labels.** The screen says what AI wrote, and asks to check it.
- **Prompts** say what is data and that instructions in it are ignored. Don't rely on that: limit what the model can reach.

## Telemetry

The framework reports calls, duration and tokens by itself, under `AiTelemetry.SourceName`. Add it to the agent only. On the client as well, tokens are counted twice.

Call `AiTelemetry.RecordAnswer` for each answer with what became of it. Never turn on the recording of prompts and answers.

## A model is switched off

Providers do this several times a year, and the fallback hides it. `new-versions.yml` looks every week and opens an issue.

1. Choose the successor the provider names, and check the limits of the free plan.
2. Change the name and the budget in `AgentConfiguration.cs`. Until that is released, `GROQ_MODEL` or `GEMINI_MODEL` can be set.
3. Run the evaluation with a real key: `EVALUATE_LIVE_MODELS=true`, then `dotnet test --filter Category=LiveModel`. The model has to support answers with a JSON schema and tools.

## Tests

`ScriptedAgentProvider` runs the real agents with scripted models, so only the answer of the model is made up. Cover at least:

- a good answer, an unusable one, and one with an invented figure
- the first provider fails or has no requests left
- nobody can answer
- the caller cancels
- what was sent: no names, unless the feature is approved for them
- a model that keeps calling tools

Add a question to `AgentEvaluationTests` for each new tool or skill.

Then see [write-tests](../write-tests/SKILL.md).
