import { Service, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import {
  AiSuggestionResponse,
  CopilotChatResponse,
  DeveloperReport,
  Overview,
  RoleType,
  SprintComparison,
  SprintGrowthSnapshot,
  SprintHealth,
  SprintVelocityTrend,
  TeamHighlight,
  TeamPerformanceSummary
} from '../models/scrum.models';

export const DEFAULT_VELOCITY_TREND_SPRINT_COUNT = 6;
export const DEFAULT_PERFORMANCE_SPRINT_COUNT = 6;
export const DEFAULT_GROWTH_TREND_SPRINT_COUNT = 8;

@Service()
export class InsightsService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = '/api';

  getIndividualAi(teamMemberId: string): Observable<AiSuggestionResponse> {
    return this.generateAiSuggestions('Individual', teamMemberId);
  }

  getProjectAi(sprintId?: string): Observable<AiSuggestionResponse> {
    return this.generateAiSuggestions('Project', undefined, sprintId);
  }

  getCompanyAi(): Observable<AiSuggestionResponse> {
    return this.generateAiSuggestions('Company');
  }

  generateAiSuggestions(level: 'Individual' | 'Project' | 'Company', teamMemberId?: string, sprintId?: string): Observable<AiSuggestionResponse> {
    return this.http.post<AiSuggestionResponse>(`${this.apiUrl}/aicoach/suggest`, { level, teamMemberId, sprintId });
  }

  askCopilot(prompt: string, context?: RoleType): Observable<CopilotChatResponse> {
    return this.http.post<CopilotChatResponse>(`${this.apiUrl}/aicoach/ask`, { prompt, context });
  }

  getVelocityTrend(count: number = DEFAULT_VELOCITY_TREND_SPRINT_COUNT): Observable<SprintVelocityTrend> {
    return this.http.get<SprintVelocityTrend>(`${this.apiUrl}/executive-reports/velocity-trend?count=${count}`);
  }

  getSprintHealth(sprintId: string): Observable<SprintHealth> {
    return this.http.get<SprintHealth>(`${this.apiUrl}/executive-reports/sprint/${sprintId}/health`);
  }

  compareSprints(sprintA: string, sprintB: string): Observable<SprintComparison> {
    return this.http.get<SprintComparison>(`${this.apiUrl}/executive-reports/compare?sprintA=${sprintA}&sprintB=${sprintB}`);
  }

  getTeamPerformanceSummary(sprintCount: number = DEFAULT_PERFORMANCE_SPRINT_COUNT): Observable<TeamPerformanceSummary> {
    return this.http.get<TeamPerformanceSummary>(`${this.apiUrl}/team-performance/summary?sprintCount=${sprintCount}`);
  }

  getTeamHighlights(sprintCount: number = DEFAULT_PERFORMANCE_SPRINT_COUNT): Observable<TeamHighlight[]> {
    return this.http.get<TeamHighlight[]>(`${this.apiUrl}/team-performance/highlights?sprintCount=${sprintCount}`);
  }

  getGrowthTrend(sprintCount: number = DEFAULT_GROWTH_TREND_SPRINT_COUNT): Observable<SprintGrowthSnapshot[]> {
    return this.http.get<SprintGrowthSnapshot[]>(`${this.apiUrl}/team-performance/growth-trend?sprintCount=${sprintCount}`);
  }

  getOverview(): Observable<Overview> {
    return this.http.get<Overview>(`${this.apiUrl}/overview`);
  }

  getDeveloperReport(fromSprintId: string, toSprintId: string): Observable<DeveloperReport> {
    return this.http.get<DeveloperReport>(`${this.apiUrl}/developer-report`, { params: { fromSprintId, toSprintId } });
  }

  exportSprintCsv(sprintId: string): void {
    window.open(`${this.apiUrl}/executive-reports/sprint/${sprintId}/export-csv`, '_blank');
  }
}
