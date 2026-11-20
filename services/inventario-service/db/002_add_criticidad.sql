IF COL_LENGTH('[inventario].[Activos]', 'Criticidad') IS NULL
BEGIN
    ALTER TABLE [inventario].[Activos] ADD [Criticidad] NVARCHAR(50) NOT NULL DEFAULT 'Media';
END;
