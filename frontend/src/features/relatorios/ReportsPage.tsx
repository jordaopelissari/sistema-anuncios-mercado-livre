import { useEffect, useRef, useState, type CSSProperties } from "react";
import { useMutation, useQuery, useQueryClient, keepPreviousData } from "@tanstack/react-query";
import { ArrowLeft, CircleDollarSign, ClipboardList, FileSpreadsheet, FileText, ImageOff, LogOut } from "lucide-react";
import { api } from "../../api/client";
import { AguardePopup, ComboSelect, LIST_SORT_OPTIONS, ListPager, PagerPlaceholder, SkeletonRows, SortSelect, formatPrice, formatUpdated, holdPagerInPlace, pagerGoesUp, scrollToListTop, stageMeta, type Ad, type ListSort, type PagerVia, type Stage } from "../../components/shared";
import { FIELDS } from "../../lib/app-helpers";
import { photoSrc } from "../../lib/photos";
import { ScreenTutorial } from "../tutorial/ScreenTutorial";

export type ReportKind = "abertos" | "publicados" | "pausados" | "finalizados" | "vendas";

// Reports a RELEASED user can pick from (the view_reports release —
// the Relatórios button and this page only exist with it): the ads
// grouped by where they stand — abertos (still moving through the
// funnel), publicados, pausados, finalizados — plus the sales
// report, which takes the finalizados that were really sold and
// computes the real gain after the configurable sale-fee percentage.
// Editing that percentage is admin-only, or released per user by the
// admin (edit_margin). The list is paginated with the reports list's
// own page size (10, 20 or 50 — the "Paginações" setting, which
// follows the same release), fetched from the server one page at a
// time with offset + limit, ordered by the organizer (price up/down,
// name A–Z/Z–A, most recent), and exportable to PDF and Excel — the
// export always takes the WHOLE report, in the order on screen.
export const REPORT_DEFS: Array<{
  key: ReportKind;
  label: string;
  hint: string;
  stages: Stage[];
}> = [
  {
    key: "abertos",
    label: "Abertos",
    hint: "Anúncios em andamento no funil: fotos, cadastro e revisão.",
    stages: ["fotos", "cadastro", "revisao"],
  },
  {
    key: "publicados",
    label: "Publicados",
    hint: "Anúncios no ar no Mercado Livre agora.",
    stages: ["publicado"],
  },
  {
    key: "pausados",
    label: "Pausados",
    hint: "Anúncios temporariamente fora do ar.",
    stages: ["pausado"],
  },
  {
    key: "finalizados",
    label: "Finalizados",
    hint: "Anúncios na etapa final: venda concluída ou encerrados.",
    stages: ["finalizado"],
  },
  {
    key: "vendas",
    label: "Vendas e ganho real",
    hint: "Os finalizados que foram vendidos mesmo, com a taxa descontada.",
    stages: ["finalizado"],
  },
];

// ── Reports: export ───────────────────────────────────────────────
// The organizer is the shared SortSelect (see ListSort in
// components/shared): the server applies the chosen order BEFORE
// cutting the page (offset/limit in getReportAds), so the order
// holds across the whole report — not just the page on screen —
// and the export follows the same order.

// The export table of a report: the same data for the PDF and the
// Excel files, always with EVERY ad of the report — the export
// never takes just the page on screen. `wide` (the Excel file)
// adds the barcode / part number / OEM columns the PDF leaves out
// to stay readable. `money` formats a value for the target file:
// the PDF shows "R$ …"; the spreadsheet gets the plain JS number,
// which the XLSX writer stores as a real numeric cell Excel sums.
function reportExportTable(
  ads: Ad[],
  report: ReportKind,
  feePercent: number,
  money: (value: number) => string,
  wide: boolean,
): { header: string[]; rows: string[][] } {
  const vendas = report === "vendas";
  const header = [
    "Título",
    "Etapa",
    "SKU",
    ...(wide ? ["Código de barras", "Nº da peça", "OEM"] : []),
    "ML ID",
    "Preço",
    ...(vendas ? ["Taxa", "Ganho real"] : []),
    "Atualizado em",
  ];
  const rows = ads.map((ad) => {
    const feeValue = ad.price != null ? ad.price * (feePercent / 100) : null;
    const gainValue =
      ad.price != null && feeValue != null ? ad.price - feeValue : null;
    return [
      ad.title,
      stageMeta(ad.stage).label,
      ad.sku ?? "",
      ...(wide
        ? [ad.barcode ?? "", ad.part_number ?? "", ad.oem_code ?? ""]
        : []),
      ad.ml_id ?? "",
      ad.price != null ? money(ad.price) : "",
      ...(vendas
        ? [
            feeValue != null ? money(feeValue) : "",
            gainValue != null ? money(gainValue) : "",
          ]
        : []),
      new Date(ad.updated_at).toLocaleDateString("pt-BR"),
    ];
  });
  return { header, rows };
}

function downloadBlob(blob: Blob, filename: string) {
  const url = URL.createObjectURL(blob);
  const a = document.createElement("a");
  a.href = url;
  a.download = filename;
  document.body.appendChild(a);
  a.click();
  a.remove();
  window.setTimeout(() => URL.revokeObjectURL(url), 5000);
}

// ── A small dependency-free XLSX writer ───────────────────────────
// Just enough Office Open XML for the reports export: one worksheet
// in a stored (uncompressed) ZIP, text as inline strings and the
// price columns as REAL numbers under an "R$" number format — a
// native .xlsx that Excel opens directly and can sum.
const XLSX_MIME =
  "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

const CRC_TABLE = (() => {
  const table = new Uint32Array(256);
  for (let n = 0; n < 256; n++) {
    let c = n;
    for (let k = 0; k < 8; k++)
      c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
    table[n] = c >>> 0;
  }
  return table;
})();

function crc32(bytes: Uint8Array): number {
  let crc = 0xffffffff;
  for (let i = 0; i < bytes.length; i++)
    crc = CRC_TABLE[(crc ^ (bytes[i] ?? 0)) & 0xff]! ^ (crc >>> 8);
  return (crc ^ 0xffffffff) >>> 0;
}

function zipStored(
  files: Array<{ name: string; data: Uint8Array }>,
): Uint8Array<ArrayBuffer> {
  const encoder = new TextEncoder();
  const u16 = (v: number) =>
    new Uint8Array([v & 0xff, (v >>> 8) & 0xff]);
  const u32 = (v: number) =>
    new Uint8Array([
      v & 0xff,
      (v >>> 8) & 0xff,
      (v >>> 16) & 0xff,
      (v >>> 24) & 0xff,
    ]);
  const chunks: Uint8Array[] = [];
  const central: Uint8Array[] = [];
  let offset = 0;
  // Fixed DOS date (1980-01-01) — the file needs no clock.
  for (const file of files) {
    const nameBytes = encoder.encode(file.name);
    const crc = crc32(file.data);
    const local = new Uint8Array([
      ...u32(0x04034b50),
      ...u16(20),
      ...u16(0x0800),
      ...u16(0),
      ...u16(0),
      ...u16(0x21),
      ...u32(crc),
      ...u32(file.data.length),
      ...u32(file.data.length),
      ...u16(nameBytes.length),
      ...u16(0),
    ]);
    chunks.push(local, nameBytes, file.data);
    central.push(
      new Uint8Array([
        ...u32(0x02014b50),
        ...u16(20),
        ...u16(20),
        ...u16(0x0800),
        ...u16(0),
        ...u16(0),
        ...u16(0x21),
        ...u32(crc),
        ...u32(file.data.length),
        ...u32(file.data.length),
        ...u16(nameBytes.length),
        ...u16(0),
        ...u16(0),
        ...u16(0),
        ...u16(0),
        ...u32(0),
        ...u32(offset),
      ]),
      nameBytes,
    );
    offset += local.length + nameBytes.length + file.data.length;
  }
  const centralSize = central.reduce((sum, c) => sum + c.length, 0);
  chunks.push(...central);
  chunks.push(
    new Uint8Array([
      ...u32(0x06054b50),
      ...u16(0),
      ...u16(0),
      ...u16(files.length),
      ...u16(files.length),
      ...u32(centralSize),
      ...u32(offset),
      ...u16(0),
    ]),
  );
  const out = new Uint8Array(chunks.reduce((sum, c) => sum + c.length, 0));
  let pos = 0;
  for (const chunk of chunks) {
    out.set(chunk, pos);
    pos += chunk.length;
  }
  return out;
}

function xmlEscape(text: string): string {
  return text
    .replace(/[\x00-\x08\x0b\x0c\x0e-\x1f]/g, "")
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;");
}

function colLetter(index: number): string {
  let n = index + 1;
  let out = "";
  while (n > 0) {
    const r = (n - 1) % 26;
    out = String.fromCharCode(65 + r) + out;
    n = Math.floor((n - 1) / 26);
  }
  return out;
}

// The Excel export: a REAL .xlsx with the whole report — header in
// bold, the price columns as numbers in an "R$" format (style 1),
// text as inline strings. The money values arrive as plain JS
// numbers ("1234.56") from reportExportTable's money formatter.
function exportReportExcel(
  table: { header: string[]; rows: string[][] },
  filename: string,
) {
  const numericHeaders = new Set(["Preço", "Taxa", "Ganho real"]);
  const numericCols = new Set(
    table.header
      .map((h, i) => (numericHeaders.has(h) ? i : -1))
      .filter((i) => i >= 0),
  );
  const cellXml = (
    value: string,
    col: number,
    row: number,
    headerRow: boolean,
  ) => {
    const ref = `${colLetter(col)}${row}`;
    const num = numericCols.has(col) && value !== "" ? Number(value) : NaN;
    if (Number.isFinite(num)) return `<c r="${ref}" s="1"><v>${num}</v></c>`;
    if (value === "") return `<c r="${ref}"/>`;
    return `<c r="${ref}"${headerRow ? ' s="2"' : ""} t="inlineStr"><is><t xml:space="preserve">${xmlEscape(value)}</t></is></c>`;
  };
  const rowXml = (cells: string[], row: number, headerRow: boolean) =>
    `<row r="${row}">${cells
      .map((v, c) => cellXml(v, c, row, headerRow))
      .join("")}</row>`;
  const widths = table.header.map((h) =>
    h === "Título" ? 55 : Math.max(13, h.length + 4),
  );
  const sheet =
    `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n` +
    `<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">` +
    `<cols>${widths
      .map(
        (w, i) =>
          `<col min="${i + 1}" max="${i + 1}" width="${w}" customWidth="1"/>`,
      )
      .join("")}</cols>` +
    `<sheetData>${rowXml(table.header, 1, true)}${table.rows
      .map((r, i) => rowXml(r, i + 2, false))
      .join("")}</sheetData></worksheet>`;
  const styles =
    `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n` +
    `<styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">` +
    `<numFmts count="1"><numFmt numFmtId="164" formatCode="R$ #,##0.00"/></numFmts>` +
    `<fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts>` +
    `<fills count="1"><fill><patternFill patternType="none"/></fill></fills>` +
    `<borders count="1"><border/></borders>` +
    `<cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs>` +
    `<cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles>` +
    `<cellXfs count="3">` +
    `<xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/>` +
    `<xf numFmtId="164" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/>` +
    `<xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0"/>` +
    `</cellXfs></styleSheet>`;
  const workbook =
    `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n` +
    `<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">` +
    `<sheets><sheet name="Relatório" sheetId="1" r:id="rId1"/></sheets></workbook>`;
  const workbookRels =
    `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n` +
    `<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">` +
    `<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>` +
    `<Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>` +
    `</Relationships>`;
  const rootRels =
    `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n` +
    `<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">` +
    `<Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>` +
    `</Relationships>`;
  const contentTypes =
    `<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n` +
    `<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">` +
    `<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>` +
    `<Default Extension="xml" ContentType="application/xml"/>` +
    `<Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>` +
    `<Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>` +
    `<Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>` +
    `</Types>`;
  const enc = new TextEncoder();
  const zip = zipStored([
    { name: "[Content_Types].xml", data: enc.encode(contentTypes) },
    { name: "_rels/.rels", data: enc.encode(rootRels) },
    { name: "xl/workbook.xml", data: enc.encode(workbook) },
    { name: "xl/_rels/workbook.xml.rels", data: enc.encode(workbookRels) },
    { name: "xl/worksheets/sheet1.xml", data: enc.encode(sheet) },
    { name: "xl/styles.xml", data: enc.encode(styles) },
  ]);
  downloadBlob(new Blob([zip], { type: XLSX_MIME }), filename);
}

// ── A small dependency-free PDF writer ────────────────────────────
// Just enough PDF 1.4 for the reports export: A4 landscape pages of
// Helvetica text runs with correct cross-reference offsets. All
// text is sanitized to Latin-1 (the standard fonts' WinAnsi range),
// so one character is always one byte and the offsets stay exact.
function pdfEscapeText(text: string): string {
  return text
    .replace(/[^\x00-\xff]/g, "?")
    .replace(/\\/g, "\\\\")
    .replace(/\(/g, "\\(")
    .replace(/\)/g, "\\)");
}

function pdfTextOp(
  font: "F1" | "F2",
  size: number,
  x: number,
  y: number,
  text: string,
): string {
  return `BT /${font} ${size} Tf 1 0 0 1 ${x} ${y} Tm (${pdfEscapeText(text)}) Tj ET`;
}

function exportReportPdf(args: {
  title: string;
  subtitle: string;
  header: string[];
  rows: string[][];
  colWidths: number[];
  summary: string;
  filename: string;
}) {
  const PAGE_W = 842;
  const MARGIN = 36;
  const ROWS_TOP = 496;
  const ROW_STEP = 13;
  const ROWS_BOTTOM = 52;
  const rowsPerPage = Math.floor((ROWS_TOP - ROWS_BOTTOM) / ROW_STEP) + 1;
  const colX: number[] = [];
  {
    let x = MARGIN;
    for (const w of args.colWidths) {
      colX.push(x);
      x += w;
    }
  }
  const trunc = (text: string, col: number) => {
    const maxChars = Math.max(
      4,
      Math.floor((args.colWidths[col] ?? 60) / 4.4),
    );
    return text.length > maxChars
      ? text.slice(0, maxChars - 3) + "..."
      : text;
  };
  const chunks: string[][][] = [];
  for (let i = 0; i < args.rows.length; i += rowsPerPage)
    chunks.push(args.rows.slice(i, i + rowsPerPage));
  if (chunks.length === 0) chunks.push([]);
  // The summary rides at the end of the last page when it fits,
  // otherwise it gets a page of its own.
  const lastChunk = chunks[chunks.length - 1]!;
  const summaryOnOwnPage = lastChunk.length > rowsPerPage - 3;
  const pageCount = chunks.length + (summaryOnOwnPage ? 1 : 0);

  const pageContents: string[] = chunks.map((chunk, pageIdx) => {
    const ops: string[] = [];
    ops.push(pdfTextOp("F2", 15, MARGIN, 557, args.title));
    ops.push(pdfTextOp("F1", 9, MARGIN, 541, args.subtitle));
    args.header.forEach((h, col) =>
      ops.push(pdfTextOp("F2", 8.5, colX[col] ?? MARGIN, 514, trunc(h, col))),
    );
    ops.push(
      `0.75 w ${MARGIN} 506 m ${PAGE_W - MARGIN} 506 l S`,
    );
    chunk.forEach((row, r) => {
      const y = ROWS_TOP - r * ROW_STEP;
      row.forEach((value, col) =>
        ops.push(
          pdfTextOp("F1", 8.5, colX[col] ?? MARGIN, y, trunc(value, col)),
        ),
      );
    });
    if (pageIdx === chunks.length - 1 && !summaryOnOwnPage) {
      const y = ROWS_TOP - chunk.length * ROW_STEP - 14;
      ops.push(pdfTextOp("F2", 9.5, MARGIN, y, args.summary));
    }
    ops.push(
      pdfTextOp("F1", 8, MARGIN, 24, `Página ${pageIdx + 1} de ${pageCount}`),
    );
    return ops.join("\n");
  });
  if (summaryOnOwnPage) {
    pageContents.push(
      [
        pdfTextOp("F2", 15, MARGIN, 557, args.title),
        pdfTextOp("F1", 9, MARGIN, 541, args.subtitle),
        pdfTextOp("F2", 9.5, MARGIN, ROWS_TOP, args.summary),
        pdfTextOp(
          "F1",
          8,
          MARGIN,
          24,
          `Página ${pageCount} de ${pageCount}`,
        ),
      ].join("\n"),
    );
  }

  // Assemble the file: object 1 catalog, 2 pages, 3/4 the fonts,
  // then one page + one content object per page.
  const bodies = new Map<number, string>();
  bodies.set(1, "<< /Type /Catalog /Pages 2 0 R >>");
  bodies.set(
    2,
    `<< /Type /Pages /Kids [${pageContents
      .map((_, i) => `${6 + i * 2} 0 R`)
      .join(" ")}] /Count ${pageContents.length} >>`,
  );
  bodies.set(
    3,
    "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
  );
  bodies.set(
    4,
    "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>",
  );
  pageContents.forEach((content, i) => {
    const contentNum = 5 + i * 2;
    const pageNum = 6 + i * 2;
    bodies.set(
      contentNum,
      `<< /Length ${content.length} >>\nstream\n${content}\nendstream`,
    );
    bodies.set(
      pageNum,
      `<< /Type /Page /Parent 2 0 R /MediaBox [0 0 ${PAGE_W} 595] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents ${contentNum} 0 R >>`,
    );
  });
  const nums = [...bodies.keys()].sort((a, b) => a - b);
  let out = "%PDF-1.4\n";
  const offsets = new Map<number, number>();
  for (const num of nums) {
    offsets.set(num, out.length);
    out += `${num} 0 obj\n${bodies.get(num)}\nendobj\n`;
  }
  const xrefAt = out.length;
  const size = (nums[nums.length - 1] ?? 0) + 1;
  out += `xref\n0 ${size}\n0000000000 65535 f \n`;
  for (let n = 1; n < size; n++)
    out += `${String(offsets.get(n) ?? 0).padStart(10, "0")} 00000 n \n`;
  out += `trailer\n<< /Size ${size} /Root 1 0 R >>\nstartxref\n${xrefAt}\n%%EOF`;
  const bytes = new Uint8Array(out.length);
  for (let i = 0; i < out.length; i++) bytes[i] = out.charCodeAt(i) & 0xff;
  downloadBlob(new Blob([bytes], { type: "application/pdf" }), args.filename);
}

export function ReportsPage(props: {
  storeId: string;
  ads: Ad[];
  salesFeePercent: number;
  canEditMargin: boolean;
  pageSize: number;
  onBack: () => void;
  onLogout: () => void;
}) {
  const queryClient = useQueryClient();
  const [report, setReport] = useState<ReportKind>("abertos");
  const [feeInput, setFeeInput] = useState(
    String(props.salesFeePercent).replace(".", ","),
  );
  const [feeSaved, setFeeSaved] = useState(false);
  const [feeError, setFeeError] = useState<string | null>(null);

  const feeMutation = useMutation({
    mutationFn: async (percent: number) =>
      await api.updateSettings({ salesFeePercent: percent }),
    onSuccess: () => {
      setFeeSaved(true);
      queryClient.invalidateQueries({ queryKey: ["settings"] });
    },
    onError: () =>
      setFeeError("Não foi possível salvar a porcentagem. Tente de novo."),
  });

  function saveFee() {
    const value = Number(feeInput.replace(",", "."));
    if (!Number.isFinite(value) || value < 0 || value > 90) {
      setFeeError("Use uma porcentagem entre 0 e 90.");
      return;
    }
    setFeeError(null);
    setFeeSaved(false);
    feeMutation.mutate(value);
  }

  const def = REPORT_DEFS.find((r) => r.key === report) ?? REPORT_DEFS[0]!;
  // The totals cover the WHOLE report — every ad in it — never just
  // the page on screen: the list below is paginated, the numbers are
  // not. (The painel already brought the store's ads, which is where
  // these full-report sums come from.)
  const allRows = props.ads.filter((ad) => def.stages.includes(ad.stage));
  const fee = props.salesFeePercent;
  const priced = allRows.filter((ad) => ad.price != null);
  const totalPrice = priced.reduce((sum, ad) => sum + (ad.price ?? 0), 0);
  const totalFee = totalPrice * (fee / 100);
  const totalGain = totalPrice - totalFee;

  // The list itself is paginated ON THE SERVER with offset + limit
  // (getReportAds), like every paginated list in the system: the
  // front asks for exactly one page — offset = page × page size —
  // in the organizer's order, and renders only it. The page size is
  // the reports list's own setting (10, 20 or 50, in the
  // "Paginações" section of Configurações).
  const [page, setPage] = useState(0);
  const [sort, setSort] = useState<ListSort>("recentes");
  const [exporting, setExporting] = useState<"pdf" | "excel" | null>(null);
  const [exportError, setExportError] = useState<string | null>(null);
  // Scroll anchor of the reports list: the "Ordenar por" row above
  // the rows — this list's right place (see the scroll rules).
  const listTopRef = useRef<HTMLDivElement | null>(null);
  const reportQuery = useQuery({
    queryKey: [
      "report-ads",
      props.storeId,
      report,
      sort,
      page,
      props.pageSize,
    ],
    queryFn: () =>
      api.getReportAds({
        storeId: props.storeId,
        report,
        sort,
        offset: page * props.pageSize,
        limit: props.pageSize,
      }),
    // Keep the previous page's data on screen while the next one
    // loads: without it the total collapsed to 0 mid-flight, the
    // page clamp below read page 0 as the only valid page and the
    // state jumped back to 1 — "vai ao 2 e volta ao 1" on every
    // second Próxima click.
    placeholderData: keepPreviousData,
  });
  const rows = reportQuery.data?.ads ?? [];
  const reportTotal = reportQuery.data?.total ?? 0;
  const reportPages = Math.max(1, Math.ceil(reportTotal / props.pageSize));
  const safePage = Math.min(page, reportPages - 1);
  useEffect(() => {
    // Clamp only against REAL data: while a page fetch is in flight
    // the numbers above still describe the previous page.
    if (!reportQuery.isPlaceholderData && page !== safePage)
      setPage(safePage);
  }, [page, safePage, reportQuery.isPlaceholderData]);

  // Page change under the system-wide scroll rules (see pagerGoesUp):
  // the top pager's Próxima, Anterior, page 1 and forward numbers
  // glide to the top of the list; the bottom pager changes in place,
  // except its numbered "1", which glides up too. An in-place change
  // HOLDS the view (see holdScrollPosition) — the rows swap when the
  // fetch lands, and the hold covers that swap too.
  function goToReportPage(
    target: number,
    via: PagerVia,
    from: "top" | "bottom",
    pagerEl: HTMLElement | null,
  ) {
    const next = Math.max(0, Math.min(reportPages - 1, target));
    if (next === safePage) return;
    if (pagerGoesUp(from, via, next, safePage)) {
      setPage(next);
      scrollToListTop(listTopRef.current);
    } else {
      holdPagerInPlace(pagerEl, listTopRef.current);
      setPage(next);
    }
  }

  function pickReport(key: ReportKind) {
    setReport(key);
    setPage(0);
  }

  // The export takes EVERYTHING: it walks the same offset/limit
  // action in big pages until the whole report is in, in the order
  // on screen — never just the page being viewed.
  async function fetchAllReportAds(): Promise<Ad[]> {
    const all: Ad[] = [];
    let offset = 0;
    for (;;) {
      const res = await api.getReportAds({
        storeId: props.storeId,
        report,
        sort,
        offset,
        limit: 1000,
      });
      all.push(...res.ads);
      offset += res.ads.length;
      if (res.ads.length === 0 || all.length >= res.total) break;
    }
    return all;
  }

  async function exportReport(format: "pdf" | "excel") {
    if (exporting) return;
    setExporting(format);
    setExportError(null);
    try {
      const all = await fetchAllReportAds();
      if (format === "excel") {
        const table = reportExportTable(
          all,
          report,
          fee,
          (v) => String(Math.round(v * 100) / 100),
          true,
        );
        exportReportExcel(table, `relatorio-${report}.xlsx`);
      } else {
        const table = reportExportTable(
          all,
          report,
          fee,
          (v) => formatPrice(v),
          false,
        );
        const sortLabel =
          LIST_SORT_OPTIONS.find((o) => o.key === sort)?.label ?? "";
        const summary =
          report === "vendas"
            ? `Total vendido: ${formatPrice(totalPrice)} · Taxas (${String(fee).replace(".", ",")}%): ${formatPrice(totalFee)} · Ganho real: ${formatPrice(totalGain)}`
            : `${all.length} anúncio(s) · Soma dos preços: ${formatPrice(totalPrice)}`;
        exportReportPdf({
          title: `Relatório — ${def.label}`,
          subtitle: `Gerado em ${new Date().toLocaleDateString("pt-BR")} · ${all.length} anúncio(s) · Ordenado por: ${sortLabel}`,
          header: table.header,
          rows: table.rows,
          colWidths:
            report === "vendas"
              ? [218, 60, 74, 58, 64, 64, 70, 96]
              : [218, 60, 74, 58, 64, 96],
          summary,
          filename: `relatorio-${report}.pdf`,
        });
      }
    } catch {
      setExportError("Não foi possível gerar a exportação. Tente de novo.");
    } finally {
      setExporting(null);
    }
  }

  return (
    <>
      {/* Page top bar — same container and alignment as the other pages. */}
      <div className="bg-[var(--header-bg)] text-[var(--header-text)]">
        <div className="mx-auto w-full max-w-5xl px-4 pt-safe pb-5">
          <div className="mt-4 flex items-center gap-3">
            <button
              type="button"
              onClick={props.onBack}
              aria-label="Voltar à página inicial do painel"
              className="group flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
            >
              <ArrowLeft
                size={16}
                aria-hidden
                className="transition-transform duration-200 group-hover:-translate-x-1"
              />
              Voltar
            </button>
            <div className="min-w-0 flex-1">
              <h1 className="truncate text-lg leading-tight font-extrabold">
                Relatórios
              </h1>
              <p className="truncate text-xs opacity-70">
                Escolha o relatório: abertos, publicados, pausados,
                finalizados ou vendas.
              </p>
            </div>
            <button
              type="button"
              onClick={props.onLogout}
              aria-label="Sair da área do admin"
              className="flex shrink-0 items-center gap-1.5 rounded-full border border-[var(--header-border)] px-3 py-2 text-sm font-bold"
            >
              <LogOut size={16} aria-hidden />
              Sair
            </button>
          </div>
        </div>
      </div>

      <main className="mx-auto w-full max-w-5xl px-4 pt-5 pb-10">
          <div className="flex flex-col gap-4">
            {/* Export FIRST — at the very beginning of the page,
                before the chosen report's description text: the
                export takes the WHOLE report in the order chosen
                below — never just the page being viewed. */}
            <div>
              <div className="flex flex-wrap gap-2">
                <button
                  type="button"
                  onClick={() => exportReport("pdf")}
                  disabled={exporting != null || reportTotal === 0}
                  className="flex items-center gap-1.5 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-3.5 py-2.5 text-sm font-bold disabled:opacity-60"
                >
                  <FileText size={16} aria-hidden />
                  {exporting === "pdf" ? "Gerando…" : "Exportar PDF"}
                </button>
                <button
                  type="button"
                  onClick={() => exportReport("excel")}
                  disabled={exporting != null || reportTotal === 0}
                  className="flex items-center gap-1.5 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-3.5 py-2.5 text-sm font-bold disabled:opacity-60"
                >
                  <FileSpreadsheet size={16} aria-hidden />
                  {exporting === "excel" ? "Gerando…" : "Exportar Excel"}
                </button>
              </div>
              <p className="mt-2 text-xs leading-relaxed text-[var(--dim)]">
                A exportação traz o relatório inteiro ({reportTotal}{" "}
                anúncio(s)), na ordem escolhida — não só a página que está
                na tela.
              </p>
              {exportError ? (
                <p className="mt-1.5 text-sm text-[var(--danger)]" role="alert">
                  {exportError}
                </p>
              ) : null}
            </div>

            {/* The chosen report's description — ONE line only,
                the full text stays available as the tooltip. */}
            <p className="truncate text-sm text-[var(--dim)]" title={def.hint}>
              {def.hint}
            </p>

            {report === "vendas" ? (
              <>
                {/* The configurable sale fee behind the real gain. */}
                <section
                  className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4"
                  aria-label="Configurar a porcentagem de taxa de venda"
                >
                  <h2 className="flex items-center gap-2 text-base font-extrabold">
                    <CircleDollarSign size={18} aria-hidden />
                    Taxa de venda (margem)
                  </h2>
                  <p className="mt-1 text-sm leading-relaxed text-[var(--dim)]">
                    A porcentagem descontada de cada venda (a taxa do
                    Mercado Livre / Mercado Pago) para chegar no ganho real.
                    {props.canEditMargin
                      ? " Você pode alterar — a mudança vale para todo o relatório."
                      : " Só quem tem a liberação de margem pode alterar."}
                  </p>
                  <div className="mt-3 flex items-end gap-2">
                    <div className="w-36">
                      <label
                        htmlFor="sales-fee-percent"
                        className="block text-xs font-bold tracking-wide uppercase text-[var(--dim)]"
                      >
                        Taxa (%)
                      </label>
                      <input
                        id="sales-fee-percent"
                        aria-label="Taxa de venda em porcentagem"
                        {...FIELDS.updateSettings.salesFeePercent}
                        value={feeInput}
                        onChange={(e) => {
                          setFeeInput(e.target.value);
                          setFeeSaved(false);
                        }}
                        disabled={!props.canEditMargin || feeMutation.isPending}
                        inputMode="decimal"
                        className="mt-1 w-full rounded-lg border border-[var(--border)] bg-[var(--surface)] px-3 py-2.5 text-sm disabled:opacity-60"
                      />
                    </div>
                    {props.canEditMargin ? (
                      <button
                        type="button"
                        onClick={saveFee}
                        disabled={feeMutation.isPending}
                        className="rounded-[var(--radius)] bg-[var(--accent)] px-4 py-2.5 font-bold text-[var(--accent-ink)] disabled:opacity-60"
                      >
                        {feeMutation.isPending ? "Salvando…" : "Salvar"}
                      </button>
                    ) : null}
                    {feeSaved ? (
                      <p className="pb-2.5 text-sm font-semibold text-[var(--success)] ">
                        Porcentagem salva.
                      </p>
                    ) : null}
                  </div>
                  {feeError ? (
                    <p className="mt-1.5 text-sm text-[var(--danger)]">{feeError}</p>
                  ) : null}
                </section>

                {/* Sales totals: sold, fees and the real gain. */}
                <section
                  className="grid grid-cols-1 gap-3 sm:grid-cols-3"
                  aria-label="Totais do relatório de vendas"
                >
                  <div className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
                    <p className="text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
                      Total vendido
                    </p>
                    <p className="mt-1 text-2xl font-extrabold">
                      {formatPrice(totalPrice)}
                    </p>
                    <p className="mt-0.5 text-xs text-[var(--dim)]">
                      {priced.length} venda(s) com preço
                    </p>
                  </div>
                  <div className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
                    <p className="text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
                      Taxas ({String(fee).replace(".", ",")}%)
                    </p>
                    <p className="mt-1 text-2xl font-extrabold">
                      {formatPrice(totalFee)}
                    </p>
                    <p className="mt-0.5 text-xs text-[var(--dim)]">
                      Descontado de cada venda
                    </p>
                  </div>
                  <div className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
                    <p className="text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
                      Ganho real
                    </p>
                    <p className="mt-1 text-2xl font-extrabold text-[var(--success)] ">
                      {formatPrice(totalGain)}
                    </p>
                    <p className="mt-0.5 text-xs text-[var(--dim)]">
                      Vendido menos as taxas
                    </p>
                  </div>
                </section>
                <p className="text-xs leading-relaxed text-[var(--dim)]">
                  Neste painel, todo anúncio na etapa Finalizado conta
                  como venda concluída neste relatório.
                </p>
              </>
            ) : (
              <section
                className="grid grid-cols-2 gap-3"
                aria-label="Totais do relatório"
              >
                <div className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
                  <p className="text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
                    Anúncios
                  </p>
                  <p className="mt-1 text-2xl font-extrabold">{allRows.length}</p>
                </div>
                <div className="rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] p-4">
                  <p className="text-xs font-bold tracking-wide uppercase text-[var(--dim)]">
                    Soma dos preços
                  </p>
                  <p className="mt-1 text-2xl font-extrabold">
                    {formatPrice(totalPrice)}
                  </p>
                </div>
              </section>
            )}

            {/* The TWO filters on ONE line, where the organizer
                used to sit alone: the report picker (ComboSelect)
                on the LEFT and the "Ordenar por" organizer
                (SortSelect) on the RIGHT — the same left/right
                pairing as the Painel's filter row. The order is
                applied by the server before the page cut, and the
                export (up at the top of the page) follows it. This
                row is also the list's RIGHT PLACE (see the scroll
                rules above): a page change that goes up lands
                here, at the filters — not at the rows below it,
                and never at the top of the screen. */}
            <div
              ref={listTopRef}
              className="flex items-start justify-between gap-2"
            >
              <ComboSelect
                caption="Relatório"
                captionIcon={<ClipboardList size={13} aria-hidden />}
                ariaLabel="Escolher relatório"
                value={report}
                onChange={(v) => pickReport(v as ReportKind)}
                options={REPORT_DEFS.map((r) => ({
                  value: r.key,
                  label: `${r.label} (${props.ads.filter((ad) => r.stages.includes(ad.stage)).length})`,
                }))}
              />
              <SortSelect
                value={sort}
                onChange={(next) => {
                  setSort(next);
                  setPage(0);
                }}
                ariaLabel="Ordenar o relatório"
              />
            </div>

            {/* The report rows: ONE page of the report, paginated
                with the reports list's own page size (10, 20 or 50)
                and the shared pager, above and below the list. */}
            <div className="flex flex-col gap-3">
              {reportQuery.isPending ? (
                <PagerPlaceholder />
              ) : (
                <ListPager
                  page={safePage}
                  pages={reportPages}
                  total={reportTotal}
                  perPage={props.pageSize}
                  itemLabel="anúncios"
                  ariaLabel="Paginação dos relatórios"
                  onGoTo={(p, via, el) => goToReportPage(p, via, "top", el)}
                />
              )}
              {reportQuery.isPending ? (
                <>
                  <SkeletonRows count={props.pageSize} />
                  <AguardePopup />
                </>
              ) : rows.length === 0 ? (
                <p className="rounded-[var(--radius)] border border-dashed border-[var(--border)] px-4 py-8 text-center text-sm text-[var(--dim)]">
                  Nenhum anúncio neste relatório por enquanto.
                </p>
              ) : (
                <ul className="no-scroll-anchor flex flex-col gap-2">
                  {rows.map((ad, i) => {
                  const meta = stageMeta(ad.stage);
                  const StageIcon = meta.icon;
                  const feeValue =
                    ad.price != null ? ad.price * (fee / 100) : null;
                  const gainValue =
                    ad.price != null && feeValue != null
                      ? ad.price - feeValue
                      : null;
                  return (
                    <li
                      key={ad.id}
                      style={
                        {
                          "--enter-delay": `${Math.min(i, 9) * 40}ms`,
                        } as CSSProperties
                      }
                      className="pager-card-enter flex items-center gap-3 rounded-[var(--radius)] border border-[var(--border)] bg-[var(--surface)] px-3 py-2.5"
                    >
                      {photoSrc(ad.photo_key) ? (
                        <img
                          src={photoSrc(ad.photo_key)!}
                          alt=""
                          className="h-12 w-12 shrink-0 rounded-lg object-cover"
                        />
                      ) : (
                        <span className="flex h-12 w-12 shrink-0 items-center justify-center rounded-lg bg-[var(--bg)] text-[var(--dim)]">
                          <ImageOff size={18} aria-hidden />
                        </span>
                      )}
                      <div className="min-w-0 flex-1">
                        <p className="truncate text-sm font-bold">{ad.title}</p>
                        <p className="mt-0.5 flex flex-wrap items-center gap-x-2 gap-y-0.5 text-xs text-[var(--dim)]">
                          <span
                            className={`inline-flex items-center gap-1 rounded-full px-2 py-0.5 font-bold ${meta.badgeClass}`}
                          >
                            <StageIcon size={11} aria-hidden />
                            {meta.label}
                          </span>
                          {ad.ml_id ? <span>ML {ad.ml_id}</span> : null}
                          <span>
                            atualizado em {formatUpdated(ad.updated_at)}
                          </span>
                        </p>
                      </div>
                      <div className="shrink-0 text-right">
                        <p className="text-sm font-extrabold">
                          {ad.price != null ? formatPrice(ad.price) : "sem preço"}
                        </p>
                        {report === "vendas" && gainValue != null ? (
                          <p className="mt-0.5 text-xs text-[var(--dim)]">
                            taxa {formatPrice(feeValue)} · ganho{" "}
                            <span className="font-bold text-[var(--success)] ">
                              {formatPrice(gainValue)}
                            </span>
                          </p>
                        ) : null}
                      </div>
                    </li>
                  );
                  })}
                </ul>
              )}
              {reportQuery.isPending ? (
                <PagerPlaceholder />
              ) : (
                <ListPager
                  page={safePage}
                  pages={reportPages}
                  total={reportTotal}
                  perPage={props.pageSize}
                  itemLabel="anúncios"
                  ariaLabel="Paginação dos relatórios"
                  onGoTo={(p, via, el) => goToReportPage(p, via, "bottom", el)}
                />
              )}
            </div>
          </div>
      </main>
      <ScreenTutorial storeId={props.storeId} tutorial="relatorios" />
    </>
  );
}
