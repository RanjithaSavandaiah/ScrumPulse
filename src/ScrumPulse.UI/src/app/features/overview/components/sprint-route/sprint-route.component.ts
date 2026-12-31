import { DatePipe } from '@angular/common';
import { Component, computed, inject, input, model, signal } from '@angular/core';
import { IconComponent, IconName } from '../../../../core/components/icon/icon.component';
import { Sprint } from '../../../../core/models/scrum.models';
import { CORE_PIPES } from '../../../../core/pipes';
import { ThemeService } from '../../../../core/services/theme.service';
import { MapStyle, readMapStyle, rememberMapStyle } from '../../../../core/utils/remembered-choices';
import { DESTINATION, FLIGHT, MAP, ROAD, drawCircles, drawRoute } from '../../route-map';
import { SprintPulse, Travel, Trip, tripsOf } from '../../sprint-pulse';
import { Stage, StageItem, StageName, bottleneckOf, duration } from '../../squad-work';

const ITEMS_PER_STEP = 5;
const OPEN_AT_FIRST: StageName[] = ['Building', 'Review', 'Testing'];

const TRAVEL: Record<Travel, { icon: IconName; name: string; pace: string }> = {
  walk: { icon: 'footprints', name: 'On foot', pace: 'at half the pace' },
  car: { icon: 'car', name: 'By car', pace: 'at the pace so far' },
  flight: { icon: 'plane', name: 'By plane', pace: 'if every day were like the best one' }
};

/** The sprint as a route planner: where the work is, who has it, what holds it up and when it arrives. */
@Component({
  selector: 'app-sprint-route',
  imports: [DatePipe, IconComponent, ...CORE_PIPES],
  templateUrl: './sprint-route.component.html',
  styleUrl: './sprint-route.component.css'
})
export class SprintRouteComponent {
  readonly stages = input.required<Stage[]>();
  readonly sprint = input.required<Sprint | null>();
  readonly pulse = input.required<SprintPulse | null>();
  readonly selectedId = model<string | null>(null);

  private readonly theme = inject(ThemeService);

  readonly map = MAP;
  readonly destination = DESTINATION;
  readonly duration = duration;
  readonly road = ROAD;
  readonly flight = FLIGHT;

  readonly mapStyle = signal<MapStyle>(readMapStyle());
  readonly city = computed(() => this.mapStyle() === 'satellite' ? 'maps/satellite.webp' : this.theme.isDark() ? 'maps/night.svg' : 'maps/day.svg');

  readonly route = computed(() => drawRoute(this.stages()));
  readonly circles = computed(() => drawCircles(this.stages()));
  readonly slowest = computed(() => bottleneckOf(this.stages()));

  /** The stage of which everything is shown, on the map and in the list. */
  readonly expanded = signal<StageName | null>(null);

  readonly steps = computed(() => this.stages().map(stage => {
    const isExpanded = stage.name === this.expanded();
    return {
      ...stage,
      isOpen: this.expanded() ? isExpanded : OPEN_AT_FIRST.includes(stage.name) && stage.count > 0,
      items: isExpanded ? stage.items : stage.items.slice(0, ITEMS_PER_STEP),
      hidden: isExpanded ? 0 : Math.max(0, stage.count - ITEMS_PER_STEP)
    };
  }));

  readonly travel = signal<Travel>('car');

  readonly trips = computed(() => {
    const pulse = this.pulse();
    return pulse?.forecast ? tripsOf(pulse).map(trip => ({ ...trip, ...TRAVEL[trip.by], news: this.newsOf(trip, pulse) })) : [];
  });
  readonly trip = computed(() => this.trips().find(({ by }) => by === this.travel()));

  readonly openCircle = computed(() => this.circles().find(({ stage }) => stage.name === this.expanded()) ?? null);

  readonly popup = computed(() => {
    const bubble = this.openCircle()?.bubbles.find(({ item }) => item.id === this.selectedId());
    return bubble && {
      ...bubble,
      left: Math.min(Math.max(bubble.x, 125), MAP.width - 125),
      isBelow: bubble.y < 150
    };
  });

  private newsOf({ date, daysLate, pointsInTime }: Trip, { planned, delivered }: SprintPulse): string {
    if (delivered >= planned) return 'Everything planned is done';
    if (date === null) return 'Too little is finished to say when';
    if (daysLate > 0) return `${daysLate} working ${daysLate === 1 ? 'day' : 'days'} late, ${pointsInTime} of ${planned} points in time`;
    return daysLate === 0 ? `All ${planned} points, just in time` : `All ${planned} points, ${-daysLate} working ${daysLate === -1 ? 'day' : 'days'} early`;
  }

  switchMap(): void {
    this.mapStyle.update(style => style === 'street' ? 'satellite' : 'street');
    rememberMapStyle(this.mapStyle());
  }

  /** The same one again folds it. */
  toggleCircle(stage: StageName | null): void {
    this.selectedId.set(null);
    this.expanded.update(current => current === stage ? null : stage);
  }

  /** The same one again closes it. Its stage opens too, so that it can be seen on the map. */
  toggle({ item }: StageItem, stage: StageName): void {
    this.selectedId.update(current => current === item.id ? null : item.id);
    this.expanded.set(stage);
  }

  describe({ item, news }: StageItem): string {
    const title = item.title === item.key ? item.key : `${item.key} ${item.title}`;
    return `${title}. ${item.assigneeName ?? 'Nobody yet'}. ${news}`;
  }
}
