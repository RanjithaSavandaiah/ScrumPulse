# API reference

JSON over HTTP, under `/api`. Requests are authenticated by the session cookie from `POST /api/auth/join`. Swagger is available at `/swagger` in Development.

**Lead** means a Scrum Master, CDL or Agile Coach session.

## Sessions

| Endpoint | Purpose | Access |
|---|---|---|
| `POST /auth/join` | Start a session with a join code and name | Anyone |
| `GET /auth/session` | Current session | Anyone |
| `GET /auth/sso` | Go to the sign-in page of the company, when it is set up | Anyone |
| `POST /auth/verify-pin` | Switch to Scrum Master | Session |
| `PUT /auth/squad/{teamId}` | Move the session to another squad | Lead |
| `POST /auth/member` | Sign in with a personal code | Session |
| `DELETE /auth/member` | End personal sign-in | Session |
| `POST /auth/logout` | End the session | Anyone |

## Demo

| Endpoint | Purpose | Access |
|---|---|---|
| `POST /demo` | Start a demo with its own sample squads. Send the returned id as `X-Demo` with every request | Anyone |
| `DELETE /demo` | Delete the demo | Demo |

## Squads and people

| Endpoint | Purpose | Access |
|---|---|---|
| `GET /teams`, `GET /teams/{id}` | Squads. Join codes appear only to members and leads | Anyone |
| `POST /teams` | Create a squad | Lead |
| `PUT /teams/{id}` | Rename a squad | Lead |
| `POST /teams/{id}/join-code` | Replace the join code | Lead |
| `GET`, `PUT /teams/{id}/quality-gates` | Ready and done checklists | Lead to change |
| `GET`, `POST /teammembers` | Roster | Session |
| `PUT`, `DELETE /teammembers/{id}` | Edit or remove a member | Lead |
| `PUT /teammembers/{id}/squad` | Move a member to another squad, or to none | Lead |
| `POST /teammembers/{id}/sign-in-code` | Issue a personal code | Lead |

## Daily work

| Endpoint | Purpose | Access |
|---|---|---|
| `GET`, `POST /sprints` | Sprints | Session |
| `POST /sprints/{id}/activate` | Make a sprint active | Session |
| `PUT`, `DELETE /sprints/{id}` | Edit or delete | Lead |
| `GET`, `POST /workitems`, `PUT /workitems/{id}` | Work items | Session |
| `POST /workitems/{id}/advance-stage` | Move to the next stage | Session |
| `DELETE /workitems/{id}` | Delete | Lead |
| `GET`, `POST /standups`, `PUT /standups/{id}` | Standups | Session |
| `GET`, `POST /blockers`, `PUT /blockers/{id}` | Blockers | Session |
| `POST /blockers/{id}/resolve` | Resolve | Session |
| `GET`, `POST /leaves` | Leave | Session |
| `GET /leaves/capacity/{sprintId}` | Capacity for a sprint | Session |
| `GET`, `POST /holidays` | Public holidays, for everybody or for one location | Lead to change |
| `DELETE /holidays/{id}` | Remove a public holiday | Lead |
| `GET`, `POST /pull-requests` | Pull request logs | Session |
| `POST /pull-requests/sync`, `/pull-requests/import` | Load from Azure DevOps or CSV | Lead |

## Team

| Endpoint | Purpose | Access |
|---|---|---|
| `GET /my/feedback` | Your own 1:1 records | Personal sign-in |
| `/feedback` | All 1:1 records | Lead |
| `/retrospectives/cards`, `/retrospectives/actions` | Retrospective board | Session |
| `GET`, `POST /kudos` | Kudos | Session |
| `/techhub/debt`, `/techhub/talks` | Technical debt and tech talks | Session |

## Reports, AI and sync

| Endpoint | Purpose | Access |
|---|---|---|
| `GET /executive-reports/sprint/{id}` | Sprint report | Session |
| `GET /executive-reports/sprint/{id}/health` | Health score | Session |
| `GET /executive-reports/velocity-trend`, `/executive-reports/compare` | Trends and comparison | Session |
| `GET /executive-reports/sprint/{id}/export-csv` | CSV export | Session |
| `GET /executive-reports/export-json` | JSON export. 1:1 records are included only for leads | Session |
| `GET /team-performance/summary` | Growth summary and grade | Session |
| `GET /overview` | Last sync and sprint patterns | Session |
| `GET /developer-report?fromSprintId=&toSprintId=` | Figures for each developer. The last six sprints by default | Lead |
| `GET /aicoach/project/{sprintId}`, `/aicoach/company` | Sprint and trend analysis | Session |
| `GET /aicoach/individual/{memberId}` | Analysis of one person | Lead |
| `POST /aicoach/chat` | Ask a question | Session |
| `GET /standup-scribe/status` | Whether voice standup is available | Lead |
| `POST /standup-scribe/transcribe` | Turn a piece of audio into text | Lead |
| `POST /standup-scribe/draft` | Suggest updates from a transcript. Saves nothing | Lead |
| `POST /standup-scribe/save` | Save updates that were checked | Lead |
| `/board-connections/*` | Azure DevOps connection, sync and import | Lead |

`GET /healthz`, outside `/api`, reports whether the app can reach its database.
