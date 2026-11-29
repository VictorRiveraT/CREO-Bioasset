import { useState, useMemo, useRef, type ReactNode } from "react";
import { toast } from "sonner";
import {
  FileSpreadsheet,
  UploadCloud,
  Download,
  AlertCircle,
  AlertTriangle,
  CheckCircle2,
  Trash2,
  RotateCcw,
  Sparkles,
  Loader2,
  X,
  FileCheck2,
} from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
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
import {
  Select,
  SelectContent,
  SelectItem,
  SelectTrigger,
  SelectValue,
} from "@/components/ui/select";
import { useBio } from "@/lib/bioasset/store";
import {
  downloadInventoryTemplate,
  parseInventoryExcel,
  validateInventoryRows,
  RawEquipmentRow,
  ValidatedEquipmentRow,
} from "@/lib/bioasset/excel-inventory";

interface BulkEquipmentDialogProps {
  trigger?: ReactNode;
}

export function BulkEquipmentDialog({ trigger }: BulkEquipmentDialogProps) {
  const {
    db,
    categorias,
    clasesActivo,
    user,
    isAdmin,
    addEquipmentsBulk,
  } = useBio();

  const [open, setOpen] = useState(false);
  const [file, setFile] = useState<File | null>(null);
  const [isParsing, setIsParsing] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);
  const [rawRows, setRawRows] = useState<RawEquipmentRow[]>([]);
  const [filterTab, setFilterTab] = useState<"all" | "errors" | "warnings" | "valid">("all");
  const fileInputRef = useRef<HTMLInputElement>(null);

  // Determinar sedes permitidas del usuario actual
  const allowedSedes = useMemo(() => {
    if (isAdmin) return [];
    const list: string[] = [];
    if (user?.sede) list.push(user.sede);
    try {
      if (user?.sedeTemporal && user.sedeTemporal.startsWith("[")) {
        const arr = JSON.parse(user.sedeTemporal);
        arr.forEach((x: any) => {
          if (x?.sede) list.push(x.sede);
        });
      }
    } catch {}
    return list;
  }, [user, isAdmin]);

  // Lista de sedes activas disponibles
  const systemSedes = useMemo(() => {
    const set = new Set<string>();
    (db.locations || []).forEach((l) => {
      if (l.activo && l.sede) set.add(l.sede.trim());
    });
    const arr = Array.from(set);
    if (isAdmin) return arr.length > 0 ? arr : ["Sede Principal", "Surco", "San Isidro"];
    return arr.filter((s) => allowedSedes.some((as) => as.toLowerCase() === s.toLowerCase()));
  }, [db.locations, isAdmin, allowedSedes]);

  // Ejecución reactiva de validación ante cualquier cambio
  const { validatedRows, summary } = useMemo(() => {
    return validateInventoryRows(rawRows, {
      existingEquipment: db.equipment || [],
      locations: db.locations || [],
      categorias: categorias || [],
      allowedSedes,
      isGlobal: isAdmin,
    });
  }, [rawRows, db.equipment, db.locations, categorias, allowedSedes, isAdmin]);

  // Filas filtradas por pestaña (Todos, Con errores, Con advertencias, Válidos)
  const displayRows = useMemo(() => {
    if (filterTab === "errors") return validatedRows.filter((r) => r.status === "error");
    if (filterTab === "warnings") return validatedRows.filter((r) => r.status === "warning");
    if (filterTab === "valid") return validatedRows.filter((r) => r.status === "valid");
    return validatedRows;
  }, [validatedRows, filterTab]);

  // Manejador de descarga de la plantilla Excel
  const handleDownloadTemplate = async () => {
    try {
      await downloadInventoryTemplate({
        categorias,
        locations: db.locations || [],
        clasesActivo,
        allowedSedes,
        isGlobal: isAdmin,
      });
      toast.success("Plantilla descargada con éxito con las categorías y sedes actuales.");
    } catch (err: any) {
      console.error(err);
      toast.error("Error al generar la plantilla Excel: " + err.message);
    }
  };

  // Manejador de selección de archivo
  const handleFileChange = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const selectedFile = e.target.files?.[0];
    if (!selectedFile) return;

    setFile(selectedFile);
    setIsParsing(true);
    try {
      const parsed = await parseInventoryExcel(selectedFile);
      if (parsed.length === 0) {
        toast.error("No se detectaron filas válidas de equipos en el archivo seleccionado.");
      } else {
        setRawRows(parsed);
        toast.success(`Se procesaron ${parsed.length} equipos del archivo.`);
      }
    } catch (err: any) {
      console.error(err);
      toast.error("Error al leer el archivo Excel: " + (err.message || "Formato no válido"));
    } finally {
      setIsParsing(false);
    }
  };

  // Edición in-situ de una celda
  const handleCellEdit = (rowId: string, field: keyof RawEquipmentRow, value: string) => {
    setRawRows((prev) =>
      prev.map((r) => {
        if (r.rowId !== rowId) return r;
        const updated = { ...r, [field]: value };

        // Si se cambia la sede, resetear o actualizar la ubicación asociada si no pertenece
        if (field === "sede") {
          const locsForSede = (db.locations || []).filter(
            (l) => l.activo && (l.sede || "Sede Principal").toLowerCase() === value.toLowerCase()
          );
          if (locsForSede.length > 0) {
            updated.ubicacionNombre = locsForSede[0].nombre;
            updated.ubicacionId = locsForSede[0].id;
          }
        }

        // Si se cambia la ubicación por nombre, sincronizar ubicacionId
        if (field === "ubicacionNombre") {
          const found = (db.locations || []).find(
            (l) => l.nombre.toLowerCase() === value.toLowerCase()
          );
          if (found) updated.ubicacionId = found.id;
        }

        return updated;
      })
    );
  };

  // Eliminar fila individual
  const handleDeleteRow = (rowId: string) => {
    setRawRows((prev) => prev.filter((r) => r.rowId !== rowId));
    toast.info("Fila eliminada de la lista de importación.");
  };

  // Descartar todas las filas con errores para importar solo las válidas
  const handleDiscardErrors = () => {
    const errorRowIds = new Set(validatedRows.filter((r) => r.status === "error").map((r) => r.rowId));
    setRawRows((prev) => prev.filter((r) => !errorRowIds.has(r.rowId)));
    toast.success("Se descartaron todas las filas que contenían errores bloqueantes.");
  };

  // Restablecer diálogo para subir otro archivo
  const handleReset = () => {
    setFile(null);
    setRawRows([]);
    setFilterTab("all");
    if (fileInputRef.current) fileInputRef.current.value = "";
  };

  // Enviar carga masiva al backend
  const handleSubmit = async () => {
    if (summary.errors > 0) {
      toast.error("Corrige o descarta los equipos con errores antes de continuar.");
      return;
    }

    if (rawRows.length === 0) {
      toast.error("No hay equipos para importar.");
      return;
    }

    setIsSubmitting(true);
    try {
      const payload = rawRows.map((r) => ({
        codigo: r.codigo.trim(),
        nombre: r.nombre.trim(),
        categoria: r.categoria.trim() || "General",
        marca: r.marca.trim(),
        modelo: r.modelo.trim(),
        serie: r.serie.trim(),
        ubicacionId: r.ubicacionId || undefined,
        ubicacionNombre: r.ubicacionNombre.trim(),
        sede: r.sede.trim(),
        estado: r.estado.trim() || "Operativo",
        criticidad: r.criticidad.trim() || "Media",
        claseActivo: r.claseActivo.trim() || "Equipo Biomédico",
        fechaAdquisicion: r.fechaAdquisicion.trim(),
        proximoMantenimiento: r.proximoMantenimiento.trim(),
      }));

      const res = await addEquipmentsBulk(payload);
      toast.success(res.message || `Se registraron ${res.count || rawRows.length} equipos exitosamente.`);
      setOpen(false);
      handleReset();
    } catch (err: any) {
      console.error(err);
      toast.error(err.message || "Error al registrar los equipos en el servidor.");
    } finally {
      setIsSubmitting(false);
    }
  };

  return (
    <Dialog open={open} onOpenChange={(val) => { setOpen(val); if (!val) handleReset(); }}>
      <DialogTrigger asChild>
        {trigger || (
          <Button size="sm" variant="outline" className="border-amber-500/30 text-amber-600 dark:text-amber-400 hover:bg-amber-500/10 gap-1.5">
            <FileSpreadsheet className="size-4 text-emerald-600 dark:text-emerald-400" />
            Carga masiva Excel
          </Button>
        )}
      </DialogTrigger>

      <DialogContent className="max-w-6xl max-h-[92vh] flex flex-col p-6 overflow-hidden">
        <DialogHeader className="flex flex-row items-start justify-between pb-3 border-b">
          <div>
            <DialogTitle className="text-xl flex items-center gap-2">
              <FileSpreadsheet className="size-5 text-emerald-600" />
              Carga Masiva de Equipos (Excel)
            </DialogTitle>
            <DialogDescription className="text-xs text-muted-foreground mt-1">
              Importa múltiples activos biomédicos a partir de una plantilla Excel oficial con validación lógica previa.
            </DialogDescription>
          </div>

          <Button
            type="button"
            variant="outline"
            size="sm"
            onClick={handleDownloadTemplate}
            className="gap-1.5 text-xs font-medium border-emerald-500/40 text-emerald-700 dark:text-emerald-300 hover:bg-emerald-50 dark:hover:bg-emerald-950/40"
          >
            <Download className="size-3.5" /> Descargar plantilla oficial
          </Button>
        </DialogHeader>

        {/* CONTENIDO PRINCIPAL: O BIEN ZONA DE CARGA O BIEN TABLA DE PREVISUALIZACIÓN */}
        <div className="flex-1 overflow-y-auto py-4">
          {!file || rawRows.length === 0 ? (
            <div className="flex flex-col items-center justify-center p-8 border-2 border-dashed rounded-xl border-border/80 bg-muted/20 hover:bg-muted/40 transition-colors">
              <input
                ref={fileInputRef}
                type="file"
                accept=".xlsx,.xls,.csv"
                onChange={handleFileChange}
                className="hidden"
                id="excel-file-upload"
              />
              <label
                htmlFor="excel-file-upload"
                className="flex flex-col items-center justify-center cursor-pointer text-center"
              >
                <div className="size-16 rounded-full bg-emerald-500/10 flex items-center justify-center text-emerald-600 mb-3 shadow-inner">
                  {isParsing ? (
                    <Loader2 className="size-8 animate-spin" />
                  ) : (
                    <UploadCloud className="size-8" />
                  )}
                </div>
                <h4 className="text-sm font-semibold mb-1">
                  {isParsing ? "Analizando estructura del archivo..." : "Haz clic o arrastra tu archivo Excel aquí"}
                </h4>
                <p className="text-xs text-muted-foreground max-w-sm">
                  Formatos compatibles: <span className="font-semibold text-foreground">.xlsx, .xls, .csv</span>. El sistema detectará automáticamente las columnas y validará cada registro.
                </p>
                <Button type="button" variant="secondary" size="sm" className="mt-4 pointer-events-none">
                  Seleccionar archivo Excel
                </Button>
              </label>

              <div className="mt-6 pt-4 border-t w-full max-w-md text-center">
                <p className="text-xs text-muted-foreground">
                  ¿Aún no tienes la estructura recomendada?{" "}
                  <button
                    type="button"
                    onClick={handleDownloadTemplate}
                    className="text-emerald-600 hover:underline font-medium"
                  >
                    Descarga la plantilla con las categorías actuales
                  </button>
                </p>
              </div>
            </div>
          ) : (
            <div className="flex flex-col gap-3">
              {/* BARRA SUPERIOR DE RESUMEN Y FILTROS */}
              <div className="flex flex-wrap items-center justify-between gap-2 p-3 bg-muted/30 rounded-lg border">
                <div className="flex items-center gap-2 flex-wrap">
                  <span className="text-xs font-semibold text-muted-foreground mr-1">
                    Archivo: <span className="text-foreground">{file.name}</span>
                  </span>

                  <button
                    type="button"
                    onClick={() => setFilterTab("all")}
                    className={`px-2.5 py-1 text-xs rounded-md font-medium transition-colors ${
                      filterTab === "all" ? "bg-primary text-primary-foreground" : "bg-muted text-muted-foreground hover:text-foreground"
                    }`}
                  >
                    Todos ({summary.total})
                  </button>

                  <button
                    type="button"
                    onClick={() => setFilterTab("valid")}
                    className={`px-2.5 py-1 text-xs rounded-md font-medium transition-colors flex items-center gap-1 ${
                      filterTab === "valid" ? "bg-emerald-600 text-white" : "bg-emerald-500/10 text-emerald-700 dark:text-emerald-300 hover:bg-emerald-500/20"
                    }`}
                  >
                    <CheckCircle2 className="size-3" /> Válidos ({summary.valid})
                  </button>

                  {summary.warnings > 0 && (
                    <button
                      type="button"
                      onClick={() => setFilterTab("warnings")}
                      className={`px-2.5 py-1 text-xs rounded-md font-medium transition-colors flex items-center gap-1 ${
                        filterTab === "warnings" ? "bg-amber-600 text-white" : "bg-amber-500/10 text-amber-700 dark:text-amber-300 hover:bg-amber-500/20"
                      }`}
                    >
                      <AlertTriangle className="size-3" /> Advertencias ({summary.warnings})
                    </button>
                  )}

                  {summary.errors > 0 && (
                    <button
                      type="button"
                      onClick={() => setFilterTab("errors")}
                      className={`px-2.5 py-1 text-xs rounded-md font-medium transition-colors flex items-center gap-1 ${
                        filterTab === "errors" ? "bg-red-600 text-white" : "bg-red-500/10 text-red-700 dark:text-red-300 hover:bg-red-500/20"
                      }`}
                    >
                      <AlertCircle className="size-3" /> Con errores ({summary.errors})
                    </button>
                  )}
                </div>

                <div className="flex items-center gap-2">
                  {summary.errors > 0 && (
                    <Button
                      type="button"
                      variant="ghost"
                      size="sm"
                      onClick={handleDiscardErrors}
                      className="text-xs text-red-600 hover:bg-red-50 dark:hover:bg-red-950/40 h-8 gap-1"
                    >
                      <Trash2 className="size-3" /> Descartar filas con error
                    </Button>
                  )}

                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    onClick={handleReset}
                    className="text-xs h-8 gap-1"
                  >
                    <RotateCcw className="size-3" /> Cambiar archivo
                  </Button>
                </div>
              </div>

              {/* TABLA DE PREVISUALIZACIÓN EDITABLE */}
              <div className="border rounded-lg overflow-x-auto max-h-[50vh]">
                <table className="w-full text-left text-xs border-collapse">
                  <thead className="bg-muted/70 sticky top-0 z-10 text-muted-foreground uppercase text-[10px] tracking-wider">
                    <tr>
                      <th className="p-2.5 border-b w-12 text-center">#</th>
                      <th className="p-2.5 border-b w-24">Estado</th>
                      <th className="p-2.5 border-b min-w-[130px]">Código (*)</th>
                      <th className="p-2.5 border-b min-w-[170px]">Nombre del Equipo (*)</th>
                      <th className="p-2.5 border-b min-w-[140px]">Categoría (*)</th>
                      <th className="p-2.5 border-b min-w-[130px]">Sede (*)</th>
                      <th className="p-2.5 border-b min-w-[140px]">Ubicación / Servicio (*)</th>
                      <th className="p-2.5 border-b min-w-[120px]">Marca</th>
                      <th className="p-2.5 border-b min-w-[120px]">Modelo</th>
                      <th className="p-2.5 border-b min-w-[120px]">Serie</th>
                      <th className="p-2.5 border-b min-w-[110px]">Estado Op.</th>
                      <th className="p-2.5 border-b min-w-[90px]">Criticidad</th>
                      <th className="p-2.5 border-b w-10 text-center"></th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-border">
                    {displayRows.map((row) => {
                      const hasErr = row.status === "error";
                      const hasWarn = row.status === "warning";

                      // Ubicaciones pertenecientes a la sede actual de la fila
                      const sedeLocs = (db.locations || []).filter(
                        (l) => l.activo && (!row.sede || (l.sede || "Sede Principal").toLowerCase() === row.sede.toLowerCase())
                      );

                      return (
                        <tr
                          key={row.rowId}
                          className={`hover:bg-muted/40 transition-colors ${
                            hasErr ? "bg-red-500/5" : hasWarn ? "bg-amber-500/5" : ""
                          }`}
                        >
                          {/* ÍNDICE */}
                          <td className="p-2 text-center text-muted-foreground font-mono">
                            {row.rowIndex}
                          </td>

                          {/* BADGE DE ESTADO CON DETALLE DE ERRORES */}
                          <td className="p-2">
                            <div className="flex flex-col gap-0.5">
                              {hasErr ? (
                                <Badge variant="destructive" className="text-[10px] py-0 px-1.5 gap-1 w-fit">
                                  <AlertCircle className="size-2.5" /> Error
                                </Badge>
                              ) : hasWarn ? (
                                <Badge className="bg-amber-500 text-white text-[10px] py-0 px-1.5 gap-1 w-fit">
                                  <AlertTriangle className="size-2.5" /> Alerta
                                </Badge>
                              ) : (
                                <Badge className="bg-emerald-600 text-white text-[10px] py-0 px-1.5 gap-1 w-fit">
                                  <CheckCircle2 className="size-2.5" /> Válido
                                </Badge>
                              )}

                              {row.issues.map((iss, i) => (
                                <span
                                  key={i}
                                  className={`text-[9px] leading-tight block mt-0.5 ${
                                    iss.type === "error" ? "text-red-600 dark:text-red-400 font-medium" : "text-amber-600 dark:text-amber-400"
                                  }`}
                                  title={iss.message}
                                >
                                  • {iss.message}
                                </span>
                              ))}
                            </div>
                          </td>

                          {/* CÓDIGO */}
                          <td className="p-2">
                            <Input
                              value={row.codigo}
                              onChange={(e) => handleCellEdit(row.rowId, "codigo", e.target.value)}
                              className={`h-7 text-xs font-mono font-medium ${
                                row.issues.some((i) => i.field === "codigo") ? "border-red-500 focus-visible:ring-red-500 bg-red-500/5" : ""
                              }`}
                              placeholder="Ej: BM-042"
                            />
                          </td>

                          {/* NOMBRE */}
                          <td className="p-2">
                            <Input
                              value={row.nombre}
                              onChange={(e) => handleCellEdit(row.rowId, "nombre", e.target.value)}
                              className={`h-7 text-xs ${
                                row.issues.some((i) => i.field === "nombre") ? "border-red-500 focus-visible:ring-red-500 bg-red-500/5" : ""
                              }`}
                              placeholder="Nombre del equipo"
                            />
                          </td>

                          {/* CATEGORÍA */}
                          <td className="p-2">
                            <Select
                              value={row.categoria}
                              onValueChange={(val) => handleCellEdit(row.rowId, "categoria", val)}
                            >
                              <SelectTrigger className="h-7 text-xs">
                                <SelectValue placeholder="Seleccionar" />
                              </SelectTrigger>
                              <SelectContent>
                                {categorias.map((c) => (
                                  <SelectItem key={c} value={c}>
                                    {c}
                                  </SelectItem>
                                ))}
                                {!categorias.includes(row.categoria) && row.categoria && (
                                  <SelectItem value={row.categoria}>
                                    {row.categoria} (Personalizada)
                                  </SelectItem>
                                )}
                              </SelectContent>
                            </Select>
                          </td>

                          {/* SEDE */}
                          <td className="p-2">
                            <Select
                              value={row.sede}
                              onValueChange={(val) => handleCellEdit(row.rowId, "sede", val)}
                            >
                              <SelectTrigger
                                className={`h-7 text-xs ${
                                  row.issues.some((i) => i.field === "sede") ? "border-red-500 text-red-600 bg-red-500/5" : ""
                                }`}
                              >
                                <SelectValue placeholder="Sede" />
                              </SelectTrigger>
                              <SelectContent>
                                {systemSedes.map((s) => (
                                  <SelectItem key={s} value={s}>
                                    {s}
                                  </SelectItem>
                                ))}
                              </SelectContent>
                            </Select>
                          </td>

                          {/* UBICACIÓN / SERVICIO */}
                          <td className="p-2">
                            <Select
                              value={row.ubicacionNombre}
                              onValueChange={(val) => handleCellEdit(row.rowId, "ubicacionNombre", val)}
                            >
                              <SelectTrigger
                                className={`h-7 text-xs ${
                                  row.issues.some((i) => i.field === "ubicacionNombre") ? "border-red-500 bg-red-500/5" : ""
                                }`}
                              >
                                <SelectValue placeholder="Servicio / Área" />
                              </SelectTrigger>
                              <SelectContent>
                                {sedeLocs.map((l) => (
                                  <SelectItem key={l.id} value={l.nombre}>
                                    {l.nombre}
                                  </SelectItem>
                                ))}
                                {!sedeLocs.some((l) => l.nombre.toLowerCase() === row.ubicacionNombre.toLowerCase()) && row.ubicacionNombre && (
                                  <SelectItem value={row.ubicacionNombre}>
                                    {row.ubicacionNombre} (No clasificada)
                                  </SelectItem>
                                )}
                              </SelectContent>
                            </Select>
                          </td>

                          {/* MARCA */}
                          <td className="p-2">
                            <Input
                              value={row.marca}
                              onChange={(e) => handleCellEdit(row.rowId, "marca", e.target.value)}
                              className="h-7 text-xs"
                              placeholder="Marca"
                            />
                          </td>

                          {/* MODELO */}
                          <td className="p-2">
                            <Input
                              value={row.modelo}
                              onChange={(e) => handleCellEdit(row.rowId, "modelo", e.target.value)}
                              className="h-7 text-xs"
                              placeholder="Modelo"
                            />
                          </td>

                          {/* SERIE */}
                          <td className="p-2">
                            <Input
                              value={row.serie}
                              onChange={(e) => handleCellEdit(row.rowId, "serie", e.target.value)}
                              className={`h-7 text-xs font-mono ${
                                row.issues.some((i) => i.field === "serie") ? "border-amber-500 bg-amber-500/5" : ""
                              }`}
                              placeholder="N° Serie"
                            />
                          </td>

                          {/* ESTADO OPERATIVO */}
                          <td className="p-2">
                            <Select
                              value={row.estado}
                              onValueChange={(val) => handleCellEdit(row.rowId, "estado", val)}
                            >
                              <SelectTrigger className="h-7 text-xs">
                                <SelectValue />
                              </SelectTrigger>
                              <SelectContent>
                                <SelectItem value="Operativo">Operativo</SelectItem>
                                <SelectItem value="En mantenimiento">En mantenimiento</SelectItem>
                                <SelectItem value="Inoperativo">Inoperativo</SelectItem>
                                <SelectItem value="Fuera de servicio">Fuera de servicio</SelectItem>
                              </SelectContent>
                            </Select>
                          </td>

                          {/* CRITICIDAD */}
                          <td className="p-2">
                            <Select
                              value={row.criticidad}
                              onValueChange={(val) => handleCellEdit(row.rowId, "criticidad", val)}
                            >
                              <SelectTrigger className="h-7 text-xs">
                                <SelectValue />
                              </SelectTrigger>
                              <SelectContent>
                                <SelectItem value="Alta">Alta</SelectItem>
                                <SelectItem value="Media">Media</SelectItem>
                                <SelectItem value="Baja">Baja</SelectItem>
                              </SelectContent>
                            </Select>
                          </td>

                          {/* ACCIONES: ELIMINAR */}
                          <td className="p-2 text-center">
                            <Button
                              type="button"
                              variant="ghost"
                              size="icon"
                              onClick={() => handleDeleteRow(row.rowId)}
                              className="size-6 text-muted-foreground hover:text-red-600 hover:bg-red-500/10"
                              title="Eliminar de la lista"
                            >
                              <Trash2 className="size-3.5" />
                            </Button>
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>

              {/* NOTA DE AYUDA INFERIOR */}
              <div className="flex items-center justify-between text-[11px] text-muted-foreground px-1">
                <span>
                  💡 Puedes editar cualquier celda directamente en la tabla para subsanar errores antes de guardar.
                </span>
                <span>
                  Mostrando {displayRows.length} de {summary.total} equipos
                </span>
              </div>
            </div>
          )}
        </div>

        {/* PIE DE PÁGINA CON BOTÓN DE ENVÍO */}
        <DialogFooter className="flex flex-row items-center justify-between pt-3 border-t">
          <Button
            type="button"
            variant="ghost"
            size="sm"
            onClick={() => setOpen(false)}
            disabled={isSubmitting}
          >
            Cancelar
          </Button>

          {rawRows.length > 0 && (
            <div className="flex items-center gap-2">
              {summary.errors > 0 ? (
                <div className="flex items-center gap-2">
                  <span className="text-xs text-red-600 font-medium">
                    {summary.errors} {summary.errors === 1 ? "error bloqueante" : "errores bloqueantes"}
                  </span>
                  <Button
                    type="button"
                    size="sm"
                    disabled
                    className="bg-muted text-muted-foreground cursor-not-allowed opacity-60"
                  >
                    Corrige los errores para importar
                  </Button>
                </div>
              ) : (
                <Button
                  type="button"
                  size="sm"
                  onClick={handleSubmit}
                  disabled={isSubmitting || summary.total === 0}
                  className="bg-emerald-600 hover:bg-emerald-700 text-white gap-1.5 shadow-sm"
                >
                  {isSubmitting ? (
                    <>
                      <Loader2 className="size-4 animate-spin" /> Guardando activos...
                    </>
                  ) : (
                    <>
                      <FileCheck2 className="size-4" /> Importar {summary.total} {summary.total === 1 ? "equipo" : "equipos"} al inventario
                    </>
                  )}
                </Button>
              )}
            </div>
          )}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
