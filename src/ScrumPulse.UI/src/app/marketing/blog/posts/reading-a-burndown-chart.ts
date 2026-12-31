import { Article } from '../article';

export const article: Article = {
  keyPoints: [
    'Burndown charts were never compulsory in modern Scrum. They are one option among several.',
    'The shape tells you more than the final value. Six shapes cover nearly everything.',
    'A burndown cannot show added work. A burn-up can, which often makes it the better choice.',
    'A line that follows the ideal exactly is not good news. It is usually made up.'
  ],
  intro: `
    <p>A burndown chart is the most common picture in Scrum and one of the least understood. Most people look at one thing only: is
    the line at zero on the last day? By then it is too late to learn from it. The useful information is in the shape, and it is
    visible in the first week.</p>`,
  sections: [
    {
      heading: 'What it shows, and what it hides',
      html: `
        <p>The vertical axis is the work left, the horizontal axis is time. The straight line from top left to bottom right is the
        "ideal": the same amount every day. It is not a target. It is a ruler laid across the picture so that you can see how reality
        bends.</p>
        <p>The chart has a serious weakness. If the team finishes five items and five new ones arrive, the line does not move. Two very
        different stories, "nothing happened" and "we worked hard and were overrun", look the same.</p>
        <p>By the way, the Scrum Guide only mentions burndowns as one of several practices that exist to forecast progress, next to
        burn-ups and cumulative flows, and adds that they do not replace learning from what has actually happened. Nobody has to use
        one.</p>`
    },
    {
      heading: 'Six shapes to recognise',
      html: `
        <figure>
          <img src="/diagrams/burndown-shapes.svg" width="760" height="400" alt="Six small burndown charts: healthy, cliff, flat start, climb, plateau and too smooth, each with its usual cause.">
          <figcaption>The dashed line is the ideal. The coloured line is what happened.</figcaption>
        </figure>
        <h3>Healthy</h3>
        <p>Small steps from day two or three, wobbling around the ideal. Items are small, and they are really finished along the way.</p>
        <h3>The cliff</h3>
        <p>Flat for days, then almost straight down at the end. The work was not idle. It was waiting for a single gate, usually testing
        or a release, that opens once per Sprint. If that gate reveals a problem, there is no time left to fix it.</p>
        <h3>The flat start</h3>
        <p>Nothing for the first third. The items were not understood, access was missing, or the last Sprint's work was still being
        finished. Look at what people did on days one to three. It was rarely nothing.</p>
        <h3>The climb</h3>
        <p>The line goes up. Work was added after planning. Sometimes that is right. If it happens every Sprint, your plan should
        reserve room for it.</p>
        <h3>The plateau</h3>
        <p>A good start, then a standstill. Often a single blocker with everything else behind it. A plateau of two days belongs in the
        next stand-up, not in the retrospective.</p>
        <h3>Too smooth</h3>
        <p>The line lies exactly on the ideal. Real work is not like that. Somebody is lowering the remaining hours so the chart looks
        right. Do not ask who. Ask what they are afraid of.</p>`
    },
    {
      heading: 'Day three, day five, day eight',
      html: `
        <p>Look at the chart at three moments in a ten-day Sprint, with one question each:</p>
        <ul>
          <li><strong>Day 3:</strong> Is anything finished at all? If not, the items are too large. Split one today.</li>
          <li><strong>Day 5:</strong> If it continues like this, where do we land? Talk to the product owner <em>now</em> about what to
          leave out. Half-way through, that is a calm conversation. On day nine it is a confession.</li>
          <li><strong>Day 8:</strong> What can really be finished? Everyone works on that, and nothing new is started.</li>
        </ul>`
    },
    {
      heading: 'Why a burn-up is often better',
      html: `
        <p>Turn the chart over. One line shows the work finished and rises. A second line shows the total planned. The distance between
        them is what remains.</p>
        <p>Now the two stories from the beginning look different. If work is added, the <em>upper</em> line rises while the lower one
        keeps climbing. The team is not slow. The target moved. In discussions about scope, that one picture settles more than an
        hour of talking.</p>`
    },
    {
      heading: 'What to put on the vertical axis',
      html: `
        <p>There are three options, and one of them is best avoided:</p>
        <ul>
          <li><strong>Remaining hours</strong> need daily updates that everyone dislikes, and they measure opinions. They are the main
          source of lines that are "too smooth".</li>
          <li><strong>Points</strong> work if they only count when an item is done. No partial credit.</li>
          <li><strong>Number of items</strong> is the simplest and hardest to dispute. If your items are of similar size, use this.</li>
        </ul>
        <p>The unit matters less than the rule that only finished work counts. An item at 90 percent is an open item.</p>`
    },
    {
      heading: 'When you want to see further',
      html: `
        <p>A burndown shows <em>that</em> it is stuck, not <em>where</em>. For that there is the cumulative flow diagram. It shows how
        many items are in each stage on each day, and a stage that is jammed becomes a band that gets wider:</p>
        <figure>
          <img src="/diagrams/cumulative-flow.svg" width="760" height="400" alt="Cumulative flow diagram. From day nine the band for items in review grows wider while finished items level off.">
          <figcaption>From day 9, items pile up in review. You see it days before anyone reports a delay.</figcaption>
        </figure>
        <p>Azure DevOps and Jira both include this diagram. Look for a band that widens, and you have found the bottleneck. Then
        <a href="/blog/why-busy-teams-are-slow">this article</a> explains what to do about it.</p>`
    },
    {
      heading: 'Who the chart belongs to',
      html: `
        <p>The team. A burndown that is sent to managers every day becomes an instrument for looking good, and you will get to know the
        sixth shape very well. Show outsiders whether the goal is still within reach and what you need from them. Keep the zigzag line
        for yourselves. It is a tool for thinking, and thinking is allowed to look untidy.</p>`
    }
  ],
  sources: [
    { title: 'The Scrum Guide: practices to forecast progress', url: 'https://scrumguides.org/scrum-guide.html' },
    { title: 'Azure DevOps: cumulative flow guidance', url: 'https://learn.microsoft.com/en-us/azure/devops/report/dashboards/cumulative-flow-cycle-lead-time-guidance' }
  ]
};
