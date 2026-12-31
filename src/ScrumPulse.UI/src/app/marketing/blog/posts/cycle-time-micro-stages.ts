import { Article } from '../article';

export const article: Article = {
  keyPoints: [
    'One cycle time number says work is slow. Seven timestamps say where.',
    'Most of an item\'s life is usually spent waiting, not being worked on.',
    'Every gap between two stages has its own owner and its own fix.',
    'Keep the measurements on the work. On people, they make reviews fast and worthless.'
  ],
  intro: `
    <p>Your team needs nine days to finish an average item, and somebody wants it to be six. The usual advice is to
    focus, multitask less, maybe work a little faster. It rarely helps, because it aims at the hours when somebody is
    working on the item. In most teams that is the smaller part.</p>`,
  sections: [
    {
      heading: 'Follow one item through its week',
      html: `
        <p>Here is an example of one ordinary change, measured in working hours:</p>
        <figure>
          <img src="/diagrams/stage-timeline.svg" width="760" height="290" alt="Timeline of one item over 40 working hours. Only 15 hours are building, reviewing and testing. The largest single block is 14 hours of waiting for a review.">
          <figcaption>An example item: 40 working hours from start to finish, 15 of them spent on the work.</figcaption>
        </figure>
        <p>Someone worked on it for 15 of the 40 hours. That share, 37.5 percent here, is called <strong>flow
        efficiency</strong>. Now test the common advice. Suppose the developer became a third faster and built it in six
        hours instead of nine: the item takes 37 hours instead of 40. Suppose instead the first review came within
        four hours rather than fourteen: 30 hours. The second change is more than three times as effective, and nobody
        had to type any faster.</p>`
    },
    {
      heading: 'The seven timestamps',
      html: `
        <p>You need surprisingly little to see this. Record the moment an item enters each of these stages:</p>
        <ol>
          <li><strong>Ready:</strong> it could be started.</li>
          <li><strong>In progress:</strong> somebody picked it up.</li>
          <li><strong>Pull request opened:</strong> the author thinks it is finished.</li>
          <li><strong>Pull request approved:</strong> somebody else agrees.</li>
          <li><strong>Merged:</strong> it is part of the product's code.</li>
          <li><strong>In test:</strong> somebody is checking it in a real environment.</li>
          <li><strong>Done:</strong> it meets the Definition of Done.</li>
        </ol>
        <p>Nobody should have to fill in a form for this. Moving a card and opening a pull request already produce the
        times. If you use Azure DevOps, <a href="/blog/cycle-time-from-azure-devops">this guide</a> shows how to get
        them out.</p>`
    },
    {
      heading: 'Each gap has a different owner',
      html: `
        <p>The total is not the interesting part. The gaps are, because each one points to a different remedy:</p>
        <table>
          <thead><tr><th scope="col">Long gap</th><th scope="col">What it usually means</th><th scope="col">What tends to help</th></tr></thead>
          <tbody>
            <tr><td>Ready to in progress</td><td>More was planned than people can start</td><td>Plan less, or stop starting new work</td></tr>
            <tr><td>In progress to pull request</td><td>Items are too large or unclear</td><td>Split them. Clarify before starting.</td></tr>
            <tr><td>Pull request to approval</td><td>Reviewing has no place in the day</td><td>Fixed review times, smaller pull requests</td></tr>
            <tr><td>Approval to merged</td><td>Fragile builds, or fear of merging</td><td>Fix the build. Merge automatically once approved.</td></tr>
            <tr><td>Merged to in test</td><td>Few test environments, or releases in batches</td><td>Deploy to test on every merge</td></tr>
            <tr><td>In test to done</td><td>Defects come back late</td><td>Agree on test cases before building</td></tr>
          </tbody>
        </table>
        <p>"We are slow" is a feeling. "Pull requests wait eleven hours for a first look" is a problem you can start
        solving this week.</p>`
    },
    {
      heading: 'Why waiting grows so quickly',
      html: `
        <p>Waiting is not a sign of laziness. It is what mathematics does to busy people. In a standard queueing model,
        when a reviewer is 80 percent occupied, a request waits about four times as long as the review itself takes. At
        90 percent, nine times. The full explanation, with the curve, is in
        <a href="/blog/why-busy-teams-are-slow">why busy teams are slow</a>. The practical conclusion is that you cannot
        fix a queue by asking the person at the front of it to hurry.</p>`
    },
    {
      heading: 'Two mistakes that spoil the numbers',
      html: `
        <h3>Counting nights and weekends</h3>
        <p>A pull request opened at 17:00 on Friday and approved at 09:00 on Monday took 64 hours by the clock and
        almost none in working time. Count clock hours and every Friday looks like a crisis.</p>
        <h3>Trusting the average</h3>
        <p>Suppose ten pull requests waited 1, 1, 1, 1, 2, 2, 2, 2, 16 and 22 hours. The average is five hours. Not one
        of them waited five hours. Eight were quick, and two waited for days. The average describes nobody, and it hides
        the two that hurt. Look instead at how many passed a limit you care about, or use
        <a href="/blog/percentiles-not-averages">percentiles</a>.</p>`
    },
    {
      heading: 'The line you should not cross',
      html: `
        <p>It is one short step from "this item waited two days for review" to "Anna takes two days to review". Do not
        take it. When review time becomes a personal score, the rational reaction is to approve quickly and read
        little. Your numbers improve and your reviews stop finding anything.</p>
        <p>So agree on this before you collect any data: the measurements belong to the work, nobody's name appears next
        to a duration, and the team sees everything before anyone outside it does. Then keep your word, because you will
        only get honest data once.</p>`
    },
    {
      heading: 'Find your own bottleneck this week',
      html: `
        <p>Take the last ten finished items. For each, write down the seven times, in working hours, as well as you can
        reconstruct them. Add up each column. Usually one column is clearly larger than the rest, and it is often not
        the one people would have guessed.</p>
        <p>Change one thing about that column for one Sprint, then measure ten more. If it moved, keep the change. If it
        did not, undo it and try the next idea. That is the whole method.</p>`
    }
  ],
  sources: [
    { title: 'The Kanban Guide: work in progress, throughput, work item age and cycle time', url: 'https://kanbanguides.org/the-kanban-guide/2025.5/' },
    { title: 'Google Engineering Practices: speed of code reviews', url: 'https://google.github.io/eng-practices/review/reviewer/speed.html' },
    { title: 'Kingman\'s formula, the mathematics of waiting', url: 'https://en.wikipedia.org/wiki/Kingman%27s_formula' }
  ]
};
