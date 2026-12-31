import { RoleType } from '../core/models/scrum.models';

export interface DemoScenario {
  title: string;
  squad: 'Checkout Squad' | 'Search Squad' | 'Mobile Squad';
  /** A tab of the dashboard, or the page of the board. */
  place: string;
  /** Scrum Master unless it says something else. */
  role?: RoleType;
  look: string;
  handling: string;
}

export const BOARD_PAGE = 'board-connection';

/** What the sample squads show, in an order that works as a presentation. */
export const DEMO_SCENARIOS: readonly DemoScenario[] = [
  {
    title: 'A sprint with several problems', squad: 'Checkout Squad', place: 'overview',
    look: 'The sprint is a road from planned to done. Select the circle at the review: "Refund to a gift card" has waited there for days.',
    handling: 'The time in a stage comes from the date of each move. From two days on average the road is orange, from four it is red.'
  },
  {
    title: 'The same problem comes back', squad: 'Checkout Squad', place: 'overview',
    look: 'Below the map: "Blockers stay open too long" was there in most of the last six sprints.',
    handling: 'Eight patterns are looked for. A share needs at least four items, so one unlucky item is not a pattern.'
  },
  {
    title: 'Work in every stage', squad: 'Checkout Squad', place: 'lifecycle',
    look: 'A critical bug that arrived during the sprint, a story with tasks, a story that is too large, and one that is not ready.',
    handling: 'Only working hours count, without nights and weekends. A step without a date stays empty and is never guessed.'
  },
  {
    title: 'Pull requests of every kind', squad: 'Checkout Squad', place: 'pr-metrics',
    look: 'Merged, waiting for a review, changes requested, and one from Iron Man that was closed without merging.',
    handling: 'Comments that led to a change are counted apart from all comments, so a long discussion does not look like a bad review.'
  },
  {
    title: 'One late answer, one still in time', squad: 'Checkout Squad', place: 'blockers',
    look: 'Legal has not answered for days. The invoice service failed three hours ago.',
    handling: 'Each blocker has a limit, eight hours by default. The hours it costs are taken off the capacity of the sprint.'
  },
  {
    title: 'Somebody is away', squad: 'Checkout Squad', place: 'capacity',
    look: 'Hulk is on leave past the end of the sprint, Spider-Man took half a day, the leave of Ms. Marvel is not approved yet, and Offshore has a regional holiday that the others do not have.',
    handling: 'Only approved leave counts, only the working days inside the sprint, and half a day as half. The holiday is in the leave of Hulk, so it is not counted twice.'
  },
  {
    title: 'A standup by voice', squad: 'Checkout Squad', place: 'standup',
    look: 'Select "Log standup by voice" and take the prepared transcript. One speaker is not in the squad, and one is unclear.',
    handling: 'Nothing is saved before a person has checked it. Unknown speakers are named and never guessed, and nobody is given a mood.'
  },
  {
    title: 'Good figures, tired person', squad: 'Checkout Squad', place: 'monthly-1on1',
    look: 'Spider-Man has the best ratings and is less happy every month. No figure of the sprint shows that.',
    handling: 'Only leads and the person can read a review. It is never sent to AI, and the exports leave it out for everybody else.'
  },
  {
    title: 'What Spider-Man sees himself', squad: 'Checkout Squad', place: 'monthly-1on1', role: 'Developer',
    look: 'Sign in with the code DEMO-WEBS-R234-5678. Only his own reviews appear.',
    handling: 'A personal code is stored as a hash and checked every time. A new one replaces it at once.'
  },
  {
    title: 'From a weak start to a good squad', squad: 'Checkout Squad', place: 'team-performance',
    look: 'Little more than half was delivered at first, later everything. Smaller stories and reviews before lunch made the difference.',
    handling: 'More than 100% counts as 100%, so a very good sprint does not hide a bad one. The running sprint is not in the grade.'
  },
  {
    title: 'A squad where all goes well', squad: 'Search Squad', place: 'team-performance',
    look: 'Small stories, reviews within three hours, nothing late: A+. Compare it with the Checkout Squad.',
    handling: 'Both are measured with the same rules. Select a part of the grade to see where its points come from.'
  },
  {
    title: 'Nothing to measure yet', squad: 'Mobile Squad', place: 'team-performance',
    look: 'Star-Lord started today. There is no grade instead of a bad one.',
    handling: 'A part without data is left out. Without a finished sprint and a commitment there is nothing to grade.'
  },
  {
    title: 'Fair figures for developers', squad: 'Checkout Squad', place: 'developer-report',
    look: '"Refund a part of an order" was closed on the last day and opened again, and counts once. Ms. Marvel is listed without a position.',
    handling: 'Tasks count and not their story as well. Who was there for less than half of the sprints is not compared with the others.'
  },
  {
    title: 'An opinion without a name', squad: 'Checkout Squad', place: 'retro',
    look: 'Select Sprint 23. One card has no name on it. Of the actions, one is done and one is late.',
    handling: 'An anonymous card is stored without its author, so nobody can look it up, not even in the database.'
  },
  {
    title: 'Debt with a plan', squad: 'Checkout Squad', place: 'tech-hub',
    look: 'From critical to low, and from planned to paid off. Next to it, who shared what they learned.',
    handling: 'Each entry has hours and a sprint, so it can be planned like any other work.'
  },
  {
    title: 'Thanks that stay', squad: 'Checkout Squad', place: 'kudos',
    look: 'Nick Fury passed on what the client said about the returns.',
    handling: 'Kudos show help that no figure measures. The developer report counts them as context, not for the order.'
  },
  {
    title: 'Somebody without a squad', squad: 'Checkout Squad', place: 'roster',
    look: 'Winter Soldier belongs to no squad yet. A Scrum Master can place him.',
    handling: 'Only leads see people without a squad. Everybody else sees their own squad and nothing more.'
  },
  {
    title: 'AI that shows its sources', squad: 'Checkout Squad', place: 'ai-coach',
    look: 'Ask "How is the health score calculated?" and then "Is Spider-Man too slow?".',
    handling: 'A figure that was not looked up is not shown. Names are removed before a question is sent, and people are never judged.'
  },
  {
    title: 'Reports for management', squad: 'Checkout Squad', place: 'executive',
    look: 'The health score with its parts, two sprints next to each other, and the export for Excel and PDF.',
    handling: 'Iron Man missed one standup without being away. Hulk is on leave, so he is not expected.'
  },
  {
    title: 'A board as it is in real life', squad: 'Checkout Squad', place: BOARD_PAGE,
    look: 'Select "Sync now". The board has a column nobody has mapped, a person from another company, and a password in a title.',
    handling: 'Unknown columns are reported and not guessed, strangers are left out, and secrets are removed before anything is stored.'
  },
  {
    title: 'A file when there is no token', squad: 'Checkout Squad', place: BOARD_PAGE,
    look: 'Further down, select "Use the example". Descriptions stay here, and Loki is only sent as L.',
    handling: 'The file is masked in the browser, and you see what will be sent before it leaves the computer.'
  }
];
