import { Article } from '../article';

export const article: Article = {
  keyPoints: [
    'A blocker with a status is easy to ignore. A blocker with a running clock is not.',
    'Count working hours, or every Monday starts with false alarms.',
    'Record why the work is blocked, not how bad it feels. The causes repeat.',
    'A time limit only works if passing it triggers one specific action by one named person.'
  ],
  intro: `
    <p>Open almost any team board and you will find a red flag, a "Blocked" column, or a sticker that means
    "this is stuck". What you will rarely find is how long it has been stuck. That missing number is the
    difference between a list people read past and a list that makes somebody pick up the phone.</p>`,
  sections: [
    {
      heading: 'Why a status is not enough',
      html: `
        <p>A status has two values: blocked, or not. So a problem raised an hour ago looks exactly like one raised
        on Tuesday. In the stand-up both get the same fifteen seconds, and the Tuesday one gets them for the fourth
        day in a row, because nothing about it looks different from yesterday.</p>
        <p>Compare two sentences:</p>
        <ul>
          <li>"I'm blocked on the client's API key."</li>
          <li>"I've been blocked on the client's API key for nineteen working hours."</li>
        </ul>
        <p>The second one carries its own argument. Nobody has to complain, exaggerate or make a case. This matters
        more than it sounds, because the most common reason a blocker stays quiet is social, not technical. Saying
        "I'm still waiting" about a colleague or a client feels like an accusation. A clock says it for you.</p>`
    },
    {
      heading: 'Why eight working hours is a sensible start',
      html: `
        <p>The exact number matters less than what it does to people's behaviour. A limit of three days gets read as
        permission to wait three days. A limit of eight working hours is roughly one working day, so any blocker
        that survives overnight is already a problem somebody has to look at.</p>
        <p>It also fits how far a blocker's damage spreads. In the first hours the person switches to something else
        and little is lost. After a day, that second task is half done as well, and you now have two unfinished items
        instead of one. Unfinished work is what slows a team down, for reasons explained in
        <a href="/blog/littles-law-for-scrum-teams">the article on Little's Law</a>.</p>
        <p>One limit does not have to fit everything. A simple version looks like this:</p>
        <table>
          <thead><tr><th scope="col">What is blocked</th><th scope="col">Limit</th><th scope="col">What happens then</th></tr></thead>
          <tbody>
            <tr><td>Something the Sprint Goal depends on</td><td>4 working hours</td><td>The Scrum Master takes it over</td></tr>
            <tr><td>Any other item in the Sprint</td><td>8 working hours</td><td>The Scrum Master contacts the person who can unblock it</td></tr>
            <tr><td>Waiting on another company</td><td>16 working hours</td><td>The delivery lead raises it with their contact</td></tr>
          </tbody>
        </table>`
    },
    {
      heading: 'Count working hours, not clock hours',
      html: `
        <p>Raise a blocker at 16:00 on Friday and look at it at 09:00 on Monday. By the clock on the wall it is 65
        hours old. In working time it is an hour or two old. Both numbers are "correct", but only one of them
        describes a delay the team could have done something about.</p>
        <p>Get this wrong and every Monday starts with a screen full of red. People learn within weeks that red means
        nothing, and the warning you built for the real problems is gone. So count only working hours, leave out
        weekends and public holidays, and for a team in two countries, use the calendar of the person who has to
        remove the blocker, not the one who is waiting.</p>`
    },
    {
      heading: 'Record the cause, not the severity',
      html: `
        <p>Many tools ask for a severity: low, medium, high. In practice that field records how frustrated somebody
        was when they filled in the form. The <em>cause</em> is far more useful, because causes repeat and can be
        removed for good. Four or five categories are enough:</p>
        <ul>
          <li><strong>Waiting for an answer:</strong> a requirement or a decision from a client or product owner.</li>
          <li><strong>Waiting for a technical decision:</strong> architecture, security or a design review.</li>
          <li><strong>Waiting for access:</strong> an environment, a permission, a licence, test data.</li>
          <li><strong>Waiting for another team or supplier:</strong> an interface, a release, a fix.</li>
        </ul>
        <p>Add up the blocked hours per cause at the end of each Sprint. Here is an <strong>example</strong>, with
        invented numbers, of what that makes visible:</p>
        <table>
          <thead><tr><th scope="col">Cause</th><th scope="col">Blockers</th><th scope="col">Hours lost</th></tr></thead>
          <tbody>
            <tr><td>Waiting for an answer</td><td>7</td><td>19</td></tr>
            <tr><td>Waiting for access</td><td>3</td><td>41</td></tr>
            <tr><td>Waiting for another team</td><td>2</td><td>12</td></tr>
          </tbody>
        </table>
        <p>Count the blockers, and unanswered questions look like the problem. Count the hours, and it is access:
        three requests cost more than everything else together. No amount of stand-up discipline fixes that. One
        conversation with whoever owns the permission process might.</p>`
    },
    {
      heading: 'Decide what happens at hour nine',
      html: `
        <p>A limit with no consequence is worse than no limit. If blockers regularly pass it and nothing changes, the
        number has taught everybody that the number does not matter. So before you switch on any clock, agree on three
        things and write them down:</p>
        <ol>
          <li><strong>Who acts.</strong> One name, not "the team".</li>
          <li><strong>What they do.</strong> "Phone the client's technical lead", not "escalate".</li>
          <li><strong>What the blocked person does meanwhile.</strong> Helping a colleague finish something is nearly
          always better than starting something new.</li>
        </ol>
        <p>The third point is the one most teams forget. Starting something new feels productive and quietly doubles
        the amount of unfinished work.</p>`
    },
    {
      heading: 'Connect the hours to your plan',
      html: `
        <p>Blocked hours are capacity you had and could not use. Subtract them, and you can explain a Sprint honestly.
        Suppose a team plans with 320 available hours and loses 40 to blockers. That is one eighth of its capacity.
        If it finishes about seven eighths of what it planned, it did not plan badly or work slowly. It was stopped.</p>
        <p>That changes the conversation with whoever asks why the Sprint "failed". Instead of defending the team, you
        can show which cause took the hours and what it would be worth to fix it.</p>`
    },
    {
      heading: 'Start tomorrow with a sheet of paper',
      html: `
        <p>You do not need software to test this. For two weeks, write down four things for every blocker: when it
        started, when it ended, the cause, and who removed it. At the end, add up the working hours per cause.</p>
        <p>Then ask one question in the retrospective: <em>what would have to be true for the biggest cause never to
        happen again?</em> If the answer is a small, concrete change, put it in the next Sprint. Removing one repeated
        cause gives back more time than asking everyone to raise blockers sooner.</p>`
    }
  ],
  sources: [
    { title: 'The Scrum Guide: the Scrum Master causes "the removal of impediments"', url: 'https://scrumguides.org/scrum-guide.html' },
    { title: 'The Kanban Guide: actively managing the items in a workflow', url: 'https://kanbanguides.org/the-kanban-guide/2025.5/' }
  ]
};
