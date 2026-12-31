import { Article } from '../article';

export const article: Article = {
  keyPoints: [
    'Dividing the backlog by average velocity gives a date you will miss about half the time.',
    'A simulation gives a date together with the chance of reaching it.',
    'Two teams with the same average can need very different deadlines.',
    'You need about eight Sprints of history, a list of numbers and no estimates at all.'
  ],
  intro: `
    <p>"When will it be done?" The usual method is to count what is left, divide it by what the team finishes in an average
    Sprint, and announce the result. Forty items left, six and a half per Sprint, so a little over six Sprints. It looks
    careful. It is close to a coin toss.</p>`,
  sections: [
    {
      heading: 'Why the average lets you down',
      html: `
        <p>An average sits in the middle. Some Sprints are better, some are worse. If you plan with it, you are assuming
        that good and bad luck will cancel out exactly, by exactly the day you promised.</p>
        <p>Here is a team that finished 6, 9, 4, 7, 8, 3, 7 and 8 items in its last eight Sprints. The average is 6.5, and
        40 ÷ 6.5 is 6.15. So "about six Sprints". We ran 200,000 simulated futures for this team. It finished within six
        Sprints in only <strong>48 percent</strong> of them.</p>`
    },
    {
      heading: 'What a simulation does',
      html: `
        <p>The method is called Monte Carlo, after the casino, and it is easier than its name. Write the results of your
        last eight Sprints on eight slips of paper and put them in a bowl. Then:</p>
        <ol>
          <li>Draw a slip. That is what the team finishes in the next Sprint. Put the slip back.</li>
          <li>Subtract it from the items left. Repeat until nothing is left. Write down how many draws it took.</li>
          <li>Start again from the beginning. Do that thousands of times.</li>
        </ol>
        <p>A computer needs a fraction of a second. You end up with thousands of possible futures, all made of things that
        really happened in your team, and you can count how many of them were finished by a certain date.</p>
        <figure>
          <img src="/diagrams/monte-carlo-forecast.svg" width="760" height="390" alt="Bar chart of simulated results for 40 items. Most runs need six or seven Sprints. 87 percent are finished within seven Sprints.">
          <figcaption>The team from the example: 48 percent of the futures finish within six Sprints, 87 percent within seven.</figcaption>
        </figure>
        <p>Now you can say something worth hearing: <em>"Seven Sprints, and we are about 87 percent sure. Six is possible, but
        that is a coin toss."</em></p>`
    },
    {
      heading: 'Same average, different deadline',
      html: `
        <p>This is the part that surprises people. Three teams each finish 6.5 items per Sprint on average, and each has 40
        items left:</p>
        <table>
          <thead><tr><th scope="col">Team</th><th scope="col">Items in the last eight Sprints</th><th scope="col">Done within 7 Sprints</th><th scope="col">Safe promise (at least 85%)</th></tr></thead>
          <tbody>
            <tr><td>Steady</td><td>6, 7, 7, 6, 7, 6, 6, 7</td><td>100%</td><td>7 Sprints</td></tr>
            <tr><td>Normal</td><td>6, 9, 4, 7, 8, 3, 7, 8</td><td>87%</td><td>7 Sprints</td></tr>
            <tr><td>Wild</td><td>2, 13, 5, 1, 12, 4, 3, 12</td><td>67%</td><td>9 Sprints</td></tr>
          </tbody>
        </table>
        <p>With two-week Sprints, the wild team has to promise a full month later than the others, although it does the same
        amount of work. That month is the price of being unpredictable. If you ever need an argument for smaller items and
        less work in progress, this is it.</p>`
    },
    {
      heading: 'You can throw the estimates away',
      html: `
        <p>The simulation counts finished <em>items</em>, not points. That seems too crude, because items differ in size. But
        the size differences are already inside your history: the Sprint with three items probably contained a monster, and it
        is one of the slips in the bowl.</p>
        <p>This works as long as future items are roughly as mixed as past ones. Test it on yourself: take data from six
        months ago, forecast the last three months, and compare the result with what happened. If counting items did as well
        as points, and it often does, you can spend the hours of estimating on something else. There is more about this in
        <a href="/blog/what-story-points-measure">what story points can and cannot do</a>.</p>`
    },
    {
      heading: 'Where forecasts go wrong',
      html: `
        <ul>
          <li><strong>The list grows.</strong> Forty items today are rarely forty items in two months. Look at how many were
          added during your last project and include that. Splitting items while you work counts as growth too.</li>
          <li><strong>The team changed.</strong> If two people left, last year's slips belong to another team. Use the most
          recent six to twelve Sprints.</li>
          <li><strong>The future is not like the past.</strong> The method knows nothing about the holiday season or a new
          technology. If you do know, adjust the number of Sprints yourself and say so.</li>
          <li><strong>Unfinished work is counted.</strong> "80 percent done" is not a finished item. Only count what met the
          Definition of Done.</li>
        </ul>`
    },
    {
      heading: 'Which percentage should you promise?',
      html: `
        <p>It depends on what being late costs. For an internal target, 50 percent is honest as long as everybody knows it
        means even odds. For a promise to a customer, 85 percent is a common choice. For something with a legal deadline, go
        for 95 or higher, and expect it to cost a few extra weeks.</p>
        <p>The useful habit is to always give two numbers: "Seven Sprints with 87 percent, eight with more than 98." The person
        asking can then decide how much certainty is worth to them. That is their job, and until now you were quietly doing it
        for them.</p>`
    },
    {
      heading: 'Do it now',
      html: `
        <p>Count how many items your team finished in each of the last eight Sprints. Count what is left. Put both in the
        <a href="/tools/sprint-forecast">Sprint forecast calculator</a>. It runs in your browser and nothing you type is
        sent anywhere.</p>
        <p>Then repeat it at the end of every Sprint. A forecast is not a promise carved in stone. It is a weather report,
        and nobody plans an outing with last month's.</p>`
    }
  ],
  sources: [
    { title: 'The Scrum Guide: "Only what has already happened may be used for forward-looking decision making"', url: 'https://scrumguides.org/scrum-guide.html' },
    { title: 'The Kanban Guide: forecasts that include a probability', url: 'https://kanbanguides.org/the-kanban-guide/2025.5/' }
  ]
};
