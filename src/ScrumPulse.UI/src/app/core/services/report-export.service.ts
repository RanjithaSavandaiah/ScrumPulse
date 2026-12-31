import { inject, Service } from '@angular/core';
import { ScrumStateService } from './scrum-state.service';
import { DailyStandup, TeamLeave, TeamMember, Sprint } from '../models/scrum.models';
import { downloadFile } from '../utils/download-file';
import { daysOffAt } from '../utils/holiday-calendar';
import { cleanName, getRoleLabel, isDeliveryRole } from '../utils/format-utils';

export interface ExportFilterOptions {
  memberId: string; // 'ALL' or specific member ID
  timeScopeType: 'SPRINT' | 'MONTH' | 'QUARTER' | 'CUSTOM' | 'ALL';
  sprintId?: string;
  month?: string; // format: 'YYYY-MM' e.g. '2026-08'
  quarter?: string; // format: '2026-Q1', '2026-Q2', '2026-Q3', '2026-Q4'
  startDate?: string; // format: 'YYYY-MM-DD'
  endDate?: string; // format: 'YYYY-MM-DD'
}

@Service()
export class ReportExportService {
  private state = inject(ScrumStateService);

  private cleanName(name: string): string {
    return cleanName(name);
  }

  private isDateInMonth(dateStr: string | Date | undefined | null, targetYearMonth: string): boolean {
    if (!dateStr || !targetYearMonth) return false;
    const date = new Date(dateStr);
    if (isNaN(date.getTime())) return false;
    const yearMonth = `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}`;
    return yearMonth === targetYearMonth;
  }

  private isDateInQuarter(dateStr: string | Date | undefined | null, targetQuarter: string): boolean {
    if (!dateStr || !targetQuarter) return false;
    const parts = targetQuarter.split('-Q');
    if (parts.length !== 2) return false;
    const year = parseInt(parts[0], 10);
    const quarter = parseInt(parts[1], 10);
    const date = new Date(dateStr);
    if (isNaN(date.getTime())) return false;
    if (date.getFullYear() !== year) return false;
    const month = date.getMonth() + 1;
    const itemQuarter = Math.ceil(month / 3);
    return itemQuarter === quarter;
  }

  private isDateInRange(dateStr: string | Date | undefined | null, startDate?: string, endDate?: string): boolean {
    if (!dateStr) return false;
    const date = new Date(dateStr);
    if (isNaN(date.getTime())) return false;
    if (startDate) {
      const start = new Date(startDate);
      start.setHours(0, 0, 0, 0);
      if (date < start) return false;
    }
    if (endDate) {
      const end = new Date(endDate);
      end.setHours(23, 59, 59, 999);
      if (date > end) return false;
    }
    return true;
  }

  public filterData(options: ExportFilterOptions) {
    const members = this.state.squadMembers();
    const sprints = this.state.sprints();
    let selectedMember: TeamMember | null = null;

    if (options.memberId !== 'ALL') {
      selectedMember = members.find(member => member.id === options.memberId) || null;
    }

    let workItems = this.state.workItems();
    if (options.memberId !== 'ALL') {
      workItems = workItems.filter(item => item.assigneeId === options.memberId);
    }
    if (options.timeScopeType === 'SPRINT' && options.sprintId && options.sprintId !== 'ALL') {
      workItems = workItems.filter(item => item.sprintId === options.sprintId);
    } else if (options.timeScopeType === 'MONTH' && options.month) {
      workItems = workItems.filter(item => this.isDateInMonth(item.createdAtUtc || item.completedAtUtc, options.month!));
    } else if (options.timeScopeType === 'QUARTER' && options.quarter) {
      workItems = workItems.filter(item => this.isDateInQuarter(item.createdAtUtc || item.completedAtUtc, options.quarter!));
    } else if (options.timeScopeType === 'CUSTOM') {
      workItems = workItems.filter(item => this.isDateInRange(item.createdAtUtc || item.completedAtUtc, options.startDate, options.endDate));
    }

    let prLogs = this.state.prLogs();
    if (options.memberId !== 'ALL') {
      prLogs = prLogs.filter(pullRequest => pullRequest.authorId === options.memberId);
    }
    if (options.timeScopeType === 'SPRINT' && options.sprintId && options.sprintId !== 'ALL') {
      prLogs = prLogs.filter(pullRequest => pullRequest.sprintId === options.sprintId);
    } else if (options.timeScopeType === 'MONTH' && options.month) {
      prLogs = prLogs.filter(pullRequest => this.isDateInMonth(pullRequest.createdAtUtc, options.month!));
    } else if (options.timeScopeType === 'QUARTER' && options.quarter) {
      prLogs = prLogs.filter(pullRequest => this.isDateInQuarter(pullRequest.createdAtUtc, options.quarter!));
    } else if (options.timeScopeType === 'CUSTOM') {
      prLogs = prLogs.filter(pullRequest => this.isDateInRange(pullRequest.createdAtUtc, options.startDate, options.endDate));
    }

    let standups = this.state.standups();
    if (options.memberId !== 'ALL') {
      standups = standups.filter(standup => standup.teamMemberId === options.memberId);
    }
    if (options.timeScopeType === 'MONTH' && options.month) {
      standups = standups.filter(standup => this.isDateInMonth(standup.standupDate, options.month!));
    } else if (options.timeScopeType === 'QUARTER' && options.quarter) {
      standups = standups.filter(standup => this.isDateInQuarter(standup.standupDate, options.quarter!));
    } else if (options.timeScopeType === 'CUSTOM') {
      standups = standups.filter(standup => this.isDateInRange(standup.standupDate, options.startDate, options.endDate));
    }

    let leaves = this.state.leaves();
    if (options.memberId !== 'ALL') {
      leaves = leaves.filter(leave => leave.teamMemberId === options.memberId);
    }
    if (options.timeScopeType === 'MONTH' && options.month) {
      leaves = leaves.filter(leave => this.isDateInMonth(leave.startDate, options.month!) || this.isDateInMonth(leave.endDate, options.month!));
    } else if (options.timeScopeType === 'QUARTER' && options.quarter) {
      leaves = leaves.filter(leave => this.isDateInQuarter(leave.startDate, options.quarter!) || this.isDateInQuarter(leave.endDate, options.quarter!));
    } else if (options.timeScopeType === 'CUSTOM') {
      leaves = leaves.filter(leave => this.isDateInRange(leave.startDate, options.startDate, options.endDate) || this.isDateInRange(leave.endDate, options.startDate, options.endDate));
    }

    let reviews = this.state.monthlyFeedbacks();
    if (options.memberId !== 'ALL') {
      reviews = reviews.filter(review => review.teamMemberId === options.memberId);
    }
    if (options.timeScopeType === 'MONTH' && options.month) {
      reviews = reviews.filter(review => review.monthYear === options.month);
    } else if (options.timeScopeType === 'CUSTOM') {
      reviews = reviews.filter(review => this.isDateInRange(review.createdAtUtc, options.startDate, options.endDate));
    }

    let kudos = this.state.kudos();
    if (options.memberId !== 'ALL') {
      kudos = kudos.filter(kudosCard => kudosCard.receiverId === options.memberId || kudosCard.senderId === options.memberId);
    }
    if (options.timeScopeType === 'MONTH' && options.month) {
      kudos = kudos.filter(kudosCard => this.isDateInMonth(kudosCard.createdAtUtc, options.month!));
    } else if (options.timeScopeType === 'QUARTER' && options.quarter) {
      kudos = kudos.filter(kudosCard => this.isDateInQuarter(kudosCard.createdAtUtc, options.quarter!));
    } else if (options.timeScopeType === 'CUSTOM') {
      kudos = kudos.filter(kudosCard => this.isDateInRange(kudosCard.createdAtUtc, options.startDate, options.endDate));
    }

    let techTalks = this.state.techTalks();
    if (options.memberId !== 'ALL') {
      techTalks = techTalks.filter(talk => talk.presenterId === options.memberId);
    }
    if (options.timeScopeType === 'MONTH' && options.month) {
      techTalks = techTalks.filter(talk => this.isDateInMonth(talk.talkDate, options.month!));
    } else if (options.timeScopeType === 'QUARTER' && options.quarter) {
      techTalks = techTalks.filter(talk => this.isDateInQuarter(talk.talkDate, options.quarter!));
    } else if (options.timeScopeType === 'CUSTOM') {
      techTalks = techTalks.filter(talk => this.isDateInRange(talk.talkDate, options.startDate, options.endDate));
    }

    let scopeLabel = 'All History';
    if (options.timeScopeType === 'SPRINT') {
      const sprint = sprints.find(sprint => sprint.id === options.sprintId);
      scopeLabel = sprint ? `Sprint: ${sprint.name}` : 'All Sprints';
    } else if (options.timeScopeType === 'MONTH' && options.month) {
      scopeLabel = `Month: ${options.month}`;
    } else if (options.timeScopeType === 'QUARTER' && options.quarter) {
      scopeLabel = `Quarter: ${options.quarter}`;
    } else if (options.timeScopeType === 'CUSTOM') {
      const startText = options.startDate || 'Start';
      const endText = options.endDate || 'Present';
      scopeLabel = `Custom: ${startText} to ${endText}`;
    }

    const memberLabel = selectedMember ? `${this.cleanName(selectedMember.name)} (${getRoleLabel(selectedMember.role)})` : 'Whole squad';

    const standupCompliance = this.calculateStandupCompliance(
      options.memberId,
      options,
      standups,
      leaves,
      sprints
    );

    let blockers = this.state.blockers();
    if (options.sprintId && options.sprintId !== 'ALL') {
      blockers = blockers.filter(blocker => blocker.sprintId === options.sprintId);
    }

    return {
      selectedMember,
      memberLabel,
      scopeLabel,
      workItems,
      prLogs,
      standups,
      leaves,
      reviews,
      kudos,
      techTalks,
      standupCompliance,
      missedBy: selectedMember ? memberLabel : 'Somebody in the squad',
      blockers
    };
  }

  public calculateStandupCompliance(
    memberId: string,
    options: ExportFilterOptions,
    standups: DailyStandup[],
    leaves: TeamLeave[],
    sprints: Sprint[]
  ) {
    const formatYmd = (date: Date): string => {
      const year = date.getFullYear();
      const month = String(date.getMonth() + 1).padStart(2, '0');
      const day = String(date.getDate()).padStart(2, '0');
      return `${year}-${month}-${day}`;
    };

    const parseToLocalMidnight = (value: string | Date): Date => {
      if (typeof value === 'string' && value.length >= 10 && value.includes('-')) {
        const parts = value.substring(0, 10).split('-').map(Number);
        if (parts.length === 3 && !isNaN(parts[0]) && !isNaN(parts[1]) && !isNaN(parts[2])) {
          return new Date(parts[0], parts[1] - 1, parts[2], 0, 0, 0, 0);
        }
      }
      const date = new Date(value);
      date.setHours(0, 0, 0, 0);
      return date;
    };

    let rangeStart: Date;
    let rangeEnd: Date;
    const now = new Date();

    if (options.timeScopeType === 'SPRINT') {
      const sprint = sprints.find(sprint => sprint.id === options.sprintId) || sprints.find(sprint => sprint.isActive) || sprints[0];
      if (sprint && sprint.startDate && sprint.endDate) {
        rangeStart = parseToLocalMidnight(sprint.startDate);
        rangeEnd = parseToLocalMidnight(sprint.endDate);
        rangeEnd.setHours(23, 59, 59, 999);
      } else {
        rangeStart = new Date(now.getTime() - 14 * 24 * 60 * 60 * 1000);
        rangeStart.setHours(0, 0, 0, 0);
        rangeEnd = now;
      }
    } else if (options.timeScopeType === 'MONTH' && options.month) {
      const parts = options.month.split('-');
      const year = parseInt(parts[0], 10);
      const month = parseInt(parts[1], 10);
      rangeStart = new Date(year, month - 1, 1, 0, 0, 0, 0);
      rangeEnd = new Date(year, month, 0, 23, 59, 59, 999);
    } else if (options.timeScopeType === 'QUARTER' && options.quarter) {
      const parts = options.quarter.split('-Q');
      const year = parseInt(parts[0], 10);
      const quarter = parseInt(parts[1], 10);
      const startMonth = (quarter - 1) * 3;
      rangeStart = new Date(year, startMonth, 1, 0, 0, 0, 0);
      rangeEnd = new Date(year, startMonth + 3, 0, 23, 59, 59, 999);
    } else if (options.timeScopeType === 'CUSTOM' && options.startDate) {
      rangeStart = parseToLocalMidnight(options.startDate);
      rangeEnd = options.endDate ? parseToLocalMidnight(options.endDate) : new Date(now);
      rangeEnd.setHours(23, 59, 59, 999);
    } else {
      const activeSprint = sprints.find(sprint => sprint.isActive);
      if (activeSprint && activeSprint.startDate) {
        rangeStart = parseToLocalMidnight(activeSprint.startDate);
        rangeEnd = parseToLocalMidnight(activeSprint.endDate || now);
        rangeEnd.setHours(23, 59, 59, 999);
      } else {
        rangeStart = new Date(now.getTime() - 14 * 24 * 60 * 60 * 1000);
        rangeStart.setHours(0, 0, 0, 0);
        rangeEnd = now;
      }
    }

    const effectiveNow = new Date();
    effectiveNow.setHours(23, 59, 59, 999);
    if (rangeEnd > effectiveNow) {
      rangeEnd = effectiveNow;
    }
    if (rangeStart > rangeEnd) {
      rangeStart = new Date(rangeEnd);
      rangeStart.setHours(0, 0, 0, 0);
    }

    // Each person is expected on their own days. One who is away or did log must not hide that somebody else didn't.
    const people = memberId === 'ALL'
      ? this.state.squadMembers().filter(member => isDeliveryRole(member.role)).map(member => member.id)
      : [memberId];
    const logged = new Set(standups
      .filter(standup => standup.standupDate)
      .map(standup => `${standup.teamMemberId} ${formatYmd(parseToLocalMidnight(standup.standupDate))}`));

    const isOnLeave = (personId: string, day: Date): boolean => leaves.some(leave =>
      leave.teamMemberId === personId && leave.startDate && leave.endDate
      && parseToLocalMidnight(leave.startDate) <= day && parseToLocalMidnight(leave.endDate) >= day);

    const locations = new Map(this.state.members().map(member => [member.id, member.location]));
    const daysOff = new Map(people.map(personId => [personId, daysOffAt(this.state.holidays(), locations.get(personId))]));

    let expectedDays = 0;
    let loggedDays = 0;
    let leaveDays = 0;
    const datesMissed = new Set<string>();

    for (const day = new Date(rangeStart); day <= rangeEnd; day.setDate(day.getDate() + 1)) {
      if (day.getDay() === 0 || day.getDay() === 6) continue;

      for (const personId of people) {
        if (daysOff.get(personId)?.has(formatYmd(day))) continue;

        if (isOnLeave(personId, day)) {
          leaveDays++;
          continue;
        }

        expectedDays++;
        if (logged.has(`${personId} ${formatYmd(day)}`)) loggedDays++;
        else datesMissed.add(formatYmd(day));
      }
    }

    const missedDays = expectedDays - loggedDays;
    const missedDates = [...datesMissed];
    const complianceRate = expectedDays > 0 ? Math.round((loggedDays / expectedDays) * 100) : 100;

    return {
      expectedDays,
      loggedDays,
      missedDays,
      leaveDays,
      complianceRate,
      missedDates
    };
  }

  // Loaded on demand, the libraries are large.
  async exportToExcel(options: ExportFilterOptions): Promise<void> {
    const { saveExcelReport } = await import('./report-export/excel-report');
    await saveExcelReport(this.filterData(options));
  }

  async exportToPdf(options: ExportFilterOptions): Promise<void> {
    const { savePdfReport } = await import('./report-export/pdf-report');
    await savePdfReport(this.filterData(options));
  }

  exportDataJson(): void {
    const data = {
      sprints: this.state.sprints(),
      members: this.state.squadMembers(),
      workItems: this.state.workItems(),
      prLogs: this.state.prLogs(),
      developerPrMetrics: this.state.developerPrMetrics(),
      blockers: this.state.blockers(),
      exportedAt: new Date().toISOString()
    };
    downloadFile(`ScrumPulse_Export_${data.exportedAt.slice(0, 10)}.json`, new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' }));
  }
}
