import ExcelJS from "exceljs";
import * as XLSX from "xlsx";
import { Equipment, Location } from "./types";

export interface RawEquipmentRow {
  rowId: string;
  rowIndex: number;
  codigo: string;
  nombre: string;
  claseActivo: string;
  categoria: string;
  marca: string;
  modelo: string;
  serie: string;
  sede: string;
  ubicacionNombre: string;
  ubicacionId: string;
  estado: string;
  criticidad: string;
  fechaAdquisicion: string;
  proximoMantenimiento: string;
}

export interface ValidationIssue {
  type: "error" | "warning";
  field: keyof RawEquipmentRow | "general";
  message: string;
}

export interface ValidatedEquipmentRow extends RawEquipmentRow {
  status: "valid" | "warning" | "error";
  issues: ValidationIssue[];
}

export interface ValidationSummary {
  total: number;
  valid: number;
  warnings: number;
  errors: number;
  canImport: boolean;
}

// -------------------------------------------------------------
// 1. GENERACIÓN DE PLANTILLA EXCEL ELEGANTE Y PROFESIONAL (.xlsx)
// -------------------------------------------------------------
export async function downloadInventoryTemplate(options: {
  categorias: string[];
  locations: Location[];
  clasesActivo?: { valor: string; prefijo: string }[];
  allowedSedes?: string[];
  isGlobal?: boolean;
}) {
  const { categorias, locations, clasesActivo, allowedSedes = [], isGlobal = true } = options;

  // Filtrar sedes y ubicaciones autorizadas
  const filteredLocs = locations.filter((l) => {
    if (!l.activo) return false;
    if (isGlobal) return true;
    const sNorm = (l.sede || "").trim().toLowerCase();
    return allowedSedes.some((as) => as.trim().toLowerCase() === sNorm);
  });

  const availableSedes = Array.from(new Set(filteredLocs.map((l) => l.sede || "Sede Principal")));
  const defaultSede = availableSedes[0] || "Sede Principal";
  const defaultLoc = filteredLocs.find((l) => (l.sede || "Sede Principal") === defaultSede)?.nombre || "Emergencia";

  const catList = categorias.length > 0 ? categorias : [
    "Diagnóstico por imagen",
    "Monitoreo",
    "Soporte vital",
    "Laboratorio",
    "Quirófano",
    "Terapia",
    "Mobiliario Clínico",
    "Tecnológico / TI",
  ];

  const clasesList = clasesActivo && clasesActivo.length > 0 ? clasesActivo.map((c) => c.valor) : [
    "Equipo Biomédico",
    "Equipo Tecnológico / TI",
    "Mobiliario",
    "Instrumental",
  ];

  const estadosList = ["Operativo", "En mantenimiento", "Inoperativo", "Fuera de servicio"];
  const criticidadList = ["Alta", "Media", "Baja"];

  const workbook = new ExcelJS.Workbook();
  workbook.creator = "CREO+ BioAsset";
  workbook.lastModifiedBy = "CREO+ BioAsset System";
  workbook.created = new Date();
  workbook.modified = new Date();

  // Estilos reutilizables
  const thinBorder: Partial<ExcelJS.Borders> = {
    top: { style: "thin", color: { argb: "FFCBD5E1" } },
    left: { style: "thin", color: { argb: "FFCBD5E1" } },
    bottom: { style: "thin", color: { argb: "FFCBD5E1" } },
    right: { style: "thin", color: { argb: "FFCBD5E1" } },
  };

  const headerBorder: Partial<ExcelJS.Borders> = {
    top: { style: "medium", color: { argb: "FF0F172A" } },
    left: { style: "thin", color: { argb: "FF475569" } },
    bottom: { style: "medium", color: { argb: "FFF59E0B" } }, // Borde inferior ámbar
    right: { style: "thin", color: { argb: "FF475569" } },
  };

  // =============================================================
  // HOJA 1: Equipos_Plantilla
  // =============================================================
  const ws1 = workbook.addWorksheet("Equipos_Plantilla", {
    views: [{ showGridLines: true }],
  });

  // Configurar anchos de columna
  ws1.columns = [
    { key: "codigo", width: 26 },
    { key: "nombre", width: 36 },
    { key: "clase", width: 24 },
    { key: "categoria", width: 28 },
    { key: "marca", width: 20 },
    { key: "modelo", width: 20 },
    { key: "serie", width: 22 },
    { key: "sede", width: 22 },
    { key: "ubicacion", width: 28 },
    { key: "estado", width: 18 },
    { key: "criticidad", width: 16 },
    { key: "fechaAdq", width: 24 },
    { key: "proxMant", width: 24 },
  ];

  // FILA 1: Banner Principal Corporativo
  ws1.mergeCells("A1:M1");
  const bannerCell = ws1.getCell("A1");
  bannerCell.value = "🏥  CREO+ BIOASSET  •  PLANTILLA OFICIAL DE CARGA MASIVA DE INVENTARIO";
  bannerCell.font = { name: "Segoe UI", size: 13, bold: true, color: { argb: "FFFFFFFF" } };
  bannerCell.alignment = { vertical: "middle", horizontal: "center" };
  bannerCell.fill = {
    type: "pattern",
    pattern: "solid",
    fgColor: { argb: "FF0F172A" }, // Azul Oscuro / Slate
  };
  ws1.getRow(1).height = 36;

  // FILA 2: Barra de Guía e Instrucciones
  ws1.mergeCells("A2:M2");
  const infoCell = ws1.getCell("A2");
  infoCell.value =
    "💡 Complete los campos obligatorios marcados con (*). Consulte la hoja 'Catalogos_Guia' para ver las categorías, sedes y estados exactos del sistema.";
  infoCell.font = { name: "Segoe UI", size: 9.5, italic: true, color: { argb: "FF334155" } };
  infoCell.alignment = { vertical: "middle", horizontal: "center" };
  infoCell.fill = {
    type: "pattern",
    pattern: "solid",
    fgColor: { argb: "FFF1F5F9" }, // Gris Suave
  };
  ws1.getRow(2).height = 22;

  // FILA 3: Espaciador
  ws1.getRow(3).height = 8;

  // FILA 4: Encabezados de Columna
  const headers = [
    "Codigo Patrimonial (*)",
    "Nombre del Equipo (*)",
    "Clase de Activo",
    "Categoria (*)",
    "Marca",
    "Modelo",
    "Numero de Serie",
    "Sede (*)",
    "Ubicacion / Servicio (*)",
    "Estado (*)",
    "Criticidad",
    "Fecha Adquisicion (YYYY-MM-DD)",
    "Proximo Mantenimiento (YYYY-MM-DD)",
  ];

  const headerRow = ws1.getRow(4);
  headerRow.height = 30;
  headers.forEach((h, idx) => {
    const colNumber = idx + 1;
    const cell = headerRow.getCell(colNumber);
    cell.value = h;
    const isRequired = h.includes("(*)");

    cell.font = {
      name: "Segoe UI",
      size: 10,
      bold: true,
      color: { argb: isRequired ? "FFFFFFFF" : "FFE2E8F0" },
    };
    cell.alignment = { vertical: "middle", horizontal: "center", wrapText: true };
    cell.fill = {
      type: "pattern",
      pattern: "solid",
      fgColor: { argb: isRequired ? "FF1E293B" : "FF334155" },
    };
    cell.border = headerBorder;
  });

  // FILAS 5 y 6: Datos de Ejemplo Realistas
  const todayStr = new Date().toISOString().slice(0, 10);
  const nextMantStr = new Date(Date.now() + 180 * 86400000).toISOString().slice(0, 10);

  const sampleRows = [
    [
      "BM-901",
      "Monitor Multiparámetro",
      "Equipo Biomédico",
      catList.find((c) => c.toLowerCase().includes("monit")) || catList[0],
      "Mindray",
      "uMEC12",
      "SN-MDR9012",
      defaultSede,
      defaultLoc,
      "Operativo",
      "Alta",
      todayStr,
      nextMantStr,
    ],
    [
      "BM-902",
      "Electrocardiógrafo 12 Canales",
      "Equipo Biomédico",
      catList.find((c) => c.toLowerCase().includes("diag")) || catList[0],
      "GE Healthcare",
      "MAC 2000",
      "SN-GEH5421",
      defaultSede,
      filteredLocs[1]?.nombre || defaultLoc,
      "Operativo",
      "Media",
      todayStr,
      nextMantStr,
    ],
  ];

  sampleRows.forEach((rowValues, sIdx) => {
    const rowNum = 5 + sIdx;
    const row = ws1.getRow(rowNum);
    row.height = 22;
    rowValues.forEach((val, cIdx) => {
      const cell = row.getCell(cIdx + 1);
      cell.value = val;
      cell.font = { name: "Segoe UI", size: 9.5, italic: true, color: { argb: "FF475569" } };
      cell.alignment = {
        vertical: "middle",
        horizontal: cIdx === 0 || cIdx === 6 || cIdx === 11 || cIdx === 12 ? "center" : "left",
      };
      cell.fill = {
        type: "pattern",
        pattern: "solid",
        fgColor: { argb: "FFF8FAFC" }, // Fondo sutil para distinguir ejemplos
      };
      cell.border = thinBorder;
    });
  });

  // FILAS 7 a 30: Filas en blanco pre-estilizadas para que el usuario empiece a escribir
  for (let r = 7; r <= 30; r++) {
    const row = ws1.getRow(r);
    row.height = 22;
    for (let c = 1; c <= 13; c++) {
      const cell = row.getCell(c);
      cell.font = { name: "Segoe UI", size: 10, color: { argb: "FF0F172A" } };
      cell.alignment = {
        vertical: "middle",
        horizontal: c === 1 || c === 7 || c === 10 || c === 11 || c === 12 || c === 13 ? "center" : "left",
      };
      cell.border = thinBorder;

      // Validación desplegable nativa de Excel en columnas estándar
      if (c === 3) {
        // Clase de Activo
        cell.dataValidation = {
          type: "list",
          allowBlank: true,
          formulae: [`"${clasesList.join(",")}"`],
        };
      } else if (c === 10) {
        // Estado
        cell.dataValidation = {
          type: "list",
          allowBlank: false,
          formulae: [`"${estadosList.join(",")}"`],
        };
      } else if (c === 11) {
        // Criticidad
        cell.dataValidation = {
          type: "list",
          allowBlank: true,
          formulae: [`"${criticidadList.join(",")}"`],
        };
      }
    }
  }

  // =============================================================
  // HOJA 2: Catalogos_Guia (Tarjetas visuales organizadas)
  // =============================================================
  const ws2 = workbook.addWorksheet("Catalogos_Guia", {
    views: [{ showGridLines: true }],
  });

  ws2.columns = [
    { key: "colA", width: 32 }, // Categorías
    { key: "colB", width: 4 },  // Separador
    { key: "colC", width: 22 }, // Sede
    { key: "colD", width: 28 }, // Ubicación
    { key: "colE", width: 4 },  // Separador
    { key: "colF", width: 24 }, // Clase
    { key: "colG", width: 4 },  // Separador
    { key: "colH", width: 20 }, // Estado
    { key: "colI", width: 14 }, // Criticidad
    { key: "colJ", width: 4 },  // Separador
    { key: "colK", width: 55 }, // Consejos
  ];

  // FILA 1: Banner Principal Guía
  ws2.mergeCells("A1:K1");
  const guideBanner = ws2.getCell("A1");
  guideBanner.value = "📋  CATÁLOGOS OFICIALES DEL SISTEMA Y REGLAS DE IMPORTACIÓN";
  guideBanner.font = { name: "Segoe UI", size: 13, bold: true, color: { argb: "FFFFFFFF" } };
  guideBanner.alignment = { vertical: "middle", horizontal: "center" };
  guideBanner.fill = {
    type: "pattern",
    pattern: "solid",
    fgColor: { argb: "FF0F172A" },
  };
  ws2.getRow(1).height = 36;

  // FILA 2: Sub-banner
  ws2.mergeCells("A2:K2");
  const guideSub = ws2.getCell("A2");
  guideSub.value =
    "Estos catálogos reflejan en tiempo real las categorías, sedes y parámetros actualmente activos en la plataforma CREO+ BioAsset.";
  guideSub.font = { name: "Segoe UI", size: 9.5, italic: true, color: { argb: "FF64748B" } };
  guideSub.alignment = { vertical: "middle", horizontal: "center" };
  guideSub.fill = {
    type: "pattern",
    pattern: "solid",
    fgColor: { argb: "FFF8FAFC" },
  };
  ws2.getRow(2).height = 22;

  // FILA 3: Espaciador
  ws2.getRow(3).height = 8;

  // FILA 4: Encabezados de Tarjetas de Catálogo con Colores Temáticos
  const cardHeaders = [
    { col: "A", text: "🏷️ CATEGORÍAS REGISTRADAS", color: "FF0284C7" }, // Sky Blue
    { col: "C", text: "SEDE", color: "FF059669" }, // Emerald
    { col: "D", text: "UBICACIÓN / SERVICIO", color: "FF059669" }, // Emerald
    { col: "F", text: "📦 CLASE DE ACTIVO", color: "FF7C3AED" }, // Purple
    { col: "H", text: "ESTADO", color: "FFD97706" }, // Amber
    { col: "I", text: "CRITICIDAD", color: "FFD97706" }, // Amber
    { col: "K", text: "📌 REGLAS Y RECOMENDACIONES", color: "FF1E293B" }, // Slate
  ];

  const guideHeaderRow = ws2.getRow(4);
  guideHeaderRow.height = 28;
  cardHeaders.forEach((ch) => {
    const cell = ws2.getCell(`${ch.col}4`);
    cell.value = ch.text;
    cell.font = { name: "Segoe UI", size: 9.5, bold: true, color: { argb: "FFFFFFFF" } };
    cell.alignment = { vertical: "middle", horizontal: "center" };
    cell.fill = {
      type: "pattern",
      pattern: "solid",
      fgColor: { argb: ch.color },
    };
    cell.border = thinBorder;
  });

  const tips = [
    "1. Las columnas con asterisco (*) son de llenado obligatorio.",
    "2. 'Codigo Patrimonial' debe ser único en toda la red hospitalaria.",
    "3. 'Numero de Serie' es opcional, pero si se ingresa no debe repetirse.",
    "4. Formato de fechas recomendado: YYYY-MM-DD (ejemplo: 2026-06-30).",
    "5. Si 'Fecha Adquisicion' se deja vacía, se asignará la fecha del día.",
    "6. Si 'Proximo Mantenimiento' se deja vacío, se programará a 6 meses.",
    "7. Al cargar el archivo podrás editar cualquier dato antes de guardar.",
  ];

  const maxRowsGuide = Math.max(
    catList.length,
    filteredLocs.length,
    clasesList.length,
    estadosList.length,
    criticidadList.length,
    tips.length
  );

  for (let i = 0; i < maxRowsGuide; i++) {
    const rowNum = 5 + i;
    const row = ws2.getRow(rowNum);
    row.height = 20;
    const isEven = i % 2 === 0;
    const rowBgColor = isEven ? "FFFFFFFF" : "FFF8FAFC";

    // Categorías (Col A)
    const catVal = catList[i] || "";
    if (catVal) {
      const c = row.getCell("A");
      c.value = catVal;
      c.font = { name: "Segoe UI", size: 9.5, color: { argb: "FF0F172A" } };
      c.alignment = { vertical: "middle", horizontal: "left" };
      c.fill = { type: "pattern", pattern: "solid", fgColor: { argb: rowBgColor } };
      c.border = thinBorder;
    }

    // Sedes y Ubicaciones (Col C y D)
    const loc = filteredLocs[i];
    if (loc) {
      const cSede = row.getCell("C");
      cSede.value = loc.sede || "Sede Principal";
      cSede.font = { name: "Segoe UI", size: 9.5, color: { argb: "FF0F172A" } };
      cSede.alignment = { vertical: "middle", horizontal: "left" };
      cSede.fill = { type: "pattern", pattern: "solid", fgColor: { argb: rowBgColor } };
      cSede.border = thinBorder;

      const cUbi = row.getCell("D");
      cUbi.value = loc.nombre || "";
      cUbi.font = { name: "Segoe UI", size: 9.5, color: { argb: "FF0F172A" } };
      cUbi.alignment = { vertical: "middle", horizontal: "left" };
      cUbi.fill = { type: "pattern", pattern: "solid", fgColor: { argb: rowBgColor } };
      cUbi.border = thinBorder;
    }

    // Clase de Activo (Col F)
    const claseVal = clasesList[i] || "";
    if (claseVal) {
      const c = row.getCell("F");
      c.value = claseVal;
      c.font = { name: "Segoe UI", size: 9.5, color: { argb: "FF0F172A" } };
      c.alignment = { vertical: "middle", horizontal: "left" };
      c.fill = { type: "pattern", pattern: "solid", fgColor: { argb: rowBgColor } };
      c.border = thinBorder;
    }

    // Estados (Col H)
    const estVal = estadosList[i] || "";
    if (estVal) {
      const c = row.getCell("H");
      c.value = estVal;
      c.font = { name: "Segoe UI", size: 9.5, color: { argb: "FF0F172A" } };
      c.alignment = { vertical: "middle", horizontal: "center" };
      c.fill = { type: "pattern", pattern: "solid", fgColor: { argb: rowBgColor } };
      c.border = thinBorder;
    }

    // Criticidad (Col I)
    const critVal = criticidadList[i] || "";
    if (critVal) {
      const c = row.getCell("I");
      c.value = critVal;
      c.font = { name: "Segoe UI", size: 9.5, color: { argb: "FF0F172A" } };
      c.alignment = { vertical: "middle", horizontal: "center" };
      c.fill = { type: "pattern", pattern: "solid", fgColor: { argb: rowBgColor } };
      c.border = thinBorder;
    }

    // Tips (Col K)
    const tipVal = tips[i] || "";
    if (tipVal) {
      const c = row.getCell("K");
      c.value = tipVal;
      c.font = { name: "Segoe UI", size: 9, color: { argb: "FF334155" } };
      c.alignment = { vertical: "middle", horizontal: "left" };
      c.fill = { type: "pattern", pattern: "solid", fgColor: { argb: rowBgColor } };
      c.border = thinBorder;
    }
  }

  // Descargar el archivo en el navegador
  const buffer = await workbook.xlsx.writeBuffer();
  const blob = new Blob([buffer], {
    type: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
  });
  const url = URL.createObjectURL(blob);
  const a = document.createElement("a");
  a.href = url;
  a.download = `Plantilla_Carga_Inventario_${todayStr}.xlsx`;
  document.body.appendChild(a);
  a.click();
  document.body.removeChild(a);
  URL.revokeObjectURL(url);
}

// -------------------------------------------------------------
// 2. PARSEO DE ARCHIVO EXCEL (.xlsx, .xls, .csv)
// -------------------------------------------------------------
export async function parseInventoryExcel(file: File): Promise<RawEquipmentRow[]> {
  const buffer = await file.arrayBuffer();
  const wb = XLSX.read(buffer, { type: "array", cellDates: true });

  // Buscar hoja adecuada (Equipos_Plantilla, Equipos, Activos o primera hoja)
  const targetSheetName =
    wb.SheetNames.find((name) => /equipos|activos|inventario|plantilla/i.test(name)) ||
    wb.SheetNames[0];

  const ws = wb.Sheets[targetSheetName];
  if (!ws) return [];

  // Convertir a matriz 2D con fechas en formato YYYY-MM-DD
  const rawRows: any[][] = XLSX.utils.sheet_to_json(ws, {
    header: 1,
    raw: false,
    dateNF: "yyyy-mm-dd",
    defval: "",
  });

  if (rawRows.length < 2) return [];

  // Localizar la fila del encabezado (primera fila que contenga 'codigo' o 'nombre')
  let headerRowIndex = -1;
  for (let i = 0; i < Math.min(rawRows.length, 12); i++) {
    const rowStr = rawRows[i].map((c) => String(c || "").toLowerCase()).join(" ");
    if (
      (rowStr.includes("codigo") || rowStr.includes("código") || rowStr.includes("patrimonial")) &&
      (rowStr.includes("nombre") || rowStr.includes("equipo"))
    ) {
      headerRowIndex = i;
      break;
    }
  }

  // Si no se detectó por combinación, tomar la fila 0
  if (headerRowIndex === -1) headerRowIndex = 0;

  const headerRow = rawRows[headerRowIndex].map((h) => String(h || "").trim());

  // Mapear índices de columnas de manera tolerante a variaciones tipográficas
  const colMap: Record<string, number> = {};
  headerRow.forEach((colName, idx) => {
    const norm = colName
      .toLowerCase()
      .normalize("NFD")
      .replace(/[\u0300-\u036f]/g, "");

    if (norm.includes("codigo") || norm.includes("patrimonial") || norm === "cod") {
      if (colMap.codigo === undefined) colMap.codigo = idx;
    } else if (norm.includes("nombre") || norm.includes("equipo") || norm.includes("denominacion")) {
      if (colMap.nombre === undefined) colMap.nombre = idx;
    } else if (norm.includes("clase") || norm.includes("tipo activo")) {
      if (colMap.claseActivo === undefined) colMap.claseActivo = idx;
    } else if (norm.includes("categoria") || norm === "cat") {
      if (colMap.categoria === undefined) colMap.categoria = idx;
    } else if (norm.includes("marca") || norm.includes("fabricante")) {
      if (colMap.marca === undefined) colMap.marca = idx;
    } else if (norm.includes("modelo") || norm === "mod") {
      if (colMap.modelo === undefined) colMap.modelo = idx;
    } else if (norm.includes("serie") || norm.includes("serial") || norm.includes("nro serie") || norm.includes("no serie")) {
      if (colMap.serie === undefined) colMap.serie = idx;
    } else if (norm.includes("sede")) {
      if (colMap.sede === undefined) colMap.sede = idx;
    } else if (norm.includes("ubicacion") || norm.includes("servicio") || norm.includes("area") || norm.includes("ambiente")) {
      if (colMap.ubicacionNombre === undefined) colMap.ubicacionNombre = idx;
    } else if (norm.includes("estado") || norm.includes("status")) {
      if (colMap.estado === undefined) colMap.estado = idx;
    } else if (norm.includes("criticidad") || norm.includes("riesgo")) {
      if (colMap.criticidad === undefined) colMap.criticidad = idx;
    } else if (norm.includes("adquisicion") || norm.includes("compra")) {
      if (colMap.fechaAdquisicion === undefined) colMap.fechaAdquisicion = idx;
    } else if (norm.includes("mantenimiento") || norm.includes("mant")) {
      if (colMap.proximoMantenimiento === undefined) colMap.proximoMantenimiento = idx;
    }
  });

  const getCell = (row: any[], field: string) => {
    const idx = colMap[field];
    if (idx === undefined || idx < 0 || idx >= row.length) return "";
    return String(row[idx] ?? "").trim();
  };

  const normalizeDate = (val: string, fallbackMonthsAhead: number = 0) => {
    if (!val) {
      const d = new Date();
      if (fallbackMonthsAhead > 0) d.setMonth(d.getMonth() + fallbackMonthsAhead);
      return d.toISOString().slice(0, 10);
    }
    // Si viene DD/MM/YYYY o DD-MM-YYYY
    const dmy = val.match(/^(\d{1,2})[/-](\d{1,2})[/-](\d{4})$/);
    if (dmy) {
      const [_, dd, mm, yyyy] = dmy;
      return `${yyyy}-${mm.padStart(2, "0")}-${dd.padStart(2, "0")}`;
    }
    // Si viene YYYY-MM-DD
    const ymd = val.match(/^(\d{4})[/-](\d{1,2})[/-](\d{1,2})/);
    if (ymd) {
      const [_, yyyy, mm, dd] = ymd;
      return `${yyyy}-${mm.padStart(2, "0")}-${dd.padStart(2, "0")}`;
    }
    return val;
  };

  const parsedList: RawEquipmentRow[] = [];

  for (let r = headerRowIndex + 1; r < rawRows.length; r++) {
    const row = rawRows[r];
    if (!row || row.every((c) => !String(c || "").trim())) continue;

    const codigo = getCell(row, "codigo");
    const nombre = getCell(row, "nombre");

    // Si ambos código y nombre están vacíos, probablemente es una fila vacía
    if (!codigo && !nombre) continue;

    const fechaAdq = normalizeDate(getCell(row, "fechaAdquisicion"), 0);
    const proxMant = normalizeDate(getCell(row, "proximoMantenimiento"), 6);

    parsedList.push({
      rowId: `row-${r}-${Date.now()}-${Math.random().toString(36).substring(2, 7)}`,
      rowIndex: r + 1,
      codigo,
      nombre,
      claseActivo: getCell(row, "claseActivo") || "Equipo Biomédico",
      categoria: getCell(row, "categoria"),
      marca: getCell(row, "marca"),
      modelo: getCell(row, "modelo"),
      serie: getCell(row, "serie"),
      sede: getCell(row, "sede"),
      ubicacionNombre: getCell(row, "ubicacionNombre"),
      ubicacionId: "",
      estado: getCell(row, "estado") || "Operativo",
      criticidad: getCell(row, "criticidad") || "Media",
      fechaAdquisicion: fechaAdq,
      proximoMantenimiento: proxMant,
    });
  }

  return parsedList;
}

// -------------------------------------------------------------
// 3. COMPROBACIÓN EXHAUSTIVA DE ERRORES LÓGICOS
// -------------------------------------------------------------
export function validateInventoryRows(
  rows: RawEquipmentRow[],
  options: {
    existingEquipment: Equipment[];
    locations: Location[];
    categorias: string[];
    allowedSedes?: string[];
    isGlobal?: boolean;
  }
): { validatedRows: ValidatedEquipmentRow[]; summary: ValidationSummary } {
  const { existingEquipment, locations, categorias, allowedSedes = [], isGlobal = true } = options;

  const existingCodigosMap = new Map<string, Equipment>();
  const existingSeriesMap = new Map<string, Equipment>();

  existingEquipment.forEach((eq) => {
    if (eq.codigo) existingCodigosMap.set(eq.codigo.trim().toLowerCase(), eq);
    if (eq.serie && eq.serie.trim()) existingSeriesMap.set(eq.serie.trim().toLowerCase(), eq);
  });

  const batchCodigoCounts = new Map<string, number>();
  const batchSerieCounts = new Map<string, number>();

  rows.forEach((r) => {
    const cNorm = r.codigo.trim().toLowerCase();
    if (cNorm) batchCodigoCounts.set(cNorm, (batchCodigoCounts.get(cNorm) || 0) + 1);

    const sNorm = r.serie.trim().toLowerCase();
    if (sNorm) batchSerieCounts.set(sNorm, (batchSerieCounts.get(sNorm) || 0) + 1);
  });

  const systemSedes = Array.from(new Set(locations.map((l) => (l.sede || "Sede Principal").trim())));
  const normalizedSystemSedes = new Map<string, string>();
  systemSedes.forEach((s) => normalizedSystemSedes.set(s.toLowerCase(), s));

  const allowedSedesNorm = allowedSedes.map((s) => s.trim().toLowerCase());
  const categoriasNorm = new Set(categorias.map((c) => c.trim().toLowerCase()));

  const validatedRows: ValidatedEquipmentRow[] = [];
  let validCount = 0;
  let warningCount = 0;
  let errorCount = 0;

  rows.forEach((row) => {
    const issues: ValidationIssue[] = [];

    const cleanCodigo = (row.codigo || "").trim();
    const cleanNombre = (row.nombre || "").trim();
    const cleanSerie = (row.serie || "").trim();
    const cleanSede = (row.sede || "").trim();
    const cleanUbi = (row.ubicacionNombre || "").trim();
    const cleanCat = (row.categoria || "").trim();
    const cleanEstado = (row.estado || "").trim();
    const cleanCrit = (row.criticidad || "").trim();

    // 1. CÓDIGO PATRIMONIAL
    if (!cleanCodigo) {
      issues.push({
        type: "error",
        field: "codigo",
        message: "El código patrimonial es obligatorio.",
      });
    } else {
      const cNorm = cleanCodigo.toLowerCase();
      if ((batchCodigoCounts.get(cNorm) || 0) > 1) {
        issues.push({
          type: "error",
          field: "codigo",
          message: `Código patrimonial duplicado en este archivo (${batchCodigoCounts.get(cNorm)} veces).`,
        });
      }
      if (existingCodigosMap.has(cNorm)) {
        const exist = existingCodigosMap.get(cNorm)!;
        issues.push({
          type: "error",
          field: "codigo",
          message: `El código patrimonial ya existe en el sistema (asignado a '${exist.nombre}').`,
        });
      }
    }

    // 2. NOMBRE DEL EQUIPO
    if (!cleanNombre) {
      issues.push({
        type: "error",
        field: "nombre",
        message: "El nombre del equipo es obligatorio.",
      });
    }

    // 3. NÚMERO DE SERIE
    if (cleanSerie) {
      const sNorm = cleanSerie.toLowerCase();
      if ((batchSerieCounts.get(sNorm) || 0) > 1) {
        issues.push({
          type: "warning",
          field: "serie",
          message: "Número de serie repetido en más de una fila del archivo.",
        });
      }
      if (existingSeriesMap.has(sNorm)) {
        const exist = existingSeriesMap.get(sNorm)!;
        issues.push({
          type: "warning",
          field: "serie",
          message: `Existe un equipo registrado con esta serie ('${exist.nombre}' - ${exist.codigo}).`,
        });
      }
    }

    // 4. SEDE Y PERMISOS GRANULARES
    let resolvedSede = cleanSede;
    if (!cleanSede) {
      issues.push({
        type: "error",
        field: "sede",
        message: "La sede es obligatoria.",
      });
    } else {
      const matchedSede = normalizedSystemSedes.get(cleanSede.toLowerCase());
      if (matchedSede) {
        resolvedSede = matchedSede;
      } else {
        issues.push({
          type: "error",
          field: "sede",
          message: `La sede '${cleanSede}' no coincide con las sedes registradas en el sistema.`,
        });
      }

      if (!isGlobal) {
        const isAllowed = allowedSedesNorm.some((as) => as === cleanSede.toLowerCase());
        if (!isAllowed) {
          issues.push({
            type: "error",
            field: "sede",
            message: `No tienes permisos para registrar equipos en la sede '${cleanSede}'.`,
          });
        }
      }
    }

    // 5. UBICACIÓN / SERVICIO
    let matchedLocationId = row.ubicacionId || "";
    if (!cleanUbi) {
      issues.push({
        type: "error",
        field: "ubicacionNombre",
        message: "La ubicación o servicio hospitalario es obligatorio.",
      });
    } else {
      const possibleLocs = locations.filter((l) => {
        const nameMatch = l.nombre.trim().toLowerCase() === cleanUbi.toLowerCase();
        if (!nameMatch) return false;
        if (resolvedSede) {
          return (l.sede || "Sede Principal").trim().toLowerCase() === resolvedSede.toLowerCase();
        }
        return true;
      });

      if (possibleLocs.length > 0) {
        matchedLocationId = possibleLocs[0].id;
      } else {
        const otherSedeLoc = locations.find((l) => l.nombre.trim().toLowerCase() === cleanUbi.toLowerCase());
        if (otherSedeLoc && resolvedSede) {
          issues.push({
            type: "warning",
            field: "ubicacionNombre",
            message: `El servicio '${cleanUbi}' figura en '${otherSedeLoc.sede}', no en '${resolvedSede}'.`,
          });
          matchedLocationId = otherSedeLoc.id;
        } else {
          issues.push({
            type: "warning",
            field: "ubicacionNombre",
            message: `Ubicación no encontrada con exactitud. Se asignará al servicio predeterminado de la sede.`,
          });
          const fallback = locations.find((l) => (l.sede || "Sede Principal").trim().toLowerCase() === (resolvedSede || "").toLowerCase());
          if (fallback) matchedLocationId = fallback.id;
        }
      }
    }

    // 6. CATEGORÍA
    if (!cleanCat) {
      issues.push({
        type: "warning",
        field: "categoria",
        message: "Sin categoría asignada. Se asignará 'General'.",
      });
    } else if (categorias.length > 0 && !categoriasNorm.has(cleanCat.toLowerCase())) {
      const foundSimilar = categorias.find((c) =>
        c.toLowerCase().includes(cleanCat.toLowerCase()) || cleanCat.toLowerCase().includes(c.toLowerCase())
      );
      if (foundSimilar) {
        issues.push({
          type: "warning",
          field: "categoria",
          message: `Categoría no oficial. ¿Quisiste decir '${foundSimilar}'?`,
        });
      } else {
        issues.push({
          type: "warning",
          field: "categoria",
          message: `La categoría '${cleanCat}' no está en el catálogo oficial (se registrará como nueva).`,
        });
      }
    }

    // 7. ESTADO
    const validEstados = ["operativo", "en mantenimiento", "inoperativo", "fuera de servicio", "calibracion", "de baja"];
    if (cleanEstado && !validEstados.includes(cleanEstado.toLowerCase())) {
      issues.push({
        type: "warning",
        field: "estado",
        message: `Estado '${cleanEstado}' no estándar. Se guardará como 'Operativo'.`,
      });
    }

    // 8. CRITICIDAD
    const validCrit = ["alta", "media", "baja"];
    if (cleanCrit && !validCrit.includes(cleanCrit.toLowerCase())) {
      issues.push({
        type: "warning",
        field: "criticidad",
        message: `Criticidad '${cleanCrit}' no estándar. Se ajustará a 'Media'.`,
      });
    }

    // 9. FECHAS Y COHERENCIA TEMPORAL
    if (row.fechaAdquisicion && row.proximoMantenimiento) {
      const dAdq = new Date(row.fechaAdquisicion);
      const dMant = new Date(row.proximoMantenimiento);
      if (!isNaN(dAdq.getTime()) && !isNaN(dMant.getTime())) {
        if (dMant < dAdq) {
          issues.push({
            type: "warning",
            field: "proximoMantenimiento",
            message: "La fecha del próximo mantenimiento es anterior a la fecha de adquisición.",
          });
        }
      }
    }

    const hasError = issues.some((i) => i.type === "error");
    const hasWarning = issues.some((i) => i.type === "warning");

    let status: "valid" | "warning" | "error" = "valid";
    if (hasError) {
      status = "error";
      errorCount++;
    } else if (hasWarning) {
      status = "warning";
      warningCount++;
    } else {
      status = "valid";
      validCount++;
    }

    validatedRows.push({
      ...row,
      sede: resolvedSede || row.sede,
      ubicacionId: matchedLocationId,
      status,
      issues,
    });
  });

  const total = validatedRows.length;
  const canImport = total > 0 && errorCount === 0;

  return {
    validatedRows,
    summary: {
      total,
      valid: validCount,
      warnings: warningCount,
      errors: errorCount,
      canImport,
    },
  };
}
