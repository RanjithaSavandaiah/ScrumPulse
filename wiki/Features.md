# Features

## Overview

The first tab. At the top is the pulse of the sprint: each working day beats as high as the work that moved on it, with the points finished that day and a forecast from the third day on.

Below it, the sprint is a route from planned to done. Each stage has a circle with the number of items in it, larger where there is more. Select it to let the items out, each with the initials of its person. Select one of those to see its name, the person, what it waits for and all its details. The road and the circle turn orange when work waits two days on average, and red from four days.

Choose how fast to travel to see when everything planned is done:

- **On foot:** at half the pace so far
- **By car:** at the pace so far
- **By plane:** if every day were like the best one of this sprint

The map can also be shown as a satellite picture. The city is made up. `node scripts/draw-maps.mjs` draws it, in the folder of the UI.

Next to it is what waits longest: late blockers, reviews older than a day and items that didn't move for three days.

Below are patterns of the last six sprints. A pattern is shown when it is present now or was in the last two sprints:

| Pattern | Present from |
|---|---|
| Changes during the sprint | 20% of the items were added after the first day |
| Overcommitting and carry-over | 20% of the items weren't finished in the sprint |
| Everything finishes at the end | 50% of the finished items were finished in the last two days or later |
| Done without all checks | 30% of the finished items lack a check. Only for items entered by hand |
| Pull requests wait for a review | 8 working hours on average |
| Blockers stay open too long | 34% weren't solved in time |
| Stories are too large | 15% have 13 points or more |
| Bugs reach production | 8% of the finished items are bugs from production |

A share needs at least four items. A pattern that was present in half of the sprints or more keeps coming back.

## Standups

Each person records what they did, what's next, any blockers and an energy score from 1 to 5. An update from a voice standup has no score. The whole squad can see these. The speaker timer gives each person two minutes and turns amber for the last 30 seconds.

A Scrum Master can also [capture a standup by voice](Voice-Standup).

## Work items

Items move through seven stages:

`Backlog → InProgress → PrCreated → PrApproved → Merged → InQa → Done`

Each move is timestamped, and the times between stages become the cycle-time figures. User stories need acceptance criteria before they can be saved. Each squad can set its own Definition of Ready and Definition of Done checklists.

## Pull requests and blockers

Pull request logs record review time and how many comments led to a change. They can be entered by hand, imported or synced from Azure DevOps.

A blocker has one of four causes: client clarification, architecture decision, environment access or third-party API. It breaches its SLA after eight hours by default, counted as elapsed time rather than working hours.

## Leave and capacity

Leave can be a full or half day. For each person:

```
available hours = (working days − leave days) × daily working hours × role factor
```

Working days are the days from Monday to Friday without the public holidays of that person.

The role factor is 0.75 for Scrum Masters, 0.5 for CDLs and 1 for developers and QA. Product owners, stakeholders and agile coaches aren't counted. Hours lost to blockers are then subtracted, and the total is divided by 6.5 hours per story point to give the recommended commitment.

### Public holidays

A Scrum Master enters them on the same screen under **Public holidays**: choose who has the day off, everyone or one location, and paste the list, one day on each line, such as `26 Jan 2027 Republic Day`. A preview shows how each line is understood. The location of a person is on the team roster.

A public holiday isn't a working day for the people it is for. That changes capacity, the days a leave costs, the burndown, the sprint forecast and the expected standups. The burndown and the forecast skip a day only when everybody in the squad has it off.

The times between two stages of a work item, such as review time, still include public holidays, because work can pass between people at different locations.

## Sprint health score

A weighted score out of 100:

| Part | Weight | Based on |
|---|---|---|
| Delivery | 25% | Points delivered against points committed |
| Blockers | 20% | Open blockers and SLA breaches |
| Reviews | 15% | Average pull request review time |
| Morale | 15% | Average standup energy score |
| Quality | 15% | Bugs, and defects that reached production |
| Capacity | 10% | Commitment against recommended commitment |

A part with no data doesn't lower the score, so a new sprint starts high.

## Team performance

Trends across recent sprints, with a grade from A+ to D. Only sprints that have ended count.

| Part | Weight | All points | No points |
|---|---|---|---|
| Delivery | 40% | Everything that was committed | Nothing |
| Quality | 25% | No bugs from production | 10% of the finished items |
| Reviews | 15% | Up to 8 working hours | 24 hours or more |
| Blockers | 10% | All solved in time | None |
| Mood | 10% | 5 out of 5 | 1 out of 5 |

A part without data is left out and the others weigh more. Without a commitment there is no grade. More than 100% delivered counts as 100%, so a very good sprint doesn't hide a bad one.

A+ starts at 90, A at 80, B+ at 70, B at 60 and C at 40. A squad that delivered less than 70% can't get better than B, less than 50% not better than C, and less than 25% gets a D.

## Developer report

Only for a Scrum Master. It covers any range of sprints and has two versions:

- **Management and clients:** planned work delivered, stories, bugs, time from request to done, reviews, blockers, each sprint with its goal, and everything that was delivered. It contains no names.
- **Scrum Master:** the same, and for each developer how many work items, estimated hours and pull requests they finished, with capacity after leave, reviews given, bug reports afterwards and every item that was counted.

Both can be printed or saved as a page or an Excel workbook.

- When a story has tasks, the tasks are counted and not the story. In **Work Items**, choose the story under **Part of**. A synced board has this already.
- An item that is closed on the last day of a sprint and created again in the next one counts once.
- The order is the average of the four positions. People who worked in fewer than half of the sprints have no position.

These are totals. They don't show how hard something was or who helped whom, so use them to ask questions and not to judge people.

## 1:1 reviews

Monthly feedback from the Scrum Master, CDL and client, with the person's own reflection, a rating and a happiness score. Leads see the whole squad's records. Everyone else sees only their own, after signing in with a personal code:

1. The Scrum Master opens **Team Roster** and selects **New sign-in code** on the person's card.
2. They send the code privately. It's shown once, and replaces any earlier code.
3. The person opens **My 1:1 Reviews** and enters it.

Records are read-only for the person concerned.

## AI coach

Analyses a sprint, or trends across sprints, and answers questions about the squad. Every analysis is labelled **AI-generated** or **Rule-based analysis**. Analysis of one person is rule-based and limited to leads. The coach holds no data about individuals, so it can't answer questions about them. When it can't back up an answer with figures of the squad, it says so instead. See [Responsible AI](Responsible-AI).

## Also included

- **Retrospectives** with four columns, anonymous cards, votes and tracked actions
- **Kudos** with badges and reactions
- **Tech hub** for technical debt and tech talks
- **Reports** to Excel, PDF, CSV and JSON. A standup is expected from each developer and tester on every working day without leave or a public holiday
