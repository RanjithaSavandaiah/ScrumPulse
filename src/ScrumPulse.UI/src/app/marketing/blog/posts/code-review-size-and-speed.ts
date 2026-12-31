import { Article } from '../article';

export const article: Article = {
  keyPoints: [
    'At Google the median change was 24 lines, and the median review finished in under four hours.',
    'Beyond about 400 lines, reviewers find fewer defects. They do not find them more slowly, they miss them.',
    'What frustrates authors is the wait for the first reply, not a strict reviewer.',
    'The number of rounds matters more than the length of each one.'
  ],
  intro: `
    <p>There is an old joke: ask a colleague to review ten lines and you get ten comments. Ask for five hundred and you get
    "looks good to me". It is funny because everybody has done it. There is good evidence behind it, and it leads to a very
    practical way of making a team faster.</p>`,
  sections: [
    {
      heading: 'What Google found in its own data',
      html: `
        <p>In 2018 researchers published a study of how code review works at Google. Some of the numbers surprise people who
        picture endless reviews in a large company:</p>
        <ul>
          <li>The median change modified <strong>24 lines</strong>.</li>
          <li>More than a third of all changes touched only one file.</li>
          <li>About one in ten changed a single line.</li>
          <li>The median review was finished in <strong>under four hours</strong>.</li>
          <li>Most changes had one reviewer, not two or three.</li>
        </ul>
        <p>Read that again with your last pull request in mind. A company with tens of thousands of engineers and very strict
        standards does not have fast reviews <em>in spite of</em> its standards. The changes are so small that being strict is
        quick.</p>`
    },
    {
      heading: 'Why big pull requests are not really reviewed',
      html: `
        <p>A widely quoted study by SmartBear at Cisco looked at how many defects reviewers find depending on how much they
        read. Its advice: no more than <strong>200 to 400 lines at a time</strong>, no faster than about 500 lines an hour, and
        no longer than about 60 minutes in one sitting. Beyond that, the ability to find defects drops.</p>
        <p>Do the sum for a pull request with 1,500 lines. At a pace where people still notice things, it takes three hours, in
        at least three sittings. No one has planned three hours for it. So it is skimmed, a few comments about names are left to
        show good will, and it is approved. You have paid the waiting time for a review and not received one.</p>`
    },
    {
      heading: 'The first reply is what counts',
      html: `
        <p>Google's own guidelines for reviewers contain a sentence worth hanging up: most complaints about the review process
        are resolved <strong>by making the process faster</strong>. People who say their reviewer is too strict often mean
        something else. They got a tough comment, fixed it, and then waited two more days.</p>
        <p>The same guide sets a clear limit: one working day is the <em>maximum</em> time to respond. It also says what not to
        do. Do not interrupt yourself in the middle of concentrated work, because getting back into it costs more than the
        author's wait. Answer at the next natural break: after lunch, after a meeting, before you start something new.</p>`
    },
    {
      heading: 'Count the rounds',
      html: `
        <p>Here is a calculation that few teams do. A pull request needs three rounds of comments and answers. Each reply takes
        a day to arrive. That is up to six days, even if the actual work in each round takes ten minutes.</p>
        <table>
          <thead><tr><th scope="col">Rounds</th><th scope="col">Reply within a day</th><th scope="col">Reply within two hours</th></tr></thead>
          <tbody>
            <tr><td>1</td><td>up to 2 days</td><td>up to 4 hours</td></tr>
            <tr><td>2</td><td>up to 4 days</td><td>up to 8 hours</td></tr>
            <tr><td>3</td><td>up to 6 days</td><td>up to 12 hours</td></tr>
          </tbody>
        </table>
        <p>There are two ways out: reply faster, or need fewer rounds. The second one is often easier. After two rounds of
        comments, stop typing and call each other. Ten minutes of talking regularly replaces three days of polite
        misunderstanding.</p>`
    },
    {
      heading: 'How to make a large change small',
      html: `
        <p>"But my change really is that big." Sometimes. Usually it is several changes that travelled together. Try separating
        them in this order:</p>
        <ol>
          <li><strong>Tidying first.</strong> Renaming, moving files and formatting go in their own pull request. It may touch
          forty files and still takes two minutes to approve, because nothing behaves differently.</li>
          <li><strong>The part nobody uses yet.</strong> A new table, a new class, a new endpoint without a button. Safe to
          merge, easy to read.</li>
          <li><strong>The switch.</strong> The small change that connects it all, perhaps behind a feature flag. This is the one
          that needs careful eyes, and now it is thirty lines rather than three hundred hidden among a thousand.</li>
        </ol>
        <p>There is a second benefit. If something goes wrong in production, undoing thirty lines is easy.</p>`
    },
    {
      heading: 'Spend human attention on what only humans see',
      html: `
        <p>A remark about a missing space costs a round, a wait and some good will. Let tools check format, style and known
        security patterns before a person looks. What remains is what machines are still poor at:</p>
        <ul>
          <li>Does this solve the problem that was described?</li>
          <li>What happens with no data, twice the data, or two clicks at once?</li>
          <li>Will somebody understand this in a year?</li>
          <li>Is there a test that would fail if it broke?</li>
        </ul>
        <p>Mark comments that are only a matter of taste as such, for instance with "optional:". The author can then tell what
        blocks the approval, and approving with small remaining remarks saves a whole round.</p>`
    },
    {
      heading: 'Do not make it a competition',
      html: `
        <p>Measure the team's waiting time, never a person's. If you publish who takes longest, everyone will be quick within a
        week, and the reviews will be worthless. It is a textbook case of a
        <a href="/blog/goodharts-law-engineering-metrics">measure that dies when it becomes a target</a>.</p>`
    },
    {
      heading: 'Three rules for the next Sprint',
      html: `
        <ol>
          <li>Two fixed times a day, for example after lunch and before going home, when everyone looks at open reviews first.</li>
          <li>Pull requests over 400 changed lines need one sentence explaining why they could not be split.</li>
          <li>After the second round of comments, talk.</li>
        </ol>
        <p>Measure the time to the first reply before and after. It is one of the few numbers in software that can improve within
        a single Sprint.</p>`
    }
  ],
  sources: [
    { title: 'Sadowski and others: Modern Code Review, a Case Study at Google (2018)', url: 'https://research.google/pubs/modern-code-review-a-case-study-at-google/' },
    { title: 'Google Engineering Practices: speed of code reviews', url: 'https://google.github.io/eng-practices/review/reviewer/speed.html' },
    { title: 'Google Engineering Practices: small changes', url: 'https://google.github.io/eng-practices/review/developer/small-cls.html' },
    { title: 'SmartBear: best practices for code review, with the Cisco study', url: 'https://smartbear.com/learn/code-review/best-practices-for-peer-code-review/' }
  ]
};
