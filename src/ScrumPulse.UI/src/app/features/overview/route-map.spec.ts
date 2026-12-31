import { WorkItem, WorkItemStatus } from '../../core/models/scrum.models';
import { MAP, ROAD, drawCircles, drawRoute } from './route-map';
import { stagesOf } from './squad-work';

const many = (count: number, status: WorkItemStatus) =>
  Array.from({ length: count }, (_, index) => ({ id: `${status}${index}`, key: 'SP-1', title: 'Login', status }) as WorkItem);

describe('Route on the map', () => {
  it('goes through every stage to the destination without a gap', () => {
    const roads = drawRoute(stagesOf([], [])).map(({ road }) => road.slice(1).split('L'));

    roads.slice(1).forEach((road, index) => expect(road[0]).toBe(roads[index].at(-1)!));
    expect(ROAD.startsWith(`M${roads[0][0]}`)).toBeTrue();
    expect(ROAD.endsWith(roads[3].at(-1)!)).toBeTrue();
  });

  it('has one circle for each stage with work, larger where there is more', () => {
    const circles = drawCircles(stagesOf([...many(24, 'Backlog'), ...many(3, 'InProgress'), ...many(1, 'PrCreated'), ...many(400, 'Done')], []));

    expect(circles.map(({ stage, bubbles }) => [stage.name, stage.count, bubbles.length > 0])).toEqual([['Planned', 24, true], ['Building', 3, true], ['Review', 1, true], ['Done', 400, true]]);
    expect(circles[0].size).toBeGreaterThan(circles[1].size);
    expect(circles[3].size).toBe(66);
  });

  it('lets many items out of every circle without anybody leaving the map', () => {
    const states: WorkItemStatus[] = ['Backlog', 'InProgress', 'PrCreated', 'InQa', 'Done'];

    for (const { x, y, bubbles } of drawCircles(stagesOf(states.flatMap(status => many(60, status)), []))) {
      expect(bubbles.length).toBe(60);
      const places = [{ x, y }, ...bubbles];
      for (const [index, place] of places.entries()) {
        expect(place.x > 15 && place.x < MAP.width - 15 && place.y > 15 && place.y < MAP.height - 15).toBeTrue();
        places.slice(index + 1).forEach(other => expect(Math.hypot(other.x - place.x, other.y - place.y)).toBeGreaterThan(30));
      }
    }
  });
});
