// PROTOTYPE (issue #612): renders the used-ground sheet for one season to a PNG with no browser.
//   node render.mjs <season> <level> <out.png> [grid | worked | grazed | felled | picked]
import fs from 'node:fs';
import path from 'node:path';
import zlib from 'node:zlib';
import { fileURLToPath } from 'node:url';
import { createBaker, textureNames, CELL } from './terrain-core.prototype.js';
import { decodePng } from '../png.mjs';
import { scene, SEASONS, TERRAINS, COLUMNS, compareColumns, W, H } from './scenes.js';

const [seasonKey = 'winter', level = '1', out = 'sheet.png', view = 'grid'] = process.argv.slice(2);
const columns = view === 'grid' ? COLUMNS : compareColumns(view);
const icons = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../../../assets/icons');
const world = SEASONS[seasonKey].world;
const textures = new Map(textureNames(world).map(n => [n, decodePng(path.join(icons, `${n}.png`))]));
const tex = name => textures.get(name) ?? (() => { throw new Error(`missing ${name}`); })();

const GAP = 8, SW = W * CELL, SH = H * CELL;
const OW = columns.length * (SW + GAP), OH = TERRAINS.length * (SH + GAP);
const sheet = new Uint8Array(OW * OH * 4);
const t0 = performance.now();
TERRAINS.forEach((terrain, row) => columns.forEach((column, col) => {
  const { map, stateAt, world } = scene(terrain, column, Number(level), seasonKey);
  const baker = createBaker(map, stateAt, world, tex);
  const px = new Uint8Array(SW * SH * 4);
  for (let cy = 0; cy < H; cy++) for (let cx = 0; cx < W; cx++) baker.bakeCell(px, 0, 0, W, cx, cy);
  baker.bakeSprites(px, 0, 0, W, H);
  const ox = col * (SW + GAP), oy = row * (SH + GAP);
  for (let y = 0; y < SH; y++) sheet.set(px.subarray(y * SW * 4, (y + 1) * SW * 4), ((oy + y) * OW + ox) * 4);
}));
console.log(`baked in ${Math.round(performance.now() - t0)} ms`);

const raw = Buffer.alloc(OH * (OW * 4 + 1));
for (let y = 0; y < OH; y++) Buffer.from(sheet.buffer, y * OW * 4, OW * 4).copy(raw, y * (OW * 4 + 1) + 1);
const chunk = (kind, data) => {
  const len = Buffer.alloc(4); len.writeUInt32BE(data.length);
  const body = Buffer.concat([Buffer.from(kind, 'latin1'), data]), crc = Buffer.alloc(4);
  crc.writeUInt32BE(zlib.crc32(body)); return Buffer.concat([len, body, crc]);
};
const ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(OW); ihdr.writeUInt32BE(OH, 4); ihdr.set([8, 6, 0, 0, 0], 8);
fs.writeFileSync(out, Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ihdr),
  chunk('IDAT', zlib.deflateSync(raw)), chunk('IEND', Buffer.alloc(0))]));
