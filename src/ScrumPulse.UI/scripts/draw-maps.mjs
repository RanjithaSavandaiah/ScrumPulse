/**
 * Draws the city behind the route on the overview: a street map for each theme, and a satellite picture.
 * Usage: node scripts/draw-maps.mjs [folder]
 */
import { mkdirSync, writeFileSync } from 'node:fs';
import { chromium } from '@playwright/test';

const folder = process.argv[2] ?? 'public/maps';
const WIDTH = 800;
const HEIGHT = 460;

/** The same city every time. */
let seed = 20;
const random = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
const between = (from, to) => from + random() * (to - from);
const pick = list => list[Math.floor(random() * list.length)];

// The straight parts between x 70 and 690 are the ones in route-map.ts.
const MAIN = [
  'M-20 398C20 390 40 385 70 385L420 385C560 385 640 402 820 384',
  'M232 480C246 430 250 410 250 385L250 150C250 90 226 50 214 -20',
  'M-20 266C80 250 170 240 250 240L440 240',
  'M360 480L360 115C360 60 382 30 398 -20',
  'M-20 96C120 128 220 115 360 115L600 115C690 115 740 92 820 78',
  'M520 480L520 115C520 70 542 30 550 -20',
  'M360 290L690 290C740 290 780 300 820 312',
  'M704 480C690 420 690 340 690 290L690 100C690 60 702 20 708 -20'
];
const SIDE = [
  'M150 480L150 262C150 200 120 160 112 118', 'M250 330L70 330C30 330 0 340 -20 346', 'M250 180L-20 188', 'M300 385L300 115', 'M250 60C300 70 350 62 372 58',
  'M440 480L440 290', 'M605 480L605 115C605 70 622 30 628 -20', 'M520 200L690 200L820 188', 'M770 480L770 82', 'M520 345L820 345', 'M360 180L520 180', 'M70 385L62 480',
  'M445 115C445 70 462 20 470 -20', 'M690 240L820 246', 'M50 262C44 200 46 150 40 106', 'M0 30C70 46 150 40 222 24', 'M605 60L820 36', 'M300 430L520 430', 'M190 385L190 240'
];
const RIVER = 'M820 178C756 214 752 322 652 352C566 378 480 408 452 480';
const PARKS = ['M374 192L508 192L508 278L454 278L454 228L374 228Z', 'M62 342L140 342L140 374L62 374Z', 'M534 128L592 128L592 188L534 188Z', 'M162 132L238 132L238 170L162 170Z'];
const LAKE = 'M470 206C486 200 502 208 500 222C498 238 478 240 468 230C460 222 460 210 470 206Z';
/** Away from the route, which would cover them. */
const NAMES = [['Station Street', 150, 249], ['Sprint Avenue', 470, 389], ['Retro Park', 420, 214], ['Harbour Road', 480, 293]];
const UPRIGHT_NAMES = [['Builder Lane', 250, 200], ['Review Road', 360, 336], ['Test Street', 520, 366], ['Summit Road', 690, 344]];

function pointsOn(path, step = 4) {
  const numbers = [...path.matchAll(/([MLCZ])([^MLCZ]*)/g)].map(([, kind, rest]) => [kind, (rest.match(/-?[\d.]+/g) ?? []).map(Number)]);
  const points = [];
  let [x, y] = [0, 0];
  for (const [kind, values] of numbers) {
    if (kind === 'M') { [x, y] = values; points.push([x, y]); continue; }
    for (let at = 0; at < values.length; at += kind === 'C' ? 6 : 2) {
      const end = kind === 'C' ? values.slice(at + 4, at + 6) : values.slice(at, at + 2);
      const length = Math.hypot(end[0] - x, end[1] - y);
      for (let index = 1, count = Math.max(1, Math.ceil(length / step)); index <= count; index++) {
        const progress = index / count, remaining = 1 - progress;
        points.push(kind === 'C'
          ? [0, 1].map(axis => remaining ** 3 * [x, y][axis] + 3 * remaining * remaining * progress * values[at + axis] + 3 * remaining * progress * progress * values[at + 2 + axis] + progress ** 3 * end[axis])
          : [x + (end[0] - x) * progress, y + (end[1] - y) * progress]);
      }
      [x, y] = end;
    }
  }
  return points;
}

const mainPoints = MAIN.flatMap(path => pointsOn(path));
const sidePoints = SIDE.flatMap(path => pointsOn(path));
const riverPoints = pointsOn(RIVER);
const parkCorners = PARKS.map(path => pointsOn(path, 500));

const nearest = (points, x, y) => points.reduce((least, [pointX, pointY]) => Math.min(least, Math.hypot(pointX - x, pointY - y)), Infinity);
const inside = (corners, x, y) => corners.reduce((is, [fromX, fromY], index) => {
  const [toX, toY] = corners[(index + corners.length - 1) % corners.length];
  return (fromY > y) !== (toY > y) && x < ((toX - fromX) * (y - fromY)) / (toY - fromY) + fromX ? !is : is;
}, false);
const inPark = (x, y) => parkCorners.some(corners => inside(corners, x, y));

const buildings = [];
for (let y = 6; y < HEIGHT; y += 15) {
  for (let x = 6; x < WIDTH; x += 17) {
    const [centreX, centreY, breadth, height] = [x + between(-2, 2), y + between(-2, 2), between(8, 15), between(7, 12)];
    const reach = Math.max(breadth, height) / 2;
    if (random() < 0.12 || [-1, 0, 1].some(sideX => [-1, 0, 1].some(sideY => inPark(centreX + sideX * breadth / 2, centreY + sideY * height / 2))) || nearest(mainPoints, centreX, centreY) < reach + 6 || nearest(sidePoints, centreX, centreY) < reach + 3.5 || nearest(riverPoints, centreX, centreY) < reach + 15) continue;
    buildings.push({ x: centreX - breadth / 2, y: centreY - height / 2, w: breadth, h: height, tone: random() });
  }
}

const trees = [];
for (let index = 0; index < 5200; index++) {
  const [x, y] = [between(0, WIDTH), between(0, HEIGHT)];
  const park = inPark(x, y);
  if (!park && random() < 0.55) continue;
  if (nearest(mainPoints, x, y) < 7.5 || nearest(sidePoints, x, y) < 5 || nearest(riverPoints, x, y) < 13) continue;
  if (buildings.some(building => x > building.x - 1.5 && x < building.x + building.w + 1.5 && y > building.y - 1.5 && y < building.y + building.h + 1.5)) continue;
  trees.push({ x, y, r: between(1.3, park ? 3.4 : 2.6), tone: random() });
}

const THEMES = {
  day: { ground: '#f3f1ec', block: '#e6e2da', edge: '#d8d3c8', side: '#ffffff', main: '#ffffff', mainEdge: '#cfd4dc', park: '#cbe6c3', tree: '#a9d3a0', water: '#a5d3f2', text: '#5b6472', halo: '#ffffff', parkText: '#3f7a43' },
  night: { ground: '#1b2333', block: '#242e42', edge: '#2e3a52', side: '#2f3b53', main: '#3d4b68', mainEdge: '#151c29', park: '#1d3a35', tree: '#28504a', water: '#10294a', text: '#a9b6cb', halo: '#1b2333', parkText: '#7fbf95' }
};

function streetMap(colours) {
  const rectangles = buildings.map(building => `M${building.x.toFixed(1)} ${building.y.toFixed(1)}h${building.w.toFixed(1)}v${building.h.toFixed(1)}h-${building.w.toFixed(1)}Z`).join('');
  const parkTrees = trees.filter(tree => inPark(tree.x, tree.y)).slice(0, 220).map(({ x, y, r: radius }) => `M${(x - radius).toFixed(1)} ${y.toFixed(1)}a${radius.toFixed(1)} ${radius.toFixed(1)} 0 1 0 ${(2 * radius).toFixed(1)} 0a${radius.toFixed(1)} ${radius.toFixed(1)} 0 1 0 -${(2 * radius).toFixed(1)} 0`).join('');
  const line = (paths, colour, width) => `<path d="${paths.join('')}" fill="none" stroke="${colour}" stroke-width="${width}" stroke-linecap="round" stroke-linejoin="round"/>`;
  const label = (name, x, y, turn = 0) => `<text x="${x}" y="${y}"${turn ? ` transform="rotate(${turn} ${x} ${y})" dy="3"` : ''}${name.includes('Park') ? ` fill="${colours.parkText}"` : ''}>${name}</text>`;

  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 ${WIDTH} ${HEIGHT}">
<rect width="${WIDTH}" height="${HEIGHT}" fill="${colours.ground}"/>
<path d="${PARKS.join('')}" fill="${colours.park}"/><path d="${parkTrees}" fill="${colours.tree}"/>
${line([RIVER], colours.water, 24)}<path d="${LAKE}" fill="${colours.water}"/>
<path d="${rectangles}" fill="${colours.block}" stroke="${colours.edge}" stroke-width=".6"/>
${line(SIDE, colours.mainEdge, 6.4)}${line(MAIN, colours.mainEdge, 11.4)}${line(SIDE, colours.side, 5)}${line(MAIN, colours.main, 9.4)}
<g font-family="system-ui,Segoe UI,Roboto,sans-serif" font-size="8.5" font-weight="500" text-anchor="middle" fill="${colours.text}" stroke="${colours.halo}" stroke-width="2.4" paint-order="stroke" stroke-linejoin="round">
${NAMES.map(([name, x, y]) => label(name, x, y)).join('')}${UPRIGHT_NAMES.map(([name, x, y]) => label(name, x, y, -90)).join('')}
</g></svg>
`;
}

/** Runs in the browser, because it needs a canvas. */
function paintSatellite({ WIDTH, HEIGHT, MAIN, SIDE, RIVER, PARKS, LAKE, buildings, trees }) {
  const scale = 2;
  const canvas = document.createElement('canvas');
  [canvas.width, canvas.height] = [WIDTH * scale, HEIGHT * scale];
  const paint = canvas.getContext('2d');
  let seed = 7;
  const random = () => (seed = (seed * 16807) % 2147483647) / 2147483647;

  /** Soft spots of several sizes, like soil and grass from above. */
  const clouds = (size, alpha, colours) => {
    const small = document.createElement('canvas');
    [small.width, small.height] = [Math.ceil(WIDTH / size), Math.ceil(HEIGHT / size)];
    const dots = small.getContext('2d');
    for (let x = 0; x < small.width; x++) for (let y = 0; y < small.height; y++) {
      dots.fillStyle = colours[Math.floor(random() * colours.length)];
      dots.fillRect(x, y, 1, 1);
    }
    paint.globalAlpha = alpha;
    paint.imageSmoothingEnabled = true;
    paint.imageSmoothingQuality = 'high';
    paint.drawImage(small, 0, 0, canvas.width, canvas.height);
    paint.globalAlpha = 1;
  };

  paint.fillStyle = '#5d6b46';
  paint.fillRect(0, 0, canvas.width, canvas.height);
  clouds(70, 0.75, ['#4f6040', '#6d7a50', '#7c7a58', '#56683f', '#86805f']);
  clouds(22, 0.4, ['#465a38', '#73805a', '#8a8567', '#5a6b45']);
  clouds(5, 0.28, ['#3c4d31', '#7d8763', '#968f72', '#596944']);
  clouds(1, 0.16, ['#000000', '#ffffff', '#46552f']);

  paint.scale(scale, scale);
  const stroke = (path, colour, width, dash = []) => {
    paint.strokeStyle = colour;
    paint.lineWidth = width;
    paint.lineCap = 'round';
    paint.lineJoin = 'round';
    paint.setLineDash(dash);
    paint.stroke(new Path2D(path));
  };

  paint.fillStyle = 'rgba(62,96,48,.75)';
  PARKS.forEach(path => paint.fill(new Path2D(path)));
  stroke(RIVER, '#6b6f52', 31); stroke(RIVER, '#23464d', 26); stroke(RIVER, 'rgba(66,116,122,.55)', 14); stroke(RIVER, 'rgba(150,190,190,.18)', 4);
  paint.fillStyle = '#2b525a';
  paint.fill(new Path2D(LAKE));

  // Shadows fall to the lower right.
  paint.fillStyle = 'rgba(12,18,10,.42)';
  buildings.forEach(building => paint.fillRect(building.x + 2.2, building.y + 2.6, building.w, building.h));
  const roofs = ['#a7a49b', '#8d8f90', '#b9b3a6', '#9a6b56', '#a97a62', '#c9c5ba', '#767b80', '#8a5a49'];
  for (const building of buildings) {
    paint.fillStyle = roofs[Math.floor(building.tone * roofs.length)];
    paint.fillRect(building.x, building.y, building.w, building.h);
    paint.fillStyle = 'rgba(255,255,255,.2)';
    if (building.tone > 0.35) paint.fillRect(building.x, building.y, building.w, building.h / 2);
    else paint.fillRect(building.x, building.y, building.w / 2, building.h);
    paint.strokeStyle = 'rgba(30,30,30,.35)';
    paint.lineWidth = 0.4;
    paint.setLineDash([]);
    paint.strokeRect(building.x, building.y, building.w, building.h);
    if (building.tone > 0.7) { paint.fillStyle = 'rgba(60,64,70,.7)'; paint.fillRect(building.x + building.w * 0.6, building.y + building.h * 0.55, 2.2, 1.8); }
  }

  SIDE.forEach(path => stroke(path, '#8b8a7c', 6.4));
  MAIN.forEach(path => stroke(path, '#96958a', 11));
  SIDE.forEach(path => stroke(path, '#5f6365', 4.6));
  MAIN.forEach(path => stroke(path, '#54585c', 8.6));
  MAIN.forEach(path => stroke(path, 'rgba(240,240,230,.6)', 0.7, [4, 5]));

  const greens = ['#2f4a26', '#3b5a2e', '#456636', '#28401f', '#52703c'];
  for (const { x, y, r: radius, tone } of trees) {
    paint.fillStyle = 'rgba(8,14,6,.4)';
    paint.beginPath(); paint.arc(x + radius * 0.6, y + radius * 0.7, radius, 0, 7); paint.fill();
    paint.fillStyle = greens[Math.floor(tone * greens.length)];
    paint.beginPath(); paint.arc(x, y, radius, 0, 7); paint.fill();
    paint.fillStyle = 'rgba(190,214,140,.24)';
    paint.beginPath(); paint.arc(x - radius * 0.3, y - radius * 0.3, radius * 0.5, 0, 7); paint.fill();
  }

  paint.setTransform(1, 0, 0, 1, 0, 0);
  clouds(1, 0.07, ['#000000', '#ffffff']);

  // The small one is for the button that switches to it.
  const small = document.createElement('canvas');
  [small.width, small.height] = [140, 140];
  small.getContext('2d').drawImage(canvas, 640, 330, 420, 420, 0, 0, 140, 140);
  return [canvas.toDataURL('image/webp', 0.78), small.toDataURL('image/webp', 0.8)].map(url => url.split(',')[1]);
}

mkdirSync(folder, { recursive: true });
for (const [name, colours] of Object.entries(THEMES)) writeFileSync(`${folder}/${name}.svg`, streetMap(colours));

const browser = await chromium.launch();
const page = await browser.newPage();
const [picture, small] = await page.evaluate(paintSatellite, { WIDTH, HEIGHT, MAIN, SIDE, RIVER, PARKS, LAKE, buildings, trees });
writeFileSync(`${folder}/satellite.webp`, Buffer.from(picture, 'base64'));
writeFileSync(`${folder}/satellite-small.webp`, Buffer.from(small, 'base64'));
await browser.close();
