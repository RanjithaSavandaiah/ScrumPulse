import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { FooterComponent } from '../../core/components/footer/footer.component';
import { MarketingHeaderComponent } from '../marketing-header.component';
import { PageMetadataService } from '../page-metadata.service';

@Component({
  selector: 'app-about',
  imports: [RouterLink, MarketingHeaderComponent, FooterComponent],
  styleUrl: '../marketing.css',
  template: `
    <app-marketing-header />

    <main class="marketing-page">
      <h1>About ScrumPulse</h1>

      <p>
        ScrumPulse is built and maintained by
        <a href="https://www.linkedin.com/in/ranjitha-savandaiah" target="_blank" rel="noopener">Ranjitha Savandaiah</a>, a software
        engineer with more than eleven years of experience in .NET and Angular, working with distributed delivery
        teams. It started as a way to answer a question that kept coming up in sprint reviews
        and that no tool on hand could answer: not <em>what</em> was delivered, but
        <em>where the time went</em>.
      </p>

      <h2>Why it exists</h2>
      <p>
        Standard delivery tooling is good at recording state. It will tell you what is in
        progress, what is done, and how many points closed. It is much weaker at the questions
        a scrum master actually gets asked - why the sprint slipped, whether the next one is
        realistic, and what to change on Monday.
      </p>
      <p>
        Answering those needs elapsed time rather than status: how long work waits between
        stages, how long blockers sit unresolved, and how much capacity leave has removed
        before anyone commits to anything. Those numbers existed in scattered places and nowhere
        together, so the reporting was manual, inconsistent, and produced too late to change the
        sprint it described.
      </p>

      <h2>The principle it is built on</h2>
      <p>
        A metric that cannot change a decision is decoration. Every measurement in ScrumPulse
        attaches to an action available this sprint - a review window to introduce, a blocker to
        escalate, a commitment to revise. Measurements that only produce a chart were left out
        deliberately, however good they look in a report.
      </p>
      <p>
        A second principle shapes how they are framed: the measurements sit on the work, not on
        people. Per-stage timings make it very easy to derive individual scorecards, and the
        moment review latency becomes somebody's number, pull requests get approved quickly and
        read by nobody. The metric would improve and the practice would get worse.
      </p>

      <h2>How the articles are made</h2>
      <p>
        Every <a routerLink="/blog">article</a> explains one idea and follows the same rules. Claims about research or about the Scrum Guide
        link to the original. Worked examples are marked as examples, and their numbers are calculated, not invented to fit. If a widely
        quoted "fact" turns out to be wrong or outdated, the article says so. Drafts are prepared with the help of AI tools and are then
        checked and edited by the author, who is responsible for every sentence.
      </p>
      <p>
        If you find a mistake, please <a routerLink="/contact">write to me</a>. Corrections are made on the page, with the date of the change.
      </p>

      <h2>How the site is paid for</h2>
      <p>
        ScrumPulse is free and its source code is public. The articles and calculators may show advertisements. The app itself never does,
        because it contains your team's data. Advertisers have no influence on what is written here.
      </p>

      <h2>How it is built</h2>
      <p>
        ASP.NET Core on .NET 11 with a clean-architecture separation, Angular on the front end,
        PostgreSQL in production. The AI coaching runs on the Microsoft Agent Framework over
        Groq and Gemini. Its answers are checked against the figures of the squad, and a
        rule-based analysis takes over when a model makes something up or cannot be reached.
        AI never rates people here, and nothing it writes is saved before a person has checked it.
      </p>
      <h2>Contact</h2>
      <p>
        Feedback, corrections and disagreement are all welcome - particularly disagreement about
        the metrics, which is how they get better. The <a routerLink="/contact">contact page</a>
        has the ways to get in touch.
      </p>
    </main>

    <app-footer />
  `
})
export class AboutComponent {
  constructor() {
    inject(PageMetadataService).apply({
      title: 'About ScrumPulse and its author',
      description:
        'Who builds ScrumPulse and writes its articles, how facts are checked, how the site is paid for, and the principles behind the metrics.',
      path: '/about'
    });
  }
}
