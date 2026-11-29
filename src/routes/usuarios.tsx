import { createFileRoute, Navigate } from "@tanstack/react-router";

import { toast } from "sonner";

import { AppShell } from "@/components/bioasset/AppShell";

import { Badge } from "@/components/ui/badge";

import { Button } from "@/components/ui/button";

import { Card, CardContent, CardHeader } from "@/components/ui/card";

import {
  AlertDialog,
  AlertDialogAction,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from "@/components/ui/alert-dialog";

import {
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableHeader,
  TableRow,
} from "@/components/ui/table";

import { useBio, DEFAULT_PERMISSIONS, formatDate } from "@/lib/bioasset/store";

import { fetchApi } from "@/lib/bioasset/apiClient";

import type { UserPermissions, Role } from "@/lib/bioasset/types";

import { useState, useMemo, useEffect } from "react";

import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  DialogTrigger,
} from "@/components/ui/dialog";

import { Input } from "@/components/ui/input";

import { Label } from "@/components/ui/label";

import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";

import { Switch } from "@/components/ui/switch";
import { Checkbox } from "@/components/ui/checkbox";
import { Textarea } from "@/components/ui/textarea";

import {
  Pencil,
  Trash2,
  Power,
  PowerOff,
  MoreHorizontal,
  Search,
  Eye,
  EyeOff,
  X,
  ChevronLeft,
  ChevronRight,
  ChevronsLeft,
  ChevronsRight,
  CalendarClock,
  Clock,
  Calendar,
  Mail,
  CheckCircle,
  Send,
  Building,
  Loader2,
  Users,
  Upload,
  CheckSquare,
  GraduationCap,
} from "lucide-react";

import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuItem,
  DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu";

export interface ReportConfigItem {
  id: string;
  usuarioId: string;
  nombre: string;
  email: string;
  rol: string;
  sede: string;
  sedeTemporal?: string;
  permisos: string;
  activo: boolean;
  horaEnvio: string;
  frecuencia: string;
  diaSemana: number;
  diaMes: number;
  incluirKpis: boolean;
  incluirAlertas: boolean;
  incluirMantenimientos: boolean;
  ultimoEnvio: string | null;
  fechaCreacion: string;
  fechaModificacion: string;
}

const DIAS_SEMANA: { [key: number]: string } = {
  1: "Lunes",
  2: "Martes",
  3: "Miércoles",
  4: "Jueves",
  5: "Viernes",
  6: "Sábado",
  7: "Domingo",
};

function formatHora(h: string) {
  if (!h) return "05:00 a. m.";
  const parts = h.split(":");
  if (parts.length < 2) return h;
  let hh = parseInt(parts[0] || "0", 10);
  const mm = parts[1];
  const ampm = hh >= 12 ? "p. m." : "a. m.";
  if (hh === 0) hh = 12;
  else if (hh > 12) hh -= 12;
  return `${hh.toString().padStart(2, "0")}:${mm} ${ampm}`;
}

function formatFrecuencia(f: string, diaSemana?: number, diaMes?: number) {
  const norm = (f || "Diario").toLowerCase();
  if (norm === "laborables") return "Lunes a Viernes (Días laborables)";
  if (norm === "semanal") return `Semanal (Cada ${DIAS_SEMANA[diaSemana || 1] || "Lunes"})`;
  if (norm === "mensual") return `Mensual (Día ${diaMes || 1} de cada mes)`;
  return "Todos los días (Diario)";
}

export const Route = createFileRoute("/usuarios")({
  head: () => ({
    meta: [{ title: "Usuarios | BIOASSET" }],
  }),

  component: UsuariosPage,
});

function UsuariosPage() {
  const { db, isAdmin, isAuditor, toggleUser, user, addUser, addUsersBulk, deleteUsersBulk } = useBio();

  const [open, setOpen] = useState(false);

  // Estados de configuraciones de reportes por usuario
  const [reportConfigs, setReportConfigs] = useState<Record<string, ReportConfigItem>>({});
  const [loadingReports, setLoadingReports] = useState(false);

  const loadReportConfigs = async () => {
    try {
      setLoadingReports(true);
      const res = await fetchApi("/alertas/reportes-config");
      const list: ReportConfigItem[] = res.configuraciones || [];
      const map: Record<string, ReportConfigItem> = {};
      list.forEach((item) => {
        map[item.usuarioId] = item;
      });
      setReportConfigs(map);
    } catch (err) {
      console.error("Error al cargar configuraciones de reportes:", err);
    } finally {
      setLoadingReports(false);
    }
  };

  useEffect(() => {
    if (isAdmin) {
      loadReportConfigs();
    }
  }, [isAdmin]);

  const [nombre, setNombre] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [showPassword, setShowPassword] = useState(false);
  const [rol, setRol] = useState<Role>("asistencial");
  const [sede, setSede] = useState(user?.sede || "Todas");
  const [clase, setClase] = useState("");
  const [accesoHasta, setAccesoHasta] = useState("");
  const [sedeTemporal, setSedeTemporal] = useState("Ninguna");
  const [sedeTemporalHasta, setSedeTemporalHasta] = useState("");
  const [accesosExtra, setAccesosExtra] = useState<{ sede: string; hasta: string }[]>([]);
  const [permisos, setPermisos] = useState<UserPermissions>(DEFAULT_PERMISSIONS.asistencial);

  // Paginación
  const PAGE_SIZE = 10;
  const [currentPage, setCurrentPage] = useState(1);

  // Filters
  const [search, setSearch] = useState("");
  const [filterRol, setFilterRol] = useState("todos");
  const [filterClase, setFilterClase] = useState("todas");

  const isGlobalUser =
    ((user?.rol || "").toLowerCase() === "admin" &&
      (!(user?.sede) || (user?.sede || "").toLowerCase().includes("todas"))) ||
    (user?.sede || "").toLowerCase().includes("todas");

  const [filterSede, setFilterSede] = useState(
    isGlobalUser ? "todas" : (user?.sede || "todas"),
  );

  const sedesList = Array.from(new Set(db.locations.map((l) => l.sede))).filter(Boolean);

  const clasesList = useMemo(() => {
    const set = new Set<string>();
    db.users.forEach((u) => {
      if (u.clase && u.clase.trim()) set.add(u.clase.trim());
    });
    return Array.from(set).sort();
  }, [db.users]);

  // Estados para Carga Masiva
  const [bulkOpen, setBulkOpen] = useState(false);
  const [bulkRawText, setBulkRawText] = useState("");
  const [bulkDefaultRol, setBulkDefaultRol] = useState("estudiante");
  const [bulkDefaultClase, setBulkDefaultClase] = useState("");
  const [bulkDefaultSede, setBulkDefaultSede] = useState(isGlobalUser ? "Todas" : (user?.sede || "Todas"));
  const [bulkDefaultPassword, setBulkDefaultPassword] = useState("Bioasset2026!");
  const [bulkUsers, setBulkUsers] = useState<Array<{ email: string; nombre: string; rol: string; clase: string; sede: string }>>([]);
  const [bulkPreviewMode, setBulkPreviewMode] = useState(false);
  const [bulkSubmitting, setBulkSubmitting] = useState(false);

  // Estados para Selección y Eliminación Masiva
  const [selectedUserIds, setSelectedUserIds] = useState<string[]>([]);
  const [bulkDeleteConfirmOpen, setBulkDeleteConfirmOpen] = useState(false);
  const [bulkDeleting, setBulkDeleting] = useState(false);

  const handleRoleChange = (r: string) => {
    setRol(r as Role);
    setPermisos(DEFAULT_PERMISSIONS[r as Role]);
  };

  const handleAddUser = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!nombre || !email || !password || !rol) return;

    try {
      await addUser({
        nombre,
        email,
        password,
        rol,
        emailVerified: false,
        permisos,
        sede: sede || "Todas",
        clase: clase ? clase.trim() : undefined,
        accesoHasta: accesoHasta ? new Date(accesoHasta).toISOString() : undefined,
        sedeTemporal: JSON.stringify(accesosExtra),
        sedeTemporalHasta: undefined,
      });

      toast.success("Usuario registrado exitosamente");
      setOpen(false);
      setNombre("");
      setEmail("");
      setPassword("");
      setRol("asistencial");
      setSede(user?.sede || "Todas");
      setClase("");
      setAccesoHasta("");
      setSedeTemporal("Ninguna");
      setSedeTemporalHasta("");
    } catch (err: any) {
      toast.error(err.message || "Ocurrió un error al registrar el usuario");
    }
  };

  const handleParseBulkText = () => {
    if (!bulkRawText.trim()) return;
    const matches = bulkRawText.match(/[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}/g) || [];
    if (matches.length === 0) {
      toast.error("No se detectaron correos electrónicos válidos en el texto pegado.");
      return;
    }
    const uniqueEmails = Array.from(new Set(matches.map((e) => e.toLowerCase().trim())));
    if (uniqueEmails.length > 100) {
      toast.warning(`Se detectaron ${uniqueEmails.length} correos. Se procesarán los primeros 100.`);
    }
    const finalEmails = uniqueEmails.slice(0, 100);

    const parsed = finalEmails.map((email) => {
      const prefix = email.split("@")[0] || "";
      const nameParts = prefix.split(/[._-]+/).filter(Boolean);
      const guessedName =
        nameParts
          .map((p) => p.charAt(0).toUpperCase() + p.slice(1).toLowerCase())
          .join(" ") || prefix;

      return {
        email,
        nombre: guessedName,
        rol: bulkDefaultRol,
        clase: bulkDefaultClase.trim(),
        sede: bulkDefaultSede,
      };
    });

    setBulkUsers(parsed);
    setBulkPreviewMode(true);
  };

  const updateBulkUserRow = (index: number, field: string, value: string) => {
    setBulkUsers((prev) => {
      const copy = [...prev];
      if (copy[index]) {
        copy[index] = { ...copy[index], [field]: value } as any;
      }
      return copy;
    });
  };

  const removeBulkUserRow = (index: number) => {
    setBulkUsers((prev) => prev.filter((_, i) => i !== index));
  };

  const resetBulkState = () => {
    setBulkRawText("");
    setBulkPreviewMode(false);
    setBulkUsers([]);
  };

  const handleSubmitBulk = async () => {
    if (bulkUsers.length === 0) return;
    try {
      setBulkSubmitting(true);
      const res = await addUsersBulk({
        usuarios: bulkUsers,
        defaultRol: bulkDefaultRol,
        defaultSede: bulkDefaultSede,
        defaultClase: bulkDefaultClase.trim() || undefined,
        defaultPassword: bulkDefaultPassword,
      });

      const creados = res?.creados ?? 0;
      const existentes = res?.existentes?.length ?? 0;

      if (creados > 0) {
        toast.success(`Carga masiva completada: ${creados} usuario(s) registrado(s) exitosamente.${existentes > 0 ? ` (${existentes} correos ya existían)` : ""}`);
      } else if (existentes > 0) {
        toast.info(`Los ${existentes} correos ya se encontraban registrados en el sistema.`);
      } else {
        toast.warning("No se registraron usuarios nuevos.");
      }

      setBulkOpen(false);
      resetBulkState();
    } catch (err: any) {
      toast.error(err.message || "Error al registrar usuarios masivamente.");
    } finally {
      setBulkSubmitting(false);
    }
  };

  const handleConfirmBulkDelete = async () => {
    if (selectedUserIds.length === 0) return;
    try {
      setBulkDeleting(true);
      const res = await deleteUsersBulk(selectedUserIds);
      const eliminados = res?.eliminados ?? 0;
      const desactivados = res?.desactivadosPorHistorial ?? 0;
      const omitidos = (res?.omitidosPropiaCuenta ?? 0) + (res?.omitidosSinPermiso ?? 0);

      toast.success(
        `Eliminación completada: ${eliminados} cuentas eliminadas${
          desactivados > 0 ? `, ${desactivados} desactivadas para proteger la trazabilidad hospitalaria` : ""
        }${omitidos > 0 ? `, ${omitidos} omitidas (propia cuenta o fuera de sede)` : ""}.`
      );

      setSelectedUserIds([]);
      setBulkDeleteConfirmOpen(false);
    } catch (err: any) {
      toast.error(err.message || "Error al eliminar usuarios en lote.");
    } finally {
      setBulkDeleting(false);
    }
  };

  const filteredUsers = useMemo(() => {
    return db.users.filter((u) => {
      const matchSearch =
        u.nombre.toLowerCase().includes(search.toLowerCase()) ||
        u.email.toLowerCase().includes(search.toLowerCase()) ||
        (u.clase && u.clase.toLowerCase().includes(search.toLowerCase()));

      const matchRol = filterRol === "todos" || u.rol === filterRol;

      const matchSede =
        filterSede === "todas" ||
        u.sede === filterSede ||
        (!u.sede && filterSede === "Todas") ||
        u.sedeTemporal === filterSede;

      const matchClase =
        filterClase === "todas" ||
        (filterClase === "sin_clase" ? !u.clase : u.clase === filterClase);

      return matchSearch && matchRol && matchSede && matchClase;
    });
  }, [db.users, search, filterRol, filterSede, filterClase]);

  // Resetear a página 1 al cambiar filtros o búsqueda
  useEffect(() => {
    setCurrentPage(1);
  }, [search, filterRol, filterSede, filterClase]);

  // Paginación: Cálculos
  const totalPages = Math.max(1, Math.ceil(filteredUsers.length / PAGE_SIZE));
  const currentPageClamped = Math.min(Math.max(1, currentPage), totalPages);
  const startIndex = (currentPageClamped - 1) * PAGE_SIZE;
  const endIndex = Math.min(startIndex + PAGE_SIZE, filteredUsers.length);
  const pagedUsers = filteredUsers.slice(startIndex, endIndex);

  const selectableUsersOnPage = useMemo(() => {
    return pagedUsers.filter((u) => {
      if (u.id === user?.id) return false;
      const isSuper = (u.rol === "admin" || (u.rol as string) === "administrador") && (!u.sede || u.sede.includes("Todas"));
      if (isSuper && !isGlobalUser) return false;
      return true;
    });
  }, [pagedUsers, user?.id, isGlobalUser]);

  const isAllSelected = selectableUsersOnPage.length > 0 && selectableUsersOnPage.every((u) => selectedUserIds.includes(u.id));

  const toggleSelectAll = () => {
    if (isAllSelected) {
      setSelectedUserIds((prev) => prev.filter((id) => !selectableUsersOnPage.some((u) => u.id === id)));
    } else {
      const newIds = Array.from(new Set([...selectedUserIds, ...selectableUsersOnPage.map((u) => u.id)]));
      setSelectedUserIds(newIds);
    }
  };

  const toggleSelectUser = (id: string) => {
    setSelectedUserIds((prev) =>
      prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]
    );
  };

  const pageNumbers = useMemo(() => {
    if (totalPages <= 5) {
      return Array.from({ length: totalPages }, (_, i) => i + 1);
    }
    if (currentPageClamped <= 3) {
      return [1, 2, 3, 4, "...", totalPages];
    }
    if (currentPageClamped >= totalPages - 2) {
      return [1, "...", totalPages - 3, totalPages - 2, totalPages - 1, totalPages];
    }
    return [1, "...", currentPageClamped - 1, currentPageClamped, currentPageClamped + 1, "...", totalPages];
  }, [totalPages, currentPageClamped]);

  if (user && !isAdmin && !isAuditor) {
    return <Navigate to="/" replace />;
  }

  return (
    <AppShell
      title="Usuarios"

      description="Personal autorizado del sistema"

      actions={
        isAdmin && (
          <div className="flex items-center gap-2">
            <Button
              variant="outline"
              onClick={() => {
                resetBulkState();
                setBulkOpen(true);
              }}
              className="gap-2 border-[#f2b705]/50 text-[#b48000] dark:text-[#f2b705] hover:bg-[#f2b705]/10 font-medium"
            >
              <Upload className="size-4" />
              Carga masiva
            </Button>

            <Dialog open={open} onOpenChange={setOpen}>
              <DialogTrigger asChild>
                <Button>+ Registrar usuario</Button>
              </DialogTrigger>

              <DialogContent>
                <form onSubmit={handleAddUser}>
                  <DialogHeader>
                    <DialogTitle>Registrar usuario</DialogTitle>
                    <DialogDescription>Cree un nuevo usuario para el sistema.</DialogDescription>
                  </DialogHeader>

                  <div className="grid gap-4 py-4 overflow-y-auto max-h-[65vh] px-1">
                    <div className="grid gap-2">
                      <Label htmlFor="nombre">Nombre completo</Label>
                      <Input
                        id="nombre"
                        value={nombre}
                        onChange={(e) => setNombre(e.target.value)}
                        required
                      />
                    </div>

                    <div className="grid gap-2">
                      <Label htmlFor="email">Correo electrónico</Label>
                      <Input
                        id="email"
                        type="email"
                        value={email}
                        onChange={(e) => setEmail(e.target.value)}
                        required
                      />
                    </div>

                    <div className="grid gap-2">
                      <Label htmlFor="password">Contraseña temporal</Label>
                      <div className="relative w-full">
                        <Input
                          id="password"
                          type={showPassword ? "text" : "password"}
                          value={password}
                          onChange={(e) => setPassword(e.target.value)}
                          required
                          className="pr-10"
                        />
                        <button
                          type="button"
                          onClick={() => setShowPassword(!showPassword)}
                          className="absolute right-3 top-1/2 -translate-y-1/2 text-muted-foreground hover:text-foreground"
                        >
                          {showPassword ? <EyeOff size={16} /> : <Eye size={16} />}
                        </button>
                      </div>
                    </div>

                    <div className="grid grid-cols-2 gap-4">
                      <div className="grid gap-2">
                        <Label htmlFor="rol">Rol</Label>
                        <Select value={rol} onValueChange={handleRoleChange} required>
                          <SelectTrigger>
                            <SelectValue />
                          </SelectTrigger>
                          <SelectContent>
                            <SelectItem value="admin">Administrador</SelectItem>
                            <SelectItem value="biomedico">Biomédico</SelectItem>
                            <SelectItem value="asistencial">Asistencial</SelectItem>
                            <SelectItem value="auditor">Auditor</SelectItem>
                            <SelectItem value="estudiante">Estudiante</SelectItem>
                          </SelectContent>
                        </Select>
                      </div>

                      <div className="grid gap-2">
                        <Label htmlFor="sede">Sede Principal</Label>
                        <Select value={sede} onValueChange={setSede}>
                          <SelectTrigger>
                            <SelectValue />
                          </SelectTrigger>
                          <SelectContent>
                            {user?.sede === "Todas" && (
                              <SelectItem value="Todas">Todas las sedes</SelectItem>
                            )}
                            {sedesList.map((s) => (
                              <SelectItem key={s} value={s as string}>
                                {s}
                              </SelectItem>
                            ))}
                          </SelectContent>
                        </Select>
                      </div>
                    </div>

                    <div className="grid gap-2">
                      <Label htmlFor="clase">Clase / Curso / Periodo (Opcional)</Label>
                      <Input
                        id="clase"
                        value={clase}
                        onChange={(e) => setClase(e.target.value)}
                        placeholder="Ej: Bioinstrumentación 2027-2"
                      />
                    </div>

                    {isGlobalUser && (
                      <div className="grid gap-2 p-3 bg-muted rounded-md">
                        <Label className="font-semibold">Accesos Temporales Adicionales</Label>
                        {accesosExtra.map((acceso, idx) => (
                          <div
                            key={idx}
                            className="flex items-center gap-2 mb-2 p-2 bg-background rounded border"
                          >
                            <span className="flex-1 text-sm">{acceso.sede}</span>
                            <span className="text-xs text-muted-foreground">Hasta: {formatDate(acceso.hasta)}</span>
                            <button
                              type="button"
                              onClick={() => setAccesosExtra(accesosExtra.filter((_, i) => i !== idx))}
                              className="text-red-500 hover:text-red-700 font-bold px-2 cursor-pointer"
                            >
                              X
                            </button>
                          </div>
                        ))}

                        <div className="grid grid-cols-12 gap-2 mt-2">
                          <div className="col-span-5">
                            <Select value={sedeTemporal} onValueChange={setSedeTemporal}>
                              <SelectTrigger className="h-8 text-xs">
                                <SelectValue placeholder="Sede" />
                              </SelectTrigger>
                              <SelectContent>
                                <SelectItem value="Ninguna">Ninguna</SelectItem>
                                {user?.sede === "Todas" && (
                                  <SelectItem value="Todas">Todas las sedes</SelectItem>
                                )}
                                {sedesList.map((s) => (
                                  <SelectItem key={s} value={s as string}>
                                    {s}
                                  </SelectItem>
                                ))}
                              </SelectContent>
                            </Select>
                          </div>

                          <div className="col-span-5">
                            <Input
                              type="date"
                              value={sedeTemporalHasta}
                              onChange={(e) => setSedeTemporalHasta(e.target.value)}
                              className="h-8 text-xs"
                              disabled={sedeTemporal === "Ninguna"}
                            />
                          </div>

                          <div className="col-span-2">
                            <button
                              type="button"
                              disabled={sedeTemporal === "Ninguna" || !sedeTemporalHasta}
                              className="w-full h-8 bg-blue-600 text-white rounded text-xs disabled:opacity-50 cursor-pointer"
                              onClick={() => {
                                setAccesosExtra([
                                  ...accesosExtra,
                                  { sede: sedeTemporal, hasta: sedeTemporalHasta },
                                ]);
                                setSedeTemporal("Ninguna");
                                setSedeTemporalHasta("");
                              }}
                            >
                              Agregar
                            </button>
                          </div>
                        </div>
                      </div>
                    )}

                    <div className="grid gap-2">
                      <Label htmlFor="accesoHasta">Expiración de Cuenta (Opcional)</Label>
                      <Input
                        id="accesoHasta"
                        type="date"
                        value={accesoHasta}
                        onChange={(e) => setAccesoHasta(e.target.value)}
                      />
                    </div>

                    <div className="col-span-full pt-4">
                      <Label>Permisos Granulares (Sobrescribir por defecto)</Label>
                      <div className="mt-2 border rounded-md overflow-hidden text-sm">
                        <table className="w-full text-left">
                          <thead className="bg-muted">
                            <tr>
                              <th className="px-3 py-2 font-medium">Módulo</th>
                              <th className="px-3 py-2 font-medium text-center">Ver</th>
                              <th className="px-3 py-2 font-medium text-center">Editar</th>
                            </tr>
                          </thead>
                          <tbody className="divide-y">
                            {(Object.keys(permisos) as Array<keyof UserPermissions>).map((k) => (
                              <tr key={k}>
                                <td className="px-3 py-2 capitalize">{k}</td>
                                <td className="px-3 py-2 text-center">
                                  <input
                                    type="checkbox"
                                    checked={permisos[k]?.view ?? false}
                                    onChange={(e) =>
                                      setPermisos({
                                        ...permisos,
                                        [k]: { ...(permisos[k] || { view: false, edit: false }), view: e.target.checked },
                                      })
                                    }
                                  />
                                </td>
                                <td className="px-3 py-2 text-center">
                                  <input
                                    type="checkbox"
                                    checked={permisos[k]?.edit ?? false}
                                    onChange={(e) =>
                                      setPermisos({
                                        ...permisos,
                                        [k]: { ...(permisos[k] || { view: false, edit: false }), edit: e.target.checked },
                                      })
                                    }
                                  />
                                </td>
                              </tr>
                            ))}
                          </tbody>
                        </table>
                      </div>
                    </div>
                  </div>

                  <DialogFooter>
                    <Button type="button" variant="outline" onClick={() => setOpen(false)}>
                      Cancelar
                    </Button>
                    <Button type="submit">Registrar</Button>
                  </DialogFooter>
                </form>
              </DialogContent>
            </Dialog>

            {/* Modal de Carga Masiva */}
            <Dialog open={bulkOpen} onOpenChange={(val) => { setBulkOpen(val); if (!val) resetBulkState(); }}>
              <DialogContent className="max-w-4xl max-h-[90vh] overflow-hidden flex flex-col">
                <DialogHeader>
                  <DialogTitle className="flex items-center gap-2">
                    <Users className="size-5 text-[#f2b705]" />
                    Carga Masiva de Usuarios y Estudiantes
                  </DialogTitle>
                  <DialogDescription>
                    Pega hasta 100 correos electrónicos separados por comas, saltos de línea o espacios. Por defecto se asignarán con el rol estudiante, con opción de personalizar rol, sede y clase individualmente.
                  </DialogDescription>
                </DialogHeader>

                {!bulkPreviewMode ? (
                  <div className="space-y-4 py-2 overflow-y-auto pr-1">
                    <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 p-3 bg-muted/40 rounded-lg border">
                      <div className="space-y-1">
                        <Label className="text-xs font-semibold">Rol por Defecto</Label>
                        <Select value={bulkDefaultRol} onValueChange={setBulkDefaultRol}>
                          <SelectTrigger className="h-8 text-xs">
                            <SelectValue />
                          </SelectTrigger>
                          <SelectContent>
                            <SelectItem value="estudiante">🎓 Estudiante (Recomendado)</SelectItem>
                            <SelectItem value="biomedico">Biomédico</SelectItem>
                            <SelectItem value="asistencial">Asistencial</SelectItem>
                            <SelectItem value="auditor">Auditor</SelectItem>
                            {isGlobalUser && <SelectItem value="admin">Administrador</SelectItem>}
                          </SelectContent>
                        </Select>
                      </div>

                      <div className="space-y-1">
                        <Label className="text-xs font-semibold">Clase / Curso / Periodo</Label>
                        <Input
                          value={bulkDefaultClase}
                          onChange={(e) => setBulkDefaultClase(e.target.value)}
                          placeholder="Ej: Bioinstrumentación 2027-2"
                          className="h-8 text-xs"
                        />
                      </div>

                      <div className="space-y-1">
                        <Label className="text-xs font-semibold">Sede</Label>
                        <Select value={bulkDefaultSede} onValueChange={setBulkDefaultSede}>
                          <SelectTrigger className="h-8 text-xs">
                            <SelectValue />
                          </SelectTrigger>
                          <SelectContent>
                            {isGlobalUser && <SelectItem value="Todas">Todas las sedes</SelectItem>}
                            {sedesList.map((s) => (
                              <SelectItem key={s} value={s as string}>{s}</SelectItem>
                            ))}
                          </SelectContent>
                        </Select>
                      </div>
                    </div>

                    <div className="space-y-2">
                      <div className="flex items-center justify-between">
                        <Label className="text-sm font-semibold">
                          Pegar correos electrónicos (hasta 100)
                        </Label>
                        <span className="text-xs text-muted-foreground">
                          Separados por comas, saltos de línea o espacios
                        </span>
                      </div>
                      <Textarea
                        value={bulkRawText}
                        onChange={(e) => setBulkRawText(e.target.value)}
                        placeholder={"estudiante1@upch.pe, estudiante2@upch.pe\nestudiante3@upch.pe\nestudiante4@upch.pe"}
                        className="font-mono text-xs min-h-[180px]"
                      />
                    </div>

                    <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                      <div className="space-y-1">
                        <Label className="text-xs font-semibold">Contraseña Inicial por Defecto</Label>
                        <Input
                          value={bulkDefaultPassword}
                          onChange={(e) => setBulkDefaultPassword(e.target.value)}
                          placeholder="Bioasset2026!"
                          className="h-8 text-xs font-mono"
                        />
                        <p className="text-[11px] text-muted-foreground">
                          Se aplicará a todos los usuarios creados en este lote.
                        </p>
                      </div>
                    </div>

                    <DialogFooter className="pt-2">
                      <Button variant="outline" onClick={() => setBulkOpen(false)}>
                        Cancelar
                      </Button>
                      <Button
                        onClick={handleParseBulkText}
                        disabled={!bulkRawText.trim()}
                        className="gap-2 bg-[#f2b705] hover:bg-[#d9a404] text-black font-semibold"
                      >
                        Procesar y Vista Previa <ChevronRight className="size-4" />
                      </Button>
                    </DialogFooter>
                  </div>
                ) : (
                  <div className="space-y-3 py-2 overflow-hidden flex flex-col flex-1">
                    <div className="flex flex-wrap items-center justify-between gap-2 bg-muted/50 p-2.5 rounded-lg border">
                      <div className="flex items-center gap-2">
                        <Badge variant="secondary" className="font-semibold text-xs bg-amber-500/10 text-amber-700 dark:text-amber-400 border border-amber-500/30">
                          {bulkUsers.length} usuario(s) detectados
                        </Badge>
                        <span className="text-xs text-muted-foreground">
                          Puedes editar nombres, roles o sedes individuales antes de confirmar.
                        </span>
                      </div>
                      <Button
                        size="sm"
                        variant="ghost"
                        onClick={() => setBulkPreviewMode(false)}
                        className="text-xs h-7 gap-1"
                      >
                        <ChevronLeft className="size-3.5" /> Volver a editar lista
                      </Button>
                    </div>

                    <div className="flex-1 overflow-y-auto border rounded-lg max-h-[48vh]">
                      <Table>
                        <TableHeader className="sticky top-0 bg-background z-10 shadow-sm">
                          <TableRow className="text-xs">
                            <TableHead className="w-[30px]">#</TableHead>
                            <TableHead>Correo</TableHead>
                            <TableHead>Nombre Sugerido</TableHead>
                            <TableHead className="w-[130px]">Rol</TableHead>
                            <TableHead className="w-[170px]">Clase / Curso</TableHead>
                            <TableHead className="w-[130px]">Sede</TableHead>
                            <TableHead className="w-[40px] text-center"></TableHead>
                          </TableRow>
                        </TableHeader>
                        <TableBody>
                          {bulkUsers.map((item, idx) => (
                            <TableRow key={idx} className="text-xs">
                              <TableCell className="text-muted-foreground font-mono">{idx + 1}</TableCell>
                              <TableCell className="font-mono text-[11px] text-slate-700 dark:text-slate-300">
                                {item.email}
                              </TableCell>
                              <TableCell>
                                <Input
                                  value={item.nombre}
                                  onChange={(e) => updateBulkUserRow(idx, "nombre", e.target.value)}
                                  className="h-7 text-xs"
                                />
                              </TableCell>
                              <TableCell>
                                <Select
                                  value={item.rol}
                                  onValueChange={(val) => updateBulkUserRow(idx, "rol", val)}
                                >
                                  <SelectTrigger className="h-7 text-xs">
                                    <SelectValue />
                                  </SelectTrigger>
                                  <SelectContent>
                                    <SelectItem value="estudiante">Estudiante</SelectItem>
                                    <SelectItem value="biomedico">Biomédico</SelectItem>
                                    <SelectItem value="asistencial">Asistencial</SelectItem>
                                    <SelectItem value="auditor">Auditor</SelectItem>
                                    {isGlobalUser && <SelectItem value="admin">Admin</SelectItem>}
                                  </SelectContent>
                                </Select>
                              </TableCell>
                              <TableCell>
                                <Input
                                  value={item.clase}
                                  onChange={(e) => updateBulkUserRow(idx, "clase", e.target.value)}
                                  placeholder="Curso..."
                                  className="h-7 text-xs"
                                />
                              </TableCell>
                              <TableCell>
                                <Select
                                  value={item.sede}
                                  onValueChange={(val) => updateBulkUserRow(idx, "sede", val)}
                                >
                                  <SelectTrigger className="h-7 text-xs">
                                    <SelectValue />
                                  </SelectTrigger>
                                  <SelectContent>
                                    {isGlobalUser && <SelectItem value="Todas">Todas</SelectItem>}
                                    {sedesList.map((s) => (
                                      <SelectItem key={s} value={s as string}>{s}</SelectItem>
                                    ))}
                                  </SelectContent>
                                </Select>
                              </TableCell>
                              <TableCell className="text-center">
                                <Button
                                  size="icon"
                                  variant="ghost"
                                  onClick={() => removeBulkUserRow(idx)}
                                  className="h-7 w-7 text-destructive hover:bg-destructive/10"
                                  title="Quitar"
                                >
                                  <X className="size-3.5" />
                                </Button>
                              </TableCell>
                            </TableRow>
                          ))}
                        </TableBody>
                      </Table>
                    </div>

                    <DialogFooter className="pt-2">
                      <Button variant="outline" onClick={() => setBulkOpen(false)} disabled={bulkSubmitting}>
                        Cancelar
                      </Button>
                      <Button
                        onClick={handleSubmitBulk}
                        disabled={bulkUsers.length === 0 || bulkSubmitting}
                        className="gap-2 bg-[#f2b705] hover:bg-[#d9a404] text-black font-semibold"
                      >
                        {bulkSubmitting ? (
                          <>
                            <Loader2 className="size-4 animate-spin" /> Registrando usuarios...
                          </>
                        ) : (
                          <>
                            <CheckCircle className="size-4" /> Registrar {bulkUsers.length} usuario(s)
                          </>
                        )}
                      </Button>
                    </DialogFooter>
                  </div>
                )}
              </DialogContent>
            </Dialog>
          </div>
        )
      }
    >
      <Card className="shadow-[var(--shadow-card)]">
        <CardHeader className="p-4 sm:p-6 pb-4 border-b">
          <div className="flex flex-col sm:flex-row gap-4">
            <div className="relative flex-1">
              <Search className="absolute left-2.5 top-2.5 h-4 w-4 text-muted-foreground" />
              <Input
                placeholder="Buscar por nombre, correo o clase..."
                className="pl-8"
                value={search}
                onChange={(e) => setSearch(e.target.value)}
              />
            </div>

            <div className="grid grid-cols-2 sm:grid-cols-3 gap-2 sm:flex sm:gap-3">
              <Select value={filterRol} onValueChange={setFilterRol}>
                <SelectTrigger className="w-full sm:w-[150px]">
                  <SelectValue placeholder="Rol" />
                </SelectTrigger>
                <SelectContent>
                  <SelectItem value="todos">Todos los roles</SelectItem>
                  <SelectItem value="admin">Administrador</SelectItem>
                  <SelectItem value="biomedico">Biomédico</SelectItem>
                  <SelectItem value="asistencial">Asistencial</SelectItem>
                  <SelectItem value="auditor">Auditor</SelectItem>
                  <SelectItem value="estudiante">Estudiante</SelectItem>
                </SelectContent>
              </Select>

              <Select value={filterClase} onValueChange={setFilterClase}>
                <SelectTrigger className="w-full sm:w-[170px]">
                  <SelectValue placeholder="Clase / Periodo" />
                </SelectTrigger>
                <SelectContent>
                  <SelectItem value="todas">Todas las clases</SelectItem>
                  <SelectItem value="sin_clase">(Sin clase asignada)</SelectItem>
                  {clasesList.map((c) => (
                    <SelectItem key={c} value={c}>
                      🎓 {c}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>

              <Select value={filterSede} onValueChange={setFilterSede}>
                <SelectTrigger className="w-full sm:w-[150px]">
                  <SelectValue placeholder="Sede" />
                </SelectTrigger>
                <SelectContent>
                  {isGlobalUser && <SelectItem value="todas">Todas las sedes</SelectItem>}
                  {isGlobalUser && <SelectItem value="Todas">Sede: Todas</SelectItem>}
                  {sedesList.map((s) => (
                    <SelectItem key={s} value={s as string}>
                      {s}
                    </SelectItem>
                  ))}
                </SelectContent>
              </Select>

              {(search || filterRol !== "todos" || filterClase !== "todas" || (isGlobalUser ? filterSede !== "todas" : filterSede !== user?.sede)) && (
                <Button
                  variant="ghost"
                  size="sm"
                  onClick={() => {
                    setSearch("");
                    setFilterRol("todos");
                    setFilterClase("todas");
                    setFilterSede(isGlobalUser ? "todas" : (user?.sede || "todas"));
                    setCurrentPage(1);
                  }}
                  className="h-9 px-2 text-xs text-muted-foreground hover:text-foreground shrink-0"
                >
                  <X className="mr-1 size-3.5" /> Limpiar
                </Button>
              )}

              {loadingReports && (
                <div className="flex items-center gap-1.5 px-2 text-xs text-muted-foreground animate-pulse shrink-0">
                  <Loader2 className="size-3.5 animate-spin text-[#f2b705]" />
                  <span className="hidden sm:inline">Cargando reportes...</span>
                </div>
              )}
            </div>
          </div>
        </CardHeader>

        <CardContent className="p-0">
          <div className="overflow-x-auto">
            <Table className="min-w-[850px]">
              <TableHeader>
                <TableRow className="bg-muted/30">
                  {isAdmin && (
                    <TableHead className="w-[40px] pl-4 pr-1">
                      <Checkbox
                        checked={isAllSelected}
                        onCheckedChange={toggleSelectAll}
                        aria-label="Seleccionar todos"
                      />
                    </TableHead>
                  )}
                  <TableHead className={isAdmin ? "" : "pl-4"}>Nombre / Correo</TableHead>
                  <TableHead>Rol</TableHead>
                  <TableHead>Clase / Curso</TableHead>
                  <TableHead>Sede</TableHead>
                  <TableHead>Mantenimientos</TableHead>
                  <TableHead>Estado</TableHead>
                  {isAdmin && <TableHead className="text-right pr-4">Acciones</TableHead>}
                </TableRow>
              </TableHeader>

              <TableBody>
                {pagedUsers.map((u) => (
                  <UserRow
                    key={u.id}
                    userItem={u}
                    sedesList={sedesList}
                    reportConfig={reportConfigs[u.id]}
                    onReloadReports={loadReportConfigs}
                    isSelected={selectedUserIds.includes(u.id)}
                    onToggleSelect={() => toggleSelectUser(u.id)}
                    selectable={selectableUsersOnPage.some((s) => s.id === u.id)}
                  />
                ))}
                {filteredUsers.length === 0 && (
                  <TableRow>
                    <TableCell colSpan={isAdmin ? 8 : 6} className="py-10 text-center text-muted-foreground">
                      No se encontraron usuarios con los filtros aplicados.
                    </TableCell>
                  </TableRow>
                )}
              </TableBody>
            </Table>
          </div>

          {/* Barra de Paginación (Máximo 10 registros por página) */}
          <div className="flex flex-col sm:flex-row items-center justify-between gap-3 px-6 py-3.5 border-t bg-card/60">
            <div className="text-xs text-muted-foreground">
              {filteredUsers.length === 0 ? (
                "0 usuarios"
              ) : (
                <>
                  Mostrando <strong className="text-foreground font-semibold">{startIndex + 1}</strong> -{" "}
                  <strong className="text-foreground font-semibold">{endIndex}</strong> de{" "}
                  <strong className="text-foreground font-semibold">{filteredUsers.length}</strong> usuarios
                  {filteredUsers.length !== (db.users?.length || 0) && (
                    <span className="ml-1 text-muted-foreground">({db.users?.length || 0} totales)</span>
                  )}
                </>
              )}
            </div>

            {totalPages > 1 && (
              <div className="flex items-center gap-1.5">
                <Button
                  variant="outline"
                  size="sm"
                  onClick={() => setCurrentPage(1)}
                  disabled={currentPageClamped <= 1}
                  className="h-8 w-8 p-0"
                  title="Primera página"
                >
                  <ChevronsLeft className="size-4" />
                </Button>

                <Button
                  variant="outline"
                  size="sm"
                  onClick={() => setCurrentPage((p) => Math.max(1, p - 1))}
                  disabled={currentPageClamped <= 1}
                  className="h-8 px-2 text-xs font-medium"
                >
                  <ChevronLeft className="size-3.5 mr-1" /> Anterior
                </Button>

                <div className="flex items-center gap-1">
                  {pageNumbers.map((p, idx) =>
                    typeof p === "number" ? (
                      <Button
                        key={p}
                        variant={p === currentPageClamped ? "default" : "outline"}
                        size="sm"
                        onClick={() => setCurrentPage(p)}
                        className={`h-8 w-8 p-0 text-xs font-semibold ${
                          p === currentPageClamped ? "shadow-xs" : ""
                        }`}
                      >
                        {p}
                      </Button>
                    ) : (
                      <span key={`ellipsis-${idx}`} className="px-1 text-xs text-muted-foreground select-none">
                        ...
                      </span>
                    )
                  )}
                </div>

                <Button
                  variant="outline"
                  size="sm"
                  onClick={() => setCurrentPage((p) => Math.min(totalPages, p + 1))}
                  disabled={currentPageClamped >= totalPages}
                  className="h-8 px-2 text-xs font-medium"
                >
                  Siguiente <ChevronRight className="size-3.5 ml-1" />
                </Button>

                <Button
                  variant="outline"
                  size="sm"
                  onClick={() => setCurrentPage(totalPages)}
                  disabled={currentPageClamped >= totalPages}
                  className="h-8 w-8 p-0"
                  title="Última página"
                >
                  <ChevronsRight className="size-4" />
                </Button>
              </div>
            )}
          </div>
        </CardContent>
      </Card>

      {/* Barra flotante de acciones masivas */}
      {selectedUserIds.length > 0 && (
        <div className="fixed bottom-6 left-1/2 -translate-x-1/2 z-50 flex items-center gap-3 bg-slate-900/95 backdrop-blur text-white px-5 py-3 rounded-xl shadow-2xl border border-slate-700 animate-in fade-in slide-in-from-bottom-4">
          <div className="flex items-center gap-2 text-sm font-medium">
            <CheckSquare className="size-4 text-[#f2b705]" />
            <span>{selectedUserIds.length} seleccionado(s)</span>
          </div>
          <div className="h-4 w-px bg-slate-700 mx-1" />
          <Button
            size="sm"
            variant="ghost"
            onClick={() => setSelectedUserIds([])}
            className="text-slate-300 hover:text-white hover:bg-slate-800 text-xs h-8"
          >
            Deseleccionar
          </Button>
          <Button
            size="sm"
            variant="destructive"
            onClick={() => setBulkDeleteConfirmOpen(true)}
            className="gap-1.5 text-xs h-8 bg-red-600 hover:bg-red-700 text-white font-medium shadow"
          >
            <Trash2 className="size-3.5" />
            Eliminar seleccionados
          </Button>
        </div>
      )}

      {/* AlertDialog para Eliminación Masiva */}
      <AlertDialog open={bulkDeleteConfirmOpen} onOpenChange={setBulkDeleteConfirmOpen}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle className="flex items-center gap-2 text-destructive">
              <Trash2 className="size-5" />
              ¿Eliminar {selectedUserIds.length} cuenta(s) seleccionada(s)?
            </AlertDialogTitle>
            <AlertDialogDescription className="space-y-2 pt-2">
              <p>
                Esta acción procesará la eliminación en lote de los usuarios seleccionados respetando los permisos de tu sede.
              </p>
              <p className="p-2.5 bg-amber-500/10 border border-amber-500/20 text-amber-800 dark:text-amber-300 rounded text-xs">
                🛡️ <strong>Garantía de Auditoría Hospitalaria:</strong> Si algún usuario cuenta con registros de mantenimientos, movimientos o incidencias clínicas, su cuenta se desactivará automáticamente para preservar intacta la trazabilidad y autoría médica.
              </p>
            </AlertDialogDescription>
          </AlertDialogHeader>
          <AlertDialogFooter>
            <AlertDialogCancel disabled={bulkDeleting}>Cancelar</AlertDialogCancel>
            <AlertDialogAction
              onClick={handleConfirmBulkDelete}
              disabled={bulkDeleting}
              className="bg-destructive text-destructive-foreground hover:bg-destructive/90"
            >
              {bulkDeleting ? (
                <>
                  <Loader2 className="size-4 animate-spin mr-2" /> Eliminando...
                </>
              ) : (
                "Confirmar eliminación"
              )}
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>
    </AppShell>
  );
}

function UserRow({
  userItem,
  sedesList,
  reportConfig,
  onReloadReports,
  isSelected = false,
  onToggleSelect,
  selectable = false,
}: {
  userItem: any;
  sedesList: any[];
  reportConfig?: ReportConfigItem;
  onReloadReports: () => void;
  isSelected?: boolean;
  onToggleSelect?: () => void;
  selectable?: boolean;
}) {
  const { db, user: currentUser, toggleUser, updateUser, deleteUser, isAdmin } = useBio();

  const isSuperAdmin =
    (userItem.rol === "admin" || userItem.rol === "administrador") &&
    (!userItem.sede || userItem.sede === "Todas" || userItem.sede.toLowerCase().includes("todas"));

  const isGlobalAdmin =
    ((currentUser?.rol || "").toLowerCase() === "admin" &&
      (!(currentUser?.sede) || (currentUser?.sede || "").toLowerCase().includes("todas"))) ||
    (currentUser?.sede || "").toLowerCase().includes("todas");

  const defaultP = DEFAULT_PERMISSIONS[userItem.rol as keyof typeof DEFAULT_PERMISSIONS] || {};
  const actualP = userItem.permisos || defaultP;
  const extraP: string[] = [];
  const revokedP: string[] = [];

  (Object.keys(actualP) as Array<keyof typeof actualP>).forEach((mod) => {
    const defView = (defaultP as any)[mod]?.view || false;
    const defEdit = (defaultP as any)[mod]?.edit || false;
    const actView = (actualP as any)[mod]?.view || false;
    const actEdit = (actualP as any)[mod]?.edit || false;

    const modName = String(mod);
    if (actView && !defView) extraP.push(`${modName} (ver)`);
    if (!actView && defView) revokedP.push(`${modName} (ver)`);
    if (actEdit && !defEdit) extraP.push(`${modName} (editar)`);
    if (!actEdit && defEdit) revokedP.push(`${modName} (editar)`);
  });

  const isSelf = userItem.id === currentUser?.id;

  const [editOpen, setEditOpen] = useState(false);

  const [deleteOpen, setDeleteOpen] = useState(false);

  // Estados para Modal de Programación de Reportes Automáticos (Requisito 5:00 a.m. por defecto)
  const [reportModalOpen, setReportModalOpen] = useState(false);
  const [savingReportModal, setSavingReportModal] = useState(false);
  const [sendingTestReport, setSendingTestReport] = useState(false);

  const [reportActivo, setReportActivo] = useState(reportConfig?.activo ?? true);
  const [reportHoraEnvio, setReportHoraEnvio] = useState(reportConfig?.horaEnvio || "05:00");
  const [reportFrecuencia, setReportFrecuencia] = useState(reportConfig?.frecuencia || "Diario");
  const [reportDiaSemana, setReportDiaSemana] = useState(reportConfig?.diaSemana || 1);
  const [reportDiaMes, setReportDiaMes] = useState(reportConfig?.diaMes || 1);
  const [reportIncluirKpis, setReportIncluirKpis] = useState(reportConfig?.incluirKpis !== false);
  const [reportIncluirAlertas, setReportIncluirAlertas] = useState(reportConfig?.incluirAlertas !== false);
  const [reportIncluirMantenimientos, setReportIncluirMantenimientos] = useState(
    reportConfig?.incluirMantenimientos !== false,
  );

  useEffect(() => {
    if (reportModalOpen) {
      if (reportConfig) {
        setReportActivo(reportConfig.activo ?? true);
        setReportHoraEnvio(reportConfig.horaEnvio || "05:00");
        setReportFrecuencia(reportConfig.frecuencia || "Diario");
        setReportDiaSemana(reportConfig.diaSemana || 1);
        setReportDiaMes(reportConfig.diaMes || 1);
        setReportIncluirKpis(reportConfig.incluirKpis !== false);
        setReportIncluirAlertas(reportConfig.incluirAlertas !== false);
        setReportIncluirMantenimientos(reportConfig.incluirMantenimientos !== false);
      } else {
        setReportActivo(true);
        setReportHoraEnvio("05:00");
        setReportFrecuencia("Diario");
        setReportDiaSemana(1);
        setReportDiaMes(1);
        setReportIncluirKpis(true);
        setReportIncluirAlertas(true);
        setReportIncluirMantenimientos(true);
      }
    }
  }, [reportModalOpen, reportConfig]);

  const handleSaveReportConfig = async () => {
    setSavingReportModal(true);
    try {
      const payload = {
        id: reportConfig?.id,
        usuarioId: userItem.id,
        activo: reportActivo,
        horaEnvio: reportHoraEnvio || "05:00",
        frecuencia: reportFrecuencia || "Diario",
        diaSemana: reportDiaSemana,
        diaMes: reportDiaMes,
        incluirKpis: reportIncluirKpis,
        incluirAlertas: reportIncluirAlertas,
        incluirMantenimientos: reportIncluirMantenimientos,
      };

      await fetchApi("/alertas/reportes-config", {
        method: "POST",
        body: JSON.stringify(payload),
      });

      toast.success(`Programación de reporte guardada para ${userItem.nombre}`);
      setReportModalOpen(false);
      onReloadReports();
    } catch (err: any) {
      toast.error(err.message || "Error al guardar la programación");
    } finally {
      setSavingReportModal(false);
    }
  };

  const handleSendTestReport = async () => {
    setSendingTestReport(true);
    try {
      await fetchApi(`/alertas/reportes-config/trigger/${userItem.id}`, { method: "POST" });
      toast.success(`Reporte de prueba enviado exitosamente a ${userItem.email || userItem.nombre}`);
      onReloadReports();
    } catch (err: any) {
      toast.error(err.message || "Error al enviar reporte de prueba");
    } finally {
      setSendingTestReport(false);
    }
  };

  const [nombre, setNombre] = useState(userItem.nombre);

  const [email, setEmail] = useState(userItem.email);

  const [password, setPassword] = useState("");

  const [showPassword, setShowPassword] = useState(false);

  const [rol, setRol] = useState<Role>(userItem.rol as Role);

  const [isResetting, setIsResetting] = useState(false);

  const handleForceReset = async () => {
    setIsResetting(true);
    try {
      await fetchApi(`/auth/usuarios/${userItem.id}/force-reset`, { method: "POST" });
      toast.success("Se forzó el restablecimiento y se envió un correo al usuario.");
    } catch (err: any) {
      toast.error(err.message || "Error al forzar restablecimiento");
    }
    setIsResetting(false);
  };

  const [sede, setSede] = useState(userItem.sede || "Todas");
  const [accesoHasta, setAccesoHasta] = useState(
    userItem.accesoHasta ? userItem.accesoHasta.substring(0, 10) : "",
  );
  const initialAccesos = (() => {
    try {
      if (userItem.sedeTemporal && userItem.sedeTemporal.startsWith("[")) {
        return JSON.parse(userItem.sedeTemporal);
      } else if (userItem.sedeTemporal && userItem.sedeTemporal !== "Ninguna") {
        return [
          {
            sede: userItem.sedeTemporal,
            hasta: userItem.sedeTemporalHasta ? userItem.sedeTemporalHasta.substring(0, 10) : "",
          },
        ];
      }
    } catch {
      // Ignorar error de parsing si el formato es texto plano
    }
    return [];
  })();
  const [accesosExtra, setAccesosExtra] =
    useState<{ sede: string; hasta: string }[]>(initialAccesos);
  const [sedeTemporal, setSedeTemporal] = useState("Ninguna");
  const [sedeTemporalHasta, setSedeTemporalHasta] = useState("");
  const [clase, setClase] = useState(userItem.clase || "");

  const [permisos, setPermisos] = useState<UserPermissions>(
    userItem.permisos || DEFAULT_PERMISSIONS[userItem.rol as Role],
  );

  useEffect(() => {
    if (editOpen) {
      setNombre(userItem.nombre);
      setEmail(userItem.email);
      setPassword("");
      setRol(userItem.rol as Role);
      setSede(userItem.sede || "Todas");
      setClase(userItem.clase || "");
      setAccesoHasta(userItem.accesoHasta ? userItem.accesoHasta.substring(0, 10) : "");
      let parsedExtra = [];
      try {
        if (userItem.sedeTemporal && userItem.sedeTemporal.startsWith("[")) {
          parsedExtra = JSON.parse(userItem.sedeTemporal);
        } else if (userItem.sedeTemporal && userItem.sedeTemporal !== "Ninguna") {
          parsedExtra = [
            {
              sede: userItem.sedeTemporal,
              hasta: userItem.sedeTemporalHasta ? userItem.sedeTemporalHasta.substring(0, 10) : "",
            },
          ];
        }
      } catch {
        // Ignorar error de parsing si el formato es texto plano
      }
      setAccesosExtra(parsedExtra);
      setSedeTemporal("Ninguna");
      setSedeTemporalHasta("");
      setPermisos(userItem.permisos || DEFAULT_PERMISSIONS[userItem.rol as Role]);
    }
  }, [editOpen, userItem]);

  const handleEditRoleChange = (r: string) => {
    setRol(r as Role);
    setPermisos(DEFAULT_PERMISSIONS[r as Role]);
  };

  const handleEditUser = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!nombre || !email || !rol) return;
    try {
      // Prevención estricta de escalada de privilegios:
      // Si el usuario se edita a sí mismo, se congelan su rol, sede, accesos temporales,
      // expiración de cuenta y permisos asignados por administración.
      // Si no es administrador global, tampoco puede alterar accesos temporales ni sedes.
      const finalRol = isSelf ? userItem.rol : rol;
      const finalSede = isSelf || !isGlobalAdmin ? (userItem.sede || "Todas") : (sede || "Todas");
      const finalSedeTemporal =
        isSelf || !isGlobalAdmin ? userItem.sedeTemporal : JSON.stringify(accesosExtra);
      const finalAccesoHasta =
        isSelf || !isGlobalAdmin
          ? userItem.accesoHasta
          : accesoHasta
            ? new Date(accesoHasta).toISOString()
            : undefined;
      const finalPermisos = isSelf ? userItem.permisos : permisos;

      await updateUser(userItem.id, {
        nombre,
        email,
        password,
        rol: finalRol,
        permisos: finalPermisos,
        sede: finalSede,
        clase: clase ? clase.trim() : null,
        accesoHasta: finalAccesoHasta,
        sedeTemporal: finalSedeTemporal,
        sedeTemporalHasta: undefined,
      });
      toast.success("Usuario actualizado exitosamente");
      setEditOpen(false);
    } catch (err: any) {
      toast.error(err.message || "Ocurrió un error al actualizar");
    }
  };

  return (
    <>
      <TableRow className={isSelected ? "bg-amber-500/10 dark:bg-amber-500/15" : undefined}>
        {isAdmin && (
          <TableCell className="w-[40px] pl-4 pr-1">
            {selectable ? (
              <Checkbox
                checked={isSelected}
                onCheckedChange={() => onToggleSelect && onToggleSelect()}
                aria-label={`Seleccionar ${userItem.nombre}`}
              />
            ) : (
              <div className="w-4 h-4" />
            )}
          </TableCell>
        )}
        <TableCell>
          <div className="font-medium">{userItem.nombre}</div>
          <div className="text-xs text-muted-foreground">{userItem.email}</div>
        </TableCell>

        <TableCell>
          <div className="capitalize font-medium">{userItem.rol}</div>
          {(extraP.length > 0 || revokedP.length > 0) && (
            <div className="flex flex-col mt-1 space-y-0.5">
              {extraP.map((p) => (
                <span key={p} className="text-xs text-blue-600 dark:text-blue-400 capitalize">
                  +{p}
                </span>
              ))}
              {revokedP.map((p) => (
                <span key={p} className="text-xs text-red-600 dark:text-red-400 capitalize">
                  -{p}
                </span>
              ))}
            </div>
          )}
        </TableCell>

        <TableCell>
          {userItem.clase ? (
            <span className="inline-flex items-center gap-1 text-xs font-medium bg-amber-500/10 text-amber-700 dark:text-amber-400 border border-amber-500/20 px-2 py-0.5 rounded-full">
              <GraduationCap className="size-3" />
              {userItem.clase}
            </span>
          ) : (
            <span className="text-xs text-muted-foreground italic">General</span>
          )}
        </TableCell>

        <TableCell>
          <div className="font-medium">{userItem.sede || "Todas"}</div>

          {(() => {
            try {
              if (userItem.sedeTemporal && userItem.sedeTemporal.startsWith("[")) {
                const arr = JSON.parse(userItem.sedeTemporal);

                return arr.map((x: any, i: number) => (
                  <div key={i} className="text-xs text-blue-600 dark:text-blue-400">
                    +{x.sede} (hasta {x.hasta ? formatDate(x.hasta) : "indefinido"})
                  </div>
                ));
              } else if (userItem.sedeTemporal && userItem.sedeTemporal !== "Ninguna" && userItem.sedeTemporal !== "[]") {
                return (
                  <div className="text-xs text-blue-600 dark:text-blue-400">
                    +{userItem.sedeTemporal} (hasta {userItem.sedeTemporalHasta ? formatDate(userItem.sedeTemporalHasta) : "indefinido"})
                  </div>
                );
              }
            } catch {
              // Ignorar error de parsing si el formato es texto plano
            }

            return null;
          })()}

          {userItem.accesoHasta && (
            <div className="text-xs text-destructive">
              Expira: {userItem.accesoHasta.substring(0, 10)}
            </div>
          )}
        </TableCell>

        <TableCell>
          {
            db.maintenance.filter(
              (m) => m.biomedicoId === userItem.id || m.tecnicoId === userItem.id,
            ).length
          }
        </TableCell>

        <TableCell>
          <Badge
            variant="outline"

            className={
              userItem.activo
                ? "border-success/30 bg-success/15 text-success"
                : "border-border bg-muted text-muted-foreground"
            }
          >
            {userItem.activo ? "Activo" : "Inactivo"}
          </Badge>
        </TableCell>

        {isAdmin && (
          <TableCell className="text-right">
            <DropdownMenu>
              <DropdownMenuTrigger asChild>
                <Button
                  variant="ghost"

                  size="icon"

                  disabled={isSuperAdmin && !isGlobalAdmin}
                >
                  <MoreHorizontal className="size-4" />
                </Button>
              </DropdownMenuTrigger>

              <DropdownMenuContent align="end">
                <DropdownMenuItem onClick={() => setEditOpen(true)}>
                  <Pencil className="mr-2 size-4" /> Editar
                </DropdownMenuItem>

                <DropdownMenuItem onClick={() => setReportModalOpen(true)}>
                  <CalendarClock className="mr-2 size-4 text-amber-500" /> Programación de reporte
                </DropdownMenuItem>

                <DropdownMenuItem
                  onClick={() => toggleUser(userItem.id)}

                  disabled={isSelf || isSuperAdmin}
                >
                  {userItem.activo ? (
                    <>
                      <PowerOff className="mr-2 size-4" /> Desactivar
                    </>
                  ) : (
                    <>
                      <Power className="mr-2 size-4" /> Activar
                    </>
                  )}
                </DropdownMenuItem>

                <DropdownMenuItem
                  className="text-destructive focus:bg-destructive focus:text-destructive-foreground"

                  onClick={() => setDeleteOpen(true)}

                  disabled={isSelf || isSuperAdmin}
                >
                  <Trash2 className="mr-2 size-4" /> Eliminar
                </DropdownMenuItem>
              </DropdownMenuContent>
            </DropdownMenu>
          </TableCell>
        )}
      </TableRow>

      <Dialog open={editOpen} onOpenChange={setEditOpen}>
        <DialogContent>
          <form onSubmit={handleEditUser}>
            <DialogHeader>
              <DialogTitle>Editar usuario</DialogTitle>

              <DialogDescription>
                Modifique los datos y permisos de {userItem.nombre}.
              </DialogDescription>
            </DialogHeader>

            <div className="grid gap-4 py-4 overflow-y-auto max-h-[65vh] px-1">
              <div className="grid gap-2">
                <Label htmlFor={"nombre-"}>Nombre completo</Label>

                <Input
                  id={"nombre-"}

                  value={nombre}

                  onChange={(e) => setNombre(e.target.value)}

                  required
                />
              </div>

              <div className="grid gap-2">
                <Label htmlFor={"email-"}>Correo electrónico</Label>

                <Input
                  id={"email-"}

                  type="email"

                  value={email}

                  onChange={(e) => setEmail(e.target.value)}

                  required
                />
              </div>

              <div className="grid gap-2">
                <Label htmlFor={"password-"}>Nueva contraseña (opcional)</Label>

                <div className="flex gap-2">
                  <div className="relative w-full">
                    <Input
                      id={"password-"}

                      type={showPassword ? "text" : "password"}

                      value={password}

                      onChange={(e) => setPassword(e.target.value)}

                      placeholder="Dejar en blanco para no cambiar"

                      className="pr-10"
                    />

                    <button
                      type="button"

                      onClick={() => setShowPassword(!showPassword)}

                      className="absolute right-3 top-1/2 -translate-y-1/2 text-muted-foreground hover:text-foreground"
                    >
                      {showPassword ? <EyeOff size={16} /> : <Eye size={16} />}
                    </button>
                  </div>

                  <Button
                    type="button"
                    variant="outline"
                    onClick={handleForceReset}
                    disabled={isResetting}
                    className="shrink-0 text-destructive border-destructive hover:bg-destructive/10"
                  >
                    Forzar restablecimiento
                  </Button>
                </div>
              </div>

              <div className="grid grid-cols-2 gap-4">
                <div className="grid gap-2">
                  <div className="flex items-center justify-between">
                    <Label htmlFor={"rol-"}>Rol</Label>
                    {isSelf && (
                      <span className="text-xs text-muted-foreground italic">
                        (Bloqueado para tu cuenta)
                      </span>
                    )}
                  </div>

                  <Select
                    value={rol}
                    onValueChange={handleEditRoleChange}
                    required
                    disabled={isSuperAdmin || isSelf}
                  >
                    <SelectTrigger>
                      <SelectValue />
                    </SelectTrigger>

                    <SelectContent>
                      <SelectItem value="admin">Administrador</SelectItem>
                      <SelectItem value="biomedico">Biomédico</SelectItem>
                      <SelectItem value="asistencial">Asistencial</SelectItem>
                      <SelectItem value="auditor">Auditor</SelectItem>
                      <SelectItem value="estudiante">Estudiante</SelectItem>
                    </SelectContent>
                  </Select>
                </div>

                <div className="grid gap-2">
                  <div className="flex items-center justify-between">
                    <Label htmlFor={"sede-"}>Sede Principal</Label>
                    {(isSelf || !isGlobalAdmin) && (
                      <span className="text-xs text-muted-foreground italic">
                        {isSelf ? "(Bloqueado para tu cuenta)" : "(Solo SuperAdmin)"}
                      </span>
                    )}
                  </div>

                  <Select
                    value={sede}
                    onValueChange={setSede}
                    disabled={isSuperAdmin || isSelf || !isGlobalAdmin}
                  >
                    <SelectTrigger>
                      <SelectValue />
                    </SelectTrigger>

                    <SelectContent>
                      {currentUser?.sede === "Todas" && (
                        <SelectItem value="Todas">Todas las sedes</SelectItem>
                      )}

                      {sedesList.map((s) => (
                        <SelectItem key={s} value={s as string}>
                          {s}
                        </SelectItem>
                      ))}
                    </SelectContent>
                  </Select>
                </div>
              </div>

              <div className="grid gap-2 p-3 bg-muted rounded-md">
                <div className="flex items-center justify-between">
                  <Label className="font-semibold">Accesos Temporales Adicionales</Label>
                  {(isSelf || !isGlobalAdmin) && (
                    <span className="text-xs text-muted-foreground italic">
                      {isSelf
                        ? "(Bloqueado para tu cuenta)"
                        : "(Solo SuperAdmin)"}
                    </span>
                  )}
                </div>

                {accesosExtra.length === 0 ? (
                  <p className="text-xs text-muted-foreground py-1">Sin accesos temporales asignados.</p>
                ) : (
                  accesosExtra.map((acceso, idx) => (
                    <div
                      key={idx}
                      className="flex items-center gap-2 mb-2 p-2 bg-background rounded border"
                    >
                      <span className="flex-1 text-sm">{acceso.sede}</span>

                      <span className="text-xs text-muted-foreground">Hasta: {formatDate(acceso.hasta)}</span>

                      {!isSuperAdmin && !isSelf && isGlobalAdmin && (
                        <button
                          type="button"
                          onClick={() => setAccesosExtra(accesosExtra.filter((_, i) => i !== idx))}
                          className="text-red-500 hover:text-red-700 font-bold px-2 cursor-pointer"
                          title="Remover acceso"
                        >
                          X
                        </button>
                      )}
                    </div>
                  ))
                )}

                {!isSuperAdmin && !isSelf && isGlobalAdmin && (
                  <div className="grid grid-cols-12 gap-2 mt-2">
                    <div className="col-span-5">
                      <Select value={sedeTemporal} onValueChange={setSedeTemporal}>
                        <SelectTrigger className="h-8 text-xs">
                          <SelectValue placeholder="Sede" />
                        </SelectTrigger>

                        <SelectContent>
                          <SelectItem value="Ninguna">Ninguna</SelectItem>

                          {currentUser?.sede === "Todas" && (
                            <SelectItem value="Todas">Todas las sedes</SelectItem>
                          )}

                          {sedesList.map((s) => (
                            <SelectItem key={s} value={s as string}>
                              {s}
                            </SelectItem>
                          ))}
                        </SelectContent>
                      </Select>
                    </div>

                    <div className="col-span-5">
                      <Input
                        type="date"
                        value={sedeTemporalHasta}
                        onChange={(e) => setSedeTemporalHasta(e.target.value)}
                        className="h-8 text-xs"
                        disabled={sedeTemporal === "Ninguna"}
                      />
                    </div>

                    <div className="col-span-2">
                      <button
                        type="button"
                        disabled={sedeTemporal === "Ninguna" || !sedeTemporalHasta}
                        className="w-full h-8 bg-blue-600 text-white rounded text-xs disabled:opacity-50 cursor-pointer"
                        onClick={() => {
                          setAccesosExtra([
                            ...accesosExtra,
                            { sede: sedeTemporal, hasta: sedeTemporalHasta },
                          ]);

                          setSedeTemporal("Ninguna");

                          setSedeTemporalHasta("");
                        }}
                      >
                        Agregar
                      </button>
                    </div>
                  </div>
                )}
              </div>

              <div className="grid gap-2">
                <Label htmlFor={"clase-"}>Clase / Curso / Periodo (Opcional)</Label>
                <Input
                  id={"clase-"}
                  value={clase}
                  onChange={(e) => setClase(e.target.value)}
                  placeholder="Ej: Bioinstrumentación 2027-2"
                />
              </div>

              <div className="grid gap-2">
                <div className="flex items-center justify-between">
                  <Label htmlFor={"accesoHasta-"}>Expiración de Cuenta (Opcional)</Label>
                  {(isSelf || !isGlobalAdmin) && (
                    <span className="text-xs text-muted-foreground italic">
                      {isSelf ? "(Bloqueado para tu cuenta)" : "(Solo SuperAdmin)"}
                    </span>
                  )}
                </div>

                <Input
                  id={"accesoHasta-"}
                  type="date"
                  value={accesoHasta}
                  onChange={(e) => setAccesoHasta(e.target.value)}
                  disabled={isSuperAdmin || isSelf || !isGlobalAdmin}
                />
              </div>

              <div className="col-span-full pt-4">
                <div className="flex items-center justify-between">
                  <Label>Permisos Granulares (Sobrescribir por defecto)</Label>
                  {isSelf && (
                    <span className="text-xs text-muted-foreground italic">
                      (Bloqueado para tu cuenta)
                    </span>
                  )}
                </div>

                <div className="mt-2 border rounded-md overflow-hidden text-sm">
                  <table className="w-full text-left">
                    <thead className="bg-muted">
                      <tr>
                        <th className="px-3 py-2 font-medium">Módulo</th>

                        <th className="px-3 py-2 font-medium text-center">Ver</th>

                        <th className="px-3 py-2 font-medium text-center">Editar</th>
                      </tr>
                    </thead>

                    <tbody className="divide-y">
                      {(Object.keys(permisos) as Array<keyof UserPermissions>).map((k) => (
                        <tr key={k}>
                          <td className="px-3 py-2 capitalize">{k}</td>

                          <td className="px-3 py-2 text-center">
                            <input
                              type="checkbox"
                              checked={permisos[k]?.view ?? false}
                              disabled={isSelf}
                              onChange={(e) =>
                                setPermisos({
                                  ...permisos,
                                  [k]: { ...(permisos[k] || { view: false, edit: false }), view: e.target.checked },
                                })
                              }
                            />
                          </td>

                          <td className="px-3 py-2 text-center">
                            <input
                              type="checkbox"
                              checked={permisos[k]?.edit ?? false}
                              disabled={isSelf}
                              onChange={(e) =>
                                setPermisos({
                                  ...permisos,

                                  [k]: { ...(permisos[k] || { view: false, edit: false }), edit: e.target.checked },
                                })
                              }
                            />
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </div>
            </div>

            <DialogFooter>
              <Button type="button" variant="outline" onClick={() => setEditOpen(false)}>
                Cancelar
              </Button>

              <Button type="submit">Guardar cambios</Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>

      <AlertDialog open={deleteOpen} onOpenChange={setDeleteOpen}>
        <AlertDialogContent>
          <AlertDialogHeader>
            <AlertDialogTitle>¿Está seguro de eliminar este usuario?</AlertDialogTitle>

            <AlertDialogDescription>
              Esta acción no se puede deshacer. Se eliminará permanentemente a {userItem.nombre} del
              sistema.
            </AlertDialogDescription>
          </AlertDialogHeader>

          <AlertDialogFooter>
            <AlertDialogCancel>Cancelar</AlertDialogCancel>

            <AlertDialogAction
              className="bg-destructive text-destructive-foreground hover:bg-destructive/90"

              onClick={async () => {
                try {
                  await deleteUser(userItem.id);

                  toast.success("Usuario eliminado");
                } catch (e: any) {
                  toast.error("Error: " + (e.message || "Error al eliminar"));
                }
              }}
            >
              Sí, eliminar
            </AlertDialogAction>
          </AlertDialogFooter>
        </AlertDialogContent>
      </AlertDialog>

      {/* MODAL: Programación de Reportes Automáticos por Usuario (Estructura idéntica a Editar Usuario) */}
      <Dialog open={reportModalOpen} onOpenChange={setReportModalOpen}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Editar programación de reporte</DialogTitle>
            <DialogDescription>
              Modifique los parámetros y horario de reporte automático para {userItem.nombre}.
            </DialogDescription>
          </DialogHeader>

          <div className="grid gap-4 py-4 overflow-y-auto max-h-[65vh] px-1">
            {/* Nombre completo */}
            <div className="grid gap-2">
              <Label htmlFor={`report-nombre-${userItem.id}`}>Nombre completo</Label>
              <Input
                id={`report-nombre-${userItem.id}`}
                value={userItem.nombre}
                disabled
                className="bg-muted text-foreground cursor-not-allowed"
              />
            </div>

            {/* Correo electrónico con botón de envío de prueba */}
            <div className="grid gap-2">
              <Label htmlFor={`report-email-${userItem.id}`}>Correo electrónico de destino</Label>
              <div className="flex gap-2">
                <Input
                  id={`report-email-${userItem.id}`}
                  type="email"
                  value={userItem.email}
                  disabled
                  className="bg-muted text-foreground cursor-not-allowed"
                />
                <Button
                  type="button"
                  variant="outline"
                  onClick={handleSendTestReport}
                  disabled={sendingTestReport}
                  className="shrink-0 text-primary border-primary/30 hover:bg-primary/10 gap-1.5"
                  title="Enviar reporte de prueba ahora a este correo"
                >
                  <Send className="size-3.5" />
                  {sendingTestReport ? "Enviando..." : "Enviar prueba"}
                </Button>
              </div>
            </div>

            {/* Rol y Sede Autorizada */}
            <div className="grid grid-cols-2 gap-4">
              <div className="grid gap-2">
                <Label>Rol</Label>
                <Input
                  value={
                    userItem.rol === "admin"
                      ? "Administrador"
                      : userItem.rol === "biomedico"
                      ? "Biomédico"
                      : userItem.rol?.charAt(0).toUpperCase() + userItem.rol?.slice(1)
                  }
                  disabled
                  className="bg-muted text-foreground capitalize cursor-not-allowed"
                />
              </div>

              <div className="grid gap-2">
                <Label>Sede Principal</Label>
                <Input
                  value={
                    userItem.sede?.toLowerCase().includes("todas")
                      ? "Todas las sedes (Global)"
                      : userItem.sede || "Todas las sedes"
                  }
                  disabled
                  className="bg-muted text-foreground cursor-not-allowed"
                />
              </div>
            </div>

            {/* Hora de envío y Frecuencia */}
            <div className="grid grid-cols-2 gap-4">
              <div className="grid gap-2">
                <Label htmlFor={`hora-${userItem.id}`}>Hora de envío (Perú / UTC-5)</Label>
                <Input
                  id={`hora-${userItem.id}`}
                  type="time"
                  value={reportHoraEnvio}
                  onChange={(e) => setReportHoraEnvio(e.target.value)}
                  className="font-mono"
                  required
                />
              </div>

              <div className="grid gap-2">
                <Label htmlFor={`frecuencia-${userItem.id}`}>Frecuencia de envío</Label>
                <Select value={reportFrecuencia} onValueChange={setReportFrecuencia}>
                  <SelectTrigger id={`frecuencia-${userItem.id}`}>
                    <SelectValue />
                  </SelectTrigger>
                  <SelectContent>
                    <SelectItem value="Diario">Todos los días (Diario)</SelectItem>
                    <SelectItem value="Laborables">Lunes a Viernes (Días laborables)</SelectItem>
                    <SelectItem value="Semanal">Semanal</SelectItem>
                    <SelectItem value="Mensual">Mensual</SelectItem>
                  </SelectContent>
                </Select>
              </div>
            </div>

            {/* Selector condicional para frecuencia Semanal */}
            {reportFrecuencia === "Semanal" && (
              <div className="grid gap-2">
                <Label htmlFor={`diasemana-${userItem.id}`}>Día de la semana</Label>
                <Select
                  value={String(reportDiaSemana)}
                  onValueChange={(val) => setReportDiaSemana(parseInt(val, 10))}
                >
                  <SelectTrigger id={`diasemana-${userItem.id}`}>
                    <SelectValue />
                  </SelectTrigger>
                  <SelectContent>
                    {Object.entries(DIAS_SEMANA).map(([num, name]) => (
                      <SelectItem key={num} value={num}>
                        Cada {name}
                      </SelectItem>
                    ))}
                  </SelectContent>
                </Select>
              </div>
            )}

            {/* Selector condicional para frecuencia Mensual */}
            {reportFrecuencia === "Mensual" && (
              <div className="grid gap-2">
                <Label htmlFor={`diames-${userItem.id}`}>Día del mes (1 al 31)</Label>
                <Input
                  id={`diames-${userItem.id}`}
                  type="number"
                  min={1}
                  max={31}
                  value={reportDiaMes}
                  onChange={(e) =>
                    setReportDiaMes(Math.max(1, Math.min(31, parseInt(e.target.value || "1", 10))))
                  }
                />
              </div>
            )}

            {/* Sección: Contenido Incluido en el Reporte */}
            <div className="grid gap-2 p-3 bg-muted rounded-md">
              <div className="flex items-center justify-between">
                <Label className="font-semibold text-sm">Contenido Incluido en el Reporte</Label>
                <span className="text-xs text-muted-foreground">Filtro de secciones</span>
              </div>

              <div className="grid grid-cols-1 sm:grid-cols-3 gap-2 mt-1">
                <label
                  className="flex items-center gap-2 p-2 bg-background rounded border cursor-pointer hover:bg-accent/40 text-xs transition-colors"
                  onClick={() => setReportIncluirKpis(!reportIncluirKpis)}
                >
                  <Checkbox
                    checked={reportIncluirKpis}
                    onCheckedChange={(c) => setReportIncluirKpis(Boolean(c))}
                  />
                  <span className="font-medium text-foreground">Resumen y KPIs</span>
                </label>

                <label
                  className="flex items-center gap-2 p-2 bg-background rounded border cursor-pointer hover:bg-accent/40 text-xs transition-colors"
                  onClick={() => setReportIncluirAlertas(!reportIncluirAlertas)}
                >
                  <Checkbox
                    checked={reportIncluirAlertas}
                    onCheckedChange={(c) => setReportIncluirAlertas(Boolean(c))}
                  />
                  <span className="font-medium text-foreground">Alertas Activas</span>
                </label>

                <label
                  className="flex items-center gap-2 p-2 bg-background rounded border cursor-pointer hover:bg-accent/40 text-xs transition-colors"
                  onClick={() => setReportIncluirMantenimientos(!reportIncluirMantenimientos)}
                >
                  <Checkbox
                    checked={reportIncluirMantenimientos}
                    onCheckedChange={(c) => setReportIncluirMantenimientos(Boolean(c))}
                  />
                  <span className="font-medium text-foreground">Mantenimientos</span>
                </label>
              </div>
            </div>

            {/* Sección: Envío Automático Activo */}
            <div className="flex items-center justify-between p-3 bg-muted rounded-md">
              <div className="space-y-0.5">
                <Label className="font-semibold text-sm">Habilitar Envío Automático</Label>
                <p className="text-xs text-muted-foreground">
                  {reportActivo
                    ? `Se despachará a las ${formatHora(reportHoraEnvio)} según la periodicidad configurada.`
                    : "Desactivado: no se despacharán correos automáticos para este usuario."}
                </p>
              </div>
              <Switch checked={reportActivo} onCheckedChange={setReportActivo} />
            </div>
          </div>

          <DialogFooter>
            <Button
              type="button"
              variant="outline"
              onClick={() => setReportModalOpen(false)}
              disabled={savingReportModal}
            >
              Cancelar
            </Button>
            <Button
              type="button"
              onClick={handleSaveReportConfig}
              disabled={savingReportModal || !reportHoraEnvio}
            >
              {savingReportModal ? "Guardando..." : "Guardar cambios"}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}
