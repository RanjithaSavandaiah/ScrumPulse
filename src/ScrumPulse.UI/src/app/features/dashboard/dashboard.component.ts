import { Component, ElementRef, afterRenderEffect, inject, linkedSignal, signal, OnInit } from '@angular/core';

import { ActivatedRoute, Router } from '@angular/router';
import { NavbarComponent } from '../navbar/navbar.component';
import { JoinSquadComponent } from '../navbar/components/join-squad/join-squad.component';
import { IconComponent } from '../../core/components/icon/icon.component';
import { ScrumStateService } from '../../core/services/scrum-state.service';
import { WorkItemsComponent } from '../work-items/work-items.component';
import { PrMetricsComponent } from '../pr-metrics/pr-metrics.component';
import { TeamRosterComponent } from '../team-roster/team-roster.component';
import { AiCoachComponent } from '../ai-coach/ai-coach.component';
import { BlockersComponent } from '../blockers/blockers.component';
import { StandupComponent } from '../standup/standup.component';
import { CapacityComponent } from '../capacity/capacity.component';
import { ReviewsComponent } from '../reviews/reviews.component';
import { MyReviewsComponent } from '../my-reviews/my-reviews.component';
import { RetroComponent } from '../retro/retro.component';
import { KudosComponent } from '../kudos/kudos.component';
import { TechHubComponent } from '../tech-hub/tech-hub.component';
import { ExecutiveComponent } from '../executive/executive.component';
import { TeamPerformanceComponent } from '../team-performance/team-performance.component';
import { OverviewComponent } from '../overview/overview.component';
import { DeveloperReportComponent } from '../developer-report/developer-report.component';
import { FooterComponent } from '../../core/components/footer/footer.component';
import { FIELD_STATUS_CLASSES } from '../../core/forms/field-status';

@Component({
  selector: 'app-dashboard',
  providers: [FIELD_STATUS_CLASSES],
  imports: [
    NavbarComponent,
    IconComponent,
    WorkItemsComponent,
    PrMetricsComponent,
    TeamRosterComponent,
    AiCoachComponent,
    BlockersComponent,
    StandupComponent,
    CapacityComponent,
    ReviewsComponent,
    MyReviewsComponent,
    RetroComponent,
    KudosComponent,
    TechHubComponent,
    ExecutiveComponent,
    TeamPerformanceComponent,
    JoinSquadComponent,
    OverviewComponent,
    DeveloperReportComponent,
    FooterComponent
],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.css'
})
export class DashboardComponent implements OnInit {
  state = inject(ScrumStateService);
  private route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly activeTab = signal<string>('overview');

  /**
   * Another number for each squad that is opened, and the open tab is built again with it. Otherwise a tab that loaded
   * figures of its own would go on showing those of the squad before.
   */
  protected readonly visit = linkedSignal<string | null, number>({
    source: () => this.state.currentTeam()?.id ?? null,
    computation: (squad, previous) => {
      const isFirstSquad = !previous || (previous.value === 0 && previous.source === null);
      return isFirstSquad || squad === previous.source ? (previous?.value ?? 0) : previous.value + 1;
    }
  });

  constructor() {
    const bar = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;

    // A link or the tour can open a tab that is outside of the bar, which scrolls sideways.
    afterRenderEffect(() => {
      this.activeTab();
      this.state.isSignedIn();
      const tab = bar.querySelector<HTMLElement>('.active-tab');
      const tabs = tab?.parentElement;
      if (!tab || !tabs) return;

      const [tabPlace, tabsPlace] = [tab.getBoundingClientRect(), tabs.getBoundingClientRect()];
      if (tabPlace.left < tabsPlace.left || tabPlace.right > tabsPlace.right) {
        tabs.scrollLeft += tabPlace.left - tabsPlace.left - (tabsPlace.width - tabPlace.width) / 2;
      }
    });
  }

  /** The address follows the tab, so a link to a tab also works after switching. */
  open(tab: string): void {
    this.activeTab.set(tab);
    void this.router.navigate([], { relativeTo: this.route, fragment: tab, replaceUrl: true });
  }

  ngOnInit(): void {
    this.route.fragment.subscribe(fragment => {
      if (fragment) {
        this.activeTab.set(fragment);
      }
    });
    this.state.loadSquad();
  }
}
