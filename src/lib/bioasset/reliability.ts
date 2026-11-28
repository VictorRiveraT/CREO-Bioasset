import type { Equipment, MaintenanceRecord, Incident } from "./types";

export interface BaseMetrics {
  totalEquipment: number;
  totalOperative: number;
  totalInMaintenance: number;
  totalOutOfService: number;
  totalCorrective: number;
  totalFailures: number;
  operatingHours: number;
  mtbfHours: number;
  mtbfDays: number;
  mtbfFormatted: string;
  mtbfStatus: "excellent" | "good" | "warning" | "critical";
  mtbfStatusText: string;
  mttrHours: number;
  mttrDays: number;
  mttrFormatted: string;
  mttrStatus: "fast" | "normal" | "slow" | "critical";
  mttrStatusText: string;
  availability: number;
  availabilityFormatted: string;
  availabilityStatus: "optimal" | "acceptable" | "warning";
}

export interface ReliabilityResult extends BaseMetrics {
  categoryBreakdown: {
    categoria: string;
    total: number;
    operativos: number;
    correctivos: number;
    mtbfHours: number;
    mttrHours: number;
    availability: number;
  }[];
}

/**
 * Función pura que calcula los valores base de confiabilidad (MTBF, MTTR, Disponibilidad)
 * para un subconjunto de equipos sin realizar llamadas recursivas.
 */
function computeBaseMetrics(
  equipmentList: Equipment[],
  maintenanceList: MaintenanceRecord[],
  incidentList: Incident[] = [],
  evaluationDays = 180,
): BaseMetrics {
  const now = new Date();
  const evalStart = new Date(now.getTime() - evaluationDays * 24 * 3600 * 1000);

  const eqIds = new Set(equipmentList.map((e) => e.id));

  // 1. Filtrar mantenimientos correctivos e incidencias asociados al conjunto de equipos
  const correctives = (maintenanceList || []).filter(
    (m) =>
      eqIds.has(m.equipoId) &&
      (m.tipo === "Correctivo" || (m.tipo as string)?.toLowerCase().includes("correctiv")),
  );

  const incidents = (incidentList || []).filter((i) =>
    eqIds.has(i.activoId || (i as any).activo_id),
  );

  // 2. Conteo de fallas reales (Correctivos registrados + equipos inoperativos/fuera de servicio sin orden previa)
  const equipmentWithCorrective = new Set(correctives.map((c) => c.equipoId));
  const outOfServiceWithoutOrder = equipmentList.filter(
    (e) =>
      (e.estado === "Fuera de servicio" || e.estado === "Inoperativo") &&
      !equipmentWithCorrective.has(e.id),
  );

  const totalFailures = Math.max(
    correctives.length + outOfServiceWithoutOrder.length,
    incidents.filter((i) => i.estado !== "Cerrada" && i.estado !== "Resuelta").length,
  );

  // 3. Cálculo de horas operativas netas (Operating Hours)
  let totalOperatingHours = 0;
  let totalOperative = 0;
  let totalInMaintenance = 0;
  let totalOutOfService = 0;

  equipmentList.forEach((e) => {
    if (e.estado === "Operativo") totalOperative++;
    else if (e.estado === "En mantenimiento") totalInMaintenance++;
    else if (e.estado === "Fuera de servicio" || e.estado === "Inoperativo") totalOutOfService++;

    // Días en servicio dentro de la ventana de evaluación
    let daysInService = evaluationDays;
    if (e.fechaAdquisicion) {
      const acqDate = new Date(e.fechaAdquisicion);
      if (!isNaN(acqDate.getTime())) {
        const daysSinceAcq = Math.max(1, (now.getTime() - acqDate.getTime()) / (1000 * 3600 * 24));
        daysInService = Math.min(evaluationDays, daysSinceAcq);
      }
    }

    // Calcular días de parada (downtime) por intervenciones correctivas o fallas en este equipo
    let downtimeDays = 0;
    const eqCorrectives = correctives.filter((c) => c.equipoId === e.id);

    eqCorrectives.forEach((c) => {
      const cDate = c.fecha ? new Date(c.fecha) : evalStart;
      const validDate = isNaN(cDate.getTime()) ? evalStart : cDate;

      if (c.resultado === "Completado") {
        downtimeDays += 1;
      } else {
        const daysElapsed = Math.max(1, (now.getTime() - validDate.getTime()) / (1000 * 3600 * 24));
        downtimeDays += Math.min(daysElapsed, daysInService);
      }
    });

    if (
      (e.estado === "Fuera de servicio" || e.estado === "Inoperativo") &&
      eqCorrectives.length === 0
    ) {
      downtimeDays += Math.min(30, daysInService);
    }

    const netOperatingDays = Math.max(1, daysInService - downtimeDays);
    totalOperatingHours += netOperatingDays * 24;
  });

  // 4. MTBF (Mean Time Between Failures)
  let mtbfHours = 0;
  let mtbfDays = 0;
  let mtbfFormatted = "";
  let mtbfStatus: BaseMetrics["mtbfStatus"] = "good";
  let mtbfStatusText = "";

  if (totalFailures === 0) {
    const avgFleetHours = Math.round(totalOperatingHours / Math.max(1, equipmentList.length));
    mtbfHours = avgFleetHours;
    mtbfDays = Number((avgFleetHours / 24).toFixed(1));
    mtbfFormatted = `> ${avgFleetHours.toLocaleString()} h`;
    mtbfStatus = "excellent";
    mtbfStatusText = "100% Confiabilidad (Sin averías registradas)";
  } else {
    mtbfHours = Math.round(totalOperatingHours / totalFailures);
    mtbfDays = Number((mtbfHours / 24).toFixed(1));
    mtbfFormatted = `${mtbfHours.toLocaleString()} h`;

    if (mtbfHours >= 720) {
      mtbfStatus = "excellent";
      mtbfStatusText = "Alta confiabilidad técnica";
    } else if (mtbfHours >= 240) {
      mtbfStatus = "good";
      mtbfStatusText = "Fiabilidad aceptable";
    } else if (mtbfHours >= 96) {
      mtbfStatus = "warning";
      mtbfStatusText = "Atención requerida (frecuencia elevada)";
    } else {
      mtbfStatus = "critical";
      mtbfStatusText = "Fallas recurrentes críticas";
    }
  }

  // 5. MTTR (Mean Time To Repair)
  let totalRepairHours = 0;
  let evaluatedRepairs = 0;

  correctives.forEach((c) => {
    evaluatedRepairs++;
    const cDate = c.fecha ? new Date(c.fecha) : now;
    const validDate = isNaN(cDate.getTime()) ? now : cDate;

    const linkedInc = c.incidenciaId ? incidents.find((i) => i.id === c.incidenciaId) : null;

    if (c.resultado === "Completado") {
      if (linkedInc && linkedInc.fecha) {
        const incDate = new Date(linkedInc.fecha);
        if (!isNaN(incDate.getTime()) && validDate >= incDate) {
          const diffHours = (validDate.getTime() - incDate.getTime()) / (1000 * 3600);
          totalRepairHours += Math.max(1, Math.min(diffHours, 72));
          return;
        }
      }
      totalRepairHours += 4.5;
    } else {
      const elapsedHours = Math.max(2, (now.getTime() - validDate.getTime()) / (1000 * 3600));
      totalRepairHours += Math.min(elapsedHours, 48);
    }
  });

  outOfServiceWithoutOrder.forEach(() => {
    evaluatedRepairs++;
    totalRepairHours += 12;
  });

  let mttrHours = 0;
  let mttrDays = 0;
  let mttrFormatted = "0.0 h";
  let mttrStatus: BaseMetrics["mttrStatus"] = "fast";
  let mttrStatusText = "Sin reparaciones requeridas";

  if (evaluatedRepairs > 0) {
    mttrHours = Number((totalRepairHours / evaluatedRepairs).toFixed(1));
    mttrDays = Number((mttrHours / 24).toFixed(1));
    mttrFormatted = `${mttrHours} h`;

    if (mttrHours <= 6) {
      mttrStatus = "fast";
      mttrStatusText = "Respuesta rápida (< 6h)";
    } else if (mttrHours <= 24) {
      mttrStatus = "normal";
      mttrStatusText = "Dentro de meta clínica (< 24h)";
    } else if (mttrHours <= 48) {
      mttrStatus = "slow";
      mttrStatusText = "Tiempo moderado (24h - 48h)";
    } else {
      mttrStatus = "critical";
      mttrStatusText = "Demora técnica crítica (> 48h)";
    }
  }

  // 6. Disponibilidad Operativa: A = MTBF / (MTBF + MTTR)
  let availability = 100;
  if (totalFailures > 0 && mtbfHours + mttrHours > 0) {
    availability = Number(((mtbfHours / (mtbfHours + mttrHours)) * 100).toFixed(1));
    if (availability > 100) availability = 100;
  }

  const availabilityFormatted = `${availability.toFixed(1)}%`;
  const availabilityStatus: BaseMetrics["availabilityStatus"] =
    availability >= 98 ? "optimal" : availability >= 95 ? "acceptable" : "warning";

  return {
    totalEquipment: equipmentList.length,
    totalOperative,
    totalInMaintenance,
    totalOutOfService,
    totalCorrective: correctives.length,
    totalFailures,
    operatingHours: Math.round(totalOperatingHours),
    mtbfHours,
    mtbfDays,
    mtbfFormatted,
    mtbfStatus,
    mtbfStatusText,
    mttrHours,
    mttrDays,
    mttrFormatted,
    mttrStatus,
    mttrStatusText,
    availability,
    availabilityFormatted,
    availabilityStatus,
  };
}

/**
 * Calcula las métricas de confiabilidad clínica (MTBF, MTTR y Disponibilidad Operativa)
 * para un conjunto de equipos, mantenimientos e incidencias, con desglose por categoría,
 * respetando el ámbito territorial (Sede) y sin recursión infinita.
 */
export function calculateReliabilityMetrics(
  equipmentList: Equipment[],
  maintenanceList: MaintenanceRecord[],
  incidentList: Incident[] = [],
  evaluationDays = 180,
): ReliabilityResult {
  // 1. Métricas globales del conjunto recibido (sin recursión)
  const base = computeBaseMetrics(equipmentList, maintenanceList, incidentList, evaluationDays);

  // 2. Desglose analítico por categoría usando la función base no-recursiva
  const categoryMap = new Map<string, Equipment[]>();
  equipmentList.forEach((e) => {
    const cat = e.categoria || "Otras";
    if (!categoryMap.has(cat)) categoryMap.set(cat, []);
    categoryMap.get(cat)!.push(e);
  });

  const categoryBreakdown = Array.from(categoryMap.entries())
    .map(([categoria, eqs]) => {
      const catSubResult = computeBaseMetrics(eqs, maintenanceList, incidentList, evaluationDays);
      return {
        categoria,
        total: eqs.length,
        operativos: catSubResult.totalOperative,
        correctivos: catSubResult.totalCorrective,
        mtbfHours: catSubResult.mtbfHours,
        mttrHours: catSubResult.mttrHours,
        availability: catSubResult.availability,
      };
    })
    .sort((a, b) => b.total - a.total);

  return {
    ...base,
    categoryBreakdown,
  };
}
