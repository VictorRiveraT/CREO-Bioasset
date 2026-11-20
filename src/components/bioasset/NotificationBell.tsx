import { useState, useMemo, useEffect, useCallback } from "react";
import { useNavigate } from "@tanstack/react-router";
import {
  Bell,
  AlertTriangle,
  Wrench,
  AlertCircle,
  Check,
  ExternalLink,
  Clock,
  CheckCheck,
} from "lucide-react";
import { useBio, daysUntil } from "@/lib/bioasset/store";
import { encryptUrlParam } from "@/lib/bioasset/security";
import { Popover, PopoverTrigger, PopoverContent } from "@/components/ui/popover";
import { Button } from "@/components/ui/button";
import { Badge } from "@/components/ui/badge";
import { toast } from "sonner";

export interface NotificationItem {
  id: string;
  equipoId?: string;
  equipoCodigo?: string;
  equipoNombre?: string;
  titulo: string;
  mensaje: string;
  tipo: "vencido" | "proximo" | "incidencia" | "alerta";
  severidad: "alta" | "media" | "baja";
  fechaTexto: string;
  leido: boolean;
}

const STORAGE_KEY = "bioasset_read_notifications";

export function NotificationBell() {
  const navigate = useNavigate();
  const { db, user } = useBio();
  const [open, setOpen] = useState(false);
  const [readIds, setReadIds] = useState<Set<string>>(() => {
    if (typeof window === "undefined") return new Set();
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      return raw ? new Set(JSON.parse(raw)) : new Set();
    } catch {
      return new Set();
    }
  });

  // QA-070: Sincronización en cliente para persistencia de notificaciones leídas tras F5 / refresh en SSR
  useEffect(() => {
    if (typeof window === "undefined") return;
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      if (raw) {
        const parsed = JSON.parse(raw);
        if (Array.isArray(parsed)) {
          setReadIds(new Set(parsed));
        }
      }
    } catch (e) {
      console.error(e);
    }
  }, []);

  const saveReadIds = (newSet: Set<string>) => {
    setReadIds(newSet);
    if (typeof window !== "undefined") {
      try {
        localStorage.setItem(STORAGE_KEY, JSON.stringify(Array.from(newSet)));
      } catch (e) {
        console.error(e);
      }
    }
  };

  // Helper para verificar si un equipo pertenece a la sede autorizada del usuario
  const isEquipmentInUserSede = useCallback((eq: any) => {
    if (!user) return true;
    const userSedeRaw = (user.sede || "").trim();
    if (
      user.rol?.toLowerCase() === "admin" &&
      (!userSedeRaw || userSedeRaw.toLowerCase().includes("todas"))
    ) {
      return true;
    }
    if (userSedeRaw.toLowerCase().includes("todas")) {
      return true;
    }
    if (!userSedeRaw) return false;

    const primarySede = userSedeRaw.toLowerCase() === "surco" ? "santiago de surco" : userSedeRaw.toLowerCase();

    const loc = db.locations.find((l) => l.id === eq.ubicacionId);
    if (!loc || !loc.sede) return false;

    let eqSede = (loc.sede || "Sede Principal").trim().toLowerCase();
    if (eqSede === "surco") eqSede = "santiago de surco";

    if (
      primarySede === eqSede ||
      primarySede.includes(eqSede) ||
      eqSede.includes(primarySede)
    ) {
      return true;
    }

    try {
      if (user.sedeTemporal && user.sedeTemporal.startsWith("[")) {
        const arr = JSON.parse(user.sedeTemporal);
        return arr.some((x: any) => {
          let s = (x?.sede || "").trim().toLowerCase();
          if (s === "surco") s = "santiago de surco";
          return s === eqSede || s.includes(eqSede) || eqSede.includes(s);
        });
      } else if (user.sedeTemporal && user.sedeTemporal !== "Ninguna" && user.sedeTemporal !== "[]") {
        let s = user.sedeTemporal.trim().toLowerCase();
        if (s === "surco") s = "santiago de surco";
        return s === eqSede || s.includes(eqSede) || eqSede.includes(s);
      }
    } catch (err) {
      console.debug("NotificationBell: Error al parsear sedeTemporal", err);
    }

    return false;
  }, [user, db.locations]);

  // Construir lista dinámica filtrada estrictamente por la SEDE del usuario
  const notifications = useMemo(() => {
    const list: NotificationItem[] = [];

    // 1. Mantenimientos Vencidos o Próximos (excluyendo equipos de baja)
    db.equipment.forEach((e) => {
      if (!e.activo || e.estado === "De baja") return;
      if (!isEquipmentInUserSede(e)) return;

      const days = daysUntil(e.proximoMantenimiento);

      if (days < 0) {
        list.push({
          id: `maint-overdue-${e.id}`,
          equipoId: e.id,
          equipoCodigo: e.codigo,
          equipoNombre: e.nombre,
          titulo: "Mantenimiento Vencido",
          mensaje: `${e.codigo} — ${e.nombre}`,
          tipo: "vencido",
          severidad: "alta",
          fechaTexto: `Vencido hace ${Math.abs(days)} día(s)`,
          leido: readIds.has(`maint-overdue-${e.id}`),
        });
      } else if (days <= 30) {
        list.push({
          id: `maint-due-${e.id}`,
          equipoId: e.id,
          equipoCodigo: e.codigo,
          equipoNombre: e.nombre,
          titulo: "Mantenimiento Próximo",
          mensaje: `${e.codigo} — ${e.nombre}`,
          tipo: "proximo",
          severidad: days <= 7 ? "alta" : "media",
          fechaTexto: `Vence en ${days} día(s)`,
          leido: readIds.has(`maint-due-${e.id}`),
        });
      }
    });

    // 2. Incidencias Abiertas o En Revisión
    db.incidents.forEach((inc) => {
      if (inc.estado === "Cerrada" || inc.estado === "Resuelta") return;
      const eq = db.equipment.find((x) => x.id === (inc.activoId || (inc as any).activo_id));
      if (!eq || !isEquipmentInUserSede(eq)) return;

      list.push({
        id: `inc-${inc.id}`,
        equipoId: inc.activoId || (inc as any).activo_id,
        equipoCodigo: eq.codigo,
        equipoNombre: eq.nombre,
        titulo: `Incidencia ${inc.estado}`,
        mensaje: inc.titulo,
        tipo: "incidencia",
        severidad: "alta",
        fechaTexto: `${eq.codigo} — ${eq.nombre}`,
        leido: readIds.has(`inc-${inc.id}`),
      });
    });

    // 3. Alertas registradas en BD (RabbitMQ / Telemetría)
    (db.alertas || []).forEach((alt) => {
      if (alt.estado === "Atendida" || alt.estado === "Resuelta") return;
      const eq = db.equipment.find((x) => x.id === (alt.activoId || (alt as any).activo_id));
      if (!eq || !isEquipmentInUserSede(eq)) return;

      list.push({
        id: `alt-${alt.id}`,
        equipoId: alt.activoId || (alt as any).activo_id,
        equipoCodigo: eq.codigo,
        equipoNombre: eq.nombre,
        titulo: alt.tipo || "Alerta Crítica",
        mensaje: alt.mensaje,
        tipo: "alerta",
        severidad: (alt.severidad?.toLowerCase() as any) === "alta" ? "alta" : "media",
        fechaTexto: eq.codigo,
        leido: readIds.has(`alt-${alt.id}`),
      });
    });

    // 4. Equipos Fuera de servicio o Inoperativos (QA-061: asegura que equipos inoperativos no se omitan)
    db.equipment.forEach((e) => {
      if (!e.activo || e.estado === "De baja") return;
      if (!isEquipmentInUserSede(e)) return;
      if ((e.estado as string) === "Fuera de servicio" || (e.estado as string) === "Inoperativo") {
        const alreadyInList = list.some((item) => item.equipoId === e.id);
        if (!alreadyInList) {
          list.push({
            id: `eq-down-${e.id}`,
            equipoId: e.id,
            equipoCodigo: e.codigo,
            equipoNombre: e.nombre,
            titulo: "Equipo Fuera de Servicio",
            mensaje: `${e.codigo} — ${e.nombre}`,
            tipo: "alerta",
            severidad: "alta",
            fechaTexto: "Requiere atención técnica",
            leido: readIds.has(`eq-down-${e.id}`),
          });
        }
      }
    });

    return list.sort((a, b) => {
      if (a.leido !== b.leido) return a.leido ? 1 : -1;
      if (a.severidad === "alta" && b.severidad !== "alta") return -1;
      if (a.severidad !== "alta" && b.severidad === "alta") return 1;
      return 0;
    });
  }, [db, readIds, isEquipmentInUserSede]);

  const unreadCount = useMemo(() => {
    return notifications.filter((n) => !n.leido).length;
  }, [notifications]);

  const hasHighSeverity = useMemo(() => {
    return notifications.some((n) => !n.leido && n.severidad === "alta");
  }, [notifications]);

  // Toast al iniciar sesión (1 sola vez por sesión activa de usuario)
  useEffect(() => {
    if (typeof window === "undefined" || !user) return;
    const sessionKey = `bioasset_toast_shown_${user.id}`;
    const alreadyShownInSession = sessionStorage.getItem(sessionKey);

    if (!alreadyShownInSession) {
      const highCount = notifications.filter((n) => n.severidad === "alta" && !n.leido).length;
      if (highCount > 0) {
        toast.warning(
          `Atención ${user.nombre}: Tienes ${highCount} alerta(s) crítica(s) en tu sede`,
          {
            description:
              "Revisa la campanita para atender los mantenimientos o incidencias pendientes.",
            action: {
              label: "Ver Alertas",
              onClick: () => {
                navigate({ to: "/alertas" });
              },
            },
          },
        );
      } else if (unreadCount > 0) {
        toast.info(`Bienvenido ${user.nombre}: Tienes ${unreadCount} notificación(es) en tu sede`, {
          description: "Haz clic en la campanita para ver el resumen de equipos.",
          action: {
            label: "Ver Alertas",
            onClick: () => {
              navigate({ to: "/alertas" });
            },
          },
        });
      } else {
        toast.success(`Bienvenido ${user.nombre}`, {
          description: "Todos los equipos de tu sede operan dentro de los parámetros esperados.",
        });
      }
      sessionStorage.setItem(sessionKey, "true");
    }
  }, [unreadCount, notifications, user, navigate]);

  const handleNotificationClick = (item: NotificationItem) => {
    const next = new Set([...readIds, item.id]);
    saveReadIds(next);
    setOpen(false);

    if (item.equipoId) {
      const encryptedId = encryptUrlParam(item.equipoId);
      navigate({ to: "/equipos/$id", params: { id: encryptedId } });
    } else {
      navigate({ to: "/alertas" });
    }
  };

  const handleMarkAllRead = () => {
    const allIds = new Set([...readIds, ...notifications.map((n) => n.id)]);
    saveReadIds(allIds);
    toast.success("Notificaciones marcadas como leídas");
  };

  return (
    <Popover open={open} onOpenChange={setOpen}>
      <PopoverTrigger asChild>
        <Button
          variant="ghost"
          size="icon"
          className="relative rounded-full text-foreground hover:bg-accent focus-visible:ring-1 shrink-0"
          aria-label="Ver notificaciones de mi sede"
        >
          <Bell className="size-5" />
          {unreadCount > 0 && (
            <span
              className="absolute -top-0.5 -right-0.5 flex size-5 items-center justify-center rounded-full bg-red-600 text-[10px] font-bold text-white shadow-sm whitespace-nowrap"
            >
              {unreadCount > 99 ? "99+" : unreadCount}
            </span>
          )}
        </Button>
      </PopoverTrigger>

      <PopoverContent
        align="end"
        className="w-80 sm:w-[400px] p-0 shadow-xl rounded-xl border border-border bg-card text-card-foreground overflow-hidden"
      >
        {/* Header pulido y ordenado */}
        <div className="border-b bg-muted/40 px-4 py-3 space-y-2">
          <div className="flex items-center justify-between gap-2">
            <div className="flex items-center gap-2 min-w-0">
              <Bell className="size-4 text-primary shrink-0" />
              <h4 className="text-sm font-bold text-foreground truncate">
                Notificaciones de mi Sede
              </h4>
            </div>
            {unreadCount > 0 && (
              <Badge
                variant="destructive"
                className="shrink-0 whitespace-nowrap px-2.5 py-0.5 text-[11px] font-bold rounded-full shadow-xs"
              >
                {unreadCount} nuevas
              </Badge>
            )}
          </div>
          {unreadCount > 0 && (
            <div className="flex justify-end">
              <button
                type="button"
                onClick={handleMarkAllRead}
                className="inline-flex items-center gap-1 text-[11px] text-muted-foreground hover:text-foreground transition-colors font-medium cursor-pointer"
              >
                <CheckCheck className="size-3 text-emerald-600" />
                Marcar todas como leídas
              </button>
            </div>
          )}
        </div>

        {/* Lista de Alertas */}
        <div className="max-h-80 overflow-y-auto divide-y divide-border/60">
          {notifications.length === 0 ? (
            <div className="flex flex-col items-center justify-center py-8 text-center text-muted-foreground">
              <Check className="size-8 text-emerald-500 mb-2" />
              <p className="text-sm font-medium">¡Sin alertas pendientes!</p>
              <p className="text-xs">Todos los equipos de tu sede están al día.</p>
            </div>
          ) : (
            notifications.map((item) => (
              <div
                key={item.id}
                onClick={() => handleNotificationClick(item)}
                className={`group flex items-start gap-3 p-3.5 text-left transition-colors cursor-pointer hover:bg-accent/60 ${
                  !item.leido ? "bg-muted/30 font-medium" : "opacity-75"
                }`}
              >
                {/* Icono por tipo */}
                <div className="mt-0.5 shrink-0">
                  {item.tipo === "vencido" && (
                    <div className="flex size-7 items-center justify-center rounded-full bg-red-100 dark:bg-red-950/60 text-red-600">
                      <AlertTriangle className="size-4" />
                    </div>
                  )}
                  {item.tipo === "proximo" && (
                    <div className="flex size-7 items-center justify-center rounded-full bg-amber-100 dark:bg-amber-950/60 text-amber-600">
                      <Clock className="size-4" />
                    </div>
                  )}
                  {item.tipo === "incidencia" && (
                    <div className="flex size-7 items-center justify-center rounded-full bg-orange-100 dark:bg-orange-950/60 text-orange-600">
                      <Wrench className="size-4" />
                    </div>
                  )}
                  {item.tipo === "alerta" && (
                    <div className="flex size-7 items-center justify-center rounded-full bg-blue-100 dark:bg-blue-950/60 text-blue-600">
                      <AlertCircle className="size-4" />
                    </div>
                  )}
                </div>

                {/* Contenido */}
                <div className="flex-1 min-w-0">
                  <div className="flex items-center justify-between gap-2">
                    <p className="text-xs font-bold text-foreground truncate">{item.titulo}</p>
                    <span className="text-[10px] text-muted-foreground whitespace-nowrap shrink-0">
                      {item.fechaTexto}
                    </span>
                  </div>
                  <p className="text-xs text-foreground/90 mt-0.5 truncate">{item.mensaje}</p>
                  {item.equipoCodigo && (
                    <span className="inline-flex items-center gap-1 mt-1 text-[11px] text-primary font-medium group-hover:underline">
                      Ir al equipo <ExternalLink className="size-3" />
                    </span>
                  )}
                </div>

                {/* Indicador no leído */}
                {!item.leido && <span className="size-2 rounded-full bg-red-600 shrink-0 mt-1.5" />}
              </div>
            ))
          )}
        </div>

        {/* Footer */}
        <div className="border-t p-2.5 bg-muted/20 text-center">
          <Button
            variant="ghost"
            size="sm"
            className="w-full text-xs text-primary font-semibold hover:bg-primary/10"
            onClick={() => {
              setOpen(false);
              navigate({ to: "/alertas" });
            }}
          >
            Ver todas las alertas y mantenimientos
          </Button>
        </div>
      </PopoverContent>
    </Popover>
  );
}
