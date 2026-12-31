import { Component, computed, inject, signal } from '@angular/core';
import { FormField, form, max, min } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { FooterComponent } from '../../core/components/footer/footer.component';
import { MarketingHeaderComponent } from '../marketing-header.component';
import { PageMetadataService } from '../page-metadata.service';
import { forecastSprints, parseNumbers } from './calculations';
import { FIELD_STATUS_CLASSES } from '../../core/forms/field-status';

@Component({
  selector: 'app-sprint-forecast',
  providers: [FIELD_STATUS_CLASSES],
  imports: [FormField, RouterLink, MarketingHeaderComponent, FooterComponent],
  styleUrls: ['../marketing.css', './tools.css'],
  template: `
    <app-marketing-header />

    <main class="marketing-page">
      <a class="back-link" routerLink="/tools">← All calculators</a>
      <h1>Sprint forecast calculator</h1>
      <p>
        When will the remaining work be finished, and how sure can you be? Enter how many items your team finished in recent
        Sprints. The calculator plays through 200,000 possible futures and counts how many of them are done by when.
      </p>

      <section class="tool-panel" aria-label="Calculator">
        <div class="tool-inputs">
          <label class="wide">
            Items finished in each of the last Sprints
            <textarea rows="2" data-testid="history" [formField]="historyField"></textarea>
            <small>Separate with commas, spaces or new lines. Six to twelve Sprints work best.</small>
          </label>
          <label>
            Items still to do
            <input type="number" data-testid="items" [formField]="itemsField" />
          </label>
          <label>
            Weeks per Sprint
            <input type="number" data-testid="weeks" [formField]="weeksField" />
          </label>
        </div>

        <div class="tool-result" role="status">
          @if (problem(); as message) {
            <p class="tool-problem">{{ message }}</p>
          } @else if (forecast(); as result) {
            <p class="tool-headline">
              <strong data-testid="likely">{{ result.likely }} Sprints</strong>, about {{ result.likely * weeks() }} weeks, is a promise you can
              expect to keep in at least 85 of 100 cases.
            </p>
            <table>
              <caption>Chance of being finished</caption>
              <thead>
                <tr><th scope="col">Within</th><th scope="col">Weeks</th><th scope="col">Chance</th><th scope="col" aria-hidden="true"></th></tr>
              </thead>
              <tbody>
                @for (row of result.rows; track row.sprints) {
                  <tr [class.is-likely]="row.sprints === result.likely">
                    <td>{{ row.sprints }} Sprints</td>
                    <td>{{ row.sprints * weeks() }}</td>
                    <td>{{ row.chance }}%</td>
                    <td class="tool-bar" aria-hidden="true"><span [style.width.%]="row.chance"></span></td>
                  </tr>
                }
              </tbody>
            </table>
            <p>
              Dividing by the average gives {{ average() }} Sprints. Compare that with the table: an average is closer to a coin toss than
              to a promise.
            </p>
          }
        </div>
      </section>

      <h2>How it works</h2>
      <p>
        Picture your past Sprints as slips of paper in a bowl. The calculator draws one, subtracts that number from the remaining work,
        puts the slip back and draws again until nothing is left. That is one possible future. It repeats this 200,000 times and counts.
        The method is called a Monte Carlo simulation, and it needs no estimates, only what your team has really finished.
      </p>

      <h2>How to read the result</h2>
      <ul>
        <li><strong>Around 50%:</strong> even odds. Fine for an internal target if everybody knows what it means.</li>
        <li><strong>85%:</strong> a common choice for a promise to a customer.</li>
        <li><strong>95% and more:</strong> for dates that must not be missed.</li>
      </ul>
      <p>Always pass on two numbers, a date and its chance. The person asking can then decide how much certainty is worth.</p>

      <h2>When not to trust it</h2>
      <ul>
        <li>The team has changed a lot. Use only the Sprints since then.</li>
        <li>The list keeps growing. Add the number of items you expect to be added.</li>
        <li>Your Sprints differ in length. Convert them to the same length first.</li>
        <li>Half-finished items were counted. Only finished ones belong here.</li>
      </ul>

      <h2>Your data stays with you</h2>
      <p>The calculation runs in your browser. Nothing you type is sent to us or stored.</p>

      <p>
        More on the method, with an example of why three teams with the same average need different deadlines:
        <a routerLink="/blog/monte-carlo-forecasting">When will it be done?</a>
      </p>
    </main>

    <app-footer />
  `
})
export class SprintForecastComponent {
  protected readonly historyText = signal('6, 9, 4, 7, 8, 3, 7, 8');
  protected readonly items = signal(40);
  protected readonly weeks = signal(2);

  protected readonly historyField = form(this.historyText);
  protected readonly itemsField = form(this.items, path => {
    min(path, 1);
    max(path, 500);
  });
  protected readonly weeksField = form(this.weeks, path => {
    min(path, 1);
    max(path, 4);
  });

  private readonly history = computed(() => parseNumbers(this.historyText()));

  protected readonly problem = computed(() => {
    const { values, rejected } = this.history();
    if (rejected.length > 0) return `This is not a number: ${rejected[0]}`;
    if (values.length < 3) return 'Enter at least three Sprints. With fewer, any forecast would be a guess.';
    if (!values.some(value => value > 0)) return 'At least one Sprint needs a finished item.';
    if (!(this.items() >= 1 && this.items() <= 500)) return 'Enter between 1 and 500 items still to do.';
    return null;
  });

  protected readonly forecast = computed(() => (this.problem() ? null : forecastSprints(this.history().values, this.items())));

  protected readonly average = computed(() => {
    const { values } = this.history();
    return ((this.items() * values.length) / values.reduce((sum, value) => sum + value, 0)).toFixed(1);
  });

  constructor() {
    inject(PageMetadataService).apply({
      title: 'Sprint forecast calculator (Monte Carlo) - ScrumPulse',
      description: 'Free calculator: enter the items finished in your last Sprints and see when the rest will be done, with the chance of each date. Runs in your browser.',
      path: '/tools/sprint-forecast'
    });
  }
}
