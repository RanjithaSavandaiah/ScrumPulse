import { Article } from '../article';

export const article: Article = {
  keyPoints: [
    'The debt metaphor was invented to explain clean-up to the finance people who paid for it.',
    'Ugly code nobody touches costs nothing. Slightly awkward code you change every week costs a lot.',
    'Measure the interest: the extra hours that every change takes.',
    'Argue with hours per month, never with the word "clean".'
  ],
  intro: `
    <p>"We need two Sprints to clean up the code." Hardly any sentence from developers is turned down as often, and usually for good
    reason. It says what it costs and not what it brings. The person who coined the term technical debt had exactly this problem,
    and his solution is still the best one.</p>`,
  sections: [
    {
      heading: 'Where the metaphor comes from',
      html: `
        <p>In 1992 Ward Cunningham was working on software for managing investments. His customers knew all about loans. So he explained
        it in their language: shipping first-time code is like going into debt. A little debt speeds up development, <em>so long as it is
        paid back promptly</em>. The danger arises when it is not: "Every minute spent on not-quite-right code counts as interest on that
        debt."</p>
        <p>Two things are often forgotten. First, he did not say debt is bad. A loan can be sensible. Second, his subject was not sloppy
        work. It was code that was right when it was written and no longer matches what the team has since understood.</p>`
    },
    {
      heading: 'Four kinds of debt',
      html: `
        <p>Martin Fowler later arranged the idea in a simple grid. Was it a conscious choice, and was it a sensible one?</p>
        <table>
          <thead><tr><th scope="col"></th><th scope="col">Reckless</th><th scope="col">Prudent</th></tr></thead>
          <tbody>
            <tr><th scope="row">Deliberate</th><td>"We have no time for design."</td><td>"We release now and deal with the consequences. Here is the plan."</td></tr>
            <tr><th scope="row">Inadvertent</th><td>"What is a layer?"</td><td>"Now we know how we should have built it."</td></tr>
          </tbody>
        </table>
        <p>The bottom right corner is the interesting one. Fowler considers it unavoidable, even for excellent teams, because you
        only understand a problem properly after you have solved it once. So a certain amount of debt is no sign of failure. It is a
        by-product of learning.</p>`
    },
    {
      heading: 'Interest matters, not the size of the loan',
      html: `
        <p>The word "debt" tempts people to add it all up. Tools even print a figure such as "214 days". That number is nearly worthless
        for decisions, because it ignores how often anyone meets the code.</p>
        <p>An example with two modules:</p>
        <table>
          <thead><tr><th scope="col"></th><th scope="col">Old report export</th><th scope="col">Order form</th></tr></thead>
          <tbody>
            <tr><td>Condition</td><td>Terrible</td><td>A bit awkward</td></tr>
            <tr><td>Changes per year</td><td>1</td><td>40</td></tr>
            <tr><td>Extra hours per change</td><td>16</td><td>5</td></tr>
            <tr><td>Interest per year</td><td>16 hours</td><td><strong>200 hours</strong></td></tr>
          </tbody>
        </table>
        <p>Every developer would like to fix the report export, because it hurts to look at. The money is in the order form. Leave the
        ugly module in peace until somebody needs it.</p>`
    },
    {
      heading: 'How to find the expensive places',
      html: `
        <p>You do not need a tool for this, only the history of your repository. Two lists are enough:</p>
        <ol>
          <li>Which files changed most often in the last twelve months?</li>
          <li>Which of these does the team dread?</li>
        </ol>
        <p>For the first, this command counts how often each file was changed:</p>
        <pre><code>git log --since="12 months ago" --name-only --pretty=format: | sort | uniq -c | sort -rn | head -30</code></pre>
        <p>Then go through the top thirty together. The files that are on both lists are your debt with the highest interest rate.
        There are usually fewer than ten.</p>`
    },
    {
      heading: 'The sentence that gets approved',
      html: `
        <p>Compare two requests to the same manager:</p>
        <blockquote><p>"We need three weeks to refactor the order form. The code is really bad."</p></blockquote>
        <blockquote><p>"Every change to the order form takes about five hours longer than it should. We make about forty of them a year,
        so 200 hours. Fixing it takes 120 hours. After about seven months we are ahead, and the two payment features planned for spring
        get cheaper too."</p></blockquote>
        <p>The second one contains no technical term at all. It names a cost, a price and a date. If you cannot fill in those three
        numbers, even roughly, consider whether the work is really that important. It is a fair test, including of yourself.</p>
        <p>Be honest about the uncertainty. These are estimates, and Fowler points out that they cannot be measured objectively. "About
        five hours" is fine. "5.3 hours" is not.</p>`
    },
    {
      heading: 'Paying it back without stopping everything',
      html: `
        <ul>
          <li><strong>Together with the feature.</strong> Before you change something, make the change easy. Then make the easy change.
          Two pull requests, one after the other. This needs no special approval and hits the right places automatically, because you
          only tidy where you are working.</li>
          <li><strong>A fixed share.</strong> Some teams reserve a tenth to a fifth of each Sprint. It works as long as it is spent on
          the list above and not on whatever annoys someone today.</li>
          <li><strong>One larger item with an end.</strong> Sometimes something big has to go. Then give it a goal that can be reached, a
          limit in days and a way to stop half-way without leaving a mess.</li>
        </ul>
        <p>What rarely works is the big rewrite. The old system has to keep running meanwhile, it keeps changing, and it contains years of
        small rules nobody has written down.</p>`
    },
    {
      heading: 'Take on new debt with your eyes open',
      html: `
        <p>Next time you choose the quick way, write three lines: what we left out, what it will cost us, and when we will look at it
        again. Put it where you will find it, as a card on the board and not as a "TODO" in the code. A loan without a contract is the
        kind you forget, and the interest is due all the same.</p>`
    },
    {
      heading: 'When it is fine to do nothing',
      html: `
        <p>If the product is switched off in a year, do not renovate it. If a module is stable and nobody touches it, let it be ugly. If
        an experiment might be thrown away next month, build it fast. Quality is an investment in future changes. Where no changes are
        coming, there is nothing to earn.</p>`
    }
  ],
  sources: [
    { title: 'Ward Cunningham: The WyCash Portfolio Management System (1992)', url: 'http://c2.com/doc/oopsla92.html' },
    { title: 'Martin Fowler: Technical Debt Quadrant', url: 'https://martinfowler.com/bliki/TechnicalDebtQuadrant.html' },
    { title: 'Martin Fowler: Technical Debt', url: 'https://martinfowler.com/bliki/TechnicalDebt.html' }
  ]
};
