import { Article } from '../article';

export const article: Article = {
  keyPoints: [
    'Story points began as days in disguise, to stop stakeholders from arguing about calendars.',
    'A likely inventor of story points has publicly said he is sorry.',
    'Velocity cannot be compared between teams, and it rises when you pay attention to it.',
    'The best thing about estimating is the discussion. You can keep that and drop the number.'
  ],
  intro: `
    <p>Few things in software cause as many tired arguments as the question whether something is a 3 or a 5. It helps to
    know where the numbers come from. The answer is not in the Scrum Guide, which does not mention story points at all, and
    the man who may have invented them has regrets.</p>`,
  sections: [
    {
      heading: 'An excuse that turned into a system',
      html: `
        <p>In early Extreme Programming, teams estimated in "ideal days": how long would it take if nobody interrupted us?
        They then multiplied by about three to get real days. Stakeholders found this maddening. How can a day's work take
        three days?</p>
        <p>So the word "days" was dropped, and they simply said "points". Ron Jeffries, one of the founders of Extreme
        Programming, tells this story himself and adds: <em>"I like to say that I may have invented story points, and if I
        did, I'm sorry now."</em></p>
        <p>In other words, points were never a deep theory of complexity. They were a way to talk about effort without
        starting an argument about the calendar.</p>`
    },
    {
      heading: 'Why the Fibonacci numbers',
      html: `
        <p>1, 2, 3, 5, 8, 13. There is nothing magical about them. The gaps grow, and that is the entire point: the larger
        something is, the less we know about it. Nobody can tell a 20 from a 21, so the scale does not offer the choice.</p>
        <p>This gives you a useful rule that has nothing to do with planning. When a team says "13", it is not telling you
        that something is large. It is telling you that <strong>it does not understand it yet</strong>. The right reaction
        is to split it or ask questions, not to write down 13.</p>`
    },
    {
      heading: 'What velocity can tell you',
      html: `
        <p>Velocity is the number of points finished per Sprint. Used by one team, for itself, over a few Sprints, it answers
        one modest question: roughly how much should we take on next time? For that it is fine.</p>
        <p>It answers nothing else, because the unit is home-made. One team's 5 is another team's 2. Asking which team has the
        higher velocity is like asking whether 20 degrees Celsius is colder than 60 degrees Fahrenheit without knowing there
        are two scales. (20 °C is the warmer one, by the way.)</p>`
    },
    {
      heading: 'Points inflation',
      html: `
        <p>Suppose a manager announces that velocity should rise by 20 percent this year. It will. No one has to cheat. In
        doubtful cases, "3 or 5?" simply becomes 5 a little more often. After a few months the chart climbs beautifully while
        customers receive exactly as much as before.</p>
        <p>Economists call this inflation: more units, same goods. The cure is the same too. Do not measure prosperity by the
        amount of money in circulation. Look at what people can buy, which here means finished features that somebody uses.</p>`
    },
    {
      heading: 'Try this experiment before the next planning',
      html: `
        <p>Take your last six Sprints and write down two numbers for each: points finished, and items finished. Divide both
        columns by their own average. Do they rise and fall together?</p>
        <p>For many teams they do, because once you regularly split large items, most items end up in a similar size range.
        If that is true for you, counting items predicts just as well as adding points. You would lose nothing by dropping the
        numbers and gain back the hours spent on them. If the columns do not move together, you have learned something as well:
        your items vary a lot in size, and that is worth fixing
        <a href="/blog/why-busy-teams-are-slow">for other reasons</a>.</p>`
    },
    {
      heading: 'Keep the good part',
      html: `
        <p>Planning poker has one moment of real value. Everybody shows a card at the same time, and there is a 2 next to a
        13. Now somebody asks why, and it turns out that one of them knows about an old interface nobody has touched for years.
        That conversation prevents a bad week.</p>
        <p>You can have it without points. Ask three questions about each item:</p>
        <ol>
          <li>Could one or two people finish this in about three days?</li>
          <li>What is the one thing that could make it take three weeks?</li>
          <li>Who sees it completely differently?</li>
        </ol>
        <p>If the answer to the first is no, split the item. If the second has an answer, look into that first. The rest needs no
        number.</p>`
    },
    {
      heading: 'If your organisation insists on points',
      html: `
        <p>Many do, and you may not be able to change that. You can still limit the damage:</p>
        <ul>
          <li><strong>Keep velocity inside the team.</strong> Give others a
          <a href="/blog/monte-carlo-forecasting">forecast with a probability</a> instead. It is what they wanted anyway.</li>
          <li><strong>Never convert points to hours officially.</strong> The moment one point equals four hours, you have hours
          with extra steps, and people will be asked to account for them.</li>
          <li><strong>Do not re-estimate finished work.</strong> Whether it "was really an 8" changes nothing about the future.</li>
          <li><strong>Do not give points for unfinished items.</strong> Half an item is worth nothing to the user. Let the
          whole number count in the Sprint in which it is done.</li>
        </ul>`
    },
    {
      heading: 'The question behind the question',
      html: `
        <p>When someone asks for an estimate, they usually need something else: whether to start at all, what to tell a
        customer, or which of two ideas to choose. Ask which of these it is. "Is this worth more than three weeks of the team's
        time?" can often be answered in two minutes, and nobody has to hold up a card.</p>`
    }
  ],
  sources: [
    { title: 'Ron Jeffries: Story Points Revisited (2019)', url: 'https://ronjeffries.com/articles/019-01ff/story-points/Index.html' },
    { title: 'The Scrum Guide, which leaves sizing to the Developers and names no method', url: 'https://scrumguides.org/scrum-guide.html' }
  ]
};
