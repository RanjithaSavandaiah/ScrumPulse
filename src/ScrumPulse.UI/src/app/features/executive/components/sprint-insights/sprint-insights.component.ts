import { Component, input } from '@angular/core';
import { IconComponent } from '../../../../core/components/icon/icon.component';
import { SprintHealth, SprintVelocityTrend } from '../../../../core/models/scrum.models';

const PIXELS_PER_POINT = 3;
const MIN_BAR_HEIGHT = 12;
const MAX_BAR_HEIGHT = 130;

@Component({
  selector: 'app-sprint-insights',
  imports: [IconComponent],
  templateUrl: './sprint-insights.component.html',
  styleUrl: './sprint-insights.component.css'
})
export class SprintInsightsComponent {
  readonly health = input<SprintHealth | null>(null);
  readonly trend = input<SprintVelocityTrend | null>(null);

  protected barHeight(points: number): number {
    return Math.min(MAX_BAR_HEIGHT, Math.max(MIN_BAR_HEIGHT, points * PIXELS_PER_POINT));
  }
}
