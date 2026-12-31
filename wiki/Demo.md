# Demo

Open <https://scrumpulse.onrender.com/demo>, or `/demo` on your own computer. You get three made-up squads and start as their Scrum Master. No account, no code.

Select **What to look at** for 21 situations. Each opens the right screen and says what to look at and how it is handled. Start with the first and select **Next** to use it as a presentation.

## The squads

| Squad | Shows |
|---|---|
| Checkout | Every kind of problem: work that is stuck, a late answer, people away, a weak start that became better |
| Search | The same rules when all goes well, A+ |
| Mobile | A squad that started today, so there is nothing to measure yet |

The dates move along. Whenever you open the demo, it is the seventh of ten working days of the sprint.

## To try everything

| What | Value |
|---|---|
| Scrum Master PIN | `1234` |
| Personal code of Spider-Man, for **My 1:1 Reviews** | `DEMO-WEBS-R234-5678` |
| Voice standup without a microphone | **Use the prepared transcript** |
| Import without a file | **Use the example** |

## What happens to your changes

You can add, change and delete anything. Only you see it.

- Each tab has its own copy. Reloading the page keeps your changes.
- When you close the tab and open the demo again, you start from the beginning. **Start over** does the same at once.
- A browser that restores its tabs after a restart may also restore the demo. Select **Start over** then.
- A copy that isn't used for three hours is deleted. When more than 30 are open, the one that wasn't used for the longest time goes first.

## What is real and what isn't

The demo runs the same code as the app, with the same rules and permissions. Only what would leave the server is replaced:

| Part | In the demo |
|---|---|
| Database | One in the memory of the server for each visitor. It has no connection to the real one |
| Chat | Looks up the real figures of the sample squad, but recognises words instead of asking a model. It says so |
| Analysis | Rule-based |
| Voice standup | The transcript is split by fixed rules. No audio is recorded or sent |
| Azure DevOps | A made-up board. Nothing is requested from Azure |

Don't enter real data anyway. It's a public page.

## Adding to it

A new feature needs sample data, so that it can be shown. Add it to `CheckoutSquad.cs` in `src/ScrumPulse.Infrastructure/Demo`, and a situation to `demo-scenarios.ts`. `e2e/demo.spec.ts` walks through all of them and checks that each screen shows what the text promises.
