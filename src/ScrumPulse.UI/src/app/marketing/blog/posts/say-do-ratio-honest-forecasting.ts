import { Article } from '../article';

export const article: Article = {
  keyPoints: [
    'The say-do ratio is delivered work divided by planned work. It describes the plan, not the people.',
    'The moment it becomes a score, teams promise less and the number turns useless.',
    'How steady it is matters more than how high it is.',
    'Check capacity first: many "bad" Sprints were simply short of people.'
  ],
  intro: `
    <p>The say-do ratio is what a team finished, divided by what it said it would finish. Planned thirty points and
    finished twenty-four? That is 80 percent. A child could calculate it, and most organisations use it in a way that
    destroys the only thing it is good for.</p>`,
  sections: [
    {
      heading: 'How a useful number destroys itself',
      html: `
        <p>Imagine you are asked to explain yourself every time the ratio is 80 percent, and left in peace when it is
        100. What would you do? You would promise less. So would any sensible person.</p>
        <p>Within a few Sprints the team only commits to what it is certain of. The ratio is a beautiful 100 percent
        every time, and it no longer tells you anything, because it now measures how careful the team is. Meanwhile
        the team delivers the same amount as before, or slightly less, since nobody pulls in extra work that might
        spoil the figure.</p>
        <p>This is not bad character. It is what happens to nearly every measure that gets turned into a target, a
        pattern known as <a href="/blog/goodharts-law-engineering-metrics">Goodhart's Law</a>.</p>`
    },
    {
      heading: 'A commitment that Scrum never asked for',
      html: `
        <p>Here is something many experienced Scrum teams do not know: the current Scrum Guide does not ask Developers
        to commit to a list of items. The commitment in a Sprint is the <strong>Sprint Goal</strong>. The guide speaks
        of <em>forecasts</em> when it describes how much can be done, and says plainly that scope may be renegotiated as
        the team learns more.</p>
        <p>So a Sprint in which the goal was reached and three less important items were left out is a success by
        Scrum's own definition, even if the say-do ratio says 75 percent. If your report cannot tell those two things
        apart, add a second line to it: <em>Sprint Goal reached, yes or no</em>. That one word often says more than the
        percentage.</p>`
    },
    {
      heading: 'What the ratio is actually good for',
      html: `
        <p>Its value lies in turning a plan into a realistic expectation. A team that lands near 80 percent Sprint after
        Sprint is not a team with a problem. It is a team whose plans you can read correctly: multiply by 0.8.</p>
        <p>That makes steadiness more important than height. Compare two teams over six Sprints:</p>
        <table>
          <thead><tr><th scope="col">Team</th><th scope="col">Say-do per Sprint</th><th scope="col">Average</th><th scope="col">Can you plan with it?</th></tr></thead>
          <tbody>
            <tr><td>A</td><td>78, 82, 80, 79, 83, 78</td><td>80%</td><td>Yes. Expect about four fifths.</td></tr>
            <tr><td>B</td><td>60, 125, 70, 110, 55, 120</td><td>90%</td><td>No. The next one could be anything.</td></tr>
          </tbody>
        </table>
        <p>Team B has the better average and is far harder to depend on. If you report only the average, you will praise
        the wrong team. Report the range next to it.</p>`
    },
    {
      heading: 'Check who was there before you judge',
      html: `
        <p>Most sudden drops are capacity in disguise. Take a team of six in a ten-day Sprint: 60 working days. Two
        people are away for a week, which removes 10. A public holiday removes up to 6 more. Together that is about a
        quarter of the capacity.</p>
        <p>If that team delivers 75 percent of its normal amount, it performed about as well as usual. Compare its
        points with last Sprint's, without looking at the calendar, and you will be drawing a chart of the holiday
        season. How to calculate this properly is covered in
        <a href="/blog/sprint-capacity-planning">the guide to Sprint capacity</a>, and there is a
        <a href="/tools/sprint-capacity">calculator</a> for it.</p>`
    },
    {
      heading: 'Three reasons the ratio is low, and three different fixes',
      html: `
        <p>When a ratio really is low while capacity was normal, look at <em>what</em> did not get finished. There are
        only a few patterns, and each has its own remedy:</p>
        <ul>
          <li><strong>Many items almost done.</strong> Too much was started at once. Limit work in progress and finish
          before starting. More estimating will not help.</li>
          <li><strong>Planned items pushed out by urgent ones.</strong> The plan was fine and the interruptions were not
          in it. Measure how much unplanned work arrives in a normal Sprint and leave room for that amount.</li>
          <li><strong>One or two large items not finished.</strong> The items were too big to understand. Split anything
          that cannot be finished in about three days.</li>
        </ul>
        <p>Notice that none of these is "try harder", and that a single percentage cannot tell you which one you
        have.</p>`
    },
    {
      heading: 'How to present it to management',
      html: `
        <p>Lead with what the listener can decide, not with the score. Compare:</p>
        <blockquote><p>"Our say-do ratio was 79 percent."</p></blockquote>
        <blockquote><p>"We land close to 80 percent of our plan, very consistently. We have planned 32 points, so please
        count on about 25. If you need all 32 by the end of the month, let's agree now which seven matter least."</p></blockquote>
        <p>The first sentence invites the question whose fault it was. The second invites a decision. Same data, and
        only one of them helps.</p>`
    },
    {
      heading: 'When you should worry',
      html: `
        <p>One low Sprint is noise. Look for a decline over three or more Sprints with normal capacity. That usually
        means something is slowly getting heavier: reviews taking longer, more defects coming back, or old code
        resisting every change. The ratio will not say which. It only says that it is time to look, and
        <a href="/blog/cycle-time-micro-stages">splitting cycle time into stages</a> is the quickest way to find out
        where.</p>`
    },
    {
      heading: 'A better one-page Sprint report',
      html: `
        <p>If you want to replace the lonely percentage, these five lines fit on one page and are hard to misread:</p>
        <ol>
          <li><strong>Sprint Goal:</strong> reached or not, in one sentence.</li>
          <li><strong>Capacity:</strong> the share of normal working time that was really available.</li>
          <li><strong>Delivered and planned:</strong> both numbers, with the range of the last six Sprints beside
          them.</li>
          <li><strong>Unplanned work:</strong> how much arrived after planning.</li>
          <li><strong>What we need from you:</strong> one decision or one obstacle to remove, or "nothing".</li>
        </ol>
        <p>The last line is the important one. A report that asks for something gets read.</p>`
    }
  ],
  sources: [
    { title: 'The Scrum Guide: Sprint Goal as the commitment, and "Sprint forecasts"', url: 'https://scrumguides.org/scrum-guide.html' },
    { title: 'Goodhart\'s law', url: 'https://en.wikipedia.org/wiki/Goodhart%27s_law' }
  ]
};
