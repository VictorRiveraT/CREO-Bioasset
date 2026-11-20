-- ===================================================
-- CREO BioAsset - Demo / Test Fixtures (OPCIONAL)
-- Utilizar SOLO para pruebas en ambientes locales o demos.
-- ===================================================
USE bioasset;

DECLARE @AdminId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM auth.Usuarios WHERE Rol = 'admin');
DECLARE @BiomedicoId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM auth.Usuarios WHERE Rol = 'biomedico');
DECLARE @AsistencialId UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM auth.Usuarios WHERE Rol = 'asistencial');

IF @BiomedicoId IS NULL SET @BiomedicoId = NEWID();
IF @AdminId IS NULL SET @AdminId = NEWID();

DECLARE @Ub_Mira_P1 UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM inventario.Ubicaciones WHERE Nombre = 'Emergencia' AND Sede = 'Miraflores');
DECLARE @Ub_Mira_P2 UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM inventario.Ubicaciones WHERE Nombre = 'UCI Adultos' AND Sede = 'Miraflores');
DECLARE @Ub_SanI_P1 UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM inventario.Ubicaciones WHERE Nombre = 'Laboratorio' AND Sede = 'San Isidro');
DECLARE @Ub_SanI_P3 UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM inventario.Ubicaciones WHERE Nombre = 'Quirofano A' AND Sede = 'San Isidro');
DECLARE @Ub_Surco_S1 UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM inventario.Ubicaciones WHERE Nombre = 'Imagenologia' AND Sede LIKE '%Surco%');
DECLARE @Ub_Surco_P2 UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM inventario.Ubicaciones WHERE Nombre = 'Pediatria' AND Sede LIKE '%Surco%');
DECLARE @Ub_Lima_P4 UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM inventario.Ubicaciones WHERE Nombre = 'Cardiologia' AND Sede = 'Lima Centro');
DECLARE @Ub_Lima_S2 UNIQUEIDENTIFIER = (SELECT TOP 1 Id FROM inventario.Ubicaciones WHERE Nombre = 'Almacen Central' AND Sede = 'Lima Centro');

IF @Ub_Mira_P1 IS NULL SET @Ub_Mira_P1 = (SELECT TOP 1 Id FROM inventario.Ubicaciones);
IF @Ub_Mira_P2 IS NULL SET @Ub_Mira_P2 = @Ub_Mira_P1;
IF @Ub_SanI_P1 IS NULL SET @Ub_SanI_P1 = @Ub_Mira_P1;
IF @Ub_SanI_P3 IS NULL SET @Ub_SanI_P3 = @Ub_Mira_P1;
IF @Ub_Surco_S1 IS NULL SET @Ub_Surco_S1 = @Ub_Mira_P1;
IF @Ub_Surco_P2 IS NULL SET @Ub_Surco_P2 = @Ub_Mira_P1;
IF @Ub_Lima_P4 IS NULL SET @Ub_Lima_P4 = @Ub_Mira_P1;
IF @Ub_Lima_S2 IS NULL SET @Ub_Lima_S2 = @Ub_Mira_P1;

DECLARE @Eq1 UNIQUEIDENTIFIER = NEWID(); DECLARE @Eq2 UNIQUEIDENTIFIER = NEWID(); DECLARE @Eq3 UNIQUEIDENTIFIER = NEWID();
DECLARE @Eq4 UNIQUEIDENTIFIER = NEWID(); DECLARE @Eq5 UNIQUEIDENTIFIER = NEWID();

INSERT INTO inventario.Activos (Id, Codigo, Nombre, Categoria, Marca, Modelo, Serie, UbicacionId, Estado, FechaAdquisicion, ProximoMantenimiento, Criticidad, ClaseActivo, activo) VALUES
(@Eq1, 'BM-001', 'Monitor Multiparámetro', 'Monitoreo', 'Philips', 'IntelliVue MX400', 'PH123001', @Ub_Mira_P2, 'Operativo', '2023-01-10', '2026-10-01', 'Alta', 'Equipo Biomédico', 1),
(@Eq2, 'BM-002', 'Monitor de Signos Vitales', 'Monitoreo', 'Philips', 'IntelliVue MX400', 'PH123002', @Ub_Mira_P1, 'Operativo', '2023-01-10', '2026-10-01', 'Media', 'Equipo Biomédico', 1),
(@Eq3, 'BM-003', 'Monitor Fetal', 'Monitoreo', 'GE Healthcare', 'Corometrics 250cx', 'GE44332', @Ub_Surco_P2, 'En mantenimiento', '2022-05-12', '2026-09-01', 'Media', 'Equipo Biomédico', 1),
(@Eq4, 'BM-004', 'Monitor Multiparámetro', 'Monitoreo', 'Mindray', 'BeneVision N12', 'MD45001', @Ub_Lima_P4, 'Operativo', '2023-05-15', '2026-11-15', 'Alta', 'Equipo Biomédico', 1),
(@Eq5, 'BM-005', 'Desfibrilador Clínico', 'Soporte vital', 'Mindray', 'BeneHeart D3', 'MD223301', @Ub_Mira_P2, 'Operativo', '2023-03-11', '2026-10-15', 'Alta', 'Equipo Biomédico', 1);
