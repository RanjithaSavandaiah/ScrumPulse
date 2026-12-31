import { Article } from '../article';

export const article: Article = {
  keyPoints: [
    'The Definition of Done is a required part of Scrum. The Definition of Ready is not in the guide at all.',
    'Work that misses the Definition of Done may not even be shown at the Sprint Review.',
    'A strict Definition of Ready can bring back the waterfall through the side door.',
    'Good definitions are short and checkable, and they change when something goes wrong.'
  ],
  intro: `
    <p>Most teams have two checklists. One says when work may begin, the other when it is finished. They look like twins and hang
    next to each other on the wall. According to Scrum, one of them is a rule and the other does not exist, and mixing them up
    causes real damage.</p>`,
  sections: [
    {
      heading: 'What the Scrum Guide says about each',
      html: `
        <p>The <strong>Definition of Done</strong> is one of three official commitments in Scrum, along with the Product Goal and
        the Sprint Goal. It describes the state of the product when it meets the required quality. The guide is unusually strict
        here: work that does not meet it cannot be released, <em>or even presented at the Sprint Review</em>. It goes back to the
        Product Backlog.</p>
        <p>Many people do not know that second part. Showing something "almost finished" to stakeholders is common, and against the
        rules for a good reason. What people have seen working, they consider done.</p>
        <p>The <strong>Definition of Ready</strong> does not appear. The guide only says that items the team can finish within one
        Sprint are "deemed ready for selection". Everything else about it comes from practice, not from Scrum.</p>`
    },
    {
      heading: 'Why "done" has to be boring',
      html: `
        <p>The word "done" is responsible for more bad news in software than almost any other. "It's done, I only need to test
        it." "It's done, it just isn't live yet." Each of these hides work that nobody has planned.</p>
        <p>A useful Definition of Done makes these sentences impossible. It is dull, and every line can be answered with yes or
        no:</p>
        <ul>
          <li>Every acceptance criterion has been checked by someone other than the author.</li>
          <li>Automated tests cover the new behaviour and pass.</li>
          <li>The code has been reviewed and merged.</li>
          <li>It runs in an environment that resembles production.</li>
          <li>Errors are logged, and somebody would notice them.</li>
          <li>The help text or documentation is correct again.</li>
        </ul>
        <p>Compare that with "code has good quality". No one can say no to it, so it protects nobody.</p>`
    },
    {
      heading: 'Undone work is a loan with a date',
      html: `
        <p>Suppose performance tests are not part of your definition, because they take two days. That is allowed, but the work does
        not go away. It collects. After six Sprints you have six Sprints of untested performance, and shortly before the release you
        find out what that means.</p>
        <p>So make the gap visible. Write down two lists: what "done" includes today, and what is still missing before a customer
        can use it. The second list is your real risk. Try to move one line from the second to the first every quarter.</p>`
    },
    {
      heading: 'The trap in the Definition of Ready',
      html: `
        <p>The idea is sensible: do not start something you do not understand. The trouble begins when the list becomes a gate.
        "Design approved, all interfaces documented, all questions answered, estimate signed off." Now somebody has to do all of this
        before the team may touch it, and that somebody is usually working one Sprint ahead.</p>
        <p>Look at what you have built. Analysis in one phase, development in the next, with a form in between. That is a waterfall
        with shorter steps. It also gives everybody a polite way to refuse: "Sorry, not ready." Uncertain work, which needs
        conversation most of all, gets stuck at the gate the longest.</p>`
    },
    {
      heading: 'A guideline instead of a gate',
      html: `
        <p>You can keep the benefit without the gate. Use questions that start a conversation instead of boxes that end one:</p>
        <ol>
          <li>Do we know who needs this, and why?</li>
          <li>Could we finish it in a few days? If not, which part could we finish?</li>
          <li>How will we recognise that it works? Name one concrete example.</li>
          <li>Are we waiting for anyone outside the team?</li>
        </ol>
        <p>If the third has no answer, spend ten minutes on it together. If the fourth is yes, contact that person today. In both
        cases the item may still go into the Sprint. The team decides with open eyes, and that is the difference.</p>`
    },
    {
      heading: 'Acceptance criteria are something else again',
      html: `
        <p>These two are often mixed up, and it is worth being clear. The Definition of Done applies to <em>everything</em> the team
        delivers and rarely changes. Acceptance criteria belong to <em>one</em> item and describe what it should do.</p>
        <p>"The page passes our accessibility check" is part of the Definition of Done. "A customer with an unpaid invoice sees a
        warning before ordering" is an acceptance criterion. If you find yourself writing the same acceptance criterion for the
        fifth time, it wants to move to the Definition of Done.</p>`
    },
    {
      heading: 'Let mistakes write the list',
      html: `
        <p>The best definitions are not invented in a workshop. They grow. Whenever a defect reaches a customer, ask one question:
        <em>which line in our Definition of Done would have caught this?</em> If there is one and it was skipped, find out why. If
        there is none, add it.</p>
        <p>And once a quarter, do the opposite. Go through the list and ask of each line when it last prevented something. Delete
        what nobody can remember. A list of eight lines that everyone knows beats one of thirty that no one reads.</p>`
    },
    {
      heading: 'When the pressure rises',
      html: `
        <p>The real test comes on the last day of the Sprint, when someone suggests counting an item although the tests are missing.
        It sounds like a small favour. In fact it changes what the word means, for this item and for every one after it.</p>
        <p>The honest alternative costs one sentence: "It isn't done. It will be on Tuesday." Stakeholders can live with Tuesday.
        What they cannot live with is a "done" that has to be asked about.</p>`
    }
  ],
  sources: [
    { title: 'The Scrum Guide: Definition of Done and Product Backlog', url: 'https://scrumguides.org/scrum-guide.html' }
  ]
};
