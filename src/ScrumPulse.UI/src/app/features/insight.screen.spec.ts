import { SquadHarness } from '../testing/squad-harness.spec';
import { ANNA, BOB, OLD_SPRINT, SPRINT, select } from '../testing/squad-data.spec';
import { AiCoachComponent } from './ai-coach/ai-coach.component';
import { AiInsightsCardComponent } from './ai-coach/components/ai-insights-card/ai-insights-card.component';
import { MyReviewsComponent } from './my-reviews/my-reviews.component';
import { TeamPerformanceComponent } from './team-performance/team-performance.component';

let squad: SquadHarness;

describe('Coach, performance and personal reviews', () => {
  beforeEach(() => (squad = new SquadHarness()));
  afterEach(() => localStorage.clear());

  const AI = '/api/aicoach/suggest';
  const reply = (level: string) => ({ level, title: level, summary: '', keyFindings: [], recommendations: [], riskLevel: 'Low' });

  it('loads insight for the chosen level, person and sprint', () => {
    spyOn(console, 'error');
    const { component, fixture } = squad.render(AiCoachComponent);
    squad.http.expectNone(AI);
    const answer = (status = 200) => {
      const request = squad.http.expectOne(AI);
      const body = request.request.body;
      request.flush(status === 200 ? reply(body.level) : 'no', { status, statusText: 'x' });
      return [body.level, body.teamMemberId ?? body.sprintId];
    };

    squad.load({ sprints: [SPRINT, OLD_SPRINT] });
    fixture.detectChanges();
    expect(answer()).toEqual(['Project', 's1']);
    squad.asScrumMaster();
    component.loadAiSuggestion('individual');
    squad.load({ members: [ANNA, BOB] });
    fixture.detectChanges();
    expect(answer()).toEqual(['Individual', 'm1']);
    component.onMemberChange('m2');
    expect(answer()).toEqual(['Individual', 'm2']);
    component.onSprintChange('s2');
    expect(answer()).toEqual(['Project', 's2']);
    component.loadAiSuggestion('company');
    expect(answer()).toEqual(['Company', undefined]);

    for (const run of [() => component.onMemberChange('m1'), () => component.onSprintChange('s1'), () => component.loadAiSuggestion('company'), () => component.loadAiSuggestion('project'), () => component.loadAiSuggestion('individual')]) {
      run();
      answer(500);
    }
    squad.state.lockSmSession();
    fixture.detectChanges();
    expect(answer()[0]).toBe('Project');
    expect(component.aiData()?.level).toBe('Project');
  });

  it('opens on the individual level for a Scrum Master', () => {
    squad.asScrumMaster().load({ members: [ANNA] });
    squad.render(AiCoachComponent);
    expect(squad.http.expectOne(AI).request.body.teamMemberId).toBe('m1');
  });

  it('answers questions, and says when it cannot', () => {
    spyOn(console, 'error');
    const { component } = squad.render(AiCoachComponent);
    component.sendChat('How are we doing?');
    squad.http.expectOne('/api/aicoach/ask').flush({ answer: 'Fine' });
    component.sendChat('And now?');
    squad.http.expectOne('/api/aicoach/ask').flush('no', { status: 500, statusText: 'x' });
    expect(component.chatMessages().slice(1).map(message => [message.isUser, message.text.slice(0, 5)])).toEqual([[true, 'How a'], [false, 'Fine'], [true, 'And n'], [false, 'That ']]);
  });

  it('passes on the selection in the insight card', () => {
    const { component } = squad.render(AiInsightsCardComponent);
    const chosen: string[] = [];
    component.memberChange.subscribe(id => chosen.push(id));
    component.sprintChange.subscribe(id => chosen.push(id));
    component.onMemberSelect(select('m1'));
    component.onSprintSelect(select('s1'));
    expect(chosen).toEqual(['m1', 's1']);
  });

  it('shows performance, or the reason it is missing', () => {
    spyOn(console, 'error');
    const URL = '/api/team-performance/summary?sprintCount=6';
    const { component } = squad.render(TeamPerformanceComponent);
    squad.http.expectOne(URL).flush('no', { status: 500, statusText: 'x' });
    expect(component.error()).toContain('500');
    expect([component.hasDataToAnalyze(), component.getMaxDelivered()]).toEqual([false, 1]);
    component.loadPerformance();
    squad.http.expectOne(URL).flush({ sprintsAnalyzed: 1, metrics: [{}], highlights: [], sprintSnapshots: [{ deliveredPoints: 5, committedPoints: 8 }], engagement: {} });
    expect([component.hasDataToAnalyze(), component.getMaxDelivered()]).toEqual([true, 8]);

    expect(new Set(['A+', 'A', 'B+', 'B', 'N/A', '--', 'C'].map(grade => component.getGradeClass(grade))).size).toBe(6);
    expect(['Up', 'Down', 'Stable'].map(direction => [component.getTrendIcon(direction), component.getTrendClass(direction)])).toEqual([['trending-up', 'trend-up'], ['trending-down', 'trend-down'], ['minus', 'trend-stable']]);
    expect(new Set(['Delivery', 'Commitment', 'Quality', 'Efficiency', 'Risk', 'Culture', 'Capacity', 'Maturity', '?'].map(category => component.getMetricCategoryClass(category))).size).toBe(9);
    expect([component.asIcon(''), component.asIcon('zap'), component.getHighlightSentimentClass('Positive'), component.getHighlightSentimentClass('Neutral')]).toEqual(['activity', 'zap', 'sentiment-positive', 'sentiment-neutral']);
  });

  it('signs a member in and out of their own reviews', () => {
    spyOn(console, 'error');
    const { component } = squad.render(MyReviewsComponent);
    squad.http.expectOne('/api/auth/session').flush({ isAuthenticated: true });
    component.signIn();
    squad.http.expectNone('/api/auth/member');

    component.code.set('CODE');
    component.signIn();
    component.signIn();
    squad.http.expectOne('/api/auth/member').flush('no', { status: 401, statusText: 'Unauthorized' });
    expect(component.error()).toContain('401');
    component.signIn();
    squad.http.expectOne('/api/auth/member').flush({ memberName: 'Anna' });
    squad.http.expectOne('/api/my/feedback').flush([{ id: 'f1' }]);
    expect([component.memberName(), component.code(), component.records().length]).toEqual(['Anna', '', 1]);
    component.signOut();
    squad.http.expectOne('/api/auth/member').flush(null);
    expect([component.memberName(), component.records().length]).toEqual([null, 0]);
  });
});
