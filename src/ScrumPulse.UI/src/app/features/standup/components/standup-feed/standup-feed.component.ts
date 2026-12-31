import { Component, computed, inject, input, linkedSignal, output, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormField, form } from '@angular/forms/signals';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { DailyStandup } from '../../../../core/models/scrum.models';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';
import { CORE_PIPES } from '../../../../core/pipes';
import { isDeliveryRole } from '../../../../core/utils/format-utils';

import { ConfirmModalComponent } from '../../../../core/components/confirm-modal/confirm-modal.component';
import { PersistSelectionDirective } from '../../../../core/directives/persist-selection.directive';

export const DEFAULT_PAGE_SIZE = 5;
export const INITIAL_PAGE_NUMBER = 1;

@Component({
  selector: 'app-standup-feed',
  imports: [FormField, IconComponent, ConfirmModalComponent, ...CORE_PIPES, PersistSelectionDirective, DatePipe],
  templateUrl: './standup-feed.component.html',
  styleUrl: './standup-feed.component.css'
})
export class StandupFeedComponent {
  state = inject(ScrumStateService);

  readonly standups = input<DailyStandup[]>([]);
  readonly logStandup = output<void>();
  readonly editStandup = output<DailyStandup>();

  readonly selectedSprintId = signal<string>('ALL');
  readonly selectedMemberId = signal<string>('ALL');

  /** Selects return text. */
  private readonly pageSizeChoice = signal(String(DEFAULT_PAGE_SIZE));
  readonly pageSize = computed(() => Number(this.pageSizeChoice()));
  /** Back to the first page when a filter changes. */
  readonly currentPage = linkedSignal({
    source: () => [this.selectedSprintId(), this.selectedMemberId(), this.pageSize()],
    computation: () => INITIAL_PAGE_NUMBER
  });

  readonly sprintField = form(this.selectedSprintId);
  readonly memberField = form(this.selectedMemberId);
  readonly pageSizeField = form(this.pageSizeChoice);

  readonly standupToDelete = signal<DailyStandup | null>(null);

  readonly filteredStandups = computed(() => {
    let list = this.state.standups();
    const current = this.state.currentTeam();
    if (current) {
      const squadMemberIds = new Set(this.state.squadMembers().map(member => member.id.toLowerCase().trim()));
      list = list.filter(standup => standup.teamMemberId && squadMemberIds.has(standup.teamMemberId.toLowerCase().trim()));
    }

    if (this.selectedSprintId() !== 'ALL') {
      list = list.filter(standup => standup.sprintId === this.selectedSprintId());
    }

    if (this.selectedMemberId() !== 'ALL') {
      list = list.filter(standup => standup.teamMemberId === this.selectedMemberId());
    }

    return list;
  });

  readonly totalPages = computed(() => {
    const total = this.filteredStandups().length;
    return Math.max(1, Math.ceil(total / this.pageSize()));
  });

  readonly paginatedStandups = computed(() => {
    const start = (this.currentPage() - 1) * this.pageSize();
    return this.filteredStandups().slice(start, start + this.pageSize());
  });

  readonly contributingMembers = computed(() => {
    return this.state.squadMembers().filter(member => isDeliveryRole(member.role));
  });

  setPage(page: number): void {
    if (page >= 1 && page <= this.totalPages()) {
      this.currentPage.set(page);
    }
  }

  onEditStandup(standup: DailyStandup): void {
    this.editStandup.emit(standup);
  }

  onDeleteStandup(standup: DailyStandup): void {
    this.standupToDelete.set(standup);
  }

  onConfirmDelete(): void {
    const target = this.standupToDelete();
    if (target) {
      this.state.deleteStandup(target.id);
      if (this.paginatedStandups().length === 1 && this.currentPage() > 1) {
        this.currentPage.update(previousPage => previousPage - 1);
      }
      this.standupToDelete.set(null);
    }
  }

  onCancelDelete(): void {
    this.standupToDelete.set(null);
  }
}
