import { mkdirSync, writeFileSync } from 'node:fs';
import { deflateSync } from 'node:zlib';

// Rasterize the local DUO mark without additional dependencies.
// Opaque background lets iOS apply its own icon mask.
const dir = new URL('../public/icons/', import.meta.url);
mkdirSync(dir, { recursive: true });
const crc32 = bytes => {
  let crc = 0xffffffff;
  for (const byte of bytes) {
    crc ^= byte;
    for (let i = 0; i < 8; i++) crc = (crc >>> 1) ^ ((crc & 1) ? 0xedb88320 : 0);
  }
  return (crc ^ 0xffffffff) >>> 0;
};
function chunk(name, data) {
  const body = Buffer.concat([Buffer.from(name), data]);
  const length = Buffer.alloc(4), crc = Buffer.alloc(4);
  length.writeUInt32BE(data.length);
  crc.writeUInt32BE(crc32(body));
  return Buffer.concat([length, body, crc]);
}
function ring(x, y, cx) {
  const distance = Math.hypot(x - cx, y - Math.max(40.5, Math.min(y, 55.5)));
  return Math.abs(distance - 16.5) <= 4.5;
}
function sample(x, y) {
  if (Math.abs(x - 48) <= 2 && y >= 40 && y <= 56) return [23, 63, 53];
  if (ring(x, y, 60.5)) return [142, 214, 171];
  if (ring(x, y, 35.5)) return [243, 250, 245];
  return [23, 63, 53];
}
for (const size of [180, 192, 512]) {
  const header = Buffer.alloc(13);
  header.writeUInt32BE(size, 0); header.writeUInt32BE(size, 4);
  header[8] = 8; header[9] = 2;
  const stride = size * 3 + 1, raw = Buffer.alloc(stride * size);
  for (let y = 0; y < size; y++) {
    for (let x = 0; x < size; x++) {
      const sum = [0, 0, 0];
      for (const dy of [0.25, 0.75]) for (const dx of [0.25, 0.75]) {
        const rgb = sample((x + dx) * 96 / size, (y + dy) * 96 / size);
        for (let k = 0; k < 3; k++) sum[k] += rgb[k];
      }
      for (let k = 0; k < 3; k++) raw[y * stride + 1 + x * 3 + k] = Math.round(sum[k] / 4);
    }
  }
  const png = Buffer.concat([
    Buffer.from([137,80,78,71,13,10,26,10]), chunk('IHDR', header),
    chunk('IDAT', deflateSync(raw)), chunk('IEND', Buffer.alloc(0))
  ]);
  writeFileSync(new URL('duo-' + size + '.png', dir), png);
  console.log('DUO icon generated: ' + size + 'px');
}
