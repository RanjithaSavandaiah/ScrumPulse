import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { CORE_PIPES } from '../../../../core/pipes';
import { ReportExportService } from '../../../../core/services/report-export.service';

type ReportData = ReturnType<ReportExportService['filterData']>;

const sum = <T>(items: readonly T[], amount: (item: T) => number | undefined) => items.reduce((total, item) => total + (amount(item) || 0), 0);

@Component({
  selector: 'app-report-preview',
  imports: [IconComponent, ...CORE_PIPES, DatePipe, DecimalPipe],
  templateUrl: './report-preview.component.html',
  styleUrl: './report-preview.component.css'
})
export class ReportPreviewComponent {
  readonly preview = input.required<ReportData>();

  readonly standups = computed(() => this.preview().standupCompliance);
  readonly totalPoints = computed(() => sum(this.preview().workItems, item => item.storyPoints));
  readonly donePoints = computed(() =>
    sum(this.preview().workItems.filter(item => String(item.status).toLowerCase().includes('done')), item => item.storyPoints)
  );
  readonly totalComments = computed(() => sum(this.preview().prLogs, log => log.totalCommentsCount));
  readonly actionableComments = computed(() => sum(this.preview().prLogs, log => log.actionableCommentsCount));
}
