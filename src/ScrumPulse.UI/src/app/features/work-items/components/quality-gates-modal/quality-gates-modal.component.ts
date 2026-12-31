import { Component, OnInit, inject, input, output } from '@angular/core';

import { IconComponent } from '../../../../core/components/icon/icon.component';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';
import { QualityGateCriterion, Team, WorkItem } from '../../../../core/models/scrum.models';
import { injectSaving } from '../../../../core/services/dialog-saves.service';

@Component({
  selector: 'app-quality-gates-modal',
  imports: [IconComponent],
  templateUrl: './quality-gates-modal.component.html',
  styleUrl: './quality-gates-modal.component.css'
})
export class QualityGatesModalComponent implements OnInit {
  readonly item = input.required<WorkItem>();
  readonly team = input<Team | null>();
  readonly close = output<void>();
  readonly save = output<WorkItem>();
  readonly openConfigure = output<void>();

  state = inject(ScrumStateService);
  readonly isSubmitting = injectSaving();

  criteriaChecks: Record<string, boolean> = {};

  ngOnInit(): void {
    this.criteriaChecks = { ...(this.item().qualityGateResults || {}) };

    // Items from before the squad had its own criteria.
    if (this.criteriaChecks['dor-ac'] === undefined) {
      this.criteriaChecks['dor-ac'] = this.item().dorAcceptanceCriteriaDefined ?? true;
    }
    if (this.criteriaChecks['dor-dep'] === undefined) {
      this.criteriaChecks['dor-dep'] = this.item().dorDependenciesIdentified ?? true;
    }
    if (this.criteriaChecks['dor-wireframe'] === undefined) {
      this.criteriaChecks['dor-wireframe'] = this.item().dorWireframeAvailable ?? true;
    }
    if (this.criteriaChecks['dod-tests'] === undefined) {
      this.criteriaChecks['dod-tests'] = this.item().dodUnitTestsPassed ?? false;
    }
    if (this.criteriaChecks['dod-review'] === undefined) {
      this.criteriaChecks['dod-review'] = this.item().dodPeerReviewCompleted ?? false;
    }
    if (this.criteriaChecks['dod-master'] === undefined) {
      this.criteriaChecks['dod-master'] = this.item().dodMergedToMaster ?? false;
    }
    if (this.criteriaChecks['dod-staging'] === undefined) {
      this.criteriaChecks['dod-staging'] = this.item().dodStagingVerified ?? false;
    }
  }

  get dorCriteria(): QualityGateCriterion[] {
    const team = this.team() || this.state.currentTeam();
    return team?.dorCriteria && team.dorCriteria.length > 0 ? team.dorCriteria : this.state.currentTeamDorCriteria();
  }

  get dodCriteria(): QualityGateCriterion[] {
    const team = this.team() || this.state.currentTeam();
    return team?.dodCriteria && team.dodCriteria.length > 0 ? team.dodCriteria : this.state.currentTeamDodCriteria();
  }

  isCriterionChecked(id: string): boolean {
    return !!this.criteriaChecks[id];
  }

  onToggleCriterion(id: string, checked: boolean): void {
    this.criteriaChecks[id] = checked;
  }

  getDorMetCount(): number {
    return this.dorCriteria.filter(criterion => this.isCriterionChecked(criterion.id)).length;
  }

  getDodMetCount(): number {
    return this.dodCriteria.filter(criterion => this.isCriterionChecked(criterion.id)).length;
  }

  onSave(): void {
    const isMet = (id: string) => this.isCriterionChecked(id);
    this.save.emit({
      ...this.item(),
      qualityGateResults: { ...this.criteriaChecks },
      dorAcceptanceCriteriaDefined: isMet('dor-ac'),
      dorDependenciesIdentified: isMet('dor-dep'),
      dorWireframeAvailable: isMet('dor-wireframe'),
      dodUnitTestsPassed: isMet('dod-tests'),
      dodPeerReviewCompleted: isMet('dod-review'),
      dodMergedToMaster: isMet('dod-master'),
      dodStagingVerified: isMet('dod-staging')
    });
  }

  getCriterionDomId(criterion: QualityGateCriterion): string {
    switch (criterion.id) {
      case 'dor-ac': return 'gateDorAcceptanceCriteria';
      case 'dor-dep': return 'gateDorDependencies';
      case 'dor-wireframe': return 'gateDorWireframe';
      case 'dod-tests': return 'gateDodUnitTests';
      case 'dod-review': return 'gateDodPeerReview';
      case 'dod-master': return 'gateDodMergedMaster';
      case 'dod-staging': return 'gateDodStagingVerified';
      default: return `gate-${criterion.id}`;
    }
  }
}
