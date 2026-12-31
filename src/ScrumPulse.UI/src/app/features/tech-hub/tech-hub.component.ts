import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { DialogSaves } from '../../core/services/dialog-saves.service';
import { TechHubActions } from '../../core/state';
import { IconComponent } from '../../core/components/icon/icon.component';
import { TechDebtRequest, TechTalkRequest } from '../../core/models/requests';
import { TechDebtItem, TechTalkLog } from '../../core/models/scrum.models';
import { TechDebtModalComponent } from './components/tech-debt-modal/tech-debt-modal.component';
import { TechTalkModalComponent } from './components/tech-talk-modal/tech-talk-modal.component';

import { ConfirmModalComponent } from '../../core/components/confirm-modal/confirm-modal.component';
import { cleanName } from '../../core/utils/format-utils';

@Component({
  selector: 'app-tech-hub',
  imports: [IconComponent, TechDebtModalComponent, TechTalkModalComponent, ConfirmModalComponent, DatePipe],
  templateUrl: './tech-hub.component.html',
  styleUrl: './tech-hub.component.css'
})
export class TechHubComponent {
  state = inject(ScrumStateService);
  private readonly saves = inject(DialogSaves);

  readonly isTechDebtModalOpen = signal<boolean>(false);
  readonly selectedTechDebt = signal<TechDebtItem | null>(null);
  readonly debtToDelete = signal<TechDebtItem | null>(null);

  readonly isTechTalkModalOpen = signal<boolean>(false);
  readonly selectedTechTalk = signal<TechTalkLog | null>(null);
  readonly talkToDelete = signal<TechTalkLog | null>(null);

  readonly techDebtFilter = signal<string>('ALL');

  readonly filteredTechDebt = computed(() => {
    const list = this.state.techDebt();
    const filter = this.techDebtFilter();
    if (filter === 'ALL') return list;
    return list.filter(item => (item.status || 'Identified').toLowerCase() === filter.toLowerCase());
  });

  getPresenterName(talk: TechTalkLog): string {
    if (talk.presenterName) return cleanName(talk.presenterName);
    const member = this.state.members().find(member => member.id === talk.presenterId);
    return member ? cleanName(member.name) : 'Team Member';
  }

  getSprintName(sprintId?: string): string {
    if (!sprintId) return 'Unassigned Backlog';
    const sprint = this.state.sprints().find(sprint => sprint.id === sprintId);
    return sprint ? sprint.name : 'Unassigned Backlog';
  }

  getAssigneeName(item: TechDebtItem): string {
    if (item.assigneeName) return cleanName(item.assigneeName);
    if (item.assigneeId) {
      const member = this.state.members().find(member => member.id === item.assigneeId);
      if (member) return cleanName(member.name);
    }
    return 'Unassigned';
  }

  openCreateTechDebt(): void {
    this.selectedTechDebt.set(null);
    this.isTechDebtModalOpen.set(true);
  }

  openEditTechDebt(item: TechDebtItem): void {
    this.selectedTechDebt.set(item);
    this.isTechDebtModalOpen.set(true);
  }

  closeTechDebtModal(): void {
    this.isTechDebtModalOpen.set(false);
    this.selectedTechDebt.set(null);
  }

  saveTechDebt(payload: TechDebtRequest): void {
    const edited = this.selectedTechDebt();
    if (edited) {
      this.saves.closeWhenSaved(TechHubActions.updateTechDebtSuccess, () => this.state.updateTechDebt(edited.id, payload), () => this.closeTechDebtModal());
    } else {
      this.saves.closeWhenSaved(TechHubActions.createTechDebtSuccess, () => this.state.createTechDebt(payload), () => this.closeTechDebtModal());
    }
  }

  deleteTechDebt(id: string): void {
    const item = this.state.techDebt().find(debtItem => debtItem.id === id);
    if (item) {
      this.closeTechDebtModal();
      this.debtToDelete.set(item);
    } else {
      this.state.deleteTechDebt(id);
      this.closeTechDebtModal();
    }
  }

  quickDeleteTechDebt(item: TechDebtItem, event: MouseEvent): void {
    event.stopPropagation();
    this.debtToDelete.set(item);
  }

  onConfirmDeleteTechDebt(): void {
    const target = this.debtToDelete();
    if (target) {
      this.state.deleteTechDebt(target.id);
      this.debtToDelete.set(null);
    }
  }

  onCancelDeleteTechDebt(): void {
    this.debtToDelete.set(null);
  }

  toggleResolveTechDebt(item: TechDebtItem, event: MouseEvent): void {
    event.stopPropagation();
    const newStatus = item.status === 'Resolved' ? 'Identified' : 'Resolved';
    this.state.resolveTechDebt(item.id, newStatus);
  }

  openCreateTechTalk(): void {
    this.selectedTechTalk.set(null);
    this.isTechTalkModalOpen.set(true);
  }

  openEditTechTalk(talk: TechTalkLog): void {
    this.selectedTechTalk.set(talk);
    this.isTechTalkModalOpen.set(true);
  }

  closeTechTalkModal(): void {
    this.isTechTalkModalOpen.set(false);
    this.selectedTechTalk.set(null);
  }

  saveTechTalk(payload: TechTalkRequest): void {
    const edited = this.selectedTechTalk();
    if (edited) {
      this.saves.closeWhenSaved(TechHubActions.updateTechTalkSuccess, () => this.state.updateTechTalk(edited.id, payload), () => this.closeTechTalkModal());
    } else {
      this.saves.closeWhenSaved(TechHubActions.logTechTalkSuccess, () => this.state.logTechTalk(payload), () => this.closeTechTalkModal());
    }
  }

  deleteTechTalk(id: string): void {
    const talk = this.state.techTalks().find(talkItem => talkItem.id === id);
    if (talk) {
      this.closeTechTalkModal();
      this.talkToDelete.set(talk);
    } else {
      this.state.deleteTechTalk(id);
      this.closeTechTalkModal();
    }
  }

  quickDeleteTechTalk(talk: TechTalkLog, event: MouseEvent): void {
    event.stopPropagation();
    this.talkToDelete.set(talk);
  }

  onConfirmDeleteTechTalk(): void {
    const target = this.talkToDelete();
    if (target) {
      this.state.deleteTechTalk(target.id);
      this.talkToDelete.set(null);
    }
  }

  onCancelDeleteTechTalk(): void {
    this.talkToDelete.set(null);
  }
}
