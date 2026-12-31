import { Component, OnInit, computed, inject, linkedSignal, signal } from '@angular/core';
import { FormField, form } from '@angular/forms/signals';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { InsightsService } from '../../core/services/insights.service';
import { NotificationService } from '../../core/services/notification.service';
import { ReportExportService, ExportFilterOptions } from '../../core/services/report-export.service';
import { IconComponent } from '../../core/components/icon/icon.component';
import { notBefore } from '../../core/forms/rules';
import { AiSuggestionResponse, SprintHealth, SprintVelocityTrend } from '../../core/models/scrum.models';
import {
  generateDynamicMonths,
  generateDynamicQuarters,
  getCurrentMonthValue,
  getCurrentQuarterValue,
  TWO_WEEKS_IN_MS,
  getDatePresetRange,
  getThisMonthDateRange,
  getSprintDateRange
} from '../../core/utils/date-utils';
import { CORE_PIPES } from '../../core/pipes';
import { AiAnalysisComponent } from './components/ai-analysis/ai-analysis.component';
import { ReportPreviewComponent } from './components/report-preview/report-preview.component';
import { SprintComparisonComponent } from './components/sprint-comparison/sprint-comparison.component';
import { SprintInsightsComponent } from './components/sprint-insights/sprint-insights.component';

export const COPY_NOTIFICATION_TIMEOUT_MS = 2500;

@Component({
  selector: 'app-executive',
  imports: [FormField, IconComponent, AiAnalysisComponent, ReportPreviewComponent, SprintComparisonComponent, SprintInsightsComponent, ...CORE_PIPES],
  templateUrl: './executive.component.html',
  styleUrl: './executive.component.css'
})
export class ExecutiveComponent implements OnInit {
  state = inject(ScrumStateService);
  private readonly insights = inject(InsightsService);
  private readonly notification = inject(NotificationService);
  protected readonly exportService = inject(ReportExportService);

  readonly selectedMemberId = signal<string>('ALL');
  readonly selectedTimeScope = signal<'SPRINT' | 'MONTH' | 'QUARTER' | 'CUSTOM' | 'ALL'>('SPRINT');
  private readonly defaultSprintId = computed(() => this.state.activeSprint()?.id || this.state.sprints()[0]?.id || 'ALL');
  readonly selectedSprintId = linkedSignal({ source: this.defaultSprintId, computation: id => id });
  readonly selectedMonth = signal<string>(getCurrentMonthValue());
  readonly selectedQuarter = signal<string>(getCurrentQuarterValue());
  readonly dateRange = signal({
    start: new Date(Date.now() - TWO_WEEKS_IN_MS).toISOString().split('T')[0],
    end: new Date().toISOString().split('T')[0]
  });

  readonly memberField = form(this.selectedMemberId);
  readonly sprintField = form(this.selectedSprintId);
  readonly monthField = form(this.selectedMonth);
  readonly quarterField = form(this.selectedQuarter);
  readonly dateFields = form(this.dateRange, path => notBefore(path.end, path.start, 'The last day cannot be before the first day'));

  readonly aiData = signal<AiSuggestionResponse | null>(null);
  readonly loadingAi = signal<boolean>(false);

  readonly velocityTrend = signal<SprintVelocityTrend | null>(null);
  readonly sprintHealth = signal<SprintHealth | null>(null);
  readonly loadingMetrics = signal<boolean>(false);

  readonly showComparison = signal(false);

  monthsList = generateDynamicMonths(11, 2);
  quartersList = generateDynamicQuarters(6, 1);

  readonly metricsError = signal<string | null>(null);

  ngOnInit(): void {
    this.refreshAiIntelligence();
    this.loadExecutiveMetrics();
  }

  loadExecutiveMetrics(): void {
    this.loadingMetrics.set(true);
    this.metricsError.set(null);
    this.insights.getVelocityTrend().subscribe({
      next: (data) => this.velocityTrend.set(data),
      error: (error) => {
        console.error('[ExecutiveComponent] Failed to load velocity trend:', error);
        this.metricsError.set('Unable to load velocity trend: ' + error.message);
      }
    });

    const sprintId = this.selectedSprintId();
    if (sprintId && sprintId !== 'ALL') {
      this.insights.getSprintHealth(sprintId).subscribe({
        next: (data) => {
          this.sprintHealth.set(data);
          this.loadingMetrics.set(false);
        },
        error: (error) => {
          console.error('[ExecutiveComponent] Failed to load sprint health:', error);
          this.metricsError.set('Unable to load sprint health: ' + error.message);
          this.loadingMetrics.set(false);
        }
      });
    } else {
      this.sprintHealth.set(null);
      this.loadingMetrics.set(false);
    }
  }

  refreshAiIntelligence(): void {
    this.loadingAi.set(true);
    const memberId = this.selectedMemberId();
    // Individual insights are only for a Scrum Master.
    if (memberId !== 'ALL' && this.state.isScrumMaster()) {
      this.insights.getIndividualAi(memberId).subscribe({
        next: (data) => { this.aiData.set(data); this.loadingAi.set(false); },
        error: (failure: Error) => this.showAiFailure(failure)
      });
    } else if (this.selectedTimeScope() === 'SPRINT') {
      const sprintId = this.selectedSprintId();
      if (sprintId && sprintId !== 'ALL') {
        this.insights.getProjectAi(sprintId).subscribe({
          next: (data) => { this.aiData.set(data); this.loadingAi.set(false); },
          error: (failure: Error) => this.showAiFailure(failure)
        });
      } else {
        this.insights.getCompanyAi().subscribe({
          next: (data) => { this.aiData.set(data); this.loadingAi.set(false); },
          error: (failure: Error) => this.showAiFailure(failure)
        });
      }
    } else {
      this.insights.getCompanyAi().subscribe({
        next: (data) => { this.aiData.set(data); this.loadingAi.set(false); },
        error: (failure: Error) => this.showAiFailure(failure)
      });
    }
  }

  private showAiFailure(failure: Error): void {
    this.loadingAi.set(false);
    this.notification.showError('Analysis Not Available', failure.message);
  }

  readonly currentOptions = computed<ExportFilterOptions>(() => {
    return {
      memberId: this.selectedMemberId(),
      timeScopeType: this.selectedTimeScope(),
      sprintId: this.selectedTimeScope() === 'SPRINT' ? this.selectedSprintId() : undefined,
      month: this.selectedTimeScope() === 'MONTH' ? this.selectedMonth() : undefined,
      quarter: this.selectedTimeScope() === 'QUARTER' ? this.selectedQuarter() : undefined,
      startDate: this.selectedTimeScope() === 'CUSTOM' ? this.dateRange().start : undefined,
      endDate: this.selectedTimeScope() === 'CUSTOM' ? this.dateRange().end : undefined
    };
  });

  readonly filteredPreview = computed(() => {
    return this.exportService.filterData(this.currentOptions());
  });

  applyCustomPreset(days: number): void {
    this.showRange(getDatePresetRange(days));
  }

  applyThisMonthPreset(): void {
    this.showRange(getThisMonthDateRange());
  }

  applySprintDatesPreset(): void {
    const active = this.state.activeSprint();
    const range = getSprintDateRange(active?.startDate, active?.endDate);
    if (range) this.showRange(range);
  }

  private showRange({ startDate, endDate }: { startDate: string; endDate: string }): void {
    this.dateRange.set({ start: startDate, end: endDate });
  }

  exportExcel(): Promise<void> {
    return this.reportFailure(this.exportService.exportToExcel(this.currentOptions()));
  }

  exportPdf(): Promise<void> {
    return this.reportFailure(this.exportService.exportToPdf(this.currentOptions()));
  }

  private async reportFailure(exporting: Promise<void>): Promise<void> {
    try {
      await exporting;
    } catch (failure) {
      console.warn('[ExecutiveComponent] Failed to create the report:', failure);
      this.notification.showError('Report Not Created', 'Reload the page and try again.');
    }
  }

  readonly copiedSummary = signal<boolean>(false);

  copySummary(): void {
    let summaryText = this.state.executiveReport()?.executiveSummaryMarkdown || '';
    const compliance = this.filteredPreview().standupCompliance;
    const missedInfo = `\n\n### Standups\n` +
      `- Logged: ${compliance.loggedDays} of ${compliance.expectedDays} (${compliance.complianceRate}%)\n` +
      `- Missed on: ${compliance.missedDates.join(', ') || 'no day'}\n`;

    summaryText = summaryText ? (summaryText + missedInfo) : missedInfo.trim();
    if (summaryText) {
      navigator.clipboard.writeText(summaryText).then(
        () => {
          this.copiedSummary.set(true);
          setTimeout(() => this.copiedSummary.set(false), COPY_NOTIFICATION_TIMEOUT_MS);
        },
        error => {
          console.warn('[ExecutiveComponent] Failed to copy the summary:', error);
          this.notification.showError('Summary Not Copied', 'The browser refused access to the clipboard.');
        }
      );
    }
  }

  exportSprintCsv(): void {
    const sprintId = this.selectedSprintId();
    if (sprintId && sprintId !== 'ALL') {
      this.insights.exportSprintCsv(sprintId);
    }
  }
}
