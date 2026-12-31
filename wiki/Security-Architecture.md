# Security

## Sessions

A session starts when someone enters a squad's join code. The server issues a signed token in an `HttpOnly`, `SameSite=Strict` cookie that lasts 12 hours. The squad and role come only from that token. Every endpoint needs a session unless it is marked `[AllowAnonymous]`.

| Secret | What it gives |
|---|---|
| Join code | Membership of one squad, with the Developer role |
| Scrum Master PIN | The Scrum Master role, for a session that already exists |
| Personal sign-in code | Access to your own 1:1 records. Doesn't change your role |
| Company account | All of this for one person, when [company sign-in](Company-Sign-In) is set up. Off by default |

The PIN is set per deployment, not per squad, and compared in constant time. Personal codes are random, stored as a SHA-256 hash and checked against the database on every use, so replacing one takes effect immediately.

If a join code leaks, select **Change join code** on the Team Roster. People already signed in stay signed in until their session ends. To end every session at once, change `SESSION_SIGNING_KEY` and restart.

## Roles

The roles below can manage sprints, the roster, 1:1 records and board connections: Scrum Master, CDL and Agile Coach. All other roles have the same access as a developer. The role menu changes what the UI shows, but only the PIN, or a role given by the company, changes what the server allows. At present, the PIN always grants the Scrum Master role.

## Squad data

Reads are limited to the session's squad by a filter in the data layer, and new records are stamped with that squad. Cached responses are kept separate by squad and by privilege.

The PIN is shared by all squads, so whoever has it can switch between them. They also see people who belong to no squad, so they can place them. Everyone else needs the join code of a squad to open it.

## The demo

Anyone can open the [demo](Demo) without a code, so it is kept apart from everything else:

- Each visitor gets a database in memory. A request with the id of a demo never has a connection to the real one.
- The id is random and only kept in the tab. The session cookie of a real squad is neither read nor changed.
- Azure DevOps, the AI providers and the transcription are replaced, so a visitor can't use our keys or make the server call an address.
- The number of demos, the size of each and how often one can be started are limited.

## What AI providers receive

| Feature | Sent | To |
|---|---|---|
| Sprint and trend analysis | Squad totals. No happiness scores or ratings | Groq or Gemini |
| Chat | The question, plus squad totals. Roster names and email addresses are removed first | Groq or Gemini |
| Analysis of one person | Nothing | |
| Voice standup | The recording and the transcript, including names | Groq only |

A chat question is free text. Personal details other than a roster name or an email address are sent as typed.

Transcripts only go to a provider with `ApprovedForPersonalData` in `AgentConfiguration.cs`. Gemini doesn't have it, because Google may use what it receives on the free plan to improve its products.

[Responsible AI](Responsible-AI) explains what the model may do, how its answers are checked and how to turn it off.

## Rate limits

| Endpoints | Limit |
|---|---|
| General | 300 requests a minute per IP address |
| Joining, PIN, sign-in and starting a demo | 5 a minute per IP address, for each endpoint |
| AI and board sync | 10 a minute per squad, with bursts up to 20 |

Limits are higher in Development.

## Attacks from the outside

| Attack | Protection |
|---|---|
| Cross-site scripting | Angular escapes everything it shows. A content security policy refuses scripts that aren't part of the build, and trusted types refuse text as HTML |
| SQL injection | Every query goes through EF Core with parameters. SQL as text is only used to change the schema, with names from the model |
| Requests from another site | The session cookie is `SameSite=Strict`, and CORS allows only the site itself |
| A stolen session | Scripts can't read the cookie, and it is only sent over HTTPS |
| Embedding in another page | `frame-ancestors 'none'` |
| Guessing codes or the PIN | Five attempts a minute, and a lock per squad after several wrong PINs |
| Harmful links | Only web addresses are accepted |
| Formulas in exports | Text that Excel would run as a formula is escaped |
| Instructions hidden in a question, a sprint name or a transcript | The model can only use the tools on a fixed list, and they only read squad figures. It can't save anything, names are removed from what a tool returns, and invented figures aren't shown |
| Large requests | 1 MB, more only where a file is expected |
| Known holes in packages | CI fails, and Dependabot proposes the update. CodeQL, which is turned on in the settings of the repository, looks for mistakes in our own code |

Public pages with ads have a looser policy, because the ads come from many addresses. Their scripts still need a random value that changes with every visit. The application itself never shows ads.

## Logs

Each request writes one line, and everything logged during it carries the same correlation id. The visitor gets the id in `X-Correlation-Id` and in error messages. In production the log is JSON, so it can be searched by field. Names, titles and codes aren't logged, with one exception: when the sample squad is created without `DemoJoinCode`, its random join code is logged once, because nobody would know it otherwise.

The same goes for traces and metrics, which are only collected when `OTEL_EXPORTER_OTLP_ENDPOINT` is set. What is asked and answered in the AI features is in neither of them.

## Caching

| What | How long |
|---|---|
| Scripts and styles, with a hash in the name | A year |
| Pictures | A day |
| Pages | Not at all, or only after asking the server |
| Answers of the API, in the browser | Not at all |
| Answers of the API, on the server | 10 to 30 seconds per squad and privilege, and gone as soon as the squad saves something |

## Reporting a vulnerability

See [SECURITY.md](https://github.com/RanjithaSavandaiah/ScrumPulse/blob/main/.github/SECURITY.md).
