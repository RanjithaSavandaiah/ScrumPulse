import { Article } from '../article';

export const article: Article = {
  keyPoints: [
    'The shared hours are the scarcest thing a distributed team owns. Do not spend them on status.',
    'The Scrum Guide dropped the famous three questions in 2020. You are free to run it differently.',
    'Go through the board from right to left, and talk about work instead of people.',
    'A question asked as someone finishes work can cost a full day. Arrange the day around that.'
  ],
  intro: `
    <p>Put half a team in Bengaluru and half in Oslo, and the stand-up quietly changes its nature. It still takes
    fifteen minutes and everyone still says what they did. But a problem mentioned at the wrong moment now waits until
    tomorrow, and the meeting starts to use up the few hours in which it could have been solved.</p>`,
  sections: [
    {
      heading: 'What the meeting is really for',
      html: `
        <p>"What did I do yesterday, what will I do today, is anything in my way?" Many teams treat those three
        questions as a rule. They were removed from the Scrum Guide in 2020. The current guide says the purpose is to
        <strong>inspect progress toward the Sprint Goal</strong> and adapt the plan, and that Developers may use whatever
        structure they like, as long as it ends in a plan for the next day.</p>
        <p>That is good news for distributed teams, because three questions times nine people is a status report. You can
        read a status report. You cannot read a decision that has not been made yet.</p>`
    },
    {
      heading: 'Do the arithmetic on your shared hours',
      html: `
        <p>Bengaluru is four and a half hours ahead of Oslo in winter and three and a half in summer. If both sides work
        from nine to five, they share about three and a half hours in winter. Take away lunch on one side and the
        meetings that always land there, and there may be two real hours left in which a question can be answered
        straight away.</p>
        <p>Fifteen minutes of round-the-table status is an eighth of that. Every day. So make a rule: <strong>anything
        that can be read is written before the call</strong>. The call is for what needs two people at the same time:
        decisions, blockers, and agreeing who helps whom.</p>`
    },
    {
      heading: 'Walk the board from right to left',
      html: `
        <p>Instead of asking each person, start with the items closest to done and move towards the ones just started.
        For each one, ask only: <em>what does this need to move today?</em></p>
        <p>Three things change at once. Work that is nearly finished gets attention first, which is where help pays off
        most. Items nobody mentions become visible, because the card is on the screen even when its owner is quiet. And
        people stop performing busyness, since the question is about the work and not about them.</p>
        <p>With many items in progress, you will not get through them in fifteen minutes. That is not a problem with the
        method. It is telling you that too much is open.</p>`
    },
    {
      heading: 'The most expensive moment to ask a question',
      html: `
        <p>Suppose a developer in Bengaluru has a question at 16:30, when it is noon in Oslo. It is answered in ten
        minutes. Ask it at 18:30 instead, just before logging off, and the answer arrives in the evening. Work resumes the
        next morning. A ten-minute answer has cost a night, and if the answer raises another question, two.</p>
        <p>You cannot remove the time difference, but you can arrange the day around it:</p>
        <ul>
          <li><strong>Start with the uncertain part.</strong> Whoever begins the day first does the work most likely to
          raise questions early, so they arrive while the others are awake.</li>
          <li><strong>Ask complete questions.</strong> What I am trying to do, what I tried, what I will do if I hear
          nothing. The last part is what lets work continue overnight.</li>
          <li><strong>Review before the author wakes up.</strong> Google's review guide gives the same advice for teams
          in different time zones: if they have finished for the day, have your review ready before they start again.</li>
        </ul>`
    },
    {
      heading: 'Write a handover that survives the night',
      html: `
        <p>A blocker mentioned aloud while the person who can solve it is asleep has not really been raised. Written down
        with a start time, it has. A useful handover fits in three lines:</p>
        <blockquote><p><strong>Goal:</strong> customers can pay by invoice.<br>
        <strong>Now:</strong> the form works. Saving fails with a permission error since 14:20 local time.<br>
        <strong>Need:</strong> someone with production access to grant the role. Until then I continue with the
        confirmation e-mail.</p></blockquote>
        <p>Whoever comes online next can act on that without a call. Compare it with "still working on invoices, slight
        issue with permissions", which needs a conversation before it can even be understood.</p>`
    },
    {
      heading: 'Share the inconvenience',
      html: `
        <p>If the meeting is always comfortable for one location, the other one learns what it is worth, whatever anybody
        says about being one team. Change the time every few Sprints so the early morning or late evening moves around. If
        one side truly cannot, say so openly and give something back, such as never booking them for anything else at
        that hour.</p>
        <p>Do the same with who speaks first. On a call, people with poor sound or less confident English lose their turn
        without anybody noticing. A visible order and a visible two-minute timer give the quietest person the same space as
        the loudest, and nobody has to interrupt anybody.</p>`
    },
    {
      heading: 'What tends not to work',
      html: `
        <ul>
          <li><strong>Recording the call for those who missed it.</strong> A twelve-minute video asks for more of someone's
          morning than three written lines, and it is much harder to search.</li>
          <li><strong>Two separate stand-ups with a messenger between them.</strong> The messenger becomes a bottleneck and
          the two halves become two teams.</li>
          <li><strong>Chat threads instead of any call.</strong> Good for status, poor for disagreement. If nobody has
          disagreed for two weeks, you may have lost something.</li>
        </ul>`
    },
    {
      heading: 'An experiment for the next two weeks',
      html: `
        <p>Everyone writes the three-line handover before finishing work. The call starts on the board, from the right.
        Anything that involves only two people moves to directly after the meeting. After ten working days, ask one
        question: <em>did we solve more things in the shared hours than before?</em> Keep what helped.</p>`
    }
  ],
  sources: [
    { title: 'The Scrum Guide: purpose and structure of the Daily Scrum', url: 'https://scrumguides.org/scrum-guide.html' },
    { title: 'Google Engineering Practices: cross-time-zone reviews', url: 'https://google.github.io/eng-practices/review/reviewer/speed.html' }
  ]
};
