import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideStore, Store } from '@ngrx/store';
import { of, throwError } from 'rxjs';
import { AiCoachComponent } from './ai-coach.component';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { InsightsService } from '../../core/services/insights.service';
import { appReducers, TeamMemberActions } from '../../core/state';
import { AiSuggestionResponse, CopilotChatResponse } from '../../core/models/scrum.models';

describe('AiCoachComponent', () => {
  let component: AiCoachComponent;
  let fixture: ComponentFixture<AiCoachComponent>;
  let stateService: ScrumStateService;

  const mockAiSuggestion: AiSuggestionResponse = {
    level: 'Individual',
    title: 'High Velocity & Low Pickup Latency',
    summary: 'Consistently picking up ready tasks quickly',
    keyFindings: ['0.8h average pickup latency', 'High unit test coverage'],
    actionableRecommendations: ['Consider mentoring junior engineers on pull request reviews'],
    riskLevel: 'Low',
    generatedAtUtc: new Date().toISOString(),
    wasModelGenerated: true
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [AiCoachComponent],
      providers: [
        ScrumStateService,
        provideHttpClient(),
        provideHttpClientTesting(),
        provideStore(appReducers)
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(AiCoachComponent);
    component = fixture.componentInstance;
    stateService = TestBed.inject(ScrumStateService);
    fixture.detectChanges();
  });

  it('should start on the sprint view for users who may not see individual insights', () => {
    expect(component).toBeTruthy();
    expect(component.aiTier()).toBe('project');
    expect(component.chatMessages().length).toBeGreaterThan(0);
  });

  it('should clear an individual insight when privileged access ends', () => {
    spyOn(TestBed.inject(InsightsService), 'getIndividualAi').and.returnValue(of(mockAiSuggestion));
    stateService.isSmAuthenticated.set(true);
    TestBed.inject(Store).dispatch(TeamMemberActions.setCurrentRole({ role: 'ScrumMaster' }));
    fixture.detectChanges();

    component.selectedMemberId.set('m1');
    component.loadAiSuggestion('individual');
    expect(component.aiData()?.level).toBe('Individual');

    stateService.isSmAuthenticated.set(false);
    fixture.detectChanges();

    expect(component.aiTier()).toBe('project');
    expect(component.aiData()).toBeNull();
  });

  it('should switch AI tiers and fetch relevant suggestions', () => {
    spyOn(TestBed.inject(InsightsService), 'getIndividualAi').and.returnValue(of(mockAiSuggestion));
    spyOn(TestBed.inject(InsightsService), 'getProjectAi').and.returnValue(of({ ...mockAiSuggestion, level: 'Project' }));
    spyOn(TestBed.inject(InsightsService), 'getCompanyAi').and.returnValue(of({ ...mockAiSuggestion, level: 'Company' }));

    component.selectedMemberId.set('m1');
    component.loadAiSuggestion('individual');
    expect(TestBed.inject(InsightsService).getIndividualAi).toHaveBeenCalledWith('m1');
    expect(component.aiData()?.level).toBe('Individual');

    component.selectedSprintId.set('s1');
    component.loadAiSuggestion('project');
    expect(TestBed.inject(InsightsService).getProjectAi).toHaveBeenCalledWith('s1');
    expect(component.aiData()?.level).toBe('Project');

    component.loadAiSuggestion('company');
    expect(TestBed.inject(InsightsService).getCompanyAi).toHaveBeenCalled();
    expect(component.aiData()?.level).toBe('Company');
  });

  it('should handle member and sprint filter changes', () => {
    spyOn(TestBed.inject(InsightsService), 'getIndividualAi').and.returnValue(of(mockAiSuggestion));
    spyOn(TestBed.inject(InsightsService), 'getProjectAi').and.returnValue(of(mockAiSuggestion));

    component.onMemberChange('m2');
    expect(component.selectedMemberId()).toBe('m2');
    expect(TestBed.inject(InsightsService).getIndividualAi).toHaveBeenCalledWith('m2');

    component.onSprintChange('s2');
    expect(component.selectedSprintId()).toBe('s2');
    expect(TestBed.inject(InsightsService).getProjectAi).toHaveBeenCalledWith('s2');
  });

  it('sends a question and shows the answer', () => {
    const mockReply: CopilotChatResponse = {
      answer: 'Sprint 34 burn-down is on track with 92% say-do ratio.',
      suggestedFollowUps: ['Review blockers', 'Check PR backlog'],
      timestampUtc: new Date().toISOString()
    };
    spyOn(TestBed.inject(InsightsService), 'askCopilot').and.returnValue(of(mockReply));

    const initialLen = component.chatMessages().length;
    component.sendChat('What is the sprint status?');

    expect(TestBed.inject(InsightsService).askCopilot).toHaveBeenCalled();
    expect(component.chatMessages().length).toBe(initialLen + 2);
    expect(component.chatMessages()[component.chatMessages().length - 1].text).toBe(mockReply.answer);
  });

  it('shows a message when the chat fails', () => {
    spyOn(console, 'error');
    spyOn(TestBed.inject(InsightsService), 'askCopilot').and.returnValue(throwError(() => new Error('Server timeout')));

    const initialLen = component.chatMessages().length;
    component.sendChat('Trigger error');

    expect(component.chatMessages().length).toBe(initialLen + 2);
    expect(component.chatMessages()[component.chatMessages().length - 1].text).toContain('That did not work');
    expect(console.error).toHaveBeenCalled();
  });
});
