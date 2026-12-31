import { Component, inject, signal } from '@angular/core';

import { ScrumStateService } from '../../core/services/scrum-state.service';
import { DialogSaves } from '../../core/services/dialog-saves.service';
import { BlockerActions } from '../../core/state';
import { IconComponent } from '../../core/components/icon/icon.component';
import { BlockerCardComponent } from './components/blocker-card/blocker-card.component';
import { AddBlockerModalComponent } from './components/add-blocker-modal/add-blocker-modal.component';
import { ResolveBlockerModalComponent } from './components/resolve-blocker-modal/resolve-blocker-modal.component';
import { ConfirmModalComponent } from '../../core/components/confirm-modal/confirm-modal.component';
import { BlockerRequest } from '../../core/models/requests';
import { Blocker } from '../../core/models/scrum.models';

@Component({
  selector: 'app-blockers',
  imports: [
    IconComponent,
    BlockerCardComponent,
    AddBlockerModalComponent,
    ResolveBlockerModalComponent,
    ConfirmModalComponent
],
  templateUrl: './blockers.component.html',
  styleUrl: './blockers.component.css'
})
export class BlockersComponent {
  state = inject(ScrumStateService);
  private readonly saves = inject(DialogSaves);
  readonly showNewBlockerModal = signal(false);
  readonly selectedBlockerForEdit = signal<Blocker | null>(null);
  readonly selectedBlockerForResolution = signal<Blocker | null>(null);
  readonly blockerToDelete = signal<Blocker | null>(null);

  onOpenCreateModal(): void {
    this.selectedBlockerForEdit.set(null);
    this.showNewBlockerModal.set(true);
  }

  onOpenEditModal(blocker: Blocker): void {
    this.selectedBlockerForEdit.set(blocker);
    this.showNewBlockerModal.set(true);
  }

  onCloseBlockerModal(): void {
    this.selectedBlockerForEdit.set(null);
    this.showNewBlockerModal.set(false);
  }

  onSaveBlocker(blockerData: BlockerRequest): void {
    const editItem = this.selectedBlockerForEdit();
    if (editItem) {
      const changes = {
        ...blockerData,
        sprintId: editItem.sprintId || this.state.activeSprint()?.id,
        raisedById: editItem.raisedById || this.state.squadMembers()[0]?.id
      };
      this.saves.closeWhenSaved(BlockerActions.updateBlockerSuccess, () => this.state.updateBlocker(editItem.id, changes), () => this.onCloseBlockerModal());
    } else {
      const blocker = {
        ...blockerData,
        sprintId: this.state.activeSprint()?.id,
        raisedById: this.state.squadMembers()[0]?.id
      };
      this.saves.closeWhenSaved(BlockerActions.createBlockerSuccess, () => this.state.createBlocker(blocker), () => this.onCloseBlockerModal());
    }
  }

  onOpenResolveModal(blocker: Blocker): void {
    this.selectedBlockerForResolution.set(blocker);
  }

  onConfirmResolve(event: { id: string; notes: string; blockedHours?: number }): void {
    this.saves.closeWhenSaved(
      BlockerActions.resolveBlockerSuccess,
      () => this.state.resolveBlocker(event.id, event.notes, event.blockedHours),
      () => this.selectedBlockerForResolution.set(null)
    );
  }

  onPromptDeleteBlocker(blocker: Blocker): void {
    this.blockerToDelete.set(blocker);
  }

  onConfirmDeleteBlocker(): void {
    const target = this.blockerToDelete();
    if (target?.id) {
      this.state.deleteBlocker(target.id);
      this.blockerToDelete.set(null);
    }
  }

  onDeleteFromModal(id: string): void {
    this.state.deleteBlocker(id);
    this.onCloseBlockerModal();
  }
}
