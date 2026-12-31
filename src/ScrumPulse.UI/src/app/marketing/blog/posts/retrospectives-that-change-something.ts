import { Article } from '../article';

export const article: Article = {
  keyPoints: [
    'A retrospective without a follow-up teaches people that speaking up is pointless.',
    'One small change per Sprint is worth more than a list of ten good intentions.',
    'Put the improvement in the Sprint Backlog. The Scrum Guide explicitly suggests it.',
    'If nobody mentions a real problem, the problem is trust, not the format.'
  ],
  intro: `
    <p>Sticky notes, three columns, a vote, a photo of the wall. Two weeks later, the same sticky notes. When a team calls its
    retrospective a waste of time, it is usually right. The meeting is not at fault. Everything that should happen after it is
    missing.</p>`,
  sections: [
    {
      heading: 'The test you can do in five minutes',
      html: `
        <p>Find the notes of your last five retrospectives. List every action you agreed on. Next to each one, write whether it
        happened. Be strict: "we talked about it again" is a no.</p>
        <p>If more than half happened, you can stop reading. If it is less than a third, you have found something more important than
        any new format. Your team has learned that what it says in this meeting has no effect. From then on people say harmless
        things, and that is entirely reasonable of them.</p>`
    },
    {
      heading: 'Begin with the last one',
      html: `
        <p>Make this the first item every time: what did we decide last time, what did we do, and did it help? Allow three
        answers:</p>
        <ul>
          <li><strong>It helped.</strong> We keep it, and say so aloud.</li>
          <li><strong>It did not help.</strong> We stop, without anybody losing face. An experiment that fails is a result.</li>
          <li><strong>We did not do it.</strong> Then we either make it smaller or admit it was not important enough.</li>
        </ul>
        <p>This takes five minutes and changes everything that follows, because everyone now knows that today's decision will be
        looked at again in two weeks.</p>`
    },
    {
      heading: 'Choose one thing, and make it tiny',
      html: `
        <p>Ten actions mean none. Everybody is busy, and improvements lose against customers every time. So choose one. Then make it
        smaller until it can be done without a hero:</p>
        <table>
          <thead><tr><th scope="col">Good intention</th><th scope="col">A change you can check</th></tr></thead>
          <tbody>
            <tr><td>"We should communicate better."</td><td>Until the next retrospective, whoever starts an item writes one sentence in its channel. Ana reminds us.</td></tr>
            <tr><td>"Reviews take too long."</td><td>Everyone looks at open reviews at 13:00. We compare the waiting time with the last Sprint.</td></tr>
            <tr><td>"We need more tests."</td><td>Every bug fixed this Sprint gets a test that fails without the fix.</td></tr>
          </tbody>
        </table>
        <p>The right-hand column has three things the left lacks: a time, a name or a rule, and a way to tell whether it
        happened.</p>`
    },
    {
      heading: 'Give it a place among the real work',
      html: `
        <p>Improvements die because they live in the minutes. The Scrum Guide has a simple answer that few teams use: the most
        effective improvements should be addressed as soon as possible and <em>may even be added to the Sprint Backlog</em> for the
        next Sprint.</p>
        <p>So make a card. Same board, same columns, with a name on it. If it takes four hours, plan four hours. That tells everyone,
        including the product owner, that improving is part of the work and not a hobby for quiet weeks.</p>`
    },
    {
      heading: 'Look at facts before opinions',
      html: `
        <p>Memory is unfair. It keeps the last two days and the loudest event. Spend the first ten minutes on what really happened,
        and put it on the wall before anyone interprets it:</p>
        <ul>
          <li>The three items that took longest, and where they waited.</li>
          <li>What arrived after planning.</li>
          <li>What was blocked, for how long and why.</li>
          <li>One thing that went better than usual.</li>
        </ul>
        <p>Then ask only: <em>what do you notice?</em> The discussion that follows is different. It is about item 214, which waited
        four days, and no longer about whether testers or developers are to blame.</p>`
    },
    {
      heading: 'Why nobody says what is really wrong',
      html: `
        <p>In 1999 Amy Edmondson, who researches how teams learn, described something she called <strong>psychological
        safety</strong>: the shared belief that a team is safe for taking risks with each other, such as asking a question or
        admitting a mistake. In her study, teams with more of it showed more learning behaviour, and that in turn went with better
        performance.</p>
        <p>You cannot order it, but you can see it. When did somebody last say "that was my mistake" in your retrospective? When did
        someone last disagree with the most senior person in the room? If you cannot remember, a new format will not help. These
        things might:</p>
        <ul>
          <li>The most senior person speaks last, and starts with a mistake of their own.</li>
          <li>Everyone writes in silence for five minutes before anyone talks.</li>
          <li>Notes can be anonymous, and nobody tries to guess the author.</li>
          <li>What is said stays in the team. Only the agreed change leaves the room.</li>
        </ul>`
    },
    {
      heading: 'The sentence to read out first',
      html: `
        <p>Norman Kerth, who wrote one of the first books on retrospectives, suggested opening with what he called the Prime
        Directive:</p>
        <blockquote><p>"Regardless of what we discover, we understand and truly believe that everyone did the best job they could,
        given what they knew at the time, their skills and abilities, the resources available, and the situation at
        hand."</p></blockquote>
        <p>Some find it sentimental. Its effect is practical. Whoever assumes this cannot stop at "Tom forgot it". They have to ask
        why it was so easy to forget, and <em>that</em> is something you can change.</p>`
    },
    {
      heading: 'A plan for the next 60 minutes',
      html: `
        <ol>
          <li><strong>5 minutes:</strong> What became of the last change?</li>
          <li><strong>10 minutes:</strong> The facts. What do you notice?</li>
          <li><strong>10 minutes:</strong> Everyone writes in silence: what cost us the most, what helped the most?</li>
          <li><strong>20 minutes:</strong> Talk about the <em>one</em> topic most people chose, and ask "why?" until it becomes
          concrete.</li>
          <li><strong>10 minutes:</strong> One small change, with a name, as a card on the board.</li>
          <li><strong>5 minutes:</strong> Was this hour worth it? Thumbs up or down.</li>
        </ol>
        <p>Six months of this gives you about a dozen changes that really happened. Most teams never get that far, and it has nothing
        to do with the colour of the sticky notes.</p>`
    }
  ],
  sources: [
    { title: 'The Scrum Guide: Sprint Retrospective', url: 'https://scrumguides.org/scrum-guide.html' },
    { title: 'Amy Edmondson: Psychological Safety and Learning Behavior in Work Teams (1999)', url: 'https://web.mit.edu/curhan/www/docs/Articles/15341_Readings/Leadership/Edmondson_1999_Psychological_safety.pdf' },
    { title: 'Norman Kerth\'s Prime Directive', url: 'https://retrospectivewiki.org/index.php?title=The_Prime_Directive' }
  ]
};
