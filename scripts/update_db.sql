-- =================================================================
-- CREO BioAsset - Actualizaciones de Esquema y Mantenimientos
-- =================================================================
USE bioasset;

-- Actualizar mantenimientos que tengan descripción nula
UPDATE mantenimiento.Mantenimientos 
SET Descripcion = 'Mantenimiento preventivo regular y pruebas de funcionamiento' 
WHERE Descripcion IS NULL AND Tipo = 'Preventivo';

UPDATE mantenimiento.Mantenimientos 
SET Descripcion = 'Intervención técnica correctiva y verificación operativa' 
WHERE Descripcion IS NULL AND Tipo = 'Correctivo';
