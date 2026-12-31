# Responsible AI

AI in ScrumPulse helps to read figures and saves typing. People decide.

## Where AI is used

| Feature | What the model does | What a person does |
|---|---|---|
| Analysis of a sprint or of trends | Explains figures that ScrumPulse has calculated | Decides whether to follow the advice |
| Chat | Looks up squad figures and answers a question | Checks the answer before acting on it |
| Voice standup | Turns speech into text and suggests who said what | Checks and corrects each update before it is saved |

Everything else, including every score and grade, is calculated with fixed rules. They are described in [Features](Features).

## What it doesn't do

- **Rate or compare people.** The analysis of one person is rule-based, and figures about one person are never sent to a model.
- **Guess how somebody feels.** The energy score in a standup comes only from the person. An update from a voice standup has none.
- **Act on its own.** The model can only read. It can't save, change or send anything.
- **Advise on hiring, pay, promotion or dismissal.** Don't use ScrumPulse for that either.

## How answers are checked

- A figure that isn't in the data of the squad is treated as invented, and the answer isn't shown.
- How a score is calculated is read from [Features](Features) and not from what a model remembers.
- An analysis that is too vague is replaced by the rule-based one.
- An analysis is labelled **AI-generated** or **Rule-based analysis**.
- Names of sprints, questions and transcripts are treated as data. Instructions hidden in them can't do harm, because the model has no access to anything but squad figures.

Every week, when the repository has a key for them, the models answer questions with a known result. `AgentEvaluationTests` checks that they look up the right figures, make none up, name nobody and follow the format. Run it before choosing another model.

The checks find wrong figures. They don't find a wrong conclusion from right figures, so read an analysis as a suggestion.

## What happens to data

- [Security](Security-Architecture) lists what each feature sends.
- Names on the roster and email addresses are removed before the coach sends anything.
- Google may use what it receives on the free plan of Gemini to improve its products. That's why transcripts, which contain names, only go to Groq.
- Prompts and answers aren't written to the log or to telemetry.

## Before your team uses it

- Ask your company whether it allows these providers, and use the [demo](Demo) until you know. It works without AI and sends nothing.
- Tell the squad before you record a standup, and accept a no. The recording can't start until you have confirmed that you told them.

## Turning it off

| What | How |
|---|---|
| All AI | Remove `GROQ_API_KEY` and `GEMINI_API_KEY`. The coach is rule-based then, and voice standup is hidden |
| Voice standup only | Set `ApprovedForPersonalData` to `false` in `AgentConfiguration.cs`, for Groq and for audio transcription |

## If something goes wrong

If an answer is harmful or shows something about a person, [write to us](https://scrumpulse.onrender.com/contact) with the time it happened.
