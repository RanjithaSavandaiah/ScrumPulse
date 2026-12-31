import { Component, effect, inject, OnInit, signal, untracked } from '@angular/core';
import { Observable } from 'rxjs';

import { ScrumStateService } from '../../core/services/scrum-state.service';
import { InsightsService } from '../../core/services/insights.service';
import { NotificationService } from '../../core/services/notification.service';
import { AiInsightsCardComponent } from './components/ai-insights-card/ai-insights-card.component';
import { CopilotChatComponent } from './components/copilot-chat/copilot-chat.component';
import { AiSuggestionResponse } from '../../core/models/scrum.models';

@Component({
  selector: 'app-ai-coach',
  imports: [AiInsightsCardComponent, CopilotChatComponent],
  templateUrl: './ai-coach.component.html',
  styleUrl: './ai-coach.component.css'
})
export class AiCoachComponent implements OnInit {
  readonly state = inject(ScrumStateService);
  private readonly insights = inject(InsightsService);
  private readonly notification = inject(NotificationService);

  readonly aiTier = signal('project');
  readonly aiData = signal<AiSuggestionResponse | null>(null);
  readonly selectedMemberId = signal('');
  readonly selectedSprintId = signal('');

  readonly chatMessages = signal<{ isUser: boolean; text: string }[]>([
    { isUser: false, text: 'Ask me about sprint risks, blockers, or delivery trends. I only cover the squad as a whole, not individual people.' }
  ]);

  constructor() {
    effect(() => {
      const canViewIndividual = this.state.isScrumMaster();
      const hasMembers = this.state.squadMembers().length > 0;
      const hasSprints = this.state.sprints().length > 0;

      untracked(() => {
        const isIndividual = this.aiTier() === 'individual';
        if (isIndividual && !canViewIndividual) {
          // The analysis is only for a Scrum Master.
          this.aiData.set(null);
          this.loadAiSuggestion('project');
        } else if (isIndividual && hasMembers && !this.selectedMemberId()) {
          this.loadAiSuggestion('individual');
        } else if (this.aiTier() === 'project' && hasSprints && !this.selectedSprintId()) {
          this.loadAiSuggestion('project');
        }
      });
    });
  }

  ngOnInit(): void {
    this.loadAiSuggestion(this.state.isScrumMaster() ? 'individual' : 'project');
  }

  loadAiSuggestion(tier: string): void {
    this.aiTier.set(tier);
    if (tier === 'individual') {
      const memberId = this.selectedMemberId() || this.state.squadMembers()[0]?.id;
      if (memberId) this.onMemberChange(memberId);
    } else if (tier === 'project') {
      const sprintId = this.selectedSprintId() || this.state.activeSprint()?.id || this.state.sprints()[0]?.id;
      if (sprintId) this.onSprintChange(sprintId);
    } else {
      this.show(this.insights.getCompanyAi());
    }
  }

  onMemberChange(memberId: string): void {
    this.selectedMemberId.set(memberId);
    this.show(this.insights.getIndividualAi(memberId));
  }

  onSprintChange(sprintId: string): void {
    this.selectedSprintId.set(sprintId);
    this.show(this.insights.getProjectAi(sprintId));
  }

  sendChat(promptMessage: string): void {
    this.addChatMessage(true, promptMessage);

    this.insights.askCopilot(promptMessage, this.state.currentRole()).subscribe({
      next: response => this.addChatMessage(false, response.answer),
      error: error => {
        console.error('[AiCoachComponent] Chat failed:', error);
        this.addChatMessage(false, 'That did not work. Please try again.');
      }
    });
  }

  private show(analysis: Observable<AiSuggestionResponse>): void {
    analysis.subscribe({
      next: suggestion => this.aiData.set(suggestion),
      error: (failure: Error) => {
        // Belongs to the previous choice.
        this.aiData.set(null);
        this.notification.showError('Analysis Not Available', failure.message);
      }
    });
  }

  private addChatMessage(isUser: boolean, text: string): void {
    this.chatMessages.update(messages => [...messages, { isUser, text }]);
  }
}
