import { Article } from '../article';

export const article: Article = {
  keyPoints: [
    'Average time to finish = work in progress ÷ items finished per day.',
    'You can halve the time an item takes without anybody working faster: open half as many.',
    'The law describes averages of the past. It is not a forecast for one item.',
    'If more is started than finished, the calculation breaks, and that is itself the warning.'
  ],
  intro: `
    <p>In 1961 a professor named John Little proved a formula so simple that people had been using it for years without
    a proof. It has three numbers, it holds for supermarkets, hospitals and software teams, and it contains the most
    useful advice about speed that most teams never hear.</p>`,
  sections: [
    {
      heading: 'The coffee shop version',
      html: `
        <p>A coffee shop serves 60 customers an hour, so one a minute. On average there are 10 people inside. How long does
        a customer spend there?</p>
        <p>Ten minutes. You did not need to follow anyone with a stopwatch: 10 people ÷ 1 per minute. That is Little's Law.
        For a team it reads:</p>
        <blockquote><p><strong>average cycle time = average work in progress ÷ average throughput</strong></p></blockquote>
        <p><em>Work in progress</em> is everything started and not finished. <em>Throughput</em> is how many items you
        finish per day. <em>Cycle time</em> is how long an item takes from start to finish.</p>`
    },
    {
      heading: 'Try it on your own board',
      html: `
        <p>Count the cards between "started" and "done". Say there are 18. Look up how many items the team finished in the
        last four weeks. Say it was 24 in 20 working days, so 1.2 per day.</p>
        <p>18 ÷ 1.2 = <strong>15 working days</strong>. That is how long an average item takes, three calendar weeks, and
        you found it without any tool. Now change one number. With nine cards open and the same 1.2 finished per day, it
        is 7.5 days. Nobody typed faster. Nobody worked late. Half as much was open at once.</p>
        <p>Most teams that want to be faster try to raise the bottom of the fraction, throughput. That is hard and slow.
        The top of the fraction, work in progress, can be changed by a decision on Monday morning.</p>`
    },
    {
      heading: 'Why fewer open items rarely means less finished',
      html: `
        <p>The usual objection is: "If we start less, we will finish less." With few people and many open items, the
        opposite is more likely. A team of six with 18 open items has three per person. At most six can be worked on at any
        moment. The other twelve are waiting while they get older, need merging again, and have to be explained in every
        stand-up.</p>
        <p>There is a limit in the other direction. With only two items for six people, somebody will be idle and throughput
        falls. A common starting point is about <strong>one item per person, or slightly fewer</strong>, so that people sometimes
        help each other. Then lower it by one each Sprint until something hurts. What hurts is your real bottleneck, and now
        you can see it.</p>`
    },
    {
      heading: 'The small print that matters',
      html: `
        <p>Little's Law is a statement about averages over a period, and it needs a few conditions to be more than a rough
        guide:</p>
        <ul>
          <li>Over the period, roughly as many items are started as finished.</li>
          <li>Everything that is started is eventually finished or explicitly removed.</li>
          <li>The amount of open work is about the same at the end as at the beginning.</li>
          <li>The three numbers use the same units and the same definition of "started" and "done".</li>
        </ul>
        <p>Many teams fail the first condition without knowing it: they start eight items a week and finish six. Then the
        pile grows every week, and so does the time everything takes. No calculation will fix that. If your numbers do not
        fit the formula, do not discard the formula. Look for the card that has been "in progress" since spring.</p>`
    },
    {
      heading: 'What it cannot tell you',
      html: `
        <p>It cannot say when <em>this</em> item will be done. An average of 15 days may hide items that took 3 and items
        that took 60. For promises about one item, use <a href="/blog/percentiles-not-averages">percentiles</a>. For a
        whole list of items, use a <a href="/blog/monte-carlo-forecasting">simulation</a>.</p>
        <p>What it can do is show the effect of a choice. "If we open four more items on top of the twelve
        we have, everything will take about a third longer." You can calculate that sentence before the meeting ends.</p>`
    },
    {
      heading: 'Three ways to use it this month',
      html: `
        <h3>In planning</h3>
        <p>Before you pull in new work, count what is still open. Eighteen open items at 1.2 per day is three weeks of
        work. A two-week Sprint is already full before anyone suggests something new.</p>
        <h3>When somebody asks for "just one more"</h3>
        <p>Say which item it should replace. If none, show what one more does to the average. The conversation moves from
        willingness to arithmetic.</p>
        <h3>In the retrospective</h3>
        <p>Draw two lines over the last ten weeks: items open, and average cycle time. They usually rise and fall together.
        Seeing your own two lines convinces a team faster than any theory.</p>`
    },
    {
      heading: 'A rule worth writing on the wall',
      html: `
        <p>Stop starting, start finishing. When you finish something, do not take the next card. Look to the right on the
        board first and ask whether you can help something reach "done". Only when the answer is no do you start something
        new.</p>
        <p>It feels slow for about a week. After that the board empties, the questions in the stand-up get shorter, and the
        formula does the rest.</p>`
    }
  ],
  sources: [
    { title: 'Little\'s law, its history and conditions', url: 'https://en.wikipedia.org/wiki/Little%27s_law' },
    { title: 'J. D. C. Little: A Proof for the Queuing Formula L = λW (1961)', url: 'https://doi.org/10.1287/opre.9.3.383' },
    { title: 'The Kanban Guide: controlling work in progress', url: 'https://kanbanguides.org/the-kanban-guide/2025.5/' }
  ]
};
