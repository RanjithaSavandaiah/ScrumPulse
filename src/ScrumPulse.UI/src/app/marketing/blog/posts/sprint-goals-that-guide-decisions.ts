import { Article } from '../article';

export const article: Article = {
  keyPoints: [
    'The Sprint Goal is the commitment in Scrum. The list of items is only the current plan for reaching it.',
    '"Finish these nine tickets" is not a goal, because nothing can be left out.',
    'A good goal answers one question: if we could only show one thing at the end, what would it be?',
    'It proves its worth on day six, when something goes wrong and you have to choose.'
  ],
  intro: `
    <p>Ask five people on a team what the goal of the current Sprint is. If you hear five different answers, or a list of ticket
    numbers, the team is not working on a Sprint. It is working through a queue that happens to be cut into two-week
    pieces.</p>`,
  sections: [
    {
      heading: 'What the goal is for',
      html: `
        <p>The Scrum Guide calls the Sprint Goal "the single objective for the Sprint". It is a commitment by the Developers, and in
        the next breath the guide says it provides <em>flexibility</em> in the exact work needed to achieve it. That sounds like a
        contradiction. It is the entire trick.</p>
        <p>Fix the result, and you may change the path. Fix the path, meaning the list of items, and you have no room left when
        reality interferes. A team with a goal can drop three items on day six and still succeed. A team with nine tickets can only
        fail.</p>`
    },
    {
      heading: 'Bad goals and what is wrong with them',
      html: `
        <table>
          <thead><tr><th scope="col">Goal</th><th scope="col">Problem</th><th scope="col">Better</th></tr></thead>
          <tbody>
            <tr><td>"Complete SP-101 to SP-109"</td><td>A list. Nothing can be dropped.</td><td>"A customer can return an order without calling us."</td></tr>
            <tr><td>"Work on performance"</td><td>Never finished, never wrong</td><td>"The product list opens in under a second on a phone."</td></tr>
            <tr><td>"Returns, new menu, upgrade and bug fixes"</td><td>Four goals make none</td><td>Choose one. The rest is extra.</td></tr>
            <tr><td>"Refactor the order module"</td><td>Nobody outside the team knows why</td><td>"We can add a new payment method in days, not weeks."</td></tr>
          </tbody>
        </table>
        <p>Notice what the better ones have in common. A person outside the team understands them, and at the end you can say yes or
        no.</p>`
    },
    {
      heading: 'Three questions that find the goal',
      html: `
        <ol>
          <li><strong>If the review lasted only two minutes, what would we show?</strong> That is usually it.</li>
          <li><strong>Who will be able to do something they cannot do today?</strong> If the answer is "nobody", ask what you will
          <em>know</em> afterwards that you do not know now. Learning is an excellent goal.</li>
          <li><strong>What would make us cancel this Sprint?</strong> The guide allows it if the goal becomes obsolete. If nothing
          could make your goal obsolete, it is too vague to guide anyone.</li>
        </ol>
        <p>Ten minutes at the beginning of planning are enough. Choose the goal first and the items afterwards, never the other way
        around. If you select the items first and look for a sentence that covers them all, you end up with "various
        improvements".</p>`
    },
    {
      heading: 'But our work is all over the place',
      html: `
        <p>Many teams maintain several products and say one goal is impossible. It is harder, but the goal does not have to cover
        everything. A useful rule of thumb is that it covers <strong>about half to two thirds</strong> of the work. The remainder is
        maintenance, small requests and surprises.</p>
        <p>What counts is the order. When time gets short, everyone knows which half is protected. Without a goal, the loudest
        request wins.</p>
        <p>If you truly cannot find anything that belongs together for two weeks, consider whether Sprints suit you at all. A flow of
        individual items with a limit on open work may fit better, and there is no shame in that.</p>`
    },
    {
      heading: 'Day six',
      html: `
        <p>Imagine the goal is "a customer can return an order without calling us". On day six it turns out that the parcel
        service's interface behaves differently from its documentation. Automatic labels will not be ready.</p>
        <p>A team with a ticket list reports: "SP-104 is blocked, we will miss the Sprint." A team with a goal asks: "Can a customer
        still return something without calling?" Yes, if a colleague sends the label by e-mail for the first few weeks. That takes
        two hours to build. The goal is reached, and customers never notice what was missing.</p>
        <p>That conversation is only possible if everyone knows <em>why</em> they are doing the work.</p>`
    },
    {
      heading: 'Keep it visible',
      html: `
        <p>A goal that is only spoken in planning is forgotten by Wednesday. Put it at the top of the board, in the name of the
        channel, in the invitation to the stand-up. And replace the usual opening question with this one: <em>are we still on track to
        reach the goal, and what is in the way?</em></p>
        <p>One more check that costs nothing. Halfway through, ask someone who was not there in planning to read the goal and say what
        will be different at the end. If they cannot, rewrite it. It is not too late.</p>`
    },
    {
      heading: 'At the end: yes or no',
      html: `
        <p>Start the review with one sentence: "Our goal was X. We reached it" or "We did not". No percentage. Stakeholders remember
        this sentence, and over time you get a simple record, for example reached in seven of ten Sprints. That says more about a
        team's reliability than any <a href="/blog/say-do-ratio-honest-forecasting">say-do ratio</a>.</p>
        <p>If you reach every goal, make the next one bolder. If you reach only every second one, the goals are too large, or something
        keeps pulling the team away from them. Which of the two it is makes a good topic for the
        <a href="/blog/retrospectives-that-change-something">retrospective</a>.</p>`
    },
    {
      heading: 'A template to borrow',
      html: `
        <blockquote><p>At the end of this Sprint, <strong>[who]</strong> can <strong>[do what]</strong>, so that <strong>[why it
        matters]</strong>. We will know because <strong>[what we can see or measure]</strong>.</p></blockquote>
        <p>Filled in: "At the end of this Sprint, customers can return an order on our website, so that they no longer wait on the
        phone. We will know because the first real return has gone through." One goal, no ticket numbers, and everybody from the
        newest colleague to the managing director understands it.</p>`
    }
  ],
  sources: [
    { title: 'The Scrum Guide: Sprint Goal, Sprint Planning and cancelling a Sprint', url: 'https://scrumguides.org/scrum-guide.html' }
  ]
};
