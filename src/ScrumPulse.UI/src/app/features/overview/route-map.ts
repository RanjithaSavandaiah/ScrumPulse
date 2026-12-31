import { Stage, StageItem, StageName } from './squad-work';

/** The map is 800 wide and 460 high. */
export const MAP = { width: 800, height: 460 };

type Point = [number, number];

interface Stretch {
  name: StageName;
  road: Point[];
  /** Where its name is. */
  side: 'below' | 'right';
  notice: { x: number; y: number };
}

/** Work in a stage is on the road that starts at its stop. */
const STRETCHES: Stretch[] = [
  { name: 'Planned', road: [[70, 385], [250, 385]], side: 'below', notice: { x: 150, y: 330 } },
  { name: 'Building', road: [[250, 385], [250, 240], [360, 240]], side: 'below', notice: { x: 392, y: 330 } },
  { name: 'Review', road: [[360, 240], [360, 115], [520, 115]], side: 'right', notice: { x: 440, y: 58 } },
  { name: 'Testing', road: [[520, 115], [520, 290], [690, 290], [690, 130]], side: 'right', notice: { x: 605, y: 345 } }
];

export const DESTINATION = { x: 690, y: 112 };
const HEAD_OF_PIN = { x: DESTINATION.x, y: DESTINATION.y - 27 };

/** From the first stop to the destination. The flight does not follow the roads. */
export const ROAD = lineThrough(STRETCHES.flatMap(({ road }) => road));
export const FLIGHT = 'M70 385C190 60 480 -20 690 124';

/** Between two bubbles. */
const DISTANCE = 38;
const RING_DISTANCE = 42;
const MARGIN = 20;

export interface Bubble extends StageItem {
  x: number;
  y: number;
}

/** One circle for all work in a stage. The items come out of it when it is opened. */
export interface StageCircle {
  stage: Stage;
  x: number;
  y: number;
  size: number;
  hasBlocked: boolean;
  bubbles: Bubble[];
}

export interface MapStretch extends Omit<Stretch, 'road'> {
  road: string;
  stop: { x: number; y: number };
  stage: Stage;
}

export function drawRoute(stages: Stage[]): MapStretch[] {
  return STRETCHES.map(({ road, ...stretch }) => ({
    ...stretch,
    road: lineThrough(road),
    stop: { x: road[0][0], y: road[0][1] },
    stage: stages.find(({ name }) => name === stretch.name)!
  }));
}

export function drawCircles(stages: Stage[]): StageCircle[] {
  return stages.filter(({ count }) => count > 0).map(stage => {
    const road = STRETCHES.find(({ name }) => name === stage.name)?.road;
    const centre = road ? { x: road[0][0], y: road[0][1] } : HEAD_OF_PIN;
    return {
      stage,
      ...centre,
      size: Math.min(66, 40 + Math.sqrt(stage.count) * 4),
      hasBlocked: stage.items.some(({ isBlocked }) => isBlocked),
      bubbles: spreadAround(centre, stage.items)
    };
  });
}

/** In rings around the circle, as far as the map has room. */
function spreadAround(centre: { x: number; y: number }, items: StageItem[]): Bubble[] {
  const spread: Bubble[] = [];

  for (let ring = 1; spread.length < items.length && ring * RING_DISTANCE < MAP.width; ring++) {
    const radius = ring * RING_DISTANCE + 12;
    const slots = Math.floor((2 * Math.PI * radius) / DISTANCE);

    for (let slot = 0; slot < slots && spread.length < items.length; slot++) {
      const angle = (slot / slots) * 2 * Math.PI - Math.PI / 2;
      const [x, y] = [centre.x + radius * Math.cos(angle), centre.y + radius * Math.sin(angle)];
      if (x > MARGIN && x < MAP.width - MARGIN && y > MARGIN && y < MAP.height - MARGIN) spread.push({ ...items[spread.length], x, y });
    }
  }

  return spread;
}

function lineThrough(road: Point[]): string {
  return `M${road.map(point => point.join(' ')).join('L')}`;
}
