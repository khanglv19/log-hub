const fs = require("fs");
const {
  Paragraph, TextRun, HeadingLevel, Table, TableRow, TableCell, WidthType, ShadingType, BorderStyle,
  ImageRun, AlignmentType, PageBreak, LevelFormat, ExternalHyperlink,
} = require("docx");

const FONT = "Arial";
const MONO = "Consolas";
const CONTENT_W = 9026; // A4, lề 1 inch
const IMG_W = 600; // px, vừa chiều rộng trang

const numberingRefs = [];
let listCounter = 0;

/** Chữ có định dạng đơn giản: **đậm**, `code`, *nghiêng*. */
function runs(text, base = {}) {
  const out = [];
  const re = /(\*\*[^*]+\*\*|`[^`]+`|\*[^*]+\*)/g;
  let last = 0;
  let m;
  while ((m = re.exec(text))) {
    if (m.index > last) out.push(new TextRun({ text: text.slice(last, m.index), font: FONT, ...base }));
    const t = m[0];
    if (t.startsWith("**")) out.push(new TextRun({ text: t.slice(2, -2), bold: true, font: FONT, ...base }));
    else if (t.startsWith("`")) out.push(new TextRun({ text: t.slice(1, -1), font: MONO, size: 20, color: "9F1239", ...base, ...(base.size ? { size: base.size - 2 } : {}) }));
    else out.push(new TextRun({ text: t.slice(1, -1), italics: true, font: FONT, ...base }));
    last = m.index + t.length;
  }
  if (last < text.length) out.push(new TextRun({ text: text.slice(last), font: FONT, ...base }));
  return out;
}

const H1 = (t) => new Paragraph({ heading: HeadingLevel.HEADING_1, children: [new TextRun({ text: t })], pageBreakBefore: true });
const H2 = (t) => new Paragraph({ heading: HeadingLevel.HEADING_2, children: [new TextRun({ text: t })] });
const H3 = (t) => new Paragraph({ heading: HeadingLevel.HEADING_3, children: [new TextRun({ text: t })] });
const P = (t, opts = {}) => new Paragraph({ children: runs(t), spacing: { after: 120, line: 300 }, ...opts });

function bullets(items, level = 0) {
  return items.map((it) =>
    Array.isArray(it)
      ? bullets(it, level + 1)
      : new Paragraph({ numbering: { reference: "bullets", level }, children: runs(it), spacing: { after: 60, line: 290 } }),
  ).flat();
}

function steps(items) {
  const ref = `num${++listCounter}`;
  numberingRefs.push(ref);
  return items.map((it) =>
    Array.isArray(it)
      ? it.map((sub) => new Paragraph({ numbering: { reference: "bullets", level: 1 }, children: runs(sub), spacing: { after: 60, line: 290 } }))
      : new Paragraph({ numbering: { reference: ref, level: 0 }, children: runs(it), spacing: { after: 80, line: 290 } }),
  ).flat();
}

const border = { style: BorderStyle.SINGLE, size: 4, color: "CBD5E1" };
const borders = { top: border, bottom: border, left: border, right: border };

/** Bảng: widths theo tỉ lệ, tự quy ra DXA cho đủ chiều rộng trang. */
function table(headers, rows, ratios) {
  const r = ratios ?? headers.map(() => 1);
  const sum = r.reduce((a, b) => a + b, 0);
  const widths = r.map((x) => Math.floor((x / sum) * CONTENT_W));
  widths[widths.length - 1] += CONTENT_W - widths.reduce((a, b) => a + b, 0);
  const cell = (text, i, header, zebra) =>
    new TableCell({
      borders,
      width: { size: widths[i], type: WidthType.DXA },
      shading: header ? { fill: "1E3A8A", type: ShadingType.CLEAR, color: "auto" } : zebra ? { fill: "F1F5F9", type: ShadingType.CLEAR, color: "auto" } : undefined,
      margins: { top: 70, bottom: 70, left: 110, right: 110 },
      children: String(text)
        .split("\n")
        .map((line) => new Paragraph({ children: runs(line, header ? { bold: true, color: "FFFFFF", size: 20 } : { size: 20 }), spacing: { after: 40 } })),
    });
  return [
    new Table({
      width: { size: CONTENT_W, type: WidthType.DXA },
      columnWidths: widths,
      rows: [
        new TableRow({ tableHeader: true, children: headers.map((h, i) => cell(h, i, true)) }),
        ...rows.map((row, ri) => new TableRow({ children: row.map((c, i) => cell(c, i, false, ri % 2 === 1)) })),
      ],
    }),
    new Paragraph({ children: [], spacing: { after: 120 } }),
  ];
}

/** Khung ghi chú nền màu. */
function note(text, kind = "info") {
  const fills = { info: ["EFF6FF", "3B82F6"], warn: ["FFFBEB", "F59E0B"], ok: ["F0FDF4", "16A34A"] };
  const [fill, line] = fills[kind];
  const b = { style: BorderStyle.SINGLE, size: 4, color: fill };
  return [
    new Table({
      width: { size: CONTENT_W, type: WidthType.DXA },
      columnWidths: [CONTENT_W],
      rows: [
        new TableRow({
          children: [
            new TableCell({
              width: { size: CONTENT_W, type: WidthType.DXA },
              shading: { fill, type: ShadingType.CLEAR, color: "auto" },
              borders: { top: b, bottom: b, right: b, left: { style: BorderStyle.SINGLE, size: 24, color: line } },
              margins: { top: 100, bottom: 100, left: 180, right: 180 },
              children: (Array.isArray(text) ? text : [text]).map((t) => new Paragraph({ children: runs(t, { size: 21 }), spacing: { after: 60, line: 290 } })),
            }),
          ],
        }),
      ],
    }),
    new Paragraph({ children: [], spacing: { after: 120 } }),
  ];
}

/** Khối code: nền xám, chữ Consolas, mỗi dòng một đoạn. */
function code(text) {
  const lines = text.replace(/\n$/, "").split("\n");
  const b = { style: BorderStyle.SINGLE, size: 4, color: "E2E8F0" };
  return [
    new Table({
      width: { size: CONTENT_W, type: WidthType.DXA },
      columnWidths: [CONTENT_W],
      rows: [
        new TableRow({
          children: [
            new TableCell({
              width: { size: CONTENT_W, type: WidthType.DXA },
              shading: { fill: "F8FAFC", type: ShadingType.CLEAR, color: "auto" },
              borders: { top: b, bottom: b, left: b, right: b },
              margins: { top: 100, bottom: 100, left: 160, right: 160 },
              children: lines.map((l) => new Paragraph({ children: [new TextRun({ text: l === "" ? " " : l, font: MONO, size: 18 })], spacing: { after: 0, line: 250 } })),
            }),
          ],
        }),
      ],
    }),
    new Paragraph({ children: [], spacing: { after: 120 } }),
  ];
}

function pngSize(file) {
  const buf = fs.readFileSync(file);
  return { w: buf.readUInt32BE(16), h: buf.readUInt32BE(20), buf };
}

function image(file, caption, widthPx = IMG_W) {
  const { w, h, buf } = pngSize(file);
  const width = Math.min(widthPx, IMG_W);
  return [
    new Paragraph({
      alignment: AlignmentType.CENTER,
      spacing: { before: 120, after: 60 },
      children: [new ImageRun({ type: "png", data: buf, transformation: { width, height: Math.round((h / w) * width) }, altText: { title: caption, description: caption, name: caption } })],
    }),
    new Paragraph({ alignment: AlignmentType.CENTER, spacing: { after: 200 }, children: [new TextRun({ text: caption, italics: true, size: 19, color: "475569", font: FONT })] }),
  ];
}

const link = (text, url) => new ExternalHyperlink({ link: url, children: [new TextRun({ text, style: "Hyperlink", font: FONT })] });
const pageBreak = () => new Paragraph({ children: [new PageBreak()] });

function numberingConfig() {
  return [
    {
      reference: "bullets",
      levels: [
        { level: 0, format: LevelFormat.BULLET, text: "•", alignment: AlignmentType.LEFT, style: { paragraph: { indent: { left: 540, hanging: 270 } } } },
        { level: 1, format: LevelFormat.BULLET, text: "–", alignment: AlignmentType.LEFT, style: { paragraph: { indent: { left: 1080, hanging: 270 } } } },
      ],
    },
    ...numberingRefs.map((reference) => ({
      reference,
      levels: [{ level: 0, format: LevelFormat.DECIMAL, text: "%1.", alignment: AlignmentType.LEFT, style: { paragraph: { indent: { left: 540, hanging: 360 } } } }],
    })),
  ];
}

module.exports = { H1, H2, H3, P, bullets, steps, table, note, code, image, link, pageBreak, runs, numberingConfig, FONT, MONO, CONTENT_W };
