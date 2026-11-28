import { createFileRoute, Link } from "@tanstack/react-router";
import { useState, useMemo } from "react";
import {
  Area,
  AreaChart,
  Bar,
  BarChart,
  CartesianGrid,
  Cell,
  Pie,
  PieChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from "recharts";
import {
  Activity,
  AlertTriangle,
  Boxes,
  Building2,
  CheckCircle2,
  ChevronRight,
  Clock,
  Gauge,
  Info,
  RotateCcw,
  ShieldCheck,
  Timer,
  Wrench,
  XCircle,
} from "lucide-react";
import { AppShell } from "@/components/bioasset/AppShell";
import { DueBadge, StatusBadge } from "@/components/bioasset/StatusBadge";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { daysUntil, formatDate, useBio } from "@/lib/bioasset/store";
import { encryptUrlParam } from "@/lib/bioasset/security";
import { calculateReliabilityMetrics } from "@/lib/bioasset/reliability";

export const Route = createFileRoute("/")({
  head: () => ({
    meta: [
      { title: "Dashboard | BIOASSET — Gestión de equipos biomédicos" },
      {
        name: "description",
        content: "Indicadores de inventario, trazabilidad, confiabilidad (MTBF/MTTR) y mantenimiento de equipos biomédicos.",
      },
      { property: "og:title", content: "Dashboard | BIOASSET" },
      {
        property: "og:description",
        content: "Inventario, trazabilidad, MTBF, MTTR y mantenimiento de equipos biomédicos.",
      },
    ],
  }),
  component: Dashboard,
});

function Kpi({
  label,
  value,
  subvalue,
  badgeText,
  badgeTone,
  icon: Icon,
  tone,
  to,
  search,
  onClick,
  tooltipText,
  progress,
  actionText,
}: {
  label: string;
  value: number | string;
  subvalue?: string;
  badgeText?: string;
  badgeTone?: "success" | "warning" | "destructive" | "info" | "default";
  icon: any;
  tone: string;
  to?: string;
  search?: Record<string, any>;
  onClick?: () => void;
  tooltipText?: string;
  progress?: { value: number; max?: number; colorClass?: string };
  actionText?: string;
}) {
  const badgeClasses = {
    success:
      "bg-emerald-50 text-emerald-700 dark:bg-emerald-950/60 dark:text-emerald-300 border-emerald-200 dark:border-emerald-800",
    warning:
      "bg-amber-50 text-amber-700 dark:bg-amber-950/60 dark:text-amber-300 border-amber-200 dark:border-amber-800",
    destructive:
      "bg-rose-50 text-rose-700 dark:bg-rose-950/60 dark:text-rose-300 border-rose-200 dark:border-rose-800",
    info:
      "bg-blue-50 text-blue-700 dark:bg-blue-950/60 dark:text-blue-300 border-blue-200 dark:border-blue-800",
    default: "bg-muted text-muted-foreground border-border",
  };

  const isClickable = Boolean(to || onClick);

  const card = (
    <Card
      onClick={onClick}
      className={`shadow-[var(--shadow-card)] transition-all duration-200 h-full border border-border/70 hover:border-primary/40 hover:shadow-md ${
        isClickable ? "cursor-pointer group hover:-translate-y-0.5" : ""
      }`}
      title={tooltipText}
    >
      <CardContent className="p-4 sm:p-5 flex flex-col justify-between h-full gap-3">
        {/* Top Header: Label & Icon */}
        <div className="flex items-center justify-between gap-3">
          <span className="text-[11px] font-bold text-muted-foreground uppercase tracking-wider truncate">
            {label}
          </span>
          <div
            className={`flex size-9 items-center justify-center rounded-lg transition-transform shrink-0 ${
              isClickable ? "group-hover:scale-110" : ""
            } ${tone}`}
          >
            <Icon className="size-4.5" />
          </div>
        </div>

        {/* Metric Value & Badge */}
        <div className="flex items-baseline justify-between gap-2 my-auto">
          <p className="text-2xl sm:text-3xl font-extrabold tracking-tight text-foreground leading-none">
            {value}
          </p>
          {badgeText && (
            <span
              className={`text-[10px] sm:text-[11px] px-2.5 py-0.5 rounded-full font-semibold border shrink-0 inline-flex items-center gap-1.5 truncate max-w-[155px] ${
                badgeClasses[badgeTone || "default"]
              }`}
              title={badgeText}
            >
              {badgeTone === "destructive" && (
                <span className="size-1.5 rounded-full bg-rose-500 shrink-0 animate-pulse" />
              )}
              {badgeTone === "success" && (
                <span className="size-1.5 rounded-full bg-emerald-500 shrink-0" />
              )}
              {badgeTone === "warning" && (
                <span className="size-1.5 rounded-full bg-amber-500 shrink-0" />
              )}
              {badgeTone === "info" && (
                <span className="size-1.5 rounded-full bg-blue-500 shrink-0" />
              )}
              <span className="truncate">{badgeText}</span>
            </span>
          )}
        </div>

        {/* Optional Progress Bar */}
        {progress && (
          <div className="space-y-1">
            <div className="h-1.5 w-full bg-muted/80 rounded-full overflow-hidden">
              <div
                className={`h-full rounded-full transition-all duration-500 ${progress.colorClass || "bg-primary"}`}
                style={{
                  width: `${Math.min(100, Math.max(0, (progress.value / (progress.max || 100)) * 100))}%`,
                }}
              />
            </div>
          </div>
        )}

        {/* Footer: Subvalue & Action hint */}
        <div className="flex items-center justify-between gap-2 pt-2.5 border-t border-border/50 text-[11px] text-muted-foreground">
          <span className="truncate" title={subvalue}>
            {subvalue}
          </span>
          {isClickable && (
            <span className="shrink-0 flex items-center gap-0.5 text-primary font-semibold text-[11px] opacity-75 group-hover:opacity-100 group-hover:translate-x-0.5 transition-all">
              {actionText || (onClick ? "Detalle" : "Ver")}
              <ChevronRight className="size-3" />
            </span>
          )}
        </div>
      </CardContent>
    </Card>
  );

  if (to) {
    return (
      <Link to={to} search={search} className="block no-underline h-full">
        {card}
      </Link>
    );
  }

  return card;
}

function Dashboard() {
  const { db, locationName, user, estadosEquipo, canView, isGlobalSedeUser } = useBio();

  // Control granular de permisos de navegación
  const canViewInventory = canView("inventario");
  const canViewMaintenance = canView("mantenimiento");
  const canViewReports = canView("reportes");

  // Estado del modal emergente desplegable de confiabilidad
  const [reliabilityModalOpen, setReliabilityModalOpen] = useState(false);
  const [activeReliabilityMetric, setActiveReliabilityMetric] = useState<
    "mtbf" | "mttr" | "availability"
  >("mtbf");

  const openReliabilityModal = (metric: "mtbf" | "mttr" | "availability") => {
    setActiveReliabilityMetric(metric);
    setReliabilityModalOpen(true);
  };

  // Lista de sedes autorizadas para el usuario actual
  // db.locations ya viene filtrado por store.tsx respetando la sede asignada y temporales vigentes
  const sedesList = useMemo(() => {
    const s = new Set<string>();
    db.locations.forEach((l) => {
      if (l.sede && l.sede !== "___EMPTY___") {
        let sedeVal = l.sede.trim();
        if (sedeVal.toLowerCase() === "surco") sedeVal = "Santiago de Surco";
        s.add(sedeVal);
      }
    });
    return Array.from(s).sort();
  }, [db.locations]);

  const [sedeFilter, setSedeFilter] = useState<string>("todas");

  // Lista de Sedes Temporales activas del usuario para la cabecera
  const temporalSedesList = useMemo(() => {
    if (!user?.sedeTemporal || user.sedeTemporal === "Ninguna" || user.sedeTemporal === "[]") {
      return [];
    }
    const today = new Date();
    today.setHours(0, 0, 0, 0);

    try {
      if (user.sedeTemporal.startsWith("[")) {
        const parsed = JSON.parse(user.sedeTemporal);
        if (Array.isArray(parsed)) {
          return parsed.filter((item: any) => {
            if (!item || !item.sede || item.sede === "Ninguna") return false;
            if (!item.hasta) return true;
            return new Date(item.hasta) >= today;
          });
        }
      }
    } catch {
      // not JSON
    }

    if (user.sedeTemporalHasta && new Date(user.sedeTemporalHasta) < today) {
      return [];
    }

    return [{ sede: user.sedeTemporal, hasta: user.sedeTemporalHasta || "" }];
  }, [user?.sedeTemporal, user?.sedeTemporalHasta]);

  // Conjunto de IDs de ubicaciones correspondientes a la sede seleccionada en el filtro
  const sedeLocations = useMemo(() => {
    if (sedeFilter === "todas") return null;

    const target = sedeFilter.trim().toLowerCase();
    const normalizedTarget = target === "surco" ? "santiago de surco" : target;

    return new Set(
      db.locations
        .filter((l) => {
          const s = (l.sede || "").trim().toLowerCase();
          const normalizedS = s === "surco" ? "santiago de surco" : s;
          return (
            normalizedS === normalizedTarget ||
            normalizedS.includes(normalizedTarget) ||
            normalizedTarget.includes(normalizedS)
          );
        })
        .map((l) => l.id),
    );
  }, [db.locations, sedeFilter]);

  // 1. Equipos filtrados por la Sede activa
  const eq = useMemo(() => {
    if (!sedeLocations) return db.equipment;
    return db.equipment.filter((e) => e.ubicacionId && sedeLocations.has(e.ubicacionId));
  }, [db.equipment, sedeLocations]);

  // 2. Mantenimientos filtrados por la Sede activa
  const filteredMaintenance = useMemo(() => {
    const eqIds = new Set(eq.map((e) => e.id));
    return (db.maintenance || []).filter((m) => eqIds.has(m.equipoId));
  }, [db.maintenance, eq]);

  // 3. Incidencias filtradas por la Sede activa
  const filteredIncidents = useMemo(() => {
    const eqIds = new Set(eq.map((e) => e.id));
    return (db.incidents || []).filter((i) => eqIds.has(i.activoId || (i as any).activo_id));
  }, [db.incidents, eq]);

  // 4. Métricas de Confiabilidad hospitalaria (MTBF, MTTR, Disponibilidad)
  const reliability = useMemo(() => {
    return calculateReliabilityMetrics(eq, filteredMaintenance, filteredIncidents);
  }, [eq, filteredMaintenance, filteredIncidents]);

  const count = (s: string) => {
    if (s === "Fuera de servicio") {
      return eq.filter((e) => e.estado === "Fuera de servicio" || e.estado === "Inoperativo").length;
    }
    return eq.filter((e) => e.estado === s).length;
  };

  const proximos = eq.filter(
    (e) =>
      e.estado !== "De baja" &&
      daysUntil(e.proximoMantenimiento) >= 0 &&
      daysUntil(e.proximoMantenimiento) <= 30,
  );
  const vencidos = eq.filter(
    (e) => e.estado !== "De baja" && daysUntil(e.proximoMantenimiento) < 0,
  );

  const statusesList =
    estadosEquipo && estadosEquipo.length > 0
      ? estadosEquipo
      : Array.from(new Set(eq.map((e) => e.estado).filter(Boolean)));
  const porEstado = statusesList
    .map((s) => ({ name: s, value: count(s) }))
    .filter((d) => d.value > 0);

  const porCategoria = Object.entries(
    eq.reduce<Record<string, number>>((acc, e) => {
      const cat = e.categoria || "Sin categoría";
      acc[cat] = (acc[cat] ?? 0) + 1;
      return acc;
    }, {}),
  )
    .map(([name, value]) => ({ name, value }))
    .sort((a, b) => b.value - a.value);

  const meses = Array.from({ length: 6 }, (_, i) => {
    const d = new Date();
    d.setDate(1);
    d.setMonth(d.getMonth() - (5 - i));
    const year = d.getFullYear();
    const month = String(d.getMonth() + 1).padStart(2, "0");
    const key = `${year}-${month}`;
    return {
      name: d.toLocaleDateString("es-PE", { month: "short" }),
      value: (filteredMaintenance || []).filter((m) => {
        const mFecha = (m?.fecha || "").substring(0, 7);
        return mFecha === key;
      }).length,
    };
  });

  const chartColors = [
    "#22c55e", // Operativo (green)
    "#eab308", // En mantenimiento (amber/yellow)
    "#ef4444", // Fuera de servicio (red)
    "#64748b", // De baja (slate)
    "#3b82f6", // Default / other
  ];

  const [mantenimientoTab, setMantenimientoTab] = useState<"proximos" | "vencidos">("proximos");

  // Equipos con fecha futura o vigente (próximos)
  const proximosFuturos = useMemo(() => {
    return [...eq]
      .filter((e) => e.estado !== "De baja" && daysUntil(e.proximoMantenimiento) >= 0)
      .sort((a, b) => daysUntil(a.proximoMantenimiento) - daysUntil(b.proximoMantenimiento))
      .slice(0, 8);
  }, [eq]);

  // Equipos con fecha vencida que requieren atención
  const vencidosUrgentes = useMemo(() => {
    return [...eq]
      .filter((e) => e.estado !== "De baja" && daysUntil(e.proximoMantenimiento) < 0)
      .sort((a, b) => daysUntil(a.proximoMantenimiento) - daysUntil(b.proximoMantenimiento))
      .slice(0, 8);
  }, [eq]);

  const listaMantenimientos = mantenimientoTab === "proximos" ? proximosFuturos : vencidosUrgentes;

  return (
    <AppShell
      title="Dashboard"
      description="Resumen en tiempo real de equipos, indicadores de fiabilidad (MTBF / MTTR) y mantenimiento"
    >
      {/* User Greeting & Sede Filter Card */}
      {user && (
        <Card className="mb-6 shadow-[var(--shadow-card)] border-l-4 border-l-primary">
          <CardContent className="py-4">
            <div className="flex flex-col lg:flex-row justify-between lg:items-center gap-4">
              <div>
                <h2 className="text-xl font-bold">¡Hola, {user.nombre}!</h2>
                <p className="text-sm text-muted-foreground">{user.email}</p>
                <div className="flex flex-wrap gap-2 text-xs mt-2">
                  <div className="bg-muted px-2.5 py-1 rounded-full">
                    <span className="font-semibold">Rol:</span>{" "}
                    <span className="capitalize">{user.rol}</span>
                  </div>
                  <div className="bg-muted px-2.5 py-1 rounded-full">
                    <span className="font-semibold">Sede Principal:</span> {user.sede || "Todas"}
                  </div>
                  {temporalSedesList.map((item, idx) => (
                    <div
                      key={idx}
                      className="inline-flex items-center gap-1.5 bg-blue-100 dark:bg-blue-900/30 text-blue-800 dark:text-blue-300 px-2.5 py-1 rounded-full border border-blue-200 dark:border-blue-800"
                    >
                      <span className="font-semibold">Sede Temporal:</span>
                      <span>{item.sede}</span>
                      {item.hasta && (
                        <span className="text-blue-700/80 dark:text-blue-300/80 font-normal">
                          (hasta {formatDate(item.hasta)})
                        </span>
                      )}
                    </div>
                  ))}
                </div>
              </div>

              {/* Multi-tenant Sede Selector */}
              <div className="flex flex-wrap items-center gap-2 bg-muted/60 p-2.5 rounded-lg border border-border/60">
                <div className="flex items-center gap-1.5 text-xs font-semibold text-muted-foreground">
                  <Building2 className="size-4 text-primary" />
                  <span>Ámbito Sede:</span>
                </div>

                {isGlobalSedeUser || sedesList.length > 1 ? (
                  <div className="flex items-center gap-1.5">
                    <Select value={sedeFilter} onValueChange={setSedeFilter}>
                      <SelectTrigger className="h-8 text-xs min-w-[170px] bg-background">
                        <SelectValue placeholder="Seleccionar sede" />
                      </SelectTrigger>
                      <SelectContent>
                        {isGlobalSedeUser && (
                          <SelectItem value="todas">Todas las sedes autorizadas</SelectItem>
                        )}
                        {!isGlobalSedeUser && (
                          <SelectItem value="todas">Todas mis sedes asignadas</SelectItem>
                        )}
                        {sedesList.map((s) => (
                          <SelectItem key={s} value={s}>
                            {s}
                          </SelectItem>
                        ))}
                      </SelectContent>
                    </Select>

                    {sedeFilter !== "todas" && (
                      <Button
                        variant="ghost"
                        size="icon"
                        className="size-8 cursor-pointer"
                        onClick={() => setSedeFilter("todas")}
                        title="Restablecer filtro a todas las sedes"
                      >
                        <RotateCcw className="size-3.5 text-muted-foreground hover:text-foreground" />
                      </Button>
                    )}
                  </div>
                ) : (
                  <Badge variant="outline" className="text-xs bg-background py-1 px-2.5 font-medium">
                    {sedesList[0] || user.sede || "Sede exclusiva"}
                  </Badge>
                )}
              </div>
            </div>
          </CardContent>
        </Card>
      )}

      {/* Primary KPI Grid (Inventory, Maintenance, MTBF & MTTR) */}
      <div className="grid gap-3.5 sm:grid-cols-2 lg:grid-cols-3">
        {/* Row 1: Inventory Fleet Status */}
        <Kpi
          label="Total de equipos"
          value={eq.length}
          subvalue={sedeFilter === "todas" ? "Total en sedes autorizadas" : `Sede ${sedeFilter}`}
          badgeText={sedeFilter === "todas" ? "Todas las sedes" : "Sede activa"}
          badgeTone="default"
          progress={{ value: 100, max: 100, colorClass: "bg-primary" }}
          icon={Boxes}
          tone="bg-primary/10 text-primary"
          to={canViewInventory ? "/equipos" : undefined}
          actionText="Ver inventario"
          tooltipText="Inventario patrimonial de equipos biomédicos"
        />
        <Kpi
          label="Equipos operativos"
          value={count("Operativo")}
          subvalue={`${count("Operativo")} de ${eq.length} aptos para uso asistencial`}
          badgeText={`${eq.length > 0 ? Math.round((count("Operativo") / eq.length) * 100) : 0}% del parque`}
          badgeTone="success"
          progress={{
            value: eq.length > 0 ? Math.round((count("Operativo") / eq.length) * 100) : 0,
            max: 100,
            colorClass: "bg-emerald-500",
          }}
          icon={CheckCircle2}
          tone="bg-emerald-500/15 text-emerald-600 dark:text-emerald-400"
          to={canViewInventory ? "/equipos" : undefined}
          search={{ estado: "Operativo" }}
          actionText="Ver activos"
          tooltipText="Equipos aptos y en funcionamiento clínico normal"
        />
        <Kpi
          label="Fuera de servicio / Inoperativos"
          value={count("Fuera de servicio")}
          subvalue="Requieren intervención correctiva inmediata"
          badgeText={count("Fuera de servicio") > 0 ? "Atención requerida" : "Sin incidencias"}
          badgeTone={count("Fuera de servicio") > 0 ? "destructive" : "success"}
          progress={{
            value: eq.length > 0 ? Math.round((count("Fuera de servicio") / eq.length) * 100) : 0,
            max: 100,
            colorClass: "bg-destructive",
          }}
          icon={XCircle}
          tone="bg-destructive/15 text-destructive"
          to={canViewInventory ? "/equipos" : undefined}
          search={{ estado: "Fuera de servicio" }}
          actionText="Ver inoperativos"
          tooltipText="Equipos retirados del servicio asistencial por avería"
        />

        {/* Row 2: Maintenance Management */}
        <Kpi
          label="En mantenimiento"
          value={count("En mantenimiento")}
          subvalue="Intervenciones técnicas en curso"
          badgeText={
            count("En mantenimiento") > 0
              ? `${eq.length > 0 ? Math.round((count("En mantenimiento") / eq.length) * 100) : 0}% del parque`
              : "0 en taller"
          }
          badgeTone={count("En mantenimiento") > 0 ? "warning" : "default"}
          progress={{
            value: eq.length > 0 ? Math.round((count("En mantenimiento") / eq.length) * 100) : 0,
            max: 100,
            colorClass: "bg-amber-500",
          }}
          icon={Wrench}
          tone="bg-amber-500/15 text-amber-600 dark:text-amber-400"
          to={canViewInventory ? "/equipos" : undefined}
          search={{ estado: "En mantenimiento" }}
          actionText="Ver en taller"
          tooltipText="Equipos en taller, calibración o ronda preventiva"
        />
        <Kpi
          label="Mantenimientos próximos (30 d)"
          value={proximos.length}
          subvalue="Planificación de rondas preventivas"
          badgeText={proximos.length > 0 ? `${proximos.length} programados` : "Al día"}
          badgeTone={proximos.length > 0 ? "info" : "success"}
          icon={Clock}
          tone="bg-blue-500/15 text-blue-600 dark:text-blue-400"
          to={canViewInventory ? "/equipos" : undefined}
          search={{ mantenimiento: "proximo" }}
          actionText="Ver calendario"
          tooltipText="Equipos con fecha preventiva dentro de los próximos 30 días"
        />
        <Kpi
          label="Mantenimientos vencidos"
          value={vencidos.length}
          subvalue="Pendientes de regularización técnica"
          badgeText={vencidos.length > 0 ? `${vencidos.length} urgentes` : "Al día"}
          badgeTone={vencidos.length > 0 ? "destructive" : "success"}
          icon={AlertTriangle}
          tone="bg-rose-500/15 text-rose-600 dark:text-rose-400"
          to={canViewInventory ? "/equipos" : undefined}
          search={{ mantenimiento: "vencido" }}
          actionText="Regularizar"
          tooltipText="Equipos con ciclo preventivo o calibración vencida"
        />

        {/* Row 3: Biomedical Reliability Metrics (Clickable to open explanation modal) */}
        <Kpi
          label="MTBF (Tiempo Entre Fallas)"
          value={reliability.mtbfFormatted}
          subvalue={`~${reliability.mtbfDays} d continuos de operación clínica`}
          badgeText={reliability.mtbfStatus === "excellent" ? "Alta Confiabilidad" : "Conforme"}
          badgeTone={reliability.mtbfStatus === "excellent" ? "success" : "warning"}
          icon={Activity}
          tone="bg-indigo-500/15 text-indigo-600 dark:text-indigo-400"
          onClick={() => openReliabilityModal("mtbf")}
          actionText="Ver fórmula"
          tooltipText="Clic para abrir el módulo desplegable con la explicación, fórmula y desglose de MTBF"
        />
        <Kpi
          label="MTTR (Tiempo De Reparación)"
          value={reliability.mttrFormatted}
          subvalue={`Promedio de ${reliability.mttrDays} d por correctivo`}
          badgeText={reliability.mttrHours <= 24 ? "Meta clínica (<24h)" : "Tiempo extendido"}
          badgeTone={reliability.mttrHours <= 24 ? "success" : "warning"}
          icon={Timer}
          tone="bg-amber-500/15 text-amber-600 dark:text-amber-400"
          onClick={() => openReliabilityModal("mttr")}
          actionText="Ver fórmula"
          tooltipText="Clic para abrir el módulo desplegable con la explicación, fórmula y desglose de MTTR"
        />
        <Kpi
          label="Disponibilidad (Uptime)"
          value={reliability.availabilityFormatted}
          subvalue="Continuidad operativa asistencial"
          badgeText={reliability.availability >= 95 ? "Meta superada (>95%)" : "Alerta de parada"}
          badgeTone={reliability.availability >= 95 ? "success" : "destructive"}
          progress={{
            value: reliability.availability,
            max: 100,
            colorClass: reliability.availability >= 95 ? "bg-emerald-500" : "bg-destructive",
          }}
          icon={ShieldCheck}
          tone="bg-emerald-500/15 text-emerald-600 dark:text-emerald-400"
          onClick={() => openReliabilityModal("availability")}
          actionText="Ver fórmula"
          tooltipText="Clic para abrir el módulo desplegable con la explicación, fórmula y desglose de Disponibilidad"
        />
      </div>

      {/* Modal Desplegable de Confiabilidad y Mantenibilidad Hospitalaria */}
      <Dialog open={reliabilityModalOpen} onOpenChange={setReliabilityModalOpen}>
        <DialogContent className="max-w-3xl max-h-[90vh] overflow-y-auto">
          <DialogHeader>
            <div className="flex items-center gap-2">
              <div className="p-2 rounded-lg bg-indigo-50 dark:bg-indigo-950/50 text-indigo-600 dark:text-indigo-400 border border-indigo-200 dark:border-indigo-800">
                <Activity className="size-5" />
              </div>
              <div>
                <DialogTitle className="text-lg font-bold">
                  Indicadores de Fiabilidad y Mantenibilidad Hospitalaria
                </DialogTitle>
                <DialogDescription className="text-xs mt-0.5">
                  Análisis técnico calculado sobre{" "}
                  <strong className="text-foreground">
                    {sedeFilter === "todas" ? "todas las sedes autorizadas" : `la sede ${sedeFilter}`}
                  </strong>{" "}
                  ({eq.length} equipos · {reliability.totalCorrective} correctivos evaluados)
                </DialogDescription>
              </div>
            </div>
          </DialogHeader>

          <Tabs
            value={activeReliabilityMetric}
            onValueChange={(v) => setActiveReliabilityMetric(v as any)}
            className="w-full mt-2"
          >
            <TabsList className="grid w-full grid-cols-3">
              <TabsTrigger value="mtbf" className="text-xs">
                MTBF ({reliability.mtbfFormatted})
              </TabsTrigger>
              <TabsTrigger value="mttr" className="text-xs">
                MTTR ({reliability.mttrFormatted})
              </TabsTrigger>
              <TabsTrigger value="availability" className="text-xs">
                Disponibilidad ({reliability.availabilityFormatted})
              </TabsTrigger>
            </TabsList>

            {/* MTBF Content */}
            <TabsContent value="mtbf" className="space-y-3 pt-2">
              <div className="bg-indigo-50/60 dark:bg-indigo-950/20 p-3.5 rounded-lg border border-indigo-100 dark:border-indigo-900/40">
                <div className="flex flex-col sm:flex-row sm:items-baseline justify-between gap-1 mb-2">
                  <h4 className="text-sm font-bold text-indigo-900 dark:text-indigo-300">
                    MTBF (Mean Time Between Failures / Tiempo Medio Entre Fallas)
                  </h4>
                  <span className="text-xs font-semibold text-indigo-700 dark:text-indigo-400">
                    Valor Actual: {reliability.mtbfFormatted} (~{reliability.mtbfDays} días continuos)
                  </span>
                </div>
                <p className="text-xs text-muted-foreground leading-relaxed">
                  El <strong>MTBF</strong> representa el tiempo promedio en que los equipos biomédicos operan en condiciones clínicas óptimas antes de experimentar una avería o requerir mantenimiento correctivo.
                </p>
                <div className="mt-2 text-xs bg-background/80 p-2.5 rounded border border-indigo-200/50 dark:border-indigo-800/50 font-mono text-[11px]">
                  Fórmula: MTBF = Horas Operativas Totales ({reliability.operatingHours.toLocaleString()} h) / Fallas Registradas ({reliability.totalFailures})
                </div>
                <div className="mt-2 text-[11px] text-muted-foreground flex items-center gap-1.5">
                  <CheckCircle2 className="size-3.5 text-emerald-600 shrink-0" />
                  <span>
                    <strong>Criterio clínico:</strong> Valores superiores a 720 h (&gt; 30 días) indican alta fiabilidad del equipamiento biomédico.
                  </span>
                </div>
              </div>
            </TabsContent>

            {/* MTTR Content */}
            <TabsContent value="mttr" className="space-y-3 pt-2">
              <div className="bg-amber-50/60 dark:bg-amber-950/20 p-3.5 rounded-lg border border-amber-100 dark:border-amber-900/40">
                <div className="flex flex-col sm:flex-row sm:items-baseline justify-between gap-1 mb-2">
                  <h4 className="text-sm font-bold text-amber-900 dark:text-amber-300">
                    MTTR (Mean Time To Repair / Tiempo Medio De Reparación)
                  </h4>
                  <span className="text-xs font-semibold text-amber-700 dark:text-amber-400">
                    Valor Actual: {reliability.mttrFormatted} ({reliability.mttrDays} días)
                  </span>
                </div>
                <p className="text-xs text-muted-foreground leading-relaxed">
                  El <strong>MTTR</strong> mide el tiempo promedio invertido por el equipo técnico biomédico desde que se reporta una falla hasta que el equipo es intervenido, reparado y restablecido a estado <em>Operativo</em>.
                </p>
                <div className="mt-2 text-xs bg-background/80 p-2.5 rounded border border-amber-200/50 dark:border-amber-800/50 font-mono text-[11px]">
                  Fórmula: MTTR = Horas Totales de Intervención / Número de Mantenimientos Correctivos
                </div>
                <div className="mt-2 text-[11px] text-muted-foreground flex items-center gap-1.5">
                  <Clock className="size-3.5 text-amber-600 shrink-0" />
                  <span>
                    <strong>Meta clínica hospitalaria:</strong> Se recomienda mantener el MTTR por debajo de 24 horas para equipos de soporte vital y diagnóstico crítico.
                  </span>
                </div>
              </div>
            </TabsContent>

            {/* Availability Content */}
            <TabsContent value="availability" className="space-y-3 pt-2">
              <div className="bg-emerald-50/60 dark:bg-emerald-950/20 p-3.5 rounded-lg border border-emerald-100 dark:border-emerald-900/40">
                <div className="flex flex-col sm:flex-row sm:items-baseline justify-between gap-1 mb-2">
                  <h4 className="text-sm font-bold text-emerald-900 dark:text-emerald-300">
                    Disponibilidad Operativa Hospitalaria (Uptime)
                  </h4>
                  <span className="text-xs font-semibold text-emerald-700 dark:text-emerald-400">
                    Valor Actual: {reliability.availabilityFormatted}
                  </span>
                </div>
                <p className="text-xs text-muted-foreground leading-relaxed">
                  La <strong>Disponibilidad Operativa</strong> indica la proporción de tiempo durante la cual el parque de equipos biomédicos está apto y disponible para su uso clínico asistencial sin interrupciones por avería.
                </p>
                <div className="mt-2 text-xs bg-background/80 p-2.5 rounded border border-emerald-200/50 dark:border-emerald-800/50 font-mono text-[11px]">
                  Fórmula: Disponibilidad = [MTBF / (MTBF + MTTR)] × 100%
                </div>
                <div className="mt-2 text-[11px] text-muted-foreground flex items-center gap-1.5">
                  <ShieldCheck className="size-3.5 text-emerald-600 shrink-0" />
                  <span>
                    <strong>Estándar asistencial:</strong> Niveles superiores al 95% garantizan continuidad en la atención médica y cuidados críticos.
                  </span>
                </div>
              </div>
            </TabsContent>
          </Tabs>

          {/* Breakdown by Category inside Modal */}
          {reliability.categoryBreakdown.length > 0 && (
            <div className="mt-4 pt-3 border-t space-y-2">
              <div className="flex items-center justify-between">
                <h5 className="text-xs font-bold text-foreground">
                  Desglose por Categoría Biomédica ({reliability.categoryBreakdown.length} categorías en {sedeFilter === "todas" ? "todas las sedes" : `sede ${sedeFilter}`})
                </h5>
                <span className="text-[10px] text-muted-foreground">
                  Datos consolidados de inventario y correctivos
                </span>
              </div>
              <div className="border rounded-md overflow-hidden max-h-56 overflow-y-auto">
                <Table className="text-xs">
                  <TableHeader>
                    <TableRow className="bg-muted/50">
                      <TableHead className="font-semibold py-2">Categoría</TableHead>
                      <TableHead className="text-center font-semibold py-2">Equipos</TableHead>
                      <TableHead className="text-center font-semibold py-2">Operativos</TableHead>
                      <TableHead className="text-center font-semibold py-2">Correctivos</TableHead>
                      <TableHead className="text-center font-semibold py-2">MTBF Estimado</TableHead>
                      <TableHead className="text-center font-semibold py-2">MTTR Promedio</TableHead>
                      <TableHead className="text-right font-semibold py-2">Disponibilidad</TableHead>
                    </TableRow>
                  </TableHeader>
                  <TableBody>
                    {reliability.categoryBreakdown.map((cat) => (
                      <TableRow key={cat.categoria} className="hover:bg-muted/30">
                        <TableCell className="font-medium text-foreground py-2">{cat.categoria}</TableCell>
                        <TableCell className="text-center py-2">{cat.total}</TableCell>
                        <TableCell className="text-center py-2">
                          <span className="text-emerald-600 dark:text-emerald-400 font-medium">
                            {cat.operativos}
                          </span>
                        </TableCell>
                        <TableCell className="text-center py-2">
                          {cat.correctivos > 0 ? (
                            <Badge variant="outline" className="text-[10px] text-amber-600 border-amber-300 py-0">
                              {cat.correctivos}
                            </Badge>
                          ) : (
                            <span className="text-muted-foreground">0</span>
                          )}
                        </TableCell>
                        <TableCell className="text-center font-semibold py-2">
                          {cat.mtbfHours > 0 ? `${cat.mtbfHours.toLocaleString()} h` : "N/A"}
                        </TableCell>
                        <TableCell className="text-center py-2">
                          {cat.mttrHours > 0 ? `${cat.mttrHours} h` : "0.0 h"}
                        </TableCell>
                        <TableCell className="text-right font-bold py-2">
                          <span
                            className={
                              cat.availability >= 98
                                ? "text-emerald-600 dark:text-emerald-400"
                                : cat.availability >= 95
                                ? "text-amber-600 dark:text-amber-400"
                                : "text-rose-600 dark:text-rose-400"
                            }
                          >
                            {cat.availability.toFixed(1)}%
                          </span>
                        </TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              </div>
            </div>
          )}

          <DialogFooter className="flex flex-col sm:flex-row items-center justify-between gap-2 pt-3 border-t mt-2">
            <div className="flex flex-wrap items-center gap-2">
              {canViewMaintenance && (
                <Button asChild variant="outline" size="sm" className="text-xs h-8">
                  <Link to="/mantenimiento" search={{ tipo: "Correctivo" }}>
                    <Wrench className="size-3.5 mr-1.5" />
                    Ver órdenes correctivas
                  </Link>
                </Button>
              )}
              {canViewReports && (
                <Button asChild variant="outline" size="sm" className="text-xs h-8">
                  <Link to="/reportes">
                    <Info className="size-3.5 mr-1.5" />
                    Ver reporte analítico
                  </Link>
                </Button>
              )}
            </div>
            <Button
              variant="default"
              size="sm"
              className="text-xs h-8 cursor-pointer"
              onClick={() => setReliabilityModalOpen(false)}
            >
              Cerrar
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* Charts Section */}
      <div className="grid gap-4 lg:grid-cols-3 mt-4 items-stretch">
        {/* Chart 1: Donut de Equipos por Estado con Total Centrado */}
        <Card className="shadow-[var(--shadow-card)] flex flex-col justify-between h-full">
          <CardHeader className="pb-2 flex flex-row items-center justify-between space-y-0">
            <CardTitle className="text-base font-bold">Equipos por estado</CardTitle>
            <Badge variant="outline" className="text-[11px] font-semibold">
              {eq.length} activos
            </Badge>
          </CardHeader>
          <CardContent className="h-56 relative flex items-center justify-center p-0">
            <ResponsiveContainer width="100%" height="100%">
              <PieChart>
                <Pie
                  data={porEstado}
                  dataKey="value"
                  nameKey="name"
                  innerRadius={52}
                  outerRadius={76}
                  paddingAngle={3}
                >
                  {porEstado.map((_, i) => (
                    <Cell
                      key={i}
                      fill={chartColors[i % chartColors.length]}
                      stroke="var(--card)"
                      strokeWidth={2}
                    />
                  ))}
                </Pie>
                <Tooltip
                  formatter={(val: number) => [val, "Cantidad"]}
                  contentStyle={{
                    backgroundColor: "var(--card)",
                    borderColor: "var(--border)",
                    borderRadius: "0.5rem",
                    fontSize: "12px",
                  }}
                />
              </PieChart>
            </ResponsiveContainer>
            {/* Cifra central en el Donut */}
            <div className="absolute inset-0 flex flex-col items-center justify-center pointer-events-none">
              <span className="text-2xl font-black text-foreground leading-none">{eq.length}</span>
              <span className="text-[10px] font-bold text-muted-foreground uppercase tracking-wider mt-1">
                Total
              </span>
            </div>
          </CardContent>
          <div className="px-4 py-2.5 border-t grid grid-cols-2 gap-1.5 text-xs">
            {porEstado.map((item, i) => (
              <div key={item.name} className="flex items-center justify-between gap-1 text-[11px]">
                <div className="flex items-center gap-1.5 min-w-0">
                  <span
                    className="size-2 rounded-full shrink-0"
                    style={{ backgroundColor: chartColors[i % chartColors.length] }}
                  />
                  <span className="text-muted-foreground truncate">{item.name}</span>
                </div>
                <span className="font-bold text-foreground shrink-0">{item.value}</span>
              </div>
            ))}
          </div>
        </Card>

        {/* Chart 2: Ranking horizontal de Equipos por Categoría (Sin cortes ni textos inclinados) */}
        <Card className="shadow-[var(--shadow-card)] flex flex-col justify-between h-full">
          <CardHeader className="pb-2 flex flex-row items-center justify-between space-y-0">
            <CardTitle className="text-base font-bold">Equipos por categoría</CardTitle>
            <Badge variant="outline" className="text-[11px] font-semibold">
              {porCategoria.length} categorías
            </Badge>
          </CardHeader>
          <CardContent className="h-56 py-1 px-4 overflow-y-auto space-y-2.5">
            {porCategoria.map((cat) => {
              const pct = eq.length > 0 ? Math.round((cat.value / eq.length) * 100) : 0;
              return (
                <div key={cat.name} className="space-y-1">
                  <div className="flex items-center justify-between text-xs">
                    <span className="font-medium text-foreground truncate max-w-[200px]" title={cat.name}>
                      {cat.name}
                    </span>
                    <div className="flex items-center gap-1.5 shrink-0 text-muted-foreground">
                      <span className="font-bold text-foreground text-xs">{cat.value}</span>
                      <span className="text-[10px]">({pct}%)</span>
                    </div>
                  </div>
                  <div className="h-1.5 w-full bg-muted/70 rounded-full overflow-hidden">
                    <div
                      className="h-full rounded-full bg-primary transition-all duration-500"
                      style={{ width: `${Math.max(4, pct)}%` }}
                    />
                  </div>
                </div>
              );
            })}
            {porCategoria.length === 0 && (
              <div className="h-full flex items-center justify-center text-xs text-muted-foreground py-8">
                Sin datos de categorías
              </div>
            )}
          </CardContent>
          <div className="px-4 py-2.5 border-t text-[11px] text-muted-foreground flex items-center justify-between">
            <span>Distribución por categoría clínica</span>
            <span className="font-semibold text-foreground">{eq.length} equipos</span>
          </div>
        </Card>

        {/* Chart 3: Tendencia evolutiva mensual de Mantenimientos (AreaChart azul sin saturación roja) */}
        <Card className="shadow-[var(--shadow-card)] flex flex-col justify-between h-full">
          <CardHeader className="pb-2 flex flex-row items-center justify-between space-y-0">
            <CardTitle className="text-base font-bold">Mantenimientos por mes</CardTitle>
            <Badge variant="outline" className="text-[11px] font-semibold">
              Últimos 6 meses
            </Badge>
          </CardHeader>
          <CardContent className="h-56 pt-2 px-2">
            <ResponsiveContainer width="100%" height="100%">
              <AreaChart
                data={meses}
                margin={{ top: 10, right: 15, left: -10, bottom: 0 }}
              >
                <defs>
                  <linearGradient id="colorMantenimientos" x1="0" y1="0" x2="0" y2="1">
                    <stop offset="5%" stopColor="#3b82f6" stopOpacity={0.35} />
                    <stop offset="95%" stopColor="#3b82f6" stopOpacity={0.0} />
                  </linearGradient>
                </defs>
                <CartesianGrid strokeDasharray="3 3" vertical={false} stroke="currentColor" className="text-border/40" />
                <XAxis
                  dataKey="name"
                  tick={{ fontSize: 11, fill: "currentColor" }}
                  className="text-muted-foreground"
                  axisLine={{ stroke: "currentColor", opacity: 0.2 }}
                  tickLine={false}
                />
                <YAxis
                  allowDecimals={false}
                  width={30}
                  tick={{ fontSize: 11, fill: "currentColor" }}
                  className="text-muted-foreground"
                  axisLine={false}
                  tickLine={false}
                />
                <Tooltip
                  formatter={(val: number) => [val, "Mantenimientos"]}
                  contentStyle={{
                    backgroundColor: "var(--card)",
                    borderColor: "var(--border)",
                    borderRadius: "0.5rem",
                    fontSize: "12px",
                  }}
                />
                <Area
                  type="monotone"
                  dataKey="value"
                  stroke="#3b82f6"
                  strokeWidth={2.5}
                  fillOpacity={1}
                  fill="url(#colorMantenimientos)"
                  dot={{ r: 3.5, fill: "#3b82f6", strokeWidth: 1.5, stroke: "#ffffff" }}
                  activeDot={{ r: 5, fill: "#2563eb" }}
                />
              </AreaChart>
            </ResponsiveContainer>
          </CardContent>
          <div className="px-4 py-2.5 border-t text-[11px] text-muted-foreground flex items-center justify-between">
            <span>Histórico de intervenciones</span>
            <span className="font-semibold text-foreground">
              {meses.reduce((acc, m) => acc + m.value, 0)} órdenes ejecutadas
            </span>
          </div>
        </Card>
      </div>

      {/* Upcoming & Overdue Maintenance Table */}
      <Card className="shadow-[var(--shadow-card)] mt-4">
        <CardHeader className="flex flex-col sm:flex-row sm:items-center justify-between pb-3 gap-2">
          <CardTitle className="text-base">
            {mantenimientoTab === "proximos"
              ? "Próximos mantenimientos programados"
              : "Mantenimientos vencidos (requieren atención)"}
          </CardTitle>
          <div className="flex items-center gap-1 bg-muted p-1 rounded-lg text-xs self-start sm:self-auto">
            <button
              type="button"
              onClick={() => setMantenimientoTab("proximos")}
              className={`px-2.5 py-1 rounded-md font-medium transition-colors cursor-pointer ${
                mantenimientoTab === "proximos"
                  ? "bg-card text-foreground shadow-xs font-semibold"
                  : "text-muted-foreground hover:text-foreground"
              }`}
            >
              Próximos ({proximosFuturos.length})
            </button>
            <button
              type="button"
              onClick={() => setMantenimientoTab("vencidos")}
              className={`px-2.5 py-1 rounded-md font-medium transition-colors cursor-pointer ${
                mantenimientoTab === "vencidos"
                  ? "bg-card text-destructive shadow-xs font-semibold"
                  : "text-muted-foreground hover:text-foreground"
              }`}
            >
              Vencidos ({vencidosUrgentes.length})
            </button>
          </div>
        </CardHeader>
        <CardContent className="p-0">
          <div className="overflow-x-auto">
            <Table className="min-w-[700px]">
              <TableHeader>
                <TableRow className="bg-muted/30">
                  <TableHead className="pl-4">Código</TableHead>
                  <TableHead>Equipo</TableHead>
                  <TableHead>Ubicación</TableHead>
                  <TableHead>Estado</TableHead>
                  <TableHead>Próximo mantenimiento</TableHead>
                  <TableHead className="pr-4">Vencimiento</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {listaMantenimientos.map((e) => (
                  <TableRow key={e.id}>
                    <TableCell className="pl-4">
                      {e && e.id ? (
                        canViewInventory ? (
                          <Link
                            to="/equipos/$id"
                            params={{ id: encryptUrlParam(e.id) }}
                            className="font-semibold text-amber-600 dark:text-amber-400 hover:underline"
                          >
                            {e.codigo}
                          </Link>
                        ) : (
                          <span className="font-semibold text-foreground">{e.codigo}</span>
                        )
                      ) : (
                        <span className="font-semibold text-muted-foreground">{e?.codigo || "N/A"}</span>
                      )}
                    </TableCell>
                    <TableCell className="font-medium">{e.nombre}</TableCell>
                    <TableCell>{locationName(e.ubicacionId)}</TableCell>
                    <TableCell>
                      <div className="flex flex-col gap-0.5 items-start">
                        <StatusBadge status={e.estado} />
                        {e.estado === "Operativo" && daysUntil(e.proximoMantenimiento) < 0 && (
                          <span className="text-[10px] text-amber-600 dark:text-amber-400 font-medium">
                            Requiere calibración
                          </span>
                        )}
                      </div>
                    </TableCell>
                    <TableCell>{formatDate(e.proximoMantenimiento)}</TableCell>
                    <TableCell className="pr-4">
                      <DueBadge days={daysUntil(e.proximoMantenimiento)} status={e.estado} />
                    </TableCell>
                  </TableRow>
                ))}
                {listaMantenimientos.length === 0 && (
                  <TableRow>
                    <TableCell colSpan={6} className="py-8 text-center text-muted-foreground text-sm">
                      {mantenimientoTab === "proximos"
                        ? "Sin mantenimientos futuros programados en la sede seleccionada."
                        : "Sin mantenimientos vencidos pendientes en la sede seleccionada."}
                    </TableCell>
                  </TableRow>
                )}
              </TableBody>
            </Table>
          </div>
        </CardContent>
      </Card>
    </AppShell>
  );
}
