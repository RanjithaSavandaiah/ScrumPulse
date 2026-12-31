import { Component, ElementRef, computed, inject, linkedSignal, signal, viewChild } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormField, form } from '@angular/forms/signals';
import { DomSanitizer } from '@angular/platform-browser';
import { IconComponent } from '../../core/components/icon/icon.component';
import { InsightsService } from '../../core/services/insights.service';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { ThemeService } from '../../core/services/theme.service';
import { downloadFile } from '../../core/utils/download-file';
import { rememberReportSaved } from '../../core/utils/remembered-choices';
import { Audience, buildReportDocument, fileNameOf } from './report-document';

const DEFAULT_SPRINT_COUNT = 6;

@Component({
  selector: 'app-developer-report',
  imports: [FormField, IconComponent],
  templateUrl: './developer-report.component.html',
  styleUrl: './developer-report.component.css',
  host: { '(window:resize)': 'fitFrame()' }
})
export class DeveloperReportComponent {
  private readonly state = inject(ScrumStateService);
  private readonly insights = inject(InsightsService);
  private readonly theme = inject(ThemeService);
  private readonly sanitizer = inject(DomSanitizer);
  private readonly frame = viewChild<ElementRef<HTMLIFrameElement>>('frame');

  readonly sprints = computed(() => this.state.sprints()
    .filter(sprint => new Date(sprint.startDate) <= new Date())
    .sort((left, right) => left.startDate.localeCompare(right.startDate)));

  readonly fromSprintId = linkedSignal(() => this.sprints().at(-DEFAULT_SPRINT_COUNT)?.id ?? this.sprints()[0]?.id ?? '');
  readonly toSprintId = linkedSignal(() => this.sprints().at(-1)?.id ?? '');
  readonly audience = signal<Audience>('scrum-master');
  readonly fromField = form(this.fromSprintId);
  readonly toField = form(this.toSprintId);
  readonly audienceField = form(this.audience);

  readonly report = rxResource({
    params: () => this.toSprintId() ? { from: this.fromSprintId(), to: this.toSprintId() } : undefined,
    stream: ({ params }) => this.insights.getDeveloperReport(params.from, params.to)
  });

  /** Every text in it is escaped, and the frame cannot run scripts. */
  readonly page = computed(() => this.report.hasValue()
    // eslint-disable-next-line no-restricted-properties -- see above
    ? this.sanitizer.bypassSecurityTrustHtml(buildReportDocument(this.report.value(), this.audience(), this.theme.theme()))
    : null);

  showWholePage(): void {
    // A list that is opened makes the page longer. The event does not bubble, so it is caught on the way down.
    this.frame()!.nativeElement.contentDocument!.addEventListener('toggle', () => this.fitFrame(), true);
    this.fitFrame();
  }

  fitFrame(): void {
    const frame = this.frame()?.nativeElement;
    if (frame) frame.style.height = `${frame.contentDocument!.body.scrollHeight}px`;
  }

  print(): void {
    this.frame()!.nativeElement.contentWindow!.print();
  }

  savePage(): void {
    const report = this.report.value()!;
    downloadFile(fileNameOf(report, this.audience(), 'html'), new Blob([buildReportDocument(report, this.audience())], { type: 'text/html' }));
    rememberReportSaved(report.generatedAtUtc);
  }

  async saveExcel(): Promise<void> {
    const { saveWorkbook } = await import('./report-workbook');
    const report = this.report.value()!;
    await saveWorkbook(report, this.audience());
    rememberReportSaved(report.generatedAtUtc);
  }
}
