import { Article } from '../article';

export const article: Article = {
  keyPoints: [
    'There are five DORA metrics now, not four, and "MTTR" is no longer one of them.',
    'Speed and stability go together. Teams that are good at one are usually good at the other.',
    'They begin when code is committed. Everything before that is invisible to them.',
    'Use them to compare your team with itself. The authors warn against comparing teams.'
  ],
  intro: `
    <p>Few measurements in software are backed by as much research as the DORA metrics, and few are quoted out of date so often. Many
    guides still describe "the four keys", including one that was renamed in 2023. Here is the current state, and what a Scrum team can
    really do with it.</p>`,
  sections: [
    {
      heading: 'The five metrics as they are today',
      html: `
        <p>DORA stands for DevOps Research and Assessment, a research programme that has been studying since 2014 what distinguishes teams
        that deliver software well. Its current model has two groups.</p>
        <p><strong>Throughput:</strong> how many changes get through?</p>
        <ul>
          <li><strong>Change lead time:</strong> from committing a change to running it in production.</li>
          <li><strong>Deployment frequency:</strong> how often you deploy.</li>
          <li><strong>Failed deployment recovery time:</strong> how long it takes to recover from a deployment that went wrong.</li>
        </ul>
        <p><strong>Instability:</strong> how often does it go wrong?</p>
        <ul>
          <li><strong>Change fail rate:</strong> the share of deployments that need immediate repair.</li>
          <li><strong>Deployment rework rate:</strong> the share of deployments that were not planned and only happened because of a problem
          in production.</li>
        </ul>
        <p>One detail surprises almost everybody: recovery time now belongs to throughput, not to stability.</p>`
    },
    {
      heading: 'What changed, and why it matters',
      html: `
        <p>The history is a nice example of researchers correcting themselves in public. In the first study in 2014, change fail rate did
        not even fit in statistically with the others, so the first model had only three metrics.</p>
        <p>In 2023 "mean time to recover" became "failed deployment recovery time". The old term mixed two things: outages caused by your
        own release, and a data centre losing power. Only the first says something about how you deliver software. In 2024 the fifth
        metric was added, for unplanned repair work.</p>
        <p>So if your dashboard has a tile called MTTR, find out what it really counts. If it includes every incident, it is measuring
        something useful, but not this.</p>`
    },
    {
      heading: 'The finding that contradicts intuition',
      html: `
        <p>Most people assume a trade-off: whoever releases more often breaks more. Year after year, the research has found the opposite
        for most teams. The best do well on all five, the weakest poorly on all five.</p>
        <p>The likely reason is size. If you release once a quarter, each release contains hundreds of changes. If something breaks, you
        search through hundreds. If you release daily, it contains three, and you know who to ask. Releasing often forces small steps,
        good tests and a quick way back, and those are exactly the things that make releases safe.</p>
        <p>It is the same effect as with <a href="/blog/code-review-size-and-speed">small pull requests</a>, one step further along.</p>`
    },
    {
      heading: 'The blind spot for Scrum teams',
      html: `
        <p>Look at where change lead time starts: with the commit. An idea may have spent four months in the backlog, three weeks waiting
        for a decision and six days in development. None of that appears. A team can have outstanding DORA figures and still take half a
        year to give a customer something they asked for.</p>
        <p>So a Scrum team needs a second measure for the part before: cycle time from "started" to "done", or lead time from the first
        request. The two fit together:</p>
        <table>
          <thead><tr><th scope="col">Question</th><th scope="col">Measure</th></tr></thead>
          <tbody>
            <tr><td>How long does a customer wait?</td><td>Lead time from request to release</td></tr>
            <tr><td>How long do we work on something?</td><td><a href="/blog/cycle-time-micro-stages">Cycle time, by stage</a></td></tr>
            <tr><td>How fast does finished code go live?</td><td>Change lead time</td></tr>
            <tr><td>How often do we break something?</td><td>Change fail rate</td></tr>
          </tbody>
        </table>`
    },
    {
      heading: 'Measure it by hand first',
      html: `
        <p>You do not need a platform to start. DORA itself warns against putting effort into perfect data before you have begun to
        improve. Take your last ten releases and note four things in a table: date, the oldest commit in it, did it need a repair, and how
        long that took.</p>
        <p>In half an hour you have a rough value for four of the five. For the fifth, count how many of the ten were themselves unplanned
        repairs. The picture will be good enough to see what hurts most.</p>`
    },
    {
      heading: 'Choose one to improve',
      html: `
        <ul>
          <li><strong>Long change lead time:</strong> find out what committed code waits for. Usually it is a review, a slow test run or a
          release date.</li>
          <li><strong>Rare deployments:</strong> ask what makes each one unpleasant, and remove one step per Sprint.</li>
          <li><strong>High change fail rate:</strong> make changes smaller before you add more checks.</li>
          <li><strong>Slow recovery:</strong> practise going back to the previous version on a quiet Tuesday. A way back that has never been
          tried is only a theory.</li>
          <li><strong>A lot of rework:</strong> look at the last five repairs. They often share a cause.</li>
        </ul>`
    },
    {
      heading: 'How to ruin them',
      html: `
        <p>The DORA team lists the most common mistakes itself. At the top is turning a metric into a goal, such as "every application must
        deploy several times a day by the end of the year". Also on the list: comparing very different applications with each other, holding
        contests between teams, and spending more energy on measuring than on improving.</p>
        <p>Why this happens so reliably is explained in the article on
        <a href="/blog/goodharts-law-engineering-metrics">Goodhart's Law</a>. The short version: use the numbers to ask better questions,
        and stop as soon as someone uses them to hand out marks.</p>`
    }
  ],
  sources: [
    { title: 'DORA: software delivery performance metrics', url: 'https://dora.dev/guides/dora-metrics/' },
    { title: 'DORA: a history of the metrics (2026)', url: 'https://dora.dev/insights/dora-metrics-history/' }
  ]
};
