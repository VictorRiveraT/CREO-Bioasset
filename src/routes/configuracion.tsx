import { createFileRoute, Link } from "@tanstack/react-router";
import { useState } from "react";
import {
  Sun,
  Moon,
  SlidersHorizontal,
  Mail,
  Send,
  ShieldAlert,
} from "lucide-react";
import { AppShell } from "@/components/bioasset/AppShell";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Switch } from "@/components/ui/switch";
import { Label } from "@/components/ui/label";
import { Button } from "@/components/ui/button";
import { useBio } from "@/lib/bioasset/store";
import { fetchApi } from "@/lib/bioasset/apiClient";
import { toast } from "sonner";

export const Route = createFileRoute("/configuracion")({
  head: () => ({
    meta: [
      { title: "Configuración | BIOASSET" },
      { name: "description", content: "Ajustes del sistema y preferencias generales." },
    ],
  }),
  component: ConfiguracionPage,
});

function ConfiguracionPage() {
  const { theme, setTheme, isAdmin, isBiomedico, user, canView, canEdit } = useBio();
  const [sendingQuickReport, setSendingQuickReport] = useState(false);

  // Enviar reporte de prueba inmediato a mi correo
  const handleSendQuickDailyReport = async () => {
    if (!canEdit("reportes")) {
      toast.error("No tienes permisos para emitir reportes.");
      return;
    }
    setSendingQuickReport(true);
    try {
      await fetchApi("/alertas/trigger-daily", { method: "POST" });
      toast.success(`Reporte diario enviado exitosamente a ${user?.email || "tu correo"}.`);
    } catch (err: any) {
      toast.error(err.message || "Error al enviar el reporte diario.");
    } finally {
      setSendingQuickReport(false);
    }
  };

  if (!canView("configuracion")) {
    return (
      <AppShell title="Configuración" description="Ajustes del sistema">
        <div className="flex flex-col items-center justify-center py-16 text-center">
          <div className="rounded-full bg-destructive/10 p-4 text-destructive mb-4">
            <ShieldAlert className="size-10" />
          </div>
          <h2 className="text-xl font-semibold">Acceso restringido</h2>
          <p className="mt-2 text-sm text-muted-foreground max-w-md">
            No tienes permisos para visualizar el módulo de configuración.
          </p>
          <Button asChild className="mt-6" variant="outline">
            <Link to="/">Volver al Inicio</Link>
          </Button>
        </div>
      </AppShell>
    );
  }

  return (
    <AppShell
      title="Configuración"
      description="Ajustes generales del sistema, interfaz y preferencias."
    >
      <div className="space-y-6">
        <div className="grid gap-6 md:grid-cols-2">
          {/* Apariencia */}
          <Card className="shadow-[var(--shadow-card)] transition-all hover:shadow-md">
            <CardHeader>
              <div className="flex items-center gap-2">
                <Sun className="size-5 text-primary" />
                <CardTitle>Apariencia</CardTitle>
              </div>
              <CardDescription>Personaliza el tema visual de la plataforma.</CardDescription>
            </CardHeader>
            <CardContent>
              <div className="flex items-center justify-between rounded-lg border p-4">
                <div className="space-y-0.5">
                  <Label className="text-base font-medium">Modo Oscuro</Label>
                  <p className="text-sm text-muted-foreground">
                    Activa la interfaz oscura para reducir la fatiga visual.
                  </p>
                </div>
                <div className="flex items-center gap-2">
                  <Sun className="size-4 text-muted-foreground" />
                  <Switch
                    checked={theme === "dark"}
                    onCheckedChange={(checked) => setTheme(checked ? "dark" : "light")}
                  />
                  <Moon className="size-4 text-muted-foreground" />
                </div>
              </div>
            </CardContent>
          </Card>

          {/* Controles y Catálogos */}
          {(canView("controles") || canView("ubicaciones")) && (
            <Card className="shadow-[var(--shadow-card)] transition-all hover:shadow-md">
              <CardHeader>
                <div className="flex items-center gap-2">
                  <SlidersHorizontal className="size-5 text-primary" />
                  <CardTitle>Controles y Catálogos</CardTitle>
                </div>
                <CardDescription>Administra los catálogos y referencias maestras.</CardDescription>
              </CardHeader>
              <CardContent className="space-y-3">
                {canView("controles") && (
                  <div className="flex items-center justify-between rounded-lg border p-3.5">
                    <div className="space-y-0.5">
                      <Label className="text-sm font-medium">Módulo de Controles</Label>
                      <p className="text-xs text-muted-foreground">
                        Categorías, estados, marcas, modelos y motivos de traslado.
                      </p>
                    </div>
                    <Button asChild size="sm" variant="outline">
                      <Link to="/controles">Gestionar</Link>
                    </Button>
                  </div>
                )}
                {canView("ubicaciones") && (
                  <div className="flex items-center justify-between rounded-lg border p-3.5">
                    <div className="space-y-0.5">
                      <Label className="text-sm font-medium">Ubicaciones y áreas</Label>
                      <p className="text-xs text-muted-foreground">
                        Pisos, áreas y sedes físicas donde se asignan los activos.
                      </p>
                    </div>
                    <Button asChild size="sm" variant="outline">
                      <Link to="/ubicaciones">Gestionar</Link>
                    </Button>
                  </div>
                )}
              </CardContent>
            </Card>
          )}
        </div>

        {/* Notificaciones y Reportes Manuales */}
        {canView("reportes") && (
          <Card className="shadow-[var(--shadow-card)] transition-all hover:shadow-md">
            <CardHeader>
              <div className="flex items-center gap-2">
                <Mail className="size-5 text-primary" />
                <CardTitle>Notificaciones y Reportes</CardTitle>
              </div>
              <CardDescription>
                Generación y despacho manual de resúmenes operativos por correo electrónico.
              </CardDescription>
            </CardHeader>
            <CardContent className="space-y-4">
              <div className="flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4 rounded-lg border p-4">
                <div className="space-y-0.5">
                  <Label className="text-base font-medium">Reporte Consolidado de tu Sede</Label>
                  <p className="text-sm text-muted-foreground">
                    Envía una copia inmediata del reporte operativo a tu correo ({user?.email || "tu usuario"}).
                  </p>
                </div>
                <Button
                  onClick={handleSendQuickDailyReport}
                  disabled={sendingQuickReport || !canEdit("reportes")}
                  variant="outline"
                  className="gap-2 shrink-0"
                  title={!canEdit("reportes") ? "Requiere permisos de edición en reportes" : undefined}
                >
                  <Send className="size-4" />
                  {sendingQuickReport ? "Enviando..." : "Enviar a mi correo"}
                </Button>
              </div>
            </CardContent>
          </Card>
        )}
      </div>
    </AppShell>
  );
}
