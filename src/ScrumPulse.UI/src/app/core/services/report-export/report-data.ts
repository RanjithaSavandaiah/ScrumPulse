import type { ReportExportService } from '../report-export.service';

export type ReportData = ReturnType<ReportExportService['filterData']>;

export const fileNameFor = (data: ReportData, extension: string) =>
  `ScrumPulse_${data.memberLabel.replace(/[^a-zA-Z0-9]/g, '_')}_${data.scopeLabel.replace(/[^a-zA-Z0-9]/g, '_')}.${extension}`;
