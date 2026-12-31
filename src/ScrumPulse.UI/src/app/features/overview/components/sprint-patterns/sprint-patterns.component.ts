import { Component, computed, input } from '@angular/core';
import { IconComponent, IconName } from '../../../../core/components/icon/icon.component';
import { Overview, SprintPattern } from '../../../../core/models/scrum.models';

const STATES: Record<SprintPattern['state'], string> = { Recurring: 'Keeps coming back', Emerging: 'New', Possible: 'Maybe' };

@Component({
  selector: 'app-sprint-patterns',
  imports: [IconComponent],
  templateUrl: './sprint-patterns.component.html',
  styleUrl: './sprint-patterns.component.css'
})
export class SprintPatternsComponent {
  readonly overview = input.required<Overview>();

  readonly patterns = computed(() => this.overview().patterns.map(pattern => {
    const values = pattern.values.map(({ value }) => value ?? 0);
    const highest = Math.max(...values, pattern.limit * 1.4);
    const known = pattern.values.filter(({ value }) => value !== null);

    return {
      ...pattern,
      stateLabel: STATES[pattern.state],
      trendIcon: (pattern.trend === 'Improving' ? 'trending-down' : pattern.trend === 'Worsening' ? 'trending-up' : 'minus') as IconName,
      latest: known[known.length - 1],
      limitHeight: (pattern.limit / highest) * 100,
      bars: pattern.values.map(({ sprint, value }) => ({
        sprint,
        text: value === null ? `${sprint}: no data` : `${sprint}: ${value} ${pattern.unit}`,
        height: ((value ?? 0) / highest) * 100,
        isPresent: value !== null && value >= pattern.limit
      }))
    };
  }));
}
