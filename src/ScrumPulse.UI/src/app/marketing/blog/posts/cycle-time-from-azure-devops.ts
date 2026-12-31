import { Article } from '../article';

export const article: Article = {
  keyPoints: [
    'Azure DevOps already calculates cycle time. What matters is knowing what it counts.',
    'Items that are reopened keep counting, including the weeks in which they were closed.',
    'It counts calendar days, so weekends are included. A zero means "started and finished on the same day".',
    'For the time per state, you read an item\'s history. It takes one request and a few lines of code.'
  ],
  intro: `
    <p>Your board in Azure DevOps has recorded every movement of every card since the first day. Most teams never look at it. This guide
    shows three ways to get cycle time out, from a finished widget to a short script, and the traps that make many of these charts quietly
    wrong.</p>`,
  sections: [
    {
      heading: 'First, what is being counted?',
      html: `
        <p>Azure DevOps sorts all states, including your own, into categories: <em>Proposed</em>, <em>In Progress</em>, <em>Resolved</em>
        and <em>Completed</em>. The calculation only looks at these:</p>
        <ul>
          <li><strong>Lead time</strong> runs from the creation of an item until it reaches a Completed state.</li>
          <li><strong>Cycle time</strong> runs from the first time it enters In Progress or Resolved until it reaches Completed.</li>
        </ul>
        <p>So the name of a state is irrelevant and its category is everything. If your team has added a state "Ready for development" and
        somebody put it in the category In Progress, the clock is running while the item is still waiting to be picked up. In the Scrum
        process, "Approved" counts as Proposed and "Committed" as In Progress. Check yours in the process settings before you trust any
        chart.</p>`
    },
    {
      heading: 'Way 1: the finished widget',
      html: `
        <p>On a dashboard, choose <strong>Add a widget</strong> and then <strong>Cycle Time</strong>. Select the team, the type of work item
        and a period. Every dot is an item, and the line is a moving average.</p>
        <p>Do not look at the line. Look at the dots at the top. The average hides exactly those items you should be talking about. The
        reasons are explained in <a href="/blog/percentiles-not-averages">percentiles, not averages</a>.</p>`
    },
    {
      heading: 'Way 2: get the raw numbers',
      html: `
        <p>For your own calculations there is Analytics, which you can query with a web address. This one returns all user stories completed
        since a certain date. Put in your own organisation, project, team and date, write it on one line, and open it in a browser where you
        are signed in:</p>
        <pre><code>https://analytics.dev.azure.com/{organization}/{project}/_odata/v3.0-preview/WorkItems?
  $filter=WorkItemType eq 'User Story'
    and StateCategory eq 'Completed'
    and CompletedDate ge 2026-07-01Z
    and Teams/any(x:x/TeamName eq '{team}')
  &amp;$select=WorkItemId,Title,CycleTimeDays,LeadTimeDays</code></pre>
        <p>In the Scrum process, replace <code>User Story</code> with <code>Product Backlog Item</code>. Excel and Power BI can read the same
        address. Copy the column <code>CycleTimeDays</code> into the <a href="/tools/cycle-time-percentiles">percentile calculator</a>, and
        you have a statement you can work with in two minutes.</p>`
    },
    {
      heading: 'Three traps in these numbers',
      html: `
        <h3>Reopened items</h3>
        <p>If an item is closed in March, reopened in May and closed again, the clock runs from the first start to the <em>last</em> closing.
        The weeks in between, when nobody was thinking about it, are included. A handful of such items can ruin an average. Better to create a
        new item for new work.</p>
        <h3>Zeros</h3>
        <p>An item that enters In Progress and Completed on the same day has a cycle time of 0. Many zeros do not mean that you are fast. They
        usually mean that people move their cards once, after they have finished. The numbers are then correct and worthless.</p>
        <h3>Weekends</h3>
        <p>The values are elapsed days. Started on Friday and finished on Monday counts as about three. That is fine if you compare your own
        months with each other. It is misleading if you compare with working days from somewhere else.</p>`
    },
    {
      heading: 'Way 3: the time in every single state',
      html: `
        <p>Cycle time says how long. To find out <em>where</em>, you need the history of an item. The REST API returns it with one
        request:</p>
        <pre><code>GET https://dev.azure.com/{organization}/{project}/_apis/wit/workItems/{id}/updates?api-version=7.1</code></pre>
        <p>Every entry lists only the fields that changed. If <code>System.State</code> is among them, the item changed its state, and the date
        is in <code>System.ChangedDate</code>:</p>
        <pre><code>const moves = updates
  .filter(update =&gt; update.fields?.['System.State'])
  .map(update =&gt; ({
    state: update.fields['System.State'].newValue,
    at: new Date(update.fields['System.ChangedDate'].newValue)
  }));

const hours = {};
for (let i = 0; i &lt; moves.length - 1; i++) {
  const spent = (moves[i + 1].at - moves[i].at) / 3_600_000;
  hours[moves[i].state] = (hours[moves[i].state] ?? 0) + spent;
}</code></pre>
        <p>Do not use the field <code>revisedDate</code> for this. It tells you when an entry was <em>replaced</em> by the next one, not when it
        was made, so everything would shift by one step.</p>
        <p>Because the hours are added up per state, an item that goes back from testing to development twice is counted correctly.</p>`
    },
    {
      heading: 'A token with as few rights as possible',
      html: `
        <p>A script needs a personal access token. Create one with exactly one right, <strong>Work Items (Read)</strong>. For Analytics, add
        <strong>Analytics (Read)</strong>. Give it a short lifetime and keep it in a secret store or an environment variable, never in the
        script itself. Whoever finds a token can do everything it is allowed to do, in your name.</p>
        <p>If you have the choice, do not use a personal token for something that runs permanently. When you leave the project, the report
        stops.</p>`
    },
    {
      heading: 'Pull requests are the missing piece',
      html: `
        <p>Work item states rarely show how long a review took, because "In progress" usually covers both writing and waiting. The dates are in
        the pull requests: when they were created, when the first reviewer reacted, when they were completed. Link pull requests to work items
        consistently, and you can later put the two together. Azure DevOps can require this link with a branch policy.</p>
        <p>This is often where the biggest surprise is. <a href="/blog/cycle-time-micro-stages">Splitting cycle time into stages</a> shows what
        to do with the result.</p>`
    },
    {
      heading: 'What to do with it on Monday',
      html: `
        <ol>
          <li>Check which category each of your states belongs to.</li>
          <li>Fetch the last thirty completed items, and calculate the median and the 85th percentile.</li>
          <li>Open the three slowest and read their history together with the team.</li>
          <li>Agree on one change, and repeat this in four weeks.</li>
        </ol>
        <p>An hour of work, no new tool, and you will know more about your team's flow than most dashboards will ever tell you.</p>`
    }
  ],
  sources: [
    { title: 'Microsoft: lead time and cycle time in Azure DevOps', url: 'https://learn.microsoft.com/en-us/azure/devops/report/dashboards/cycle-time-and-lead-time' },
    { title: 'Microsoft: workflow states and state categories', url: 'https://learn.microsoft.com/en-us/azure/devops/boards/work-items/workflow-and-state-categories' },
    { title: 'Microsoft: Analytics sample queries for lead and cycle time', url: 'https://learn.microsoft.com/en-us/azure/devops/report/powerbi/sample-boards-leadcycletime' },
    { title: 'Microsoft: REST API for work item updates', url: 'https://learn.microsoft.com/en-us/rest/api/azure/devops/wit/updates/list' }
  ]
};
