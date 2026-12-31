import { Article } from '../article';

export const article: Article = {
  keyPoints: [
    'Waiting time does not grow in a straight line. It explodes as people approach full occupancy.',
    'From 80 to 90 percent busy, output rises by an eighth while waiting more than doubles.',
    'Uneven work makes it worse, so small, similar items are a speed improvement in themselves.',
    'Slack is not waste. It is what makes a team responsive.'
  ],
  intro: `
    <p>A manager looks at the team's calendar and sees that everyone is fully booked. Good, no wasted time. In the same
    week, a two-hour change takes nine days to reach a customer. These are not two separate facts. The first one causes
    the second, and you can calculate by how much.</p>`,
  sections: [
    {
      heading: 'The motorway you already understand',
      html: `
        <p>A motorway at half its capacity flows freely. At 70 percent it still flows. Somewhere above that, one driver
        brakes, and a queue forms that takes an hour to clear although nothing really happened. Nobody would measure the
        success of a motorway by how many cars fit on it bumper to bumper. A full road is a car park.</p>
        <p>People and teams follow the same rule. We just measure them differently, and praise them for being full.</p>`
    },
    {
      heading: 'The curve that explains your week',
      html: `
        <p>Queueing theory has studied this for more than a century, starting with telephone exchanges. For the simplest
        case, one person handling work that arrives at irregular times, the average waiting time is the time the work takes
        multiplied by <strong>u / (1 − u)</strong>, where u is the share of time the person is occupied.</p>
        <figure>
          <img src="/diagrams/utilisation-and-waiting.svg" width="760" height="400" alt="Curve of average waiting time against how busy a person is. It is 1.5 times the work at 60 percent, 4 times at 80 percent, 9 times at 90 percent and 19 times at 95 percent.">
          <figcaption>Average waiting time for one person with irregular work (the M/M/1 queue).</figcaption>
        </figure>
        <p>Say a code review takes one hour. If the reviewer is 60 percent occupied, a request waits about an hour and a
        half. At 80 percent, four hours. At 90 percent, nine hours, more than a working day. At 95 percent, nineteen.
        The review itself still takes one hour in every case.</p>`
    },
    {
      heading: 'The most expensive ten percent you can buy',
      html: `
        <p>Look at the step from 80 to 90 percent. The person now does an eighth more work. Everyone else waits more than
        twice as long. From 90 to 95 percent, output rises by about six percent and waiting doubles again.</p>
        <p>This is why "we just need to use the remaining capacity" backfires. On a spreadsheet that remaining ten percent
        looks like free money. In reality it was the shock absorber, and you have sold it.</p>
        <p>It also explains a common puzzle: why a team that is asked to take on "just one more small project" slows down
        on everything, not only on the new work.</p>`
    },
    {
      heading: 'The second lever: irregular work',
      html: `
        <p>In 1961 the British mathematician John Kingman published an approximation that covers more realistic situations.
        It says waiting time is the product of three things:</p>
        <ol>
          <li>how busy the person is,</li>
          <li>how irregular the work is, both in when it arrives and how long it takes,</li>
          <li>how long an average piece of work takes.</li>
        </ol>
        <p>They are multiplied, so you can attack any of the three. Few managers know about the second. Halve
        that factor and you halve the waiting, with the same people working exactly as much as before.</p>
        <p>What makes work irregular? A backlog where one item takes two hours and the next three weeks. Requests that all
        arrive on the last day of the month. Six changes released together. Making items <strong>small and similar in
        size</strong> is therefore not a matter of tidiness. It directly shortens the queue.</p>`
    },
    {
      heading: 'Where the queues hide',
      html: `
        <p>The busiest person is usually the one with the most knowledge: the architect who approves every design, the only
        person who can deploy, the tester who serves two teams. The queue in front of them is invisible, because it is made
        of e-mails, messages and cards in a column called "In review". Look for these signs:</p>
        <ul>
          <li>A name that comes up whenever you ask "what are we waiting for?"</li>
          <li>Somebody who apologises for being late with everything and works in the evening.</li>
          <li>A column on the board that is always full, while the one after it is often empty.</li>
        </ul>
        <p>That person does not need a course in time management. They need fewer things that only they can do.</p>`
    },
    {
      heading: 'What to do instead of filling every hour',
      html: `
        <ul>
          <li><strong>Plan the team to about 80 percent.</strong> The remainder is not idle time. It is for reviews,
          questions, defects and whatever arrives on Wednesday.</li>
          <li><strong>Protect the bottleneck.</strong> Take work away from the busiest person first. An hour freed there is
          worth more than an hour freed anywhere else.</li>
          <li><strong>Limit what is in progress.</strong> If the review column is full, reviewing is now everybody's next
          task. Building more only makes the queue longer.</li>
          <li><strong>Make work smaller.</strong> Smaller items are less irregular and get through faster.</li>
          <li><strong>Teach a second person.</strong> Two people sharing one queue do better than two people with a queue
          each, because nobody gets stuck behind one long task while the other person is free.</li>
        </ul>`
    },
    {
      heading: 'How to explain it upstairs',
      html: `
        <p>"The team needs slack" sounds like a request for a rest. Try this instead: <em>"At the moment a small change
        takes nine days, and seven of those are waiting. If we plan to 80 percent instead of 95, we deliver slightly less
        per month on paper, and each change reaches customers in a fraction of the time. Which matters more to you this
        quarter?"</em></p>
        <p>Then show the curve. It is one of the few pictures in project management that changes people's minds, because
        everybody has been stuck on that motorway.</p>`
    },
    {
      heading: 'What the formula does not say',
      html: `
        <p>The exact multiples belong to a simplified model: one person, work handled in order, random arrivals. Your team
        is messier, so do not quote "4×" as a measurement of your own reviews. What holds in general is the
        <em>shape</em>: flat for a long time, then steep. To find out where your team is on the curve, measure how long
        work waits. <a href="/blog/cycle-time-micro-stages">Splitting cycle time into stages</a> gives you that number.</p>`
    }
  ],
  sources: [
    { title: 'Kingman\'s formula (J. F. C. Kingman, 1961)', url: 'https://en.wikipedia.org/wiki/Kingman%27s_formula' },
    { title: 'The Kanban Guide: flow theory, queueing theory and controlling work in progress', url: 'https://kanbanguides.org/the-kanban-guide/2025.5/' }
  ]
};
