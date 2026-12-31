import { Component, input, output } from '@angular/core';

import { IconComponent } from '../../../../core/components/icon/icon.component';
import { AiSuggestionResponse, Sprint, TeamMember } from '../../../../core/models/scrum.models';

import { CORE_PIPES } from '../../../../core/pipes';

@Component({
  selector: 'app-ai-insights-card',
  imports: [IconComponent, ...CORE_PIPES],
  templateUrl: './ai-insights-card.component.html',
  styleUrl: './ai-insights-card.component.css'
})
export class AiInsightsCardComponent {
  readonly aiTier = input<string>('individual');
  readonly canViewIndividual = input(false);
  readonly aiData = input<AiSuggestionResponse | null>(null);
  readonly members = input<TeamMember[]>([]);
  readonly sprints = input<Sprint[]>([]);
  readonly selectedMemberId = input<string>('');
  readonly selectedSprintId = input<string>('');

  readonly tierChange = output<string>();
  readonly memberChange = output<string>();
  readonly sprintChange = output<string>();

  onMemberSelect(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    this.memberChange.emit(value);
  }

  onSprintSelect(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    this.sprintChange.emit(value);
  }
}
