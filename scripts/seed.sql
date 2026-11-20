-- =================================================================
-- CREO BioAsset - Script de Inicialización Limpia de Producción
-- Configura las Ubicaciones y los Catálogos Maestros de la Clínica.
-- Cero datos estáticos o ficticios (sin activos ni mantenimientos falsos).
-- =================================================================
USE bioasset;

-- Limpieza de tablas transaccionales (para inicialización limpia)
DELETE FROM inventario.Movimientos;
DELETE FROM mantenimiento.Mantenimientos;
DELETE FROM mantenimiento.Incidencias;
DELETE FROM alertas.Alertas;
DELETE FROM analitica.Metricas;
DELETE FROM inventario.Activos;

-- -----------------------------------------------------------------
-- 1. Ubicaciones Físicas y Sedes Hospitalarias Oficiales
-- -----------------------------------------------------------------
DELETE FROM inventario.Ubicaciones;

INSERT INTO inventario.Ubicaciones (Id, Nombre, Descripcion, Piso, Sede, Activo) VALUES 
(NEWID(), 'Emergencia', 'Sala de Triaje y Emergencias', 'Piso 1', 'Miraflores', 1),
(NEWID(), 'UCI Adultos', 'Unidad de Cuidados Intensivos', 'Piso 2', 'Miraflores', 1),
(NEWID(), 'Laboratorio', 'Análisis clínicos y patología', 'Piso 1', 'San Isidro', 1),
(NEWID(), 'Quirófano A', 'Centro Quirúrgico Principal', 'Piso 3', 'San Isidro', 1),
(NEWID(), 'Imagenología', 'Rayos X, RM y Tomografía', 'Sótano 1', 'Santiago de Surco', 1),
(NEWID(), 'Pediatría', 'Hospitalización Infantil', 'Piso 2', 'Santiago de Surco', 1),
(NEWID(), 'Cardiología', 'Pabellón de Cardiología y Procedimientos', 'Piso 4', 'Lima Centro', 1),
(NEWID(), 'Almacén Central', 'Almacén general y equipos de reserva', 'Sótano 2', 'Lima Centro', 1);

-- -----------------------------------------------------------------
-- 2. Catálogos Maestros del Sistema (inventario.OpcionesCatalogo)
-- -----------------------------------------------------------------
DELETE FROM inventario.OpcionesCatalogo;

-- Clases de Activo Patrimonial
INSERT INTO inventario.OpcionesCatalogo (Id, Tipo, Valor, Descripcion, Sede, Orden, Activo) VALUES
(NEWID(), 'clase_activo', 'Equipo Biomédico', '[BM] Equipos médicos y electromédicos de uso clínico y asistencial', 'Todas', 1, 1),
(NEWID(), 'clase_activo', 'Equipo Tecnológico / TI', '[TI] Equipos de cómputo, servidores, redes y tecnología hospitalaria', 'Todas', 2, 1),
(NEWID(), 'clase_activo', 'Mobiliario', '[MO] Camas clínicas, camillas, vitrinas y mobiliario hospitalario', 'Todas', 3, 1),
(NEWID(), 'clase_activo', 'Instrumental', '[IN] Cajas quirúrgicas, instrumental quirúrgico y accesorios médicos esterilizables', 'Todas', 4, 1);

-- Categorías de Equipos
INSERT INTO inventario.OpcionesCatalogo (Id, Tipo, Valor, Descripcion, Sede, Orden, Activo) VALUES
(NEWID(), 'categoria', 'Diagnóstico por imagen', 'Rayos X, ecografía, resonancia y tomografía', 'Todas', 1, 1),
(NEWID(), 'categoria', 'Monitoreo', 'Monitores multiparámetro, signos vitales y fetales', 'Todas', 2, 1),
(NEWID(), 'categoria', 'Soporte vital', 'Ventiladores, desfibriladores y anestesia', 'Todas', 3, 1),
(NEWID(), 'categoria', 'Terapia', 'Bombas de infusión, electrobisturí y fototerapia', 'Todas', 4, 1),
(NEWID(), 'categoria', 'Laboratorio', 'Analizadores clínicos, centrífugas y microscopios', 'Todas', 5, 1),
(NEWID(), 'categoria', 'Odontología', 'Sillones dentales, compresoras y piezas de mano', 'Todas', 6, 1),
(NEWID(), 'categoria', 'Rehabilitación', 'Equipos de terapia física y estimulación', 'Todas', 7, 1),
(NEWID(), 'categoria', 'Tecnológico / TI', 'Servidores, estaciones de trabajo y switches', 'Todas', 8, 1);

-- Estados Operativos de Equipos
INSERT INTO inventario.OpcionesCatalogo (Id, Tipo, Valor, Descripcion, Sede, Orden, Activo) VALUES
(NEWID(), 'estado_equipo', 'Operativo', 'Equipo en funcionamiento normal y apto para uso clínico', 'Todas', 1, 1),
(NEWID(), 'estado_equipo', 'En mantenimiento', 'Equipo en intervención técnica o ronda preventiva', 'Todas', 2, 1),
(NEWID(), 'estado_equipo', 'Fuera de servicio', 'Equipo con falla crítica retirado de atención', 'Todas', 3, 1),
(NEWID(), 'estado_equipo', 'De baja', 'Equipo desincorporado del parque biomédico', 'Todas', 4, 1);

-- Motivos de Traslado y Movimiento
INSERT INTO inventario.OpcionesCatalogo (Id, Tipo, Valor, Descripcion, Sede, Orden, Activo) VALUES
(NEWID(), 'motivo_traslado', 'Mantenimiento preventivo', 'Traslado a taller para calibración o ronda', 'Todas', 1, 1),
(NEWID(), 'motivo_traslado', 'Mantenimiento correctivo', 'Traslado por avería o reemplazo de componentes', 'Todas', 2, 1),
(NEWID(), 'motivo_traslado', 'Calibración', 'Envío a metrología o calibración certificada', 'Todas', 3, 1),
(NEWID(), 'motivo_traslado', 'Préstamo inter-áreas', 'Cesión temporal a otro servicio clínico', 'Todas', 4, 1),
(NEWID(), 'motivo_traslado', 'Reubicación permanente', 'Cambio definitivo de área o servicio', 'Todas', 5, 1),
(NEWID(), 'motivo_traslado', 'Baja temporal', 'Almacenamiento temporal por desuso', 'Todas', 6, 1),
(NEWID(), 'motivo_traslado', 'Actualización tecnológica', 'Mejora de hardware o software', 'Todas', 7, 1),
(NEWID(), 'motivo_traslado', 'Evaluación técnica', 'Inspección de seguridad eléctrica o peritaje', 'Todas', 8, 1);

-- Tipos de Mantenimiento
INSERT INTO inventario.OpcionesCatalogo (Id, Tipo, Valor, Descripcion, Sede, Orden, Activo) VALUES
(NEWID(), 'tipo_mantenimiento', 'Preventivo', 'Mantenimiento programado periódico y limpieza', 'Todas', 1, 1),
(NEWID(), 'tipo_mantenimiento', 'Correctivo', 'Reparación ante falla o avería imprevista', 'Todas', 2, 1),
(NEWID(), 'tipo_mantenimiento', 'Calibración', 'Ajuste metrológico según patrones trazables', 'Todas', 3, 1),
(NEWID(), 'tipo_mantenimiento', 'Predictivo', 'Análisis de tendencias y desgaste de componentes', 'Todas', 4, 1),
(NEWID(), 'tipo_mantenimiento', 'Instalación / Puesta en marcha', 'Comisionamiento inicial de equipo nuevo', 'Todas', 5, 1);

-- Resultados de Mantenimiento
INSERT INTO inventario.OpcionesCatalogo (Id, Tipo, Valor, Descripcion, Sede, Orden, Activo) VALUES
(NEWID(), 'resultado_mantenimiento', 'Completado / Operativo', 'Equipo verificado y entregado conforme', 'Todas', 1, 1),
(NEWID(), 'resultado_mantenimiento', 'Pendiente de repuestos', 'En espera de repuestos o insumos críticos', 'Todas', 2, 1),
(NEWID(), 'resultado_mantenimiento', 'Requiere evaluación adicional', 'Derivado a soporte técnico especializado', 'Todas', 3, 1),
(NEWID(), 'resultado_mantenimiento', 'No superó pruebas / Fuera de servicio', 'Rechazado en control de calidad técnica', 'Todas', 4, 1);

-- Fallas Frecuentes y Síntomas
INSERT INTO inventario.OpcionesCatalogo (Id, Tipo, Valor, Descripcion, Sede, Orden, Activo) VALUES
(NEWID(), 'falla_frecuente', 'Falla de encendido / No inicia', '{"categoria":"Todas","marca":"Todas","modelo":"Todos","detalle":"Problema en cable poder o circuito fuente"}', 'Todas', 1, 1),
(NEWID(), 'falla_frecuente', 'Falla en sensor SpO2 / Cables ECG', '{"categoria":"Monitoreo","marca":"Todas","modelo":"Todos","detalle":"Sensor desconectado o cable roto"}', 'Todas', 2, 1),
(NEWID(), 'falla_frecuente', 'Fuga de aire / presión en manguera NIBP', '{"categoria":"Monitoreo","marca":"Todas","modelo":"Todos","detalle":"Manguito o conector rápido agrietado"}', 'Todas', 3, 1),
(NEWID(), 'falla_frecuente', 'Error de calibración en celda de O2', '{"categoria":"Soporte vital","marca":"Todas","modelo":"Todos","detalle":"Celda de oxígeno agotada o desajustada"}', 'Todas', 4, 1),
(NEWID(), 'falla_frecuente', 'Batería degradada / no retiene carga', '{"categoria":"Soporte vital","marca":"Todas","modelo":"Todos","detalle":"Batería de litio superó ciclos de vida"}', 'Todas', 5, 1),
(NEWID(), 'falla_frecuente', 'Pantalla táctil o perilla no responde', '{"categoria":"Monitoreo","marca":"Todas","modelo":"Todos","detalle":"Encoder rotativo o digitalizador descalibrado"}', 'Todas', 6, 1),
(NEWID(), 'falla_frecuente', 'Alarma persistente sin causa aparente', '{"categoria":"Todas","marca":"Todas","modelo":"Todos","detalle":"Sensor sucio o umbral desajustado"}', 'Todas', 7, 1),
(NEWID(), 'falla_frecuente', 'Fallo de palas / descarga de desfibrilador', '{"categoria":"Reanimación","marca":"Todas","modelo":"Todos","detalle":"Error de sincronismo o impedancia alta"}', 'Todas', 8, 1),
(NEWID(), 'falla_frecuente', 'Descalibración o lectura errónea en cartucho', '{"categoria":"Laboratorio","marca":"Todas","modelo":"Todos","detalle":"Error de temperatura o pines sucios"}', 'Todas', 9, 1),
(NEWID(), 'falla_frecuente', 'Problema de conexión / red / impresión', '{"categoria":"Tecnológico / TI","marca":"Todas","modelo":"Todos","detalle":"Falla en tarjeta de red o puerto de comunicación"}', 'Todas', 10, 1);
