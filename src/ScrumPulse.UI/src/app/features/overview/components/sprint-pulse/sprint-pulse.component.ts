import { DatePipe } from '@angular/common';
import { Component, computed, input } from '@angular/core';
import { IconComponent, IconName } from '../../../../core/components/icon/icon.component';
import { Forecast, PULSE_HEIGHT, PulseDay, SprintPulse } from '../../sprint-pulse';

const FORECAST_ICONS: Record<Forecast['state'], IconName> = { 'On track': 'check-circle', 'At risk': 'alert-circle', 'Behind': 'alert-triangle' };

/** The heartbeat of a sprint. A day beats as high as the work that moved on it. */
@Component({
  selector: 'app-sprint-pulse',
  imports: [DatePipe, IconComponent],
  templateUrl: './sprint-pulse.component.html',
  styleUrl: './sprint-pulse.component.css'
})
export class SprintPulseComponent {
  readonly pulse = input.required<SprintPulse>();

  readonly height = PULSE_HEIGHT;
  readonly forecastIcons = FORECAST_ICONS;
  readonly share = computed(() => this.pulse().planned > 0 ? Math.round((this.pulse().delivered / this.pulse().planned) * 100) : 0);
  readonly now = computed(() => this.pulse().days.filter(day => !day.isFuture).at(-1)?.x ?? 0);

  describe({ moves, points, isFuture }: PulseDay): string {
    if (isFuture) return 'Still to come';
    return `${moves} ${moves === 1 ? 'step' : 'steps'} forward, ${points} points done`;
  }
}
