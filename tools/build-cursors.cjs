const fs = require("node:fs/promises");
const path = require("node:path");
const sharp = require("sharp");

const root = path.join(__dirname, "..");
const assets = path.join(root, "assets");
const resources = path.join(assets, "cursors");
const frameSizes = [32, 40, 48, 56, 64, 72, 80, 96, 128];
const sheets = ["01-09.png", "10-17.png"];

// Positions refer to the functional part of each prop on the 1254px atlases.
// A box identifies a rounded tip. Fixed points mark the centers of symbols.
const roles = [
  ["Arrow", "普通选择", { tip: "nw", box: [56, 101, 98, 149] }],
  ["Hand", "链接选择", { tip: "top", box: [501, 89, 560, 129] }],
  ["IBeam", "文本选择", [964, 226]],
  ["Wait", "忙碌等待", [220, 670]],
  ["AppStarting", "后台工作", { tip: "nw", box: [468, 512, 525, 553] }],
  ["SizeAll", "四向移动", [1028, 665]],
  ["SizeWE", "左右调整", [219, 1076]],
  ["SizeNS", "上下调整", [597, 1057]],
  ["SizeNWSE", "斜向调整 ↘", [1006, 1047]],
  ["SizeNESW", "斜向调整 ↗", [226, 238]],
  ["Crosshair", "精确选择", [606, 257]],
  ["Help", "帮助选择", { tip: "nw", box: [880, 120, 924, 168] }],
  ["NWPen", "手写输入", { tip: "nw", box: [53, 476, 93, 521] }],
  ["No", "不可用", [617, 666]],
  ["UpArrow", "向上箭头", { tip: "top", box: [954, 502, 1003, 544] }],
  ["Pin", "位置选择", { tip: "bottom", box: [176, 1175, 222, 1211] }],
  ["Person", "人员选择", [600, 1027]],
];

function findBounds(sheet, index) {
  const cell = sheet.info.width / 3;
  const left = (index % 3) * cell;
  const top = Math.floor(index / 3) * cell;
  let xmin = left + cell, ymin = top + cell, xmax = -1, ymax = -1;
  for (let y = top; y < top + cell; y++) {
    for (let x = left; x < left + cell; x++) {
      if (sheet.data[(y * sheet.info.width + x) * 4 + 3] < 110) continue;
      xmin = Math.min(xmin, x);
      xmax = Math.max(xmax, x);
      ymin = Math.min(ymin, y);
      ymax = Math.max(ymax, y);
    }
  }
  if (xmax < xmin || ymax < ymin) throw new Error("Empty atlas cell " + index);
  return { left: xmin - 3, top: ymin - 3, width: xmax - xmin + 7, height: ymax - ymin + 7 };
}

function sourceHotspot(sheet, target) {
  if (Array.isArray(target)) return target;
  const [left, top, right, bottom] = target.box;
  let best = Infinity, positions = [];
  for (let y = top; y <= bottom; y++) {
    for (let x = left; x <= right; x++) {
      if (sheet.data[(y * sheet.info.width + x) * 4 + 3] < 160) continue;
      const score = target.tip === "nw" ? x + y : target.tip === "top" ? y : -y;
      if (score < best) { best = score; positions = []; }
      if (score === best) positions.push([x, y]);
    }
  }
  if (!positions.length) throw new Error("No visible tip in " + target.box);
  return [0, 1].map(axis => positions.reduce((v, p) => v + p[axis], 0) / positions.length);
}

async function makeFrame(sheet, bounds, point, size) {
  const pad = Math.max(1, Math.round(size / 64));
  const scale = (size - pad * 2) / Math.max(bounds.width, bounds.height);
  const width = Math.round(bounds.width * scale), height = Math.round(bounds.height * scale);
  const dx = Math.floor((size - width) / 2), dy = Math.floor((size - height) / 2);
  const trimmed = await sharp(sheet.data, { raw: sheet.info }).extract(bounds)
    .resize(width, height, { fit: "fill", kernel: "lanczos3" }).raw().toBuffer();
  const rgba = Buffer.alloc(size * size * 4);
  for (let y = 0; y < height; y++) {
    trimmed.copy(rgba, ((dy + y) * size + dx) * 4, y * width * 4, (y + 1) * width * 4);
  }
  const xhot = dx + Math.round((point[0] + .5 - bounds.left) * width / bounds.width - .5);
  const yhot = dy + Math.round((point[1] + .5 - bounds.top) * height / bounds.height - .5);
  if (Math.min(xhot, yhot) < 0 || Math.max(xhot, yhot) >= size) throw new Error("Hotspot outside frame");
  return { rgba, size, xhot, yhot };
}

function dib(frame) {
  const { rgba, size } = frame;
  const pixelBytes = size * size * 4;
  const maskStride = Math.ceil(size / 32) * 4;
  const data = Buffer.alloc(40 + pixelBytes + size * maskStride);
  data.writeUInt32LE(40, 0);
  data.writeInt32LE(size, 4);
  data.writeInt32LE(size * 2, 8);
  data.writeUInt16LE(1, 12);
  data.writeUInt16LE(32, 14);
  data.writeUInt32LE(pixelBytes + size * maskStride, 20);
  for (let y = 0; y < size; y++) {
    const row = size - y - 1;
    for (let x = 0; x < size; x++) {
      const source = (y * size + x) * 4;
      const dest = 40 + (row * size + x) * 4;
      const alpha = rgba[source + 3];
      if (!alpha) {
        data[40 + pixelBytes + row * maskStride + (x >> 3)] |= 0x80 >> (x & 7);
        continue;
      }
      data[dest] = rgba[source + 2];
      data[dest + 1] = rgba[source + 1];
      data[dest + 2] = rgba[source];
      data[dest + 3] = alpha;
    }
  }
  return data;
}

function cursorFile(frames) {
  const directory = Buffer.alloc(6 + 16 * frames.length);
  directory.writeUInt16LE(2, 2);
  directory.writeUInt16LE(frames.length, 4);
  let offset = directory.length;
  const chunks = frames.map((frame, i) => {
    const data = dib(frame), p = 6 + 16 * i;
    directory[p] = directory[p + 1] = frame.size;
    directory.writeUInt16LE(frame.xhot, p + 4);
    directory.writeUInt16LE(frame.yhot, p + 6);
    directory.writeUInt32LE(data.length, p + 8);
    directory.writeUInt32LE(offset, p + 12);
    offset += data.length;
    return data;
  });
  return Buffer.concat([directory, ...chunks]);
}

async function png(frame) {
  return sharp(frame.rgba, { raw: { width: frame.size, height: frame.size, channels: 4 } }).png().toBuffer();
}

async function preview(items) {
  const width = 1000, height = 585;
  const drawings = [
    '<rect width="100%" height="100%" fill="#fffaf0"/>',
    '<text x="37" y="51" font-size="29" font-weight="700" fill="#392b22">奶蛙鼠标指针</text>',
    '<text x="962" y="49" font-size="17" text-anchor="end" fill="#66584c">Windows · 17 种静态样式</text>',
    '<path d="M36 76 H964" stroke="#e5d7be" stroke-width="1.4"/>',
    '<text x="962" y="574" font-size="14" text-anchor="end" fill="#66584c">图片来源于小红书博主 @豆冻球，本项目开源已获原作者授权。</text>',
  ];
  const sprites = [];
  for (let i = 0; i < items.length; i++) {
    const col = i % 6, row = Math.floor(i / 6);
    const last = row === 2 ? 80 : 0;
    const center = 100 + col * 160 + last, top = 93 + row * 161;
    drawings.push('<text x="' + center + '" y="' + (top + 132) + '" text-anchor="middle" font-size="19" fill="#42342a">' + items[i].label + '</text>');
    sprites.push({ input: await png(items[i].frames.find(f => f.size === 96)), left: center - 48, top: top + 6 });
  }
  const vector = '<svg xmlns="http://www.w3.org/2000/svg" width="' + width + '" height="' + height + '"><g font-family="Microsoft YaHei, sans-serif">' + drawings.join('') + '</g></svg>';
  await sharp(Buffer.from(vector)).composite(sprites).png().toFile(path.join(root, "docs", "cursors.png"));
}

async function main() {
  await fs.mkdir(resources, { recursive: true });
  const atlases = await Promise.all(sheets.map(name => sharp(path.join(assets, "atlases", name)).ensureAlpha().raw().toBuffer({ resolveWithObject: true })));
  if (atlases.some(a => a.info.width !== 1254 || a.info.height !== 1254)) throw new Error("Unexpected atlas dimensions");
  const items = [];
  for (const [index, [file, label, target]] of roles.entries()) {
    const sheet = atlases[Math.floor(index / 9)], bounds = findBounds(sheet, index % 9);
    const hot = sourceHotspot(sheet, target);
    const frames = await Promise.all(frameSizes.map(s => makeFrame(sheet, bounds, hot, s)));
    const cursor = cursorFile(frames);
    await fs.writeFile(path.join(resources, file + ".cur"), cursor);
    if (["Arrow", "Hand", "Wait"].includes(file)) {
      await fs.writeFile(path.join(assets, "ui", file + ".png"), await png(frames.find(frame => frame.size === 128)));
    }
    if (file === "Arrow") {
      const icon = Buffer.from(cursor);
      icon.writeUInt16LE(1, 2);
      for (let i = 0; i < frames.length; i++) {
        const entry = 6 + i * 16;
        icon.writeUInt16LE(1, entry + 4);
        icon.writeUInt16LE(32, entry + 6);
      }
      await fs.writeFile(path.join(assets, "MilkFrog.ico"), icon);
    }
    items.push({ label, frames });
    console.log(file, "32px hotspot", [frames[0].xhot, frames[0].yhot], "atlas", hot);
  }
  await preview(items);
}
main().catch(e => { console.error(e); process.exitCode = 1; });
