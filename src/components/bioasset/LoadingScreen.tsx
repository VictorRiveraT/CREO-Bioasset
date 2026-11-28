import { useEffect, useState } from "react";
import { useRouterState } from "@tanstack/react-router";
import { Activity, Boxes, Loader2, Sparkles } from "lucide-react";
import { cn } from "@/lib/utils";
import { Card, CardContent, CardHeader } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";

interface SplashScreenProps {
  message?: string;
  submessage?: string;
  className?: string;
}

const DEFAULT_MESSAGES = [
  "Iniciando plataforma BIOASSET...",
  "Conectando con servicios de inventario...",
  "Sincronizando trazabilidad y alertas...",
  "Verificando accesos y módulos...",
  "Optimizando indicadores clínicos...",
];

/**
 * Pantalla de carga principal / Splash Screen con identidad corporativa de CREO+ BIOASSET.
 * Diseño biomédico elegante, pulso ECG y transiciones fluidas.
 */
export function SystemSplashScreen({
  message,
  submessage = "Sistema Inteligente de Gestión y Trazabilidad de Equipos Biomédicos",
  className,
}: SplashScreenProps) {
  const [currentMessageIndex, setCurrentMessageIndex] = useState(0);

  useEffect(() => {
    if (message) return;
    const interval = setInterval(() => {
      setCurrentMessageIndex((prev) => (prev + 1) % DEFAULT_MESSAGES.length);
    }, 2400);
    return () => clearInterval(interval);
  }, [message]);

  const activeMessage = message || DEFAULT_MESSAGES[currentMessageIndex];

  return (
    <div
      className={cn(
        "fixed inset-0 z-[9999] flex flex-col items-center justify-center bg-background/95 backdrop-blur-md transition-all duration-300 select-none",
        className,
      )}
      role="status"
      aria-live="polite"
      aria-label="Cargando sistema BIOASSET"
    >
      {/* Fondo sutil con brillo radial amber corporativo */}
      <div className="absolute inset-0 bg-[radial-gradient(ellipse_at_center,_var(--tw-gradient-stops))] from-[#f2b705]/10 via-background/40 to-background pointer-events-none" />

      <div className="relative z-10 flex flex-col items-center text-center px-4 max-w-md w-full animate-in fade-in duration-500">
        {/* Contenedor del ícono biomédico con pulso */}
        <div className="relative mb-6 flex size-20 items-center justify-center rounded-2xl bg-gradient-to-br from-[#f2b705]/20 via-[#f2b705]/10 to-transparent border border-[#f2b705]/30 shadow-xl shadow-[#f2b705]/10">
          <Activity className="size-10 text-[#f2b705] animate-pulse" />
          <span className="absolute -inset-1 rounded-2xl border border-[#f2b705]/30 animate-ping opacity-30 pointer-events-none" />
        </div>

        {/* Tipografía oficial Creo+ BIOASSET */}
        <div className="text-4xl font-extrabold tracking-tight text-foreground flex items-center justify-center gap-0.5">
          <span>Creo</span>
          <span className="text-[#f2b705] font-black text-5xl leading-none -mt-1">+</span>
        </div>

        <div className="inline-flex items-center gap-1.5 px-2.5 py-0.5 rounded-full bg-[#f2b705]/15 border border-[#f2b705]/30 text-[#f2b705] font-bold text-xs tracking-wider uppercase mt-1 mb-2">
          <Sparkles className="size-3" />
          <span>BIOASSET</span>
        </div>

        <p className="text-xs text-muted-foreground font-medium max-w-xs leading-relaxed">
          {submessage}
        </p>

        {/* Gráfico vectorial ECG animado (Heartbeat Waveform) */}
        <div className="w-56 h-12 my-6 flex items-center justify-center overflow-hidden">
          <svg
            className="w-full h-full stroke-[#f2b705] drop-shadow-[0_0_8px_rgba(242,183,5,0.4)]"
            viewBox="0 0 240 40"
            fill="none"
            xmlns="http://www.w3.org/2000/svg"
          >
            <path
              d="M0,20 L45,20 L58,8 L68,32 L78,14 L88,26 L98,20 L135,20 L148,4 L158,36 L168,16 L178,24 L188,20 L240,20"
              strokeWidth="2.5"
              strokeLinecap="round"
              strokeLinejoin="round"
              className="animate-ecg-draw"
            />
          </svg>
        </div>

        {/* Barra de progreso indeterminada con acento ámbar */}
        <div className="w-64 h-1.5 bg-muted/80 rounded-full overflow-hidden relative shadow-inner">
          <div className="absolute inset-y-0 bg-gradient-to-r from-[#f2b705]/40 via-[#f2b705] to-[#f2b705]/40 rounded-full animate-indeterminate-bar w-2/5" />
        </div>

        {/* Mensaje de estado dinámico */}
        <div className="mt-4 flex items-center justify-center gap-2 text-xs text-muted-foreground min-h-[1.5rem]">
          <span className="size-1.5 rounded-full bg-[#f2b705] animate-ping shrink-0" />
          <span className="font-mono transition-opacity duration-300">
            {activeMessage}
          </span>
        </div>
      </div>
    </div>
  );
}

/**
 * Barra de progreso superior ultrafina y brillante tipo NProgress.
 * Se activa automáticamente durante cambios de ruta en TanStack Router.
 */
export function RouteProgressBar() {
  const isLoading = useRouterState({
    select: (s) => s.status === "pending" || s.isLoading,
  });

  const [visible, setVisible] = useState(false);
  const [progress, setProgress] = useState(0);

  useEffect(() => {
    let timer: any;
    if (isLoading) {
      setVisible(true);
      setProgress(15);
      timer = setInterval(() => {
        setProgress((prev) => {
          if (prev >= 85) return prev;
          const inc = Math.max(1, (90 - prev) * 0.1);
          return Math.min(85, prev + inc);
        });
      }, 150);
    } else if (visible) {
      setProgress(100);
      const hideTimeout = setTimeout(() => {
        setVisible(false);
        setProgress(0);
      }, 250);
      return () => {
        clearTimeout(hideTimeout);
        if (timer) clearInterval(timer);
      };
    }

    return () => {
      if (timer) clearInterval(timer);
    };
  }, [isLoading, visible]);

  if (!visible && progress === 0) return null;

  return (
    <div
      className="fixed top-0 left-0 right-0 z-[99999] h-[3px] bg-transparent pointer-events-none overflow-hidden"
      aria-hidden="true"
    >
      <div
        className="h-full bg-gradient-to-r from-[#f2b705] via-amber-400 to-[#f2b705] shadow-[0_0_10px_#f2b705] transition-all duration-200 ease-out"
        style={{
          width: `${progress}%`,
          opacity: visible ? 1 : 0,
        }}
      />
    </div>
  );
}

/**
 * Skeleton estético para pantallas completas cuando una ruta carga en segundo plano.
 */
export function PageLoadingSkeleton({ title = "Cargando módulo..." }: { title?: string }) {
  return (
    <div className="flex-1 space-y-6 p-4 md:p-6 lg:p-8 animate-in fade-in duration-300">
      {/* Header Skeleton */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4">
        <div className="space-y-2">
          <Skeleton className="h-8 w-48 sm:w-64" />
          <Skeleton className="h-4 w-72 sm:w-96" />
        </div>
        <div className="flex items-center gap-2">
          <Skeleton className="h-9 w-28" />
          <Skeleton className="h-9 w-32" />
        </div>
      </div>

      {/* KPI Cards Skeleton */}
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        {[1, 2, 3, 4].map((i) => (
          <Card key={i} className="shadow-[var(--shadow-card)]">
            <CardContent className="flex items-center gap-4 py-5">
              <Skeleton className="size-11 rounded-lg" />
              <div className="space-y-2 flex-1">
                <Skeleton className="h-3.5 w-24" />
                <Skeleton className="h-7 w-16" />
              </div>
            </CardContent>
          </Card>
        ))}
      </div>

      {/* Filters Bar Skeleton */}
      <Card className="shadow-[var(--shadow-card)]">
        <CardContent className="py-4">
          <div className="grid gap-3 sm:grid-cols-2 md:grid-cols-4">
            <Skeleton className="h-9 w-full" />
            <Skeleton className="h-9 w-full" />
            <Skeleton className="h-9 w-full" />
            <Skeleton className="h-9 w-full" />
          </div>
        </CardContent>
      </Card>

      {/* Table Skeleton */}
      <Card className="shadow-[var(--shadow-card)]">
        <CardHeader className="py-4 border-b">
          <div className="flex items-center justify-between">
            <div className="flex items-center gap-2">
              <Loader2 className="size-4 animate-spin text-[#f2b705]" />
              <span className="text-sm font-medium text-muted-foreground">{title}</span>
            </div>
            <Skeleton className="h-4 w-20" />
          </div>
        </CardHeader>
        <CardContent className="p-0">
          <TableLoadingSkeleton rows={6} />
        </CardContent>
      </Card>
    </div>
  );
}

/**
 * Skeleton reutilizable para tablas de datos.
 */
export function TableLoadingSkeleton({ rows = 5, cols = 5 }: { rows?: number; cols?: number }) {
  return (
    <div className="w-full divide-y divide-border/60">
      {/* Table header skeleton */}
      <div className="flex items-center px-4 py-3 bg-muted/30 gap-4">
        {Array.from({ length: cols }).map((_, i) => (
          <Skeleton key={`th-${i}`} className="h-4 flex-1" />
        ))}
      </div>
      {/* Table rows skeleton */}
      {Array.from({ length: rows }).map((_, r) => (
        <div key={`tr-${r}`} className="flex items-center px-4 py-3.5 gap-4">
          {Array.from({ length: cols }).map((_, c) => (
            <Skeleton
              key={`td-${r}-${c}`}
              className={cn(
                "h-4 flex-1",
                c === 0 && "max-w-[120px] font-semibold",
                c === cols - 1 && "max-w-[80px]",
              )}
            />
          ))}
        </div>
      ))}
    </div>
  );
}

/**
 * Skeleton de detalle de equipo biomédico (equipos.$id.tsx).
 */
export function EquipmentDetailSkeleton() {
  return (
    <div className="flex-1 space-y-6 p-4 md:p-6 lg:p-8 animate-in fade-in duration-300">
      {/* Top Header & Actions */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4 pb-4 border-b">
        <div className="space-y-2">
          <div className="flex items-center gap-2">
            <Skeleton className="h-5 w-24 rounded-full" />
            <Skeleton className="h-5 w-28 rounded-full" />
          </div>
          <Skeleton className="h-8 w-64 sm:w-80" />
          <Skeleton className="h-4 w-40" />
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <Skeleton className="h-9 w-28" />
          <Skeleton className="h-9 w-32" />
          <Skeleton className="h-9 w-24" />
        </div>
      </div>

      {/* Main Grid: Card info + Tech specs */}
      <div className="grid gap-6 md:grid-cols-3">
        {/* Left Column (Details) */}
        <div className="md:col-span-2 space-y-6">
          <Card className="shadow-[var(--shadow-card)]">
            <CardHeader>
              <div className="flex items-center gap-2">
                <Boxes className="size-4 text-[#f2b705]" />
                <Skeleton className="h-5 w-40" />
              </div>
            </CardHeader>
            <CardContent className="grid gap-4 sm:grid-cols-2">
              {[1, 2, 3, 4, 5, 6].map((i) => (
                <div key={i} className="space-y-1.5 p-3 rounded-lg bg-muted/20 border border-border/40">
                  <Skeleton className="h-3.5 w-20" />
                  <Skeleton className="h-5 w-36" />
                </div>
              ))}
            </CardContent>
          </Card>

          {/* Maintenance History Card Skeleton */}
          <Card className="shadow-[var(--shadow-card)]">
            <CardHeader>
              <Skeleton className="h-5 w-52" />
            </CardHeader>
            <CardContent>
              <TableLoadingSkeleton rows={3} cols={4} />
            </CardContent>
          </Card>
        </div>

        {/* Right Column: Photo & QR preview */}
        <div className="space-y-6">
          <Card className="shadow-[var(--shadow-card)]">
            <CardHeader>
              <Skeleton className="h-5 w-32" />
            </CardHeader>
            <CardContent className="flex flex-col items-center">
              <Skeleton className="size-48 rounded-xl mb-4" />
              <Skeleton className="h-4 w-36 mb-2" />
              <Skeleton className="h-9 w-full mt-2" />
            </CardContent>
          </Card>

          <Card className="shadow-[var(--shadow-card)]">
            <CardHeader>
              <Skeleton className="h-5 w-28" />
            </CardHeader>
            <CardContent className="space-y-3">
              <Skeleton className="h-4 w-full" />
              <Skeleton className="h-4 w-3/4" />
              <Skeleton className="h-8 w-full mt-2" />
            </CardContent>
          </Card>
        </div>
      </div>
    </div>
  );
}

/**
 * Skeleton para vista pública de QR (qr.$id.tsx).
 */
export function PublicQrSkeleton() {
  return (
    <div className="min-h-screen bg-muted/30 p-4 sm:p-8 flex flex-col items-center justify-center animate-in fade-in duration-300">
      <div className="w-full max-w-md space-y-5">
        {/* Header Skeleton */}
        <div className="flex items-center justify-between pb-2 border-b">
          <div className="space-y-1">
            <div className="flex items-center gap-1">
              <Skeleton className="h-6 w-16" />
              <span className="text-[#f2b705] font-black text-xl">+</span>
            </div>
            <Skeleton className="h-3 w-28" />
          </div>
          <Skeleton className="h-8 w-24" />
        </div>

        {/* Main Card Skeleton */}
        <Card className="shadow-lg border-primary/20">
          <CardHeader className="text-center items-center pb-3">
            <div className="size-12 rounded-xl bg-muted flex items-center justify-center mb-2">
              <Loader2 className="size-6 animate-spin text-[#f2b705]" />
            </div>
            <Skeleton className="h-6 w-48 mb-2" />
            <Skeleton className="h-4 w-32" />
          </CardHeader>
          <CardContent className="space-y-4">
            <div className="flex justify-center my-2">
              <Skeleton className="size-40 rounded-xl" />
            </div>
            <div className="space-y-2">
              {[1, 2, 3, 4].map((i) => (
                <div key={i} className="flex justify-between py-1.5 border-b border-border/40 text-xs">
                  <Skeleton className="h-3.5 w-24" />
                  <Skeleton className="h-3.5 w-32" />
                </div>
              ))}
            </div>
            <Skeleton className="h-10 w-full rounded-md mt-4" />
          </CardContent>
        </Card>
      </div>
    </div>
  );
}

/**
 * Mini spinner estético para botones y micro-interacciones.
 */
export function ButtonSpinner({ className }: { className?: string }) {
  return <Loader2 className={cn("size-4 animate-spin shrink-0", className)} />;
}
