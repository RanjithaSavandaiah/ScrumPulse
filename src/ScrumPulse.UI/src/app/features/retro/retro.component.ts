import { Component, OnInit, computed, inject, signal } from '@angular/core';

import { FormField, form } from '@angular/forms/signals';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { DialogSaves } from '../../core/services/dialog-saves.service';
import { RetroActions } from '../../core/state';
import { IconComponent } from '../../core/components/icon/icon.component';
import { ConfirmModalComponent } from '../../core/components/confirm-modal/confirm-modal.component';
import { AddRetroCardModalComponent, RetroCardForm } from './components/add-retro-card-modal/add-retro-card-modal.component';
import { RetroActionForm, RetroActionModalComponent } from './components/retro-action-modal/retro-action-modal.component';
import { RetroActionItem, RetroCard, RetroCategory } from '../../core/models/scrum.models';

@Component({
  selector: 'app-retro',
  imports: [FormField, IconComponent, AddRetroCardModalComponent, RetroActionModalComponent, ConfirmModalComponent],
  templateUrl: './retro.component.html',
  styleUrl: './retro.component.css'
})
export class RetroComponent implements OnInit {
  state = inject(ScrumStateService);
  private readonly saves = inject(DialogSaves);

  readonly showRetroModal = signal(false);
  readonly editingCard = signal<RetroCard | null>(null);
  readonly cardToDelete = signal<RetroCard | null>(null);

  readonly showActionModal = signal(false);
  readonly editingAction = signal<RetroActionItem | null>(null);
  readonly actionToDelete = signal<RetroActionItem | null>(null);

  readonly selectedSprintId = signal<string>('ALL');
  readonly sprintField = form(this.selectedSprintId);

  ngOnInit(): void {
    const active = this.state.activeSprint();
    if (active) {
      this.selectedSprintId.set(active.id);
    }
  }

  readonly selectedSprintObj = computed(() => {
    const id = this.selectedSprintId();
    if (id === 'ALL') return null;
    return this.state.sprints().find(sprint => sprint.id === id) || null;
  });

  readonly filteredCards = computed(() => {
    const sprintId = this.selectedSprintId();
    let cards = this.state.retroCards();
    const current = this.state.currentTeam();
    if (current) {
      const squadMemberIds = new Set(this.state.squadMembers().map(member => member.id.toLowerCase().trim()));
      cards = cards.filter(card => !card.authorId || squadMemberIds.has(card.authorId.toLowerCase().trim()));
    }
    if (sprintId === 'ALL') return cards;
    return cards.filter(card => card.sprintId === sprintId);
  });

  readonly filteredActions = computed(() => {
    const sprintId = this.selectedSprintId();
    let actions = this.state.retroActions();
    const current = this.state.currentTeam();
    if (current) {
      const squadMemberIds = new Set(this.state.squadMembers().map(member => member.id.toLowerCase().trim()));
      actions = actions.filter(action => !action.assigneeId || squadMemberIds.has(action.assigneeId.toLowerCase().trim()));
    }
    if (sprintId === 'ALL') return actions;
    return actions.filter(action => action.sprintId === sprintId);
  });

  getCardsByCategory(category: RetroCategory): RetroCard[] {
    return this.filteredCards().filter(card => card.category === category);
  }

  onOpenAddCard(): void {
    this.editingCard.set(null);
    this.showRetroModal.set(true);
  }

  onEditCard(card: RetroCard): void {
    this.editingCard.set(card);
    this.showRetroModal.set(true);
  }

  onDeleteCard(card: RetroCard): void {
    this.cardToDelete.set(card);
  }

  onConfirmDeleteCard(): void {
    const card = this.cardToDelete();
    if (card) {
      this.state.deleteRetroCard(card.id);
      this.cardToDelete.set(null);
    }
  }

  onCancelDeleteCard(): void {
    this.cardToDelete.set(null);
  }

  onSaveRetroCard(cardData: RetroCardForm): void {
    const edit = this.editingCard();
    if (edit) {
      const changes = { ...cardData, authorId: cardData.authorId || null, sprintId: edit.sprintId };
      this.saves.closeWhenSaved(RetroActions.updateRetroCardSuccess, () => this.state.updateRetroCard(edit.id, changes), () => this.closeCardModal());
    } else {
      const targetSprintId = this.selectedSprintId() !== 'ALL'
        ? this.selectedSprintId()
        : this.state.activeSprint()?.id;

      const card = { ...cardData, sprintId: targetSprintId, authorId: cardData.authorId || null };
      this.saves.closeWhenSaved(RetroActions.createRetroCardSuccess, () => this.state.createRetroCard(card), () => this.closeCardModal());
    }
  }

  closeCardModal(): void {
    this.showRetroModal.set(false);
    this.editingCard.set(null);
  }

  onOpenAddAction(): void {
    this.editingAction.set(null);
    this.showActionModal.set(true);
  }

  onEditAction(action: RetroActionItem): void {
    this.editingAction.set(action);
    this.showActionModal.set(true);
  }

  onDeleteAction(action: RetroActionItem): void {
    this.actionToDelete.set(action);
  }

  onConfirmDeleteAction(): void {
    const action = this.actionToDelete();
    if (action) {
      this.state.deleteRetroAction(action.id);
      this.actionToDelete.set(null);
    }
  }

  onCancelDeleteAction(): void {
    this.actionToDelete.set(null);
  }

  onSaveAction({ title, assigneeId, dueDate, isCompleted }: RetroActionForm): void {
    const edit = this.editingAction();
    const chosenSprintId = this.selectedSprintId() !== 'ALL' ? this.selectedSprintId() : this.state.activeSprint()?.id;
    const action = { sprintId: edit?.sprintId || chosenSprintId, title, assigneeId: assigneeId || null, dueDate: dueDate || null };
    const close = () => this.showActionModal.set(false);

    if (edit) {
      this.saves.closeWhenSaved(RetroActions.updateRetroActionSuccess, () => this.state.updateRetroAction(edit.id, { ...action, isCompleted }), close);
    } else {
      this.saves.closeWhenSaved(RetroActions.createRetroActionSuccess, () => this.state.createRetroAction(action), close);
    }
  }
}
