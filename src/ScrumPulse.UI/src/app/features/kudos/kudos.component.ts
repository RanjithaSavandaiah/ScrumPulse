import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { KudosRequest } from '../../core/models/requests';
import { BadgeType, KudosCard } from '../../core/models/scrum.models';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { DialogSaves } from '../../core/services/dialog-saves.service';
import { KudosActions } from '../../core/state';
import { IconComponent, IconName } from '../../core/components/icon/icon.component';
import { GiveKudosModalComponent } from './components/give-kudos-modal/give-kudos-modal.component';

import { CORE_PIPES } from '../../core/pipes';

const BADGE_ICONS: Record<BadgeType, IconName> = {
  ProblemSolver: 'rocket',
  TeamPlayer: 'users',
  GoalCrusher: 'target',
  QualityGuardian: 'shield',
  InnovationStar: 'sparkles',
  ClientShoutout: 'trophy'
};

@Component({
  selector: 'app-kudos',
  imports: [IconComponent, GiveKudosModalComponent, ...CORE_PIPES, DatePipe],
  templateUrl: './kudos.component.html',
  styleUrl: './kudos.component.css'
})
export class KudosComponent {
  state = inject(ScrumStateService);
  private readonly saves = inject(DialogSaves);
  readonly showKudosModal = signal(false);

  readonly filteredKudos = computed(() => {
    const list = this.state.kudos();
    const current = this.state.currentTeam();
    if (!current) return list;
    const squadMemberIds = new Set(this.state.squadMembers().map(member => member.id.toLowerCase().trim()));
    return list.filter(kudosCard =>
      (kudosCard.senderId && squadMemberIds.has(kudosCard.senderId.toLowerCase().trim())) ||
      (kudosCard.receiverId && squadMemberIds.has(kudosCard.receiverId.toLowerCase().trim()))
    );
  });

  onSaveKudos(kudos: KudosRequest): void {
    if (kudos.senderId && kudos.receiverId) {
      this.saves.closeWhenSaved(
        KudosActions.giveKudosSuccess,
        () => this.state.giveKudos(kudos),
        () => this.showKudosModal.set(false)
      );
    }
  }

  getReactionCount(card: KudosCard, key: string): number {
    return card.reactionEmojis?.[key] ?? 0;
  }

  getBadgeIcon(badge: BadgeType): IconName {
    return BADGE_ICONS[badge] ?? 'award';
  }
}
