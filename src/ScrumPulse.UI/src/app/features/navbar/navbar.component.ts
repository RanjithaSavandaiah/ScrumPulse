import { Component, inject, signal } from '@angular/core';

import { ScrumStateService } from '../../core/services/scrum-state.service';
import { ThemeService } from '../../core/services/theme.service';
import { RoleType } from '../../core/models/scrum.models';
import { RouterLink } from '@angular/router';
import { IconComponent } from '../../core/components/icon/icon.component';
import { SmPinModalComponent } from '../../core/components/sm-pin-modal/sm-pin-modal.component';
import { SquadModalComponent, SquadModalTab } from './components/squad-modal/squad-modal.component';

@Component({
  selector: 'app-navbar',
  imports: [RouterLink, IconComponent, SmPinModalComponent, SquadModalComponent],
  templateUrl: './navbar.component.html',
  styleUrl: './navbar.component.css'
})
export class NavbarComponent {
  state = inject(ScrumStateService);

  private readonly theme = inject(ThemeService);

  readonly isDark = this.theme.isDark;

  readonly showPinModal = signal(false);

  readonly showSquadModal = signal(false);
  readonly squadModalTab = signal<SquadModalTab>('create');
  readonly squadModalReason = signal<string | null>(null);

  onRoleChange(changeEvent: Event) {
    const selectEl = changeEvent.target as HTMLSelectElement;
    const selectedRole = selectEl.value as RoleType;

    if (selectedRole === 'ScrumMaster') {
      if (!this.state.isSmAuthenticated()) {
        selectEl.value = this.state.currentRole();
        this.showPinModal.set(true);
        return;
      }
    }

    this.state.setCurrentRole(selectedRole);
  }

  onSquadChange(event: Event): void {
    const selectEl = event.target as HTMLSelectElement;
    const teamId = selectEl.value;
    if (teamId === '__join__') {
      selectEl.value = this.state.currentTeam()?.id || '';
      this.openSquadModal('join');
      return;
    }

    if (!teamId) {
      this.state.selectTeam(null);
    } else {
      const found = this.state.teams().find(team => team.id === teamId);
      if (!found) return;
      this.state.switchTeam(found).subscribe({
        error: (failure: Error) => {
          selectEl.value = this.state.currentTeam()?.id || '';
          this.openSquadModal('join', failure.message);
        }
      });
    }
  }

  openSquadModal(tab: SquadModalTab = 'create', reason: string | null = null): void {
    this.squadModalTab.set(this.state.canEditOrDelete() ? tab : 'join');
    this.squadModalReason.set(reason);
    this.showSquadModal.set(true);
  }

  openSmAuth(): void {
    this.showPinModal.set(true);
  }

  onPinAuthenticated(): void {
    this.showPinModal.set(false);
    this.state.loadTeams();
    this.state.refreshAllData();
  }

  onPinCancelled(): void {
    this.showPinModal.set(false);
  }

  lockSm(): void {
    this.state.lockSmSession();
  }

  toggleTheme(): void {
    this.theme.toggle();
  }
}
