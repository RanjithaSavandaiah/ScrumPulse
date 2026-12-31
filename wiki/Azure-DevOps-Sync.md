# Azure DevOps sync

The sync reads each work item's revision history and works out when it reached each stage. Two rules keep the figures honest:

- The **first** time an item enters a stage counts, so work sent back from review shows its full elapsed time.
- A skipped stage stays empty. It isn't filled in with a guess.

## Two ways to import

**Personal access token.** A Scrum Master saves a token and ScrumPulse queries the board. Later syncs fetch only recent changes, with a two-hour overlap to allow for clock differences.

**CSV file.** Useful when the client won't issue a token. A CSV has no history, so most stage times stay empty and show as not measured. Importing a file never removes times found by an earlier sync.

The file is masked in the browser before it is sent, and the screen shows the result first:

- Only the columns ScrumPulse needs are sent. Descriptions, tags, area paths, links and anything else stay on your computer.
- Titles become `Work item 1234` or `Pull request 501`. Work carried to the next sprint is still recognised.
- People and sprints are sent only by the name ScrumPulse already has. Anyone else is sent by their initials, such as `E.S.`, unless you choose who they are on the roster. That choice is kept in your browser.

To keep real names off the server altogether, put initials on the roster, such as "ES". They are matched by themselves when only one person in the file has them. With other names, such as "Developer 1", choose the matching person at the first import.

Masking can be switched off for one file. It doesn't apply to a sync with a token, because the server reads the board itself, so titles pass through its memory even when they aren't stored. States and work item types are sent as they are.

### Columns to export

In Azure DevOps, open the query, select **Column options**, add these and save. Then choose **Export to CSV**. The import screen shows the same list, and says what is missing in the file you chose.

| Column | Used for |
|---|---|
| ID | Finding the item again. Required |
| Title | Recognising work that was carried to the next sprint |
| Work Item Type | Telling stories, bugs and tasks apart |
| State | The stage. Without it, everything is in the backlog |
| Assigned To | The developer report |
| Iteration Path | The sprint. Its last part has to be the name of a sprint in ScrumPulse |
| Story Points | Velocity, and delivered against committed |
| Original Estimate | Hours in the developer report |
| Parent | Which story a task belongs to, so work is counted once |
| Priority | How urgent it is |
| Created Date | What was added during the sprint |
| Activated Date, Closed Date | Cycle time |

Some processes name a column differently, such as **Effort** or **Size** for the story points. Those names are recognised too. Export in the language English, because the names are compared.

Items are matched on their board ID, so importing twice doesn't create duplicates. Items created by hand in ScrumPulse aren't overwritten. Unknown board states and unmatched assignees are listed after each import.

Iterations with dates are added as sprints when there is none with that name. Enter their commitment by hand, because the board doesn't know it.

After an update that reads more fields, such as the parent and the original estimate, choose **Full resync** once. Otherwise only items that change from then on have them.

## What is stored

By default:

- The state and type of the story a task belongs to are stored with the task, without its title.
- Only items assigned to people on the roster, or to nobody, are imported.
- Titles are replaced with the reference, such as `AB#1234` or `Pull request #501`. Descriptions, links and review summaries from a file are dropped.
- The next sync or import also removes the title and link of a pull request that was stored with them earlier.

Two looser settings keep titles, or titles and descriptions, after removing links, secrets, email addresses and IP addresses. Descriptions are never read from a CSV.

## The token

It's encrypted with AES-256, and no endpoint returns it. The key is derived from `SESSION_SIGNING_KEY`, so after changing that variable the token has to be entered again.

Only HTTPS addresses on `dev.azure.com` or `*.visualstudio.com` are accepted, so the server can't be pointed at an internal address.
