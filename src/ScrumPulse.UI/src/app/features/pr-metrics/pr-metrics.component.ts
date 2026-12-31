import { Component, computed, inject, signal } from '@angular/core';

import { FormField, form } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { PullRequestImportService } from '../../core/services/pull-request-import.service';
import { DialogSaves } from '../../core/services/dialog-saves.service';
import { PullRequestActions } from '../../core/state';
import { IconComponent } from '../../core/components/icon/icon.component';
import { ConfirmModalComponent } from '../../core/components/confirm-modal/confirm-modal.component';
import { PullRequestLogRequest } from '../../core/models/requests';
import { DeveloperPrMetrics, PullRequestLog, PullRequestSyncResult } from '../../core/models/scrum.models';

import { CORE_PIPES } from '../../core/pipes';
import { cleanName, getInitials, isDeliveryRole } from '../../core/utils/format-utils';
import { ImportPullRequestsModalComponent } from './components/import-pull-requests-modal/import-pull-requests-modal.component';
import { LogPullRequestModalComponent } from './components/log-pull-request-modal/log-pull-request-modal.component';

const PERCENTAGE_FACTOR = 100;
const DECIMAL_ROUNDING_FACTOR = 10;

@Component({
  selector: 'app-pr-metrics',
  imports: [FormField, RouterLink, IconComponent, ConfirmModalComponent, LogPullRequestModalComponent, ImportPullRequestsModalComponent, ...CORE_PIPES],
  templateUrl: './pr-metrics.component.html',
  styleUrls: ['./pr-metrics.component.css', './pr-metrics.table.css']
})
export class PrMetricsComponent {
  state = inject(ScrumStateService);
  private readonly saves = inject(DialogSaves);
  private readonly imports = inject(PullRequestImportService);

  readonly selectedSprintId = signal<string>('ALL');
  readonly sprintField = form(this.selectedSprintId);
  readonly selectedDeveloperId = signal<string>('ALL');
  readonly showLogPrModal = signal<boolean>(false);
  readonly showImportPrModal = signal<boolean>(false);
  readonly prToDelete = signal<PullRequestLog | null>(null);

  readonly isSyncingPrs = signal<boolean>(false);
  readonly isImportingCsv = signal<boolean>(false);
  readonly syncResultBanner = signal<PullRequestSyncResult | null>(null);
  readonly syncErrorMessage = signal<string | null>(null);

  readonly developerMembers = computed(() => {
    return this.state.squadMembers().filter(member => isDeliveryRole(member.role));
  });

  /** Squads without developers can log pull requests too. */
  readonly possibleAuthors = computed(() => (this.developerMembers().length > 0 ? this.developerMembers() : this.state.squadMembers()));

  readonly filteredPrLogs = computed(() => {
    let list = this.state.prLogs();
    const current = this.state.currentTeam();
    if (current) {
      const squadMemberIds = new Set(this.state.squadMembers().map(member => member.id.toLowerCase().trim()));
      list = list.filter(pullRequest => pullRequest.authorId && squadMemberIds.has(pullRequest.authorId.toLowerCase().trim()));
    }

    const sprintFilter = this.selectedSprintId();
    const developerFilter = this.selectedDeveloperId();

    if (sprintFilter !== 'ALL') {
      list = list.filter(pullRequest => pullRequest.sprintId === sprintFilter);
    }
    if (developerFilter !== 'ALL') {
      list = list.filter(pullRequest => pullRequest.authorId === developerFilter);
    }
    return list;
  });

  readonly totalPrs = computed(() => this.filteredPrLogs().length);
  readonly totalComments = computed(() => this.filteredPrLogs().reduce((totalCommentsCount, pullRequest) => totalCommentsCount + pullRequest.totalCommentsCount, 0));
  readonly totalActionableComments = computed(() => this.filteredPrLogs().reduce((sum, pullRequest) => sum + pullRequest.actionableCommentsCount, 0));
  readonly overallActionabilityRate = computed(() => {
    const total = this.totalComments();
    if (total === 0) return 0;
    return Math.round((this.totalActionableComments() / total) * PERCENTAGE_FACTOR);
  });

  readonly developerMetrics = computed<DeveloperPrMetrics[]>(() => {
    const contributingDevelopers = this.developerMembers();
    const pullRequests = this.selectedSprintId() === 'ALL'
      ? this.state.prLogs()
      : this.state.prLogs().filter(pullRequest => pullRequest.sprintId === this.selectedSprintId());

    return contributingDevelopers.map(developer => {
      const ownPullRequests = pullRequests.filter(pullRequest => pullRequest.authorId === developer.id);
      const pullRequestCount = ownPullRequests.length;
      const commentCount = ownPullRequests.reduce((totalCommentsCount, pullRequest) => totalCommentsCount + pullRequest.totalCommentsCount, 0);
      const actionableCount = ownPullRequests.reduce((sum, pullRequest) => sum + pullRequest.actionableCommentsCount, 0);
      const rate = commentCount > 0 ? Math.round((actionableCount / commentCount) * PERCENTAGE_FACTOR) : 0;
      const avg = pullRequestCount > 0 ? Math.round((commentCount / pullRequestCount) * DECIMAL_ROUNDING_FACTOR) / DECIMAL_ROUNDING_FACTOR : 0;
      const developerName = cleanName(developer.name);

      return {
        developerId: developer.id,
        developerName: developerName,
        developerRole: developer.role,
        developerAvatar: developer.avatar || getInitials(developerName),
        totalPrsCreated: pullRequestCount,
        totalCommentsReceived: commentCount,
        actionableCommentsReceived: actionableCount,
        actionabilityRatePercentage: rate,
        avgCommentsPerPr: avg,
        prs: ownPullRequests
      };
    });
  });

  onSavePrLog(log: PullRequestLogRequest): void {
    this.saves.closeWhenSaved(PullRequestActions.createPullRequestLogSuccess, () => this.state.createPullRequestLog(log), () => this.showLogPrModal.set(false));
  }

  onConfirmDeletePr(): void {
    const target = this.prToDelete();
    if (target) {
      this.state.deletePullRequestLog(target.id);
      this.prToDelete.set(null);
    }
  }

  getReviewStatusColor(status: string): string {
    switch (status?.toLowerCase()) {
      case 'merged': return 'var(--success-text)';
      case 'approved': return 'var(--primary-text)';
      case 'changesrequested': return 'var(--warning-text)';
      default: return 'var(--text-secondary)';
    }
  }

  onSyncAzureDevopsPrs(): void {
    this.isSyncingPrs.set(true);
    this.syncErrorMessage.set(null);
    this.syncResultBanner.set(null);

    this.imports.sync().subscribe({
      next: (result) => {
        this.syncResultBanner.set(result);
        this.isSyncingPrs.set(false);
      },
      error: (error) => {
        this.syncErrorMessage.set(error.message);
        this.isSyncingPrs.set(false);
      }
    });
  }

  openImportPrModal(): void {
    this.syncErrorMessage.set(null);
    this.showImportPrModal.set(true);
  }

  onImportCsv(file: File): void {
    this.isImportingCsv.set(true);
    this.syncErrorMessage.set(null);

    this.imports.importCsv(file).subscribe({
      next: (result) => {
        this.syncResultBanner.set(result);
        this.isImportingCsv.set(false);
        this.showImportPrModal.set(false);
      },
      error: (error) => {
        this.syncErrorMessage.set(error.message);
        this.isImportingCsv.set(false);
      }
    });
  }

  dismissBanner(): void {
    this.syncResultBanner.set(null);
    this.syncErrorMessage.set(null);
  }
}
