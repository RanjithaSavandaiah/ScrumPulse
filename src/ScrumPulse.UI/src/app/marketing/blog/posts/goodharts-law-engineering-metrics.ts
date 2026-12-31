import { Article } from '../article';

export const article: Article = {
  keyPoints: [
    'The famous sentence is not by Goodhart. It was written later by an anthropologist.',
    'People rarely cheat. They simply do more of what is counted and less of what is not.',
    'Always pair a measure with one that would get worse if the first were gamed.',
    'A number that is used to judge people stops being a source of truth about the work.'
  ],
  intro: `
    <p>"When a measure becomes a target, it ceases to be a good measure." Almost every article about metrics quotes this
    sentence, and most get its author wrong. The story behind it is short, and it explains more about software teams than most
    management books.</p>`,
  sections: [
    {
      heading: 'A central bank and an anthropologist',
      html: `
        <p>In 1975 the British economist Charles Goodhart was thinking about monetary policy. The central bank had noticed that
        certain figures moved together reliably, and wanted to steer one by controlling the other. As soon as it tried, the
        connection fell apart. His version was dry: <em>"Any observed statistical regularity will tend to collapse once pressure is
        placed upon it for control purposes."</em></p>
        <p>The catchy version came more than twenty years later. The anthropologist Marilyn Strathern used it in 1997, writing
        about how universities are assessed. So the most quoted sentence about business metrics was written about professors.</p>
        <p>The original is worth remembering for one word: <strong>pressure</strong>. Measuring is harmless. Pressing is what
        breaks it.</p>`
    },
    {
      heading: 'It happens without anyone cheating',
      html: `
        <p>We like to imagine dishonest people fiddling with figures. The normal case is more ordinary. Everyone has more to do than
        time allows and makes hundreds of small decisions a week. If one kind of work is counted and another is not, each of those
        decisions leans a tiny bit towards the counted one.</p>
        <p>After a quarter, helping others, tidying up and thinking ahead have quietly dried up. No one decided that. Ask anyone,
        and they will say honestly that they did good work.</p>`
    },
    {
      heading: 'What you get when you press on each number',
      html: `
        <table>
          <thead><tr><th scope="col">Target</th><th scope="col">What you hope for</th><th scope="col">What you tend to get</th></tr></thead>
          <tbody>
            <tr><td>More story points</td><td>More delivered</td><td>The same work with bigger numbers</td></tr>
            <tr><td>100% say-do ratio</td><td>Reliable plans</td><td>Timid plans</td></tr>
            <tr><td>80% test coverage</td><td>Fewer defects</td><td>Tests that run code and check nothing</td></tr>
            <tr><td>Fast code reviews</td><td>Quick feedback</td><td>"Looks good to me"</td></tr>
            <tr><td>Fewer reported bugs</td><td>Better quality</td><td>Fewer reports</td></tr>
            <tr><td>Tickets closed per person</td><td>Hard work</td><td>Small tickets, and nobody helps anybody</td></tr>
          </tbody>
        </table>
        <p>None of these numbers is bad. Each is useful when a team looks at it to understand itself. They break when somebody's
        bonus, reputation or peace of mind depends on them.</p>`
    },
    {
      heading: 'Give every number an opponent',
      html: `
        <p>The best protection is to never look at one measure alone. Choose a second one that would get worse if someone gamed the
        first:</p>
        <ul>
          <li>Speed of review, together with defects found after release.</li>
          <li>Number of deployments, together with the share that had to be repaired.</li>
          <li>Test coverage, together with the number of defects a test should have caught.</li>
          <li>Delivered items, together with how many of them are still used a month later.</li>
        </ul>
        <p>This is not a new trick. The well-known DORA metrics for software delivery are built this way. They combine measures of
        throughput with measures of instability, and their authors list "setting metrics as a goal" first among the common mistakes.
        <a href="/blog/dora-metrics-for-scrum-teams">More about them here</a>.</p>`
    },
    {
      heading: 'Three questions before you introduce a metric',
      html: `
        <ol>
          <li><strong>What will we do differently when it changes?</strong> If there is no answer, do not collect it. It will be
          used for something else sooner or later.</li>
          <li><strong>How would a clever, tired person make it look good without improving anything?</strong> Let the team answer.
          They will find three ways in two minutes, and you have learned what to watch for.</li>
          <li><strong>Who gets to see it?</strong> The further a number travels from the team, the less anyone knows about its
          context and the more it is used to judge.</li>
        </ol>
        <p>The second question is the best twenty minutes you can spend on a dashboard. It is also a lot of fun.</p>`
    },
    {
      heading: 'What to do if targets already exist',
      html: `
        <p>Perhaps your organisation wants velocity figures every month, and you cannot stop that. Then add what is missing. Next to
        the requested number, put its opponent and one sentence of context: <em>"Velocity is down 15 percent. Two people were on
        leave, which explains 14 of them. The number of defects has not changed."</em></p>
        <p>You are not refusing the number. You are making it harder to misread. After a few months many managers stop asking for the
        bare figure, because yours answers the question they really had.</p>`
    },
    {
      heading: 'Set goals for outcomes, use measures as instruments',
      html: `
        <p>So may teams have no goals? Of course they may, but let the goal describe a result that somebody cares about: "customers
        can change their address without calling us". The numbers then help you see whether you are getting there. A pilot has a
        destination and an altimeter. No sensible airline pays pilots for altitude.</p>
        <p>When a number and your own eyes disagree, trust your eyes long enough to go and look. The number is a summary somebody
        made of the world. The team is the world.</p>`
    }
  ],
  sources: [
    { title: 'Goodhart\'s law, with the original wording and Strathern\'s version', url: 'https://en.wikipedia.org/wiki/Goodhart%27s_law' },
    { title: 'DORA: software delivery metrics and common pitfalls', url: 'https://dora.dev/guides/dora-metrics/' }
  ]
};
