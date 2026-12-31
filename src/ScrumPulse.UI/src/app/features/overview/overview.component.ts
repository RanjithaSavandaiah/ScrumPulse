import { DatePipe } from '@angular/common';
import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormField, form } from '@angular/forms/signals';
import { RouterLink } from '@angular/router';
import { IconComponent } from '../../core/components/icon/icon.component';
import { CORE_PIPES } from '../../core/pipes';
import { InsightsService } from '../../core/services/insights.service';
import { MemberSessionService } from '../../core/services/member-session.service';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { DAY_IN_MS } from '../../core/utils/date-utils';
import { cleanName } from '../../core/utils/format-utils';
import { readReportSaved } from '../../core/utils/remembered-choices';
import { SprintPatternsComponent } from './components/sprint-patterns/sprint-patterns.component';
import { SprintPulseComponent } from './components/sprint-pulse/sprint-pulse.component';
import { SprintRouteComponent } from './components/sprint-route/sprint-route.component';
import { pulseOf } from './sprint-pulse';
import { WorkItemDetailsComponent } from './components/work-item-details/work-item-details.component';
import { STATES, TYPES, duration, keyFigures, needsAttention, stagesOf, workInSprint } from './squad-work';

const MAX_ATTENTION = 5;

@Component({
  selector: 'app-overview',
  imports: [DatePipe, FormField, RouterLink, IconComponent, SprintPatternsComponent, SprintPulseComponent, SprintRouteComponent, WorkItemDetailsComponent, ...CORE_PIPES],
  templateUrl: './overview.component.html',
  styleUrl: './overview.component.css'
})
export class OverviewComponent {
  readonly state = inject(ScrumStateService);
  private readonly insights = inject(InsightsService);
  private readonly memberSession = inject(MemberSessionService);

  readonly types = TYPES;
  readonly states = STATES;

  readonly overview = rxResource({
    params: () => ({ version: this.state.dataVersion() }),
    stream: () => this.insights.getOverview()
  });

  /** Known after signing in with a personal code. */
  readonly signedInMember = computed(() => {
    const name = cleanName(this.memberSession.memberName());
    return name ? this.state.squadMembers().find(member => cleanName(member.name) === name) : undefined;
  });

  readonly personId = linkedSignal(() => this.signedInMember()?.id ?? '');
  readonly search = signal('');
  readonly personField = form(this.personId);
  readonly searchField = form(this.search);
  readonly view = signal<'route' | 'list'>('route');
  readonly selectedId = signal<string | null>(null);

  readonly person = computed(() => this.state.squadMembers().find(member => member.id === this.personId()));

  private readonly itemsOfPerson = computed(() =>
    this.state.workItems().filter(item => !this.person() || item.assigneeId === this.personId()));

  private readonly inSprint = computed(() => workInSprint(this.itemsOfPerson(), this.state.activeSprint()));

  readonly shown = computed(() => {
    const words = this.search().toLowerCase().trim();
    return this.inSprint().filter(item => !words || `${item.key} ${item.title} ${item.assigneeName ?? ''}`.toLowerCase().includes(words));
  });

  /** Always of the whole squad, because a sprint belongs to all of them. */
  readonly pulse = computed(() => {
    const sprint = this.state.activeSprint();
    return sprint ? pulseOf(sprint, this.state.workItems(), new Date(), this.state.squadDaysOff()) : null;
  });

  readonly stages = computed(() => stagesOf(this.shown(), this.state.blockers()));
  readonly selected = computed(() => this.shown().find(item => item.id === this.selectedId()));
  readonly selectedBlockers = computed(() => this.state.blockers().filter(blocker => !blocker.isResolved && blocker.workItemId === this.selectedId()));

  readonly attention = computed(() => {
    const blockers = this.state.blockers().filter(blocker => !this.person() || blocker.workItemId || blocker.raisedById === this.personId());
    return needsAttention(this.inSprint(), blockers).slice(0, MAX_ATTENTION);
  });

  readonly waitingForReview = computed(() => {
    const waiting = this.state.workItems().filter(item => item.status === 'PrCreated');
    return this.person() ? waiting.filter(item => item.prReviewerId === this.personId()).length : waiting.length;
  });

  readonly figures = computed(() => keyFigures({
    items: this.inSprint(),
    blockers: this.state.blockers().filter(blocker => !this.person() || blocker.raisedById === this.personId()),
    pullRequests: this.state.prLogs().filter(pullRequest => !this.person() || pullRequest.authorId === this.personId()),
    sprint: this.state.activeSprint(),
    retroActions: this.state.retroActions().filter(action => !this.person() || action.assigneeId === this.personId()),
    techDebt: this.state.techDebt().filter(debt => !this.person() || debt.assigneeId === this.personId())
  }));

  readonly latestKudos = computed(() => [...this.state.kudos()].sort((left, right) => right.createdAtUtc.localeCompare(left.createdAtUtc))[0]);

  readonly syncedAgo = computed(() => ago(this.overview.hasValue() ? this.overview.value().lastSyncedAtUtc : null));
  readonly reportSavedAgo = ago(readReportSaved());

  closeDetails(): void {
    this.selectedId.set(null);
  }
}

function ago(date: string | null): string | null {
  return date ? duration((Date.now() - new Date(date).getTime()) / DAY_IN_MS) : null;
}
