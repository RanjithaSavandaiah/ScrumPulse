import { ArticleSummary } from './article';

/** To publish an article, add a file to ./posts and an entry here. Routes and sitemap follow from this list. */
export const BLOG_POSTS: readonly ArticleSummary[] = [
  {
    slug: 'why-busy-teams-are-slow',
    title: 'Why busy teams are slow, and the curve that proves it',
    summary: 'From 80 to 90 percent busy, output rises by an eighth while waiting more than doubles. The mathematics of queues, explained without formulas.',
    publishedOn: '2026-12-29',
    readingMinutes: 5,
    topic: 'Flow and queues',
    load: () => import('./posts/why-busy-teams-are-slow').then(file => file.article)
  },
  {
    slug: 'monte-carlo-forecasting',
    title: 'When will it be done? A better answer than dividing by velocity',
    summary: 'Planning with average velocity fails about half the time. How to give a date together with the chance of reaching it, from eight numbers you already have.',
    publishedOn: '2026-12-29',
    readingMinutes: 4,
    topic: 'Forecasting',
    load: () => import('./posts/monte-carlo-forecasting').then(file => file.article)
  },
  {
    slug: 'percentiles-not-averages',
    title: 'Stop reporting the average. Use percentiles.',
    summary: 'Delivery times are lopsided, so averages mislead. How the 85th percentile turns your history into a promise you can keep, with a worked example.',
    publishedOn: '2026-12-29',
    readingMinutes: 4,
    topic: 'Metrics',
    load: () => import('./posts/percentiles-not-averages').then(file => file.article)
  },
  {
    slug: 'littles-law-for-scrum-teams',
    title: 'Little\'s Law: how to finish sooner without working faster',
    summary: 'One formula from 1961 explains why open work makes everything slow, and how to halve your cycle time with a decision on Monday morning.',
    publishedOn: '2026-12-29',
    readingMinutes: 4,
    topic: 'Flow and queues',
    load: () => import('./posts/littles-law-for-scrum-teams').then(file => file.article)
  },
  {
    slug: 'code-review-size-and-speed',
    title: 'What Google\'s data says about fast code reviews',
    summary: 'The median change at Google was 24 lines and was reviewed in under four hours. What that means for your pull requests, and three rules to copy.',
    publishedOn: '2026-12-29',
    readingMinutes: 5,
    topic: 'Code and quality',
    load: () => import('./posts/code-review-size-and-speed').then(file => file.article)
  },
  {
    slug: 'goodharts-law-engineering-metrics',
    title: 'Goodhart\'s Law: why good metrics go bad',
    summary: 'The famous quote is not by Goodhart. What he really said, how it ruins engineering metrics, and how to give every number an opponent.',
    publishedOn: '2026-12-29',
    readingMinutes: 4,
    topic: 'Metrics',
    load: () => import('./posts/goodharts-law-engineering-metrics').then(file => file.article)
  },
  {
    slug: 'cycle-time-from-azure-devops',
    title: 'How to get honest cycle times out of Azure DevOps',
    summary: 'A widget, a query and a short script, plus the three traps that make many Azure DevOps cycle time charts quietly wrong.',
    publishedOn: '2026-12-29',
    readingMinutes: 5,
    topic: 'Tools and data',
    load: () => import('./posts/cycle-time-from-azure-devops').then(file => file.article)
  },
  {
    slug: 'what-story-points-measure',
    title: 'What story points really measure, and why their inventor is sorry',
    summary: 'Story points began as days in disguise. What velocity can and cannot tell you, and how to keep the good part of estimating without the number.',
    publishedOn: '2026-12-29',
    readingMinutes: 5,
    topic: 'Forecasting',
    load: () => import('./posts/what-story-points-measure').then(file => file.article)
  },
  {
    slug: 'sprint-capacity-planning',
    title: 'Sprint capacity: why six people and ten days are not 480 hours',
    summary: 'From the calendar to real working hours in five steps, the four classic mistakes with leave, and a ten-minute checklist for planning.',
    publishedOn: '2026-12-29',
    readingMinutes: 5,
    topic: 'Forecasting',
    load: () => import('./posts/sprint-capacity-planning').then(file => file.article)
  },
  {
    slug: 'technical-debt-in-business-terms',
    title: 'How to explain technical debt so that it gets approved',
    summary: 'Ugly code nobody touches costs nothing. How to find the debt with the highest interest, and the sentence that convinces a manager.',
    publishedOn: '2026-12-29',
    readingMinutes: 5,
    topic: 'Code and quality',
    load: () => import('./posts/technical-debt-in-business-terms').then(file => file.article)
  },
  {
    slug: 'retrospectives-that-change-something',
    title: 'Retrospectives that change something',
    summary: 'Most retrospective actions are never done. A five-minute test, one tiny change per Sprint, and a 60-minute plan that gets real results.',
    publishedOn: '2026-12-29',
    readingMinutes: 5,
    topic: 'Scrum practice',
    load: () => import('./posts/retrospectives-that-change-something').then(file => file.article)
  },
  {
    slug: 'dora-metrics-for-scrum-teams',
    title: 'The five DORA metrics, and what most guides get wrong',
    summary: 'There are five now, not four, and MTTR is gone. The current DORA model explained for Scrum teams, including its blind spot.',
    publishedOn: '2026-12-29',
    readingMinutes: 4,
    topic: 'Metrics',
    load: () => import('./posts/dora-metrics-for-scrum-teams').then(file => file.article)
  },
  {
    slug: 'sprint-goals-that-guide-decisions',
    title: 'How to write a Sprint Goal that survives day six',
    summary: '"Finish these nine tickets" is not a goal. Three questions that find a real one, examples of bad and better goals, and a template to borrow.',
    publishedOn: '2026-12-29',
    readingMinutes: 5,
    topic: 'Scrum practice',
    load: () => import('./posts/sprint-goals-that-guide-decisions').then(file => file.article)
  },
  {
    slug: 'reading-a-burndown-chart',
    title: 'How to read a burndown chart: six shapes and what they mean',
    summary: 'The cliff, the plateau, the line that is too smooth. What the shape of a burndown says in the first week, and when a burn-up is better.',
    publishedOn: '2026-12-29',
    readingMinutes: 4,
    topic: 'Metrics',
    load: () => import('./posts/reading-a-burndown-chart').then(file => file.article)
  },
  {
    slug: 'definition-of-ready-and-done',
    title: 'Definition of Ready and Definition of Done are not twins',
    summary: 'One is a rule in Scrum and the other is not in the guide at all. What belongs in each, and how a strict Definition of Ready brings back the waterfall.',
    publishedOn: '2026-12-29',
    readingMinutes: 5,
    topic: 'Scrum practice',
    load: () => import('./posts/definition-of-ready-and-done').then(file => file.article)
  },
  {
    slug: 'ai-summaries-you-can-trust',
    title: 'Five rules for AI summaries of your team\'s work',
    summary: 'A language model invents figures as fluently as it reports them. Five rules for using AI on delivery data without false numbers or leaked names.',
    publishedOn: '2026-12-29',
    readingMinutes: 5,
    topic: 'Tools and data',
    load: () => import('./posts/ai-summaries-you-can-trust').then(file => file.article)
  },
  {
    slug: 'blocker-sla-why-eight-hours',
    title: 'Give every blocker a clock: the eight-hour rule',
    summary: 'Most teams track that work is blocked, not for how long. How a working-hours limit changes who acts, when, and what you learn from it.',
    publishedOn: '2026-09-02',
    updatedOn: '2026-12-29',
    readingMinutes: 5,
    topic: 'Flow and queues',
    load: () => import('./posts/blocker-sla-why-eight-hours').then(file => file.article)
  },
  {
    slug: 'say-do-ratio-honest-forecasting',
    title: 'The say-do ratio is a forecast, not a school report',
    summary: 'Planned against delivered is the most misused number in Scrum. Why chasing 100 percent ruins it, and how to present it so that it helps.',
    publishedOn: '2026-08-21',
    updatedOn: '2026-12-29',
    readingMinutes: 5,
    topic: 'Forecasting',
    load: () => import('./posts/say-do-ratio-honest-forecasting').then(file => file.article)
  },
  {
    slug: 'cycle-time-micro-stages',
    title: 'Split cycle time into stages and find the real bottleneck',
    summary: 'One cycle time number says work is slow. Seven timestamps say where, and it is rarely the stage people expect. With a worked example.',
    publishedOn: '2026-08-07',
    updatedOn: '2026-12-29',
    readingMinutes: 4,
    topic: 'Flow and queues',
    load: () => import('./posts/cycle-time-micro-stages').then(file => file.article)
  },
  {
    slug: 'running-standups-across-timezones',
    title: 'Stand-ups across time zones: protect the hours you share',
    summary: 'How to run a daily stand-up when half the team is about to go home: written status, a board read from right to left, and handovers that work.',
    publishedOn: '2026-07-19',
    updatedOn: '2026-12-29',
    readingMinutes: 5,
    topic: 'Scrum practice',
    load: () => import('./posts/running-standups-across-timezones').then(file => file.article)
  }
];

export function findPostBySlug(slug: string): ArticleSummary | undefined {
  return BLOG_POSTS.find(post => post.slug === slug);
}

/** Always three, from other topics if necessary. */
export function relatedPosts(slug: string): ArticleSummary[] {
  const topic = findPostBySlug(slug)?.topic;
  const others = BLOG_POSTS.filter(post => post.slug !== slug);
  return [...others.filter(post => post.topic === topic), ...others.filter(post => post.topic !== topic)].slice(0, 3);
}
