import { Article } from '../article';

export const article: Article = {
  keyPoints: [
    'Delivery times are lopsided: many short, a few very long. Averages describe that badly.',
    'In the example here, 15 of 20 items took no longer than the average, and the slowest took 27 days.',
    'The 85th percentile turns history into a promise you can keep.',
    'A few very old items do more damage than many slightly slow ones.'
  ],
  intro: `
    <p>If nine people in a bar earn a normal salary and a billionaire walks in, the average guest becomes a millionaire.
    Nobody would use that average to decide what to charge for a beer. Yet teams use exactly this kind of average, every
    week, to tell customers when they can expect something.</p>`,
  sections: [
    {
      heading: 'Twenty items and one misleading number',
      html: `
        <p>Here are twenty finished items from an example team, with the days each one took:</p>
        <figure>
          <img src="/diagrams/cycle-time-scatter.svg" width="760" height="400" alt="Twenty dots showing how many days each item took. Most lie at five days or below, while three took 12, 19 and 27 days. Lines mark 3, 6 and 9 days.">
          <figcaption>Each dot is one item. The average of 6 days fits only one of them.</figcaption>
        </figure>
        <p>The average is six days. So you tell a colleague, "it usually takes about six days". But fifteen of the twenty
        took six days or less, half of them took three or less, and one took 27. The statement was wrong in both directions:
        too long for the normal case, and no warning at all for the bad one.</p>`
    },
    {
      heading: 'Why work is always lopsided',
      html: `
        <p>The height of people is spread evenly around the middle. Delivery times are not, for a simple reason: a task
        cannot take less than zero days, but there is no limit to how long it can take. It can only surprise you in one
        direction.</p>
        <p>Every dependency, unclear requirement and holiday pushes a few items far to the right and none to the left. So the
        average is dragged upwards by a handful of extreme cases, and it moves every time another one arrives, even if
        nothing about your normal work changed.</p>`
    },
    {
      heading: 'What a percentile says',
      html: `
        <p>Sort the items from fastest to slowest and walk along the row. The value at 50 percent is the 50th percentile: half
        were at least that fast. The value at 85 percent is the 85th percentile. For the example:</p>
        <table>
          <thead><tr><th scope="col">Percentile</th><th scope="col">Days</th><th scope="col">What you can say</th></tr></thead>
          <tbody>
            <tr><td>50th</td><td>3</td><td>"Half of our items take three days or less."</td></tr>
            <tr><td>85th</td><td>9</td><td>"In 85 out of 100 cases we finish within nine days."</td></tr>
            <tr><td>95th</td><td>19</td><td>"In very rare cases it takes more than nineteen."</td></tr>
          </tbody>
        </table>
        <p>Each line is true, and each can be used. "Nine days, and we keep that in 85 percent of cases" is something a
        colleague can plan with.</p>`
    },
    {
      heading: 'The name for this: a service level expectation',
      html: `
        <p>The Kanban Guide has a term for such a sentence, the <strong>service level expectation</strong>, or SLE. It always
        has two parts, a period of time and a probability, for example "85 percent of work items will be finished in eight
        days or less". Without the probability it is not an expectation. It is a wish.</p>
        <p>Do not confuse it with a service level <em>agreement</em>, which is a contract with consequences. An SLE is a
        forecast from your own history. When your history changes, so does the SLE, and that is allowed.</p>`
    },
    {
      heading: 'Use it while the work is still running',
      html: `
        <p>Most reports look at finished items, when it is too late to do anything. The better use is on open ones. Compare
        the <em>age</em> of each open item with your percentiles:</p>
        <ul>
          <li><strong>Older than the 50th percentile:</strong> it is no longer a quick one. Mention it in the stand-up.</li>
          <li><strong>Older than the 85th:</strong> something is wrong. Somebody should help today.</li>
          <li><strong>Older than the 95th:</strong> stop and decide. Split it, drop it or put two people on it.</li>
        </ul>
        <p>This changes the daily question from "what are you doing?" to "which item is getting old?" The second is easier to
        answer and much more useful.</p>`
    },
    {
      heading: 'Two ways people misuse percentiles',
      html: `
        <h3>Mixing different kinds of work</h3>
        <p>If you mix two-hour text changes with three-week integrations, the 85th percentile describes neither. Calculate
        them separately once you have at least about twenty of each.</p>
        <h3>Adding them up</h3>
        <p>If the design takes at most five days in 85 percent of cases, and the build at most nine, the two together do
        <em>not</em> take at most fourteen days in 85 percent of cases. Percentiles cannot be added. Measure the whole
        journey, or use a <a href="/blog/monte-carlo-forecasting">simulation</a>.</p>`
    },
    {
      heading: 'Improve the right end first',
      html: `
        <p>Suppose the example team made every normal item half a day faster. That is hard work, and customers would hardly
        notice. Suppose instead it had caught the 19- and 27-day items at day nine. The average would fall from 6 to about
        4.6 days, and the promise it can make would become far more reliable.</p>
        <p>So in the next retrospective, skip the average. Take the three slowest items and ask of each: <em>on which day did
        we know this was going wrong, and what did we do that day?</em> The gap between knowing and acting is usually where
        the improvement is.</p>`
    },
    {
      heading: 'Try it with your own numbers',
      html: `
        <p>Copy the durations of your last twenty to thirty items into the
        <a href="/tools/cycle-time-percentiles">percentile calculator</a>. It gives you the average, the percentiles and a
        ready-made sentence for your team page. Put that sentence where the people who ask you for dates can see it.</p>`
    }
  ],
  sources: [
    { title: 'The Kanban Guide: service level expectation and work item age', url: 'https://kanbanguides.org/the-kanban-guide/2025.5/' },
    { title: 'Azure DevOps: cumulative flow, lead time and cycle time guidance', url: 'https://learn.microsoft.com/en-us/azure/devops/report/dashboards/cumulative-flow-cycle-lead-time-guidance' }
  ]
};
