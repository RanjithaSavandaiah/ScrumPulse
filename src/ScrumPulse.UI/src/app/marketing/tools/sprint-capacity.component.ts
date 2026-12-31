import { Component, computed, inject, signal } from '@angular/core';
import { FormField, form, max, min } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { FooterComponent } from '../../core/components/footer/footer.component';
import { MarketingHeaderComponent } from '../marketing-header.component';
import { PageMetadataService } from '../page-metadata.service';
import { CapacityInput, sprintCapacity } from './calculations';
import { FIELD_STATUS_CLASSES } from '../../core/forms/field-status';

interface Field {
  key: keyof CapacityInput;
  label: string;
  hint: string;
  max: number;
  step: number;
}

@Component({
  selector: 'app-sprint-capacity',
  providers: [FIELD_STATUS_CLASSES],
  imports: [FormField, RouterLink, MarketingHeaderComponent, FooterComponent],
  styleUrls: ['../marketing.css', './tools.css'],
  template: `
    <app-marketing-header />

    <main class="marketing-page">
      <a class="back-link" routerLink="/tools">← All calculators</a>
      <h1>Sprint capacity calculator</h1>
      <p>
        How many hours does your team really have for planned work in the next Sprint? Fill in the calendar, and see step by step what is
        left of the number on paper.
      </p>

      <section class="tool-panel" aria-label="Calculator">
        <div class="tool-inputs">
          @for (field of fields; track field.key) {
            <label>
              {{ field.label }}
              <input
                type="number"
                [step]="field.step"
                [attr.data-testid]="field.key"
                [formField]="inputFields[field.key]"
              />
              <small>{{ field.hint }}</small>
            </label>
          }
        </div>

        <div class="tool-result" role="status">
          @if (problem(); as message) {
            <p class="tool-problem">{{ message }}</p>
          } @else {
            <p class="tool-headline">
              <strong data-testid="capacity">{{ available() }} hours</strong> for planned work. That is {{ share() }}% of the hours on paper.
            </p>
            <table>
              <caption>Where the hours go</caption>
              <thead><tr><th scope="col">Step</th><th scope="col">Hours left</th><th scope="col" aria-hidden="true"></th></tr></thead>
              <tbody>
                @for (step of steps(); track step.label) {
                  <tr>
                    <td>{{ step.label }}</td>
                    <td>{{ step.hours }}</td>
                    <td class="tool-bar" aria-hidden="true"><span [style.width.%]="(step.hours / steps()[0].hours) * 100"></span></td>
                  </tr>
                }
              </tbody>
            </table>
          }
        </div>
      </section>

      <h2>How to fill in the fields</h2>
      <ul>
        <li><strong>Leave days</strong> are the total for the team, and only working days that fall inside this Sprint. Two people away for
          three days each make six.</li>
        <li><strong>Meetings</strong> include planning, stand-ups, review and retrospective. In a two-week Sprint those alone take up
          several hours for each person.</li>
        <li><strong>Reviews, questions and support</strong> is the work that never gets a card. If you do not know the figure, let everyone
          note for one week how many hours went into Sprint items. The rest is your answer.</li>
      </ul>

      <h2>From hours to a plan</h2>
      <p>
        Do not fill all of these hours. Things turn out harder than expected, and a full plan has no room for that. Many teams choose items
        for about 80 percent and keep a few small ones ready.
      </p>
      <p>
        If your team plans in points or items, compare capacities. If the last Sprint had 300 real hours and this one has 240, plan 80
        percent of what you finished last time. You never need to convert points into hours for this, and you should not.
      </p>

      <h2>What no calculator knows</h2>
      <p>
        If the only person who can deploy is on holiday, the hours look fine and nothing gets released. So after the arithmetic, ask one more
        question: <em>what can we not do while these people are away?</em>
      </p>

      <h2>Your data stays with you</h2>
      <p>The calculation runs in your browser. Nothing you type is sent to us or stored.</p>

      <p>
        The reasoning, the classic mistakes and a planning checklist:
        <a routerLink="/blog/sprint-capacity-planning">Why six people and ten days are not 480 hours</a>
      </p>
    </main>

    <app-footer />
  `
})
export class SprintCapacityComponent {
  protected readonly fields: Field[] = [
    { key: 'people', label: 'People in the team', hint: 'Only those who work on Sprint items', max: 50, step: 1 },
    { key: 'days', label: 'Working days in the Sprint', hint: 'Without weekends', max: 23, step: 1 },
    { key: 'hoursPerDay', label: 'Hours per day', hint: 'As agreed in the contract', max: 12, step: 0.5 },
    { key: 'publicHolidays', label: 'Public holidays', hint: 'Days when nobody works', max: 23, step: 0.5 },
    { key: 'leaveDays', label: 'Leave days, all together', hint: 'Holiday, training and other absence', max: 1000, step: 0.5 },
    { key: 'meetingShare', label: 'Meetings, in percent', hint: '10 to 20 is common', max: 100, step: 5 },
    { key: 'supportShare', label: 'Reviews and support, in percent', hint: '15 to 30 is common', max: 100, step: 5 }
  ];

  protected readonly input = signal<CapacityInput>({
    people: 6, days: 10, hoursPerDay: 8, publicHolidays: 1, leaveDays: 6, meetingShare: 15, supportShare: 20
  });
  protected readonly inputFields = form(this.input, path => {
    for (const field of this.fields) {
      min(path[field.key], 0);
      max(path[field.key], field.max);
    }
  });

  protected readonly problem = computed(() => {
    const wrong = this.fields.find(({ key, max }) => !(this.input()[key] >= 0 && this.input()[key] <= max));
    if (wrong) return `"${wrong.label}" must be between 0 and ${wrong.max}.`;
    return this.steps()[0].hours > 0 ? null : 'Enter at least one person, one day and one hour.';
  });

  protected readonly steps = computed(() => sprintCapacity(this.input()));
  protected readonly available = computed(() => this.steps()[this.steps().length - 1].hours);
  protected readonly share = computed(() => Math.round((this.available() / this.steps()[0].hours) * 100));

  constructor() {
    inject(PageMetadataService).apply({
      title: 'Sprint capacity calculator - ScrumPulse',
      description: 'Free calculator: from team size, leave, public holidays and meetings to the hours that are really left for planned work. Runs in your browser.',
      path: '/tools/sprint-capacity'
    });
  }
}
