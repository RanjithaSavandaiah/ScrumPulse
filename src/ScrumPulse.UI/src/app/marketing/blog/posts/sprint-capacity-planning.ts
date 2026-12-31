import { Article } from '../article';

export const article: Article = {
  keyPoints: [
    'Six people and ten days are not 480 hours. Often it is closer to 260.',
    'Count leave only on the days that fall inside the Sprint, and only on working days.',
    'Use last Sprint\'s real result to check your calculation. It includes everything you forgot.',
    'Capacity tells you when to stop adding work. It is not a target to be filled.'
  ],
  intro: `
    <p>Sprint Planning often starts with a sentence like "we did 34 points last time, so let's take 34". Nobody mentions that
    two colleagues are away next week and that Thursday is a public holiday. Fourteen days later everyone wonders what went
    wrong. Ten minutes of arithmetic would have told them.</p>`,
  sections: [
    {
      heading: 'From the calendar to real hours',
      html: `
        <p>Let's calculate one Sprint for an example team: six people, two weeks, eight-hour days.</p>
        <table>
          <thead><tr><th scope="col">Step</th><th scope="col">Calculation</th><th scope="col">Hours left</th></tr></thead>
          <tbody>
            <tr><td>On paper</td><td>6 people × 10 days × 8 hours</td><td>480</td></tr>
            <tr><td>Public holiday</td><td>6 people × 1 day × 8 hours</td><td>432</td></tr>
            <tr><td>Leave: 4 + 2 days</td><td>6 days × 8 hours</td><td>384</td></tr>
            <tr><td>Scrum events and other meetings, 15%</td><td>384 × 0.85</td><td>326</td></tr>
            <tr><td>Reviews, questions, support, 20%</td><td>326 × 0.80</td><td>261</td></tr>
          </tbody>
        </table>
        <p>A little over half of what the paper promised. Nobody was lazy. If you plan 480 hours of work, or even 384, this
        Sprint is lost before it has begun. The
        <a href="/tools/sprint-capacity">capacity calculator</a> does these steps for you.</p>`
    },
    {
      heading: 'Why the last two steps feel wrong',
      html: `
        <p>Holidays and leave are easy to accept, because they are in the calendar. The other two feel like excuses. They are not.
        Reviewing a colleague's work, answering a question from support and explaining something to a new team member <em>are</em>
        the work. They just do not appear on the board.</p>
        <p>You do not have to guess the percentages. For one week, ask everyone to note at the end of the day how many hours they
        spent on items from the Sprint. No names in the result, only the total. Most teams are surprised, and the figure is good
        for months.</p>`
    },
    {
      heading: 'The four classic mistakes with leave',
      html: `
        <ul>
          <li><strong>Counting the whole holiday.</strong> A colleague is away for three weeks, and only the last two days
          fall into your Sprint. Then it is two days, not fifteen.</li>
          <li><strong>Counting weekends.</strong> Leave from Thursday to Tuesday is four working days, not six.</li>
          <li><strong>Forgetting half days.</strong> Four half days make two missing days.</li>
          <li><strong>Assuming people can be swapped.</strong> If the only person who knows the database is away, you have not
          lost a sixth of your capacity. For database work, you have lost all of it.</li>
        </ul>
        <p>The last one is the most expensive and never appears in a spreadsheet. So ask in planning not only <em>how much</em>
        is missing but <em>what</em> we cannot do while they are away.</p>`
    },
    {
      heading: 'Two countries, two calendars',
      html: `
        <p>A team in India and Norway has different public holidays, and different ideas of what a normal week looks like. In
        Norway, much of the country is away in July. In India, regional holidays differ between states, so even two colleagues
        in the same company can have different days off.</p>
        <p>Keep one shared list with everybody's local holidays for the next three months and look at it <em>before</em> you
        choose a Sprint Goal. It is the cheapest risk management there is.</p>`
    },
    {
      heading: 'Check the result against reality',
      html: `
        <p>Now the most useful step, which many leave out. Compare the calculation with what actually happened last time:</p>
        <ol>
          <li>Last Sprint you had 300 real hours and finished 30 points. That makes 10 hours per point.</li>
          <li>The coming Sprint has 261 hours. So expect about 26 points.</li>
          <li>Repeat after every Sprint, and use the average of the last three to smooth out luck.</li>
        </ol>
        <p>This ratio quietly contains everything you did not think of: slow test systems, unplanned defects, optimism. You do not
        need to know the reasons to plan correctly. But never publish the "10 hours per point". Someone will use it to calculate
        how much a person should achieve, and from that day your data is worthless.</p>`
    },
    {
      heading: 'Do not fill the glass to the brim',
      html: `
        <p>You have calculated 261 hours. Should you plan 261? No. The figure already leaves out meetings and support, but not
        surprises. Work that turns out harder than expected has to go somewhere, and when every hour is taken, it pushes
        everything else back. Why delays grow so steeply in a full system is explained in
        <a href="/blog/why-busy-teams-are-slow">why busy teams are slow</a>.</p>
        <p>A simple approach is to choose items for about 80 percent that belong to the Sprint Goal, and to have a few small,
        useful ones ready for the case that things go well. Pulling in something extra on day eight feels good. Explaining what is
        missing on day ten does not.</p>`
    },
    {
      heading: 'What the Scrum Guide says about it',
      html: `
        <p>Not much, but it is precise. The more the Developers know about their <strong>past performance, their upcoming
        capacity and their Definition of Done</strong>, the more confident they will be in their Sprint forecasts. Those are
        exactly the three ingredients: history, calendar, and a clear idea of what "finished" means. If your planning uses only
        the first, now you know which two to add.</p>`
    },
    {
      heading: 'A ten-minute checklist',
      html: `
        <ol>
          <li>Who is away, on which working days inside this Sprint?</li>
          <li>Are there public holidays, in any country we work in?</li>
          <li>Is anyone partly needed elsewhere: another project, training, on call?</li>
          <li>Is there something only one person can do, and are they here?</li>
          <li>How many real hours is that compared with last time, in percent?</li>
          <li>So how much smaller, or larger, should the plan be?</li>
        </ol>
        <p>If the answer to the fifth is 80 percent, then plan 80 percent of last time. It really can be that simple.</p>`
    }
  ],
  sources: [
    { title: 'The Scrum Guide: Sprint Planning, topic two', url: 'https://scrumguides.org/scrum-guide.html' },
    { title: 'Kingman\'s formula: why full systems are slow', url: 'https://en.wikipedia.org/wiki/Kingman%27s_formula' }
  ]
};
