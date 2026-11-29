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
// 1. GENERACIÓN DE PLANTILLA EXCEL (.xlsx)
// -------------------------------------------------------------
export function downloadInventoryTemplate(options: {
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
    "Soporte de vida",
    "Laboratorio",
    "Quirúrgico",
    "Terapia",
    "Mobiliario Clínico",
    "Informática Médica",
  ];

  const clasesList = clasesActivo && clasesActivo.length > 0 ? clasesActivo.map((c) => c.valor) : [
    "Equipo Biomédico",
    "Equipo Tecnológico / TI",
    "Mobiliario",
    "Instrumental",
  ];

  const estadosList = ["Operativo", "En mantenimiento", "Inoperativo", "Fuera de servicio"];
  const criticidadList = ["Alta", "Media", "Baja"];

  // HOJA 1: Equipos_Plantilla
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
      new Date().toISOString().slice(0, 10),
      new Date(Date.now() + 180 * 86400000).toISOString().slice(0, 10),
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
      new Date().toISOString().slice(0, 10),
      new Date(Date.now() + 180 * 86400000).toISOString().slice(0, 10),
    ],
  ];

  const wsTemplateData = [headers, ...sampleRows];
  const wsTemplate = XLSX.utils.aoa_to_sheet(wsTemplateData);

  // Anchos de columna automáticos y legibles
  wsTemplate["!cols"] = [
    { wch: 24 }, // Codigo
    { wch: 32 }, // Nombre
    { wch: 22 }, // Clase
    { wch: 26 }, // Categoria
    { wch: 18 }, // Marca
    { wch: 18 }, // Modelo
    { wch: 20 }, // Serie
    { wch: 20 }, // Sede
    { wch: 26 }, // Ubicacion
    { wch: 16 }, // Estado
    { wch: 14 }, // Criticidad
    { wch: 28 }, // Fecha Adq
    { wch: 32 }, // Prox Mant
  ];

  // HOJA 2: Catalogos_Guia (Catálogo dinámico actual)
  const maxRows = Math.max(
    catList.length,
    filteredLocs.length,
    clasesList.length,
    estadosList.length,
    criticidadList.length,
    6
  );

  const guiaRows: any[][] = [
    [
      "CATEGORÍAS OFICIALES",
      "",
      "SEDE",
      "UBICACIÓN / SERVICIO",
      "",
      "CLASE DE ACTIVO",
      "",
      "ESTADOS VÁLIDOS",
      "",
      "CRITICIDAD",
      "",
      "RECOMENDACIONES IMPORTANTES",
    ],
  ];

  const tips = [
    "1. Las columnas con (*) son estrictamente obligatorias.",
    "2. El 'Codigo Patrimonial' debe ser único en todo el inventario hospitalario.",
    "3. Si completas 'Numero de Serie', este no debe repetirse en otros equipos.",
    "4. Formato de fechas recomendado: YYYY-MM-DD (ej: 2026-06-30).",
    "5. Si dejas 'Fecha Adquisicion' vacía, el sistema asignará la fecha actual.",
    "6. Si dejas 'Proximo Mantenimiento' vacío, se programará a 6 meses de la adquisición.",
  ];

  for (let i = 0; i < maxRows; i++) {
    const cat = catList[i] || "";
    const loc = filteredLocs[i];
    const sede = loc?.sede || "";
    const ubi = loc?.nombre || "";
    const clase = clasesList[i] || "";
    const est = estadosList[i] || "";
    const crit = criticidadList[i] || "";
    const tip = tips[i] || "";

    guiaRows.push([cat, "", sede, ubi, "", clase, "", est, "", crit, "", tip]);
  }

  const wsGuia = XLSX.utils.aoa_to_sheet(guiaRows);
  wsGuia["!cols"] = [
    { wch: 30 }, // Cat
    { wch: 4 },
    { wch: 20 }, // Sede
    { wch: 26 }, // Ubicacion
    { wch: 4 },
    { wch: 24 }, // Clase
    { wch: 4 },
    { wch: 18 }, // Estado
    { wch: 4 },
    { wch: 14 }, // Criticidad
    { wch: 4 },
    { wch: 60 }, // Tips
  ];

  const wb = XLSX.utils.book_new();
  XLSX.utils.book_append_sheet(wb, wsTemplate, "Equipos_Plantilla");
  XLSX.utils.book_append_sheet(wb, wsGuia, "Catalogos_Guia");

  const todayStr = new Date().toISOString().slice(0, 10);
  XLSX.writeFile(wb, `Plantilla_Carga_Inventario_${todayStr}.xlsx`);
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
  for (let i = 0; i < Math.min(rawRows.length, 10); i++) {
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
    if (!row || row.every((c) => !String(c || "").trim())) continue; // Saltar filas completamente vacías

    const codigo = getCell(row, "codigo");
    const nombre = getCell(row, "nombre");

    // Si ambos código y nombre están vacíos, probablemente es una fila vacía o nota al final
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

  // Mapas en memoria para validación rápida
  const existingCodigosMap = new Map<string, Equipment>();
  const existingSeriesMap = new Map<string, Equipment>();

  existingEquipment.forEach((eq) => {
    if (eq.codigo) existingCodigosMap.set(eq.codigo.trim().toLowerCase(), eq);
    if (eq.serie && eq.serie.trim()) existingSeriesMap.set(eq.serie.trim().toLowerCase(), eq);
  });

  // Conteo de repeticiones dentro del lote (para detectar duplicados en el mismo archivo)
  const batchCodigoCounts = new Map<string, number>();
  const batchSerieCounts = new Map<string, number>();

  rows.forEach((r) => {
    const cNorm = r.codigo.trim().toLowerCase();
    if (cNorm) batchCodigoCounts.set(cNorm, (batchCodigoCounts.get(cNorm) || 0) + 1);

    const sNorm = r.serie.trim().toLowerCase();
    if (sNorm) batchSerieCounts.set(sNorm, (batchSerieCounts.get(sNorm) || 0) + 1);
  });

  // Lista de sedes disponibles y normalizadas en el sistema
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

      // Verificación de permisos granulares por sede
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
      // Buscar coincidencia en locations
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
        // ¿Existe con ese nombre pero en otra sede?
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
      // Sugerencia de categoría similar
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

    // DETERMINACIÓN DE ESTADO DE LA FILA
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
  // Se puede importar si no hay errores bloqueantes y al menos 1 fila es válida o con advertencia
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
