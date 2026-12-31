import { Component, OnInit, inject, output, signal } from '@angular/core';
import { FormField, form } from '@angular/forms/signals';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { SprintComparison } from '../../../../core/models/scrum.models';
import { ScrumStateService } from '../../../../core/services/scrum-state.service';
import { InsightsService } from '../../../../core/services/insights.service';

@Component({
  selector: 'app-sprint-comparison',
  imports: [FormField, IconComponent],
  templateUrl: './sprint-comparison.component.html',
  styleUrl: './sprint-comparison.component.css'
})
export class SprintComparisonComponent implements OnInit {
  protected readonly state = inject(ScrumStateService);
  private readonly insights = inject(InsightsService);

  readonly closed = output<void>();

  readonly selection = signal({ sprintA: '', sprintB: '' });
  readonly fields = form(this.selection);
  readonly comparison = signal<SprintComparison | null>(null);
  readonly error = signal<string | null>(null);

  ngOnInit(): void {
    const [latest, previous = latest] = this.state.sprints();
    if (!latest) return;

    this.selection.set({ sprintA: previous.id, sprintB: latest.id });
    this.compare();
  }

  compare(): void {
    const { sprintA, sprintB } = this.selection();
    if (!sprintA || !sprintB) return;

    this.error.set(null);
    this.insights.compareSprints(sprintA, sprintB).subscribe({
      next: comparison => this.comparison.set(comparison),
      error: (failure: Error) => {
        console.error('[SprintComparisonComponent] Sprint comparison failed:', failure);
        this.error.set(failure.message);
      }
    });
  }
}
