import { Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, of, switchMap } from 'rxjs';
import { ScrumStateService } from '../core/services/scrum-state.service';
import { DemoModeService } from './demo-mode.service';
import { BOARD_PAGE, DEMO_SCENARIOS, DemoScenario } from './demo-scenarios';

/** Leads through what the sample squads show, one scenario after the other or in any order. */
@Component({
  selector: 'app-demo-tour',
  templateUrl: './demo-tour.component.html',
  styleUrl: './demo-tour.component.css'
})
export class DemoTourComponent {
  private readonly state = inject(ScrumStateService);
  private readonly router = inject(Router);
  protected readonly demoMode = inject(DemoModeService);

  protected readonly scenarios = DEMO_SCENARIOS;
  protected readonly isListOpen = signal(false);

  /** Null while nobody follows the tour. */
  protected readonly step = signal<number | null>(null);
  protected readonly current = computed(() => (this.step() === null ? null : DEMO_SCENARIOS[this.step()!]));

  protected show(step: number): void {
    const scenario = DEMO_SCENARIOS[step];
    this.isListOpen.set(false);

    this.becomeScrumMaster()
      .pipe(switchMap(() => this.openSquad(scenario)))
      .subscribe(() => {
        if (scenario.role) this.state.setCurrentRole(scenario.role);
        this.step.set(step);
        void this.router.navigate([scenario.place === BOARD_PAGE ? `/app/${BOARD_PAGE}` : '/app'], {
          fragment: scenario.place === BOARD_PAGE ? undefined : scenario.place
        });
      });
  }

  protected startOver(): void {
    this.step.set(null);
    void this.router.navigate(['/demo']);
  }

  protected exit(): void {
    this.demoMode.end();
    void this.router.navigate(['/']);
  }

  private becomeScrumMaster(): Observable<unknown> {
    if (this.state.isScrumMaster()) return of(true);
    if (!this.state.isSmAuthenticated()) return this.state.verifyAndUnlockSm(this.demoMode.session()!.pin);

    this.state.setCurrentRole('ScrumMaster');
    return of(true);
  }

  private openSquad({ squad }: DemoScenario): Observable<unknown> {
    const team = this.state.teams().find(({ name }) => name === squad);
    return !team || team.id === this.state.currentTeam()?.id ? of(null) : this.state.switchTeam(team);
  }
}
