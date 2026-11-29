using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;
using RabbitMQ.Client;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore.Infrastructure;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Authorization;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCors();
builder.Services.AddDbContext<MantDb>(o => o.UseSqlServer(
    builder.Configuration.GetConnectionString("Default"),
    sqlOpts => sqlOpts.EnableRetryOnFailure(5, TimeSpan.FromSeconds(10), null)
));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options => {
        options.TokenValidationParameters = new TokenValidationParameters {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Secret"])),
            ValidateIssuer = false, ValidateAudience = false
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();
app.UseCors(b => b.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());
app.UseAuthentication();
app.UseAuthorization();

var uploadsPath = Path.Combine(Directory.GetCurrentDirectory(), "uploads");
if (!Directory.Exists(uploadsPath)) Directory.CreateDirectory(uploadsPath);
app.UseStaticFiles(new StaticFileOptions {
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(uploadsPath),
    RequestPath = "/uploads"
});

async Task<string?> ProcessUpload(string? base64Str) {
    if (!string.IsNullOrEmpty(base64Str) && base64Str.StartsWith("data:")) {
        var parts = base64Str.Split(',');
        if (parts.Length > 1) {
            var meta = parts[0];
            var base64Data = parts[1];
            if (base64Data.Length > 20 * 1024 * 1024) return null; // Reject > ~15MB
            var ext = meta.Contains("application/pdf") ? ".pdf" : 
                      meta.Contains("image/png") ? ".png" : 
                      meta.Contains("image/jpeg") ? ".jpg" : ".bin";
            var fileName = $"{Guid.NewGuid()}{ext}";
            var filePath = Path.Combine(uploadsPath, fileName);
            await System.IO.File.WriteAllBytesAsync(filePath, Convert.FromBase64String(base64Data));
            return $"/api/mantenimiento/uploads/{fileName}";
        }
    }
    return base64Str;
}

async Task<string?> ProcessObservacionesWithUploads(string? obsJson) {
    if (string.IsNullOrEmpty(obsJson)) return obsJson;
    try {
        var node = System.Text.Json.Nodes.JsonNode.Parse(obsJson);
        if (node is System.Text.Json.Nodes.JsonObject obj && obj.TryGetPropertyValue("fotos", out var fotosNode) && fotosNode is System.Text.Json.Nodes.JsonArray arr) {
            for (int i = 0; i < arr.Count; i++) {
                var item = arr[i]?.ToString();
                if (!string.IsNullOrEmpty(item) && item.StartsWith("data:")) {
                    var uploadedUrl = await ProcessUpload(item);
                    arr[i] = uploadedUrl;
                }
            }
            return obj.ToJsonString();
        }
    } catch {
        // Ignorar si no es JSON estructurado
    }
    return obsJson;
}

static List<string> GetUserAllowedSedes(HttpContext ctx) {
    var list = new List<string>();
    var sede = ctx.User.FindFirst("sede")?.Value;
    if (!string.IsNullOrEmpty(sede)) {
        var sl = sede.Trim().ToLower();
        if (sl != "todas" && !sl.Contains("todas")) {
            list.Add(sl);
            if (sl == "surco") list.Add("santiago de surco");
            if (sl == "santiago de surco") list.Add("surco");
        }
    }
    var sedeTemporal = ctx.User.FindFirst("sedeTemporal")?.Value;
    if (!string.IsNullOrEmpty(sedeTemporal) && sedeTemporal != "[]" && sedeTemporal != "Ninguna") {
        var today = DateTime.UtcNow.AddHours(-5).Date;
        try {
            var temp = System.Text.Json.JsonSerializer.Deserialize<List<string>>(sedeTemporal);
            if (temp != null) {
                foreach (var s in temp) {
                    var sl = s.Trim().ToLower();
                    if (sl != "todas" && !sl.Contains("todas")) {
                        list.Add(sl);
                        if (sl == "surco") list.Add("santiago de surco");
                        if (sl == "santiago de surco") list.Add("surco");
                    }
                }
            }
        } catch {}
        try {
            var temp = System.Text.Json.JsonSerializer.Deserialize<List<System.Text.Json.JsonElement>>(sedeTemporal);
            foreach(var t in temp ?? new List<System.Text.Json.JsonElement>()) {
                if (t.TryGetProperty("sede", out var s) && s.GetString() != null) {
                    var sl = s.GetString()!.Trim().ToLower();
                    if (sl != "todas" && !sl.Contains("todas")) {
                        bool expired = false;
                        if (t.TryGetProperty("hasta", out var h) && h.GetString() != null) {
                            if (DateTime.TryParse(h.GetString(), out var dH) && dH.Date < today) {
                                expired = true;
                            }
                        }
                        if (!expired) {
                            list.Add(sl);
                            if (sl == "surco") list.Add("santiago de surco");
                            if (sl == "santiago de surco") list.Add("surco");
                        }
                    }
                }
            }
        } catch {}
    }
    return list.Distinct().ToList();
}

static bool IsUserGlobal(HttpContext ctx) {
    var sede = ctx.User.FindFirst("sede")?.Value;
    if (string.IsNullOrEmpty(sede) || sede.Trim().ToLower() == "todas" || sede.ToLower().Contains("todas")) {
        return true;
    }
    var sedeTemporal = ctx.User.FindFirst("sedeTemporal")?.Value;
    if (!string.IsNullOrEmpty(sedeTemporal) && sedeTemporal != "[]" && sedeTemporal != "Ninguna") {
        var today = DateTime.UtcNow.AddHours(-5).Date;
        try {
            var temp = System.Text.Json.JsonSerializer.Deserialize<List<string>>(sedeTemporal);
            if (temp != null && temp.Any(s => s.Trim().ToLower() == "todas" || s.ToLower().Contains("todas"))) {
                return true;
            }
        } catch {}
        try {
            var temp = System.Text.Json.JsonSerializer.Deserialize<List<System.Text.Json.JsonElement>>(sedeTemporal);
            foreach(var t in temp ?? new List<System.Text.Json.JsonElement>()) {
                if (t.TryGetProperty("sede", out var s) && s.GetString() != null) {
                    var sVal = s.GetString()!.Trim().ToLower();
                    if (sVal == "todas" || sVal.Contains("todas")) {
                        bool expired = false;
                        if (t.TryGetProperty("hasta", out var h) && h.GetString() != null) {
                            if (DateTime.TryParse(h.GetString(), out var dH) && dH.Date < today) {
                                expired = true;
                            }
                        }
                        if (!expired) return true;
                    }
                }
            }
        } catch {}
    }
    return false;
}

static bool CanUserEdit(HttpContext ctx, string module) {
    var permisosJson = ctx.User.FindFirst("permisos")?.Value;
    if (!string.IsNullOrEmpty(permisosJson) && permisosJson != "{}") {
        try {
            using var doc = System.Text.Json.JsonDocument.Parse(permisosJson);
            if (doc.RootElement.TryGetProperty(module, out var modElem)) {
                if (modElem.ValueKind == System.Text.Json.JsonValueKind.True) return true;
                if (modElem.ValueKind == System.Text.Json.JsonValueKind.False) return false;
                if (modElem.ValueKind == System.Text.Json.JsonValueKind.Object) {
                    if (modElem.TryGetProperty("edit", out var editProp)) {
                        return editProp.GetBoolean();
                    }
                }
            }
        } catch {}
    }

    var rol = (ctx.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "").Trim().ToLower();
    if (rol == "admin" || rol == "administrador") return true;

    if (rol == "biomedico") {
        return module switch {
            "inventario" => true,
            "movimientos" => true,
            "mantenimiento" => true,
            "incidencias" => true,
            "alertas" => true,
            "reportes" => true,
            "controles" => true,
            _ => false
        };
    }
    if (rol == "asistencial") {
        return module == "incidencias";
    }
    return false;
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapPost("/upload", [Authorize] async (System.Text.Json.Nodes.JsonObject req) => {
    if (req.TryGetPropertyValue("base64", out var b64) && b64 != null) {
        var url = await ProcessUpload(b64.ToString());
        return Results.Ok(new { url });
    }
    return Results.BadRequest(new { error = "No se proporcionó archivo base64." });
});

app.MapGet("/mantenimientos", [Authorize] async (MantDb db, HttpContext ctx, int page = 1, int limit = 1000) => {
    var q = db.Mantenimientos.AsQueryable();
    if (!IsUserGlobal(ctx)) {
        var sedesPermitidas = GetUserAllowedSedes(ctx);
        var allUbicaciones = await db.Ubicaciones.ToListAsync();
        var allowedUbicaciones = allUbicaciones
            .Where(u => sedesPermitidas.Contains((u.Sede ?? "").Trim().ToLower()))
            .Select(u => u.Id)
            .ToList();
        var allowedActivos = await db.Activos.Where(a => allowedUbicaciones.Contains(a.UbicacionId)).Select(a => a.Id).ToListAsync();
        q = q.Where(m => allowedActivos.Contains(m.ActivoId));
    }
    var total = await q.CountAsync();
    var items = await q.OrderByDescending(m => m.Fecha).Skip((page - 1) * limit).Take(limit).ToListAsync();
    return Results.Ok(new { mantenimientos = items, total, page, limit });
});

app.MapGet("/mantenimientos/{id}", [Authorize] async (Guid id, MantDb db, HttpContext ctx) => {
    var m = await db.Mantenimientos.FindAsync(id);
    if (m == null) return Results.NotFound();

    if (!IsUserGlobal(ctx)) {
        var sedesPermitidas = GetUserAllowedSedes(ctx);
        var a = await db.Activos.FindAsync(m.ActivoId);
        if (a != null) {
            var u = await db.Ubicaciones.FindAsync(a.UbicacionId);
            if (u == null || !sedesPermitidas.Contains((u.Sede ?? "").Trim().ToLower())) return Results.Forbid();
        }
    }

    return Results.Ok(new { mantenimiento = m });
});

app.MapPost("/mantenimientos", [Authorize(Roles = "admin,biomedico")] async (CreateMantenimientoDto dto, MantDb db, HttpContext ctx) => {
    if (!CanUserEdit(ctx, "mantenimiento")) return Results.Forbid();
    if (!IsUserGlobal(ctx)) {
        var sedesPermitidas = GetUserAllowedSedes(ctx);
        var a = await db.Activos.FindAsync(dto.ActivoId);
        if (a != null) {
            var u = await db.Ubicaciones.FindAsync(a.UbicacionId);
            if (u == null || !sedesPermitidas.Contains((u.Sede ?? "").Trim().ToLower())) return Results.Forbid();
        }
    }
    var userIdStr = ctx.User.FindFirst("id")?.Value;
    Guid userGuid = Guid.Empty;
    if (!string.IsNullOrEmpty(userIdStr)) Guid.TryParse(userIdStr, out userGuid);

    var entity = new Mantenimiento {
        Id = Guid.NewGuid(),
        ActivoId = dto.ActivoId,
        BiomedicoId = dto.BiomedicoId.HasValue && dto.BiomedicoId.Value != Guid.Empty ? dto.BiomedicoId.Value : userGuid,
        Tipo = dto.Tipo ?? "Preventivo",
        Estado = dto.Estado ?? "Pendiente",
        Descripcion = dto.Descripcion ?? "",
        ProximaFecha = dto.ProximaFecha,
        Fecha = dto.Fecha ?? DateTime.UtcNow.ToString("yyyy-MM-dd"),
        Observaciones = await ProcessObservacionesWithUploads(dto.Observaciones),
        ArchivoBase64 = await ProcessUpload(dto.ArchivoBase64),
        IncidenciaId = dto.IncidenciaId,
        Costo = dto.Costo,
        Proveedor = dto.Proveedor
    };
    db.Mantenimientos.Add(entity);

    if (entity.IncidenciaId.HasValue) {
        var inc = await db.Incidencias.FindAsync(entity.IncidenciaId.Value);
        if (inc != null) {
            if (entity.Estado == "Completado" || entity.Estado == "Finalizado" || entity.Estado == "De baja") {
                inc.Estado = "Cerrada";
            } else if (entity.Estado == "En progreso") {
                inc.Estado = "En revision";
            }
        }
    }

    // Update equipment next maintenance date & status directly
    var activoTarget = await db.Activos.FindAsync(entity.ActivoId);
    if (activoTarget != null) {
        if (!string.IsNullOrEmpty(entity.ProximaFecha)) {
            activoTarget.ProximoMantenimiento = entity.ProximaFecha;
        }
        if (entity.Estado == "Completado" || entity.Estado == "Finalizado") {
            activoTarget.Estado = "Operativo";
        } else if (entity.Estado == "En progreso") {
            activoTarget.Estado = "En mantenimiento";
        }
    }

    await db.SaveChangesAsync();
    EventBus.Publish("mantenimientos_q", new { Action = "Created", Data = entity });
    return Results.Created($"/mantenimientos/{entity.Id}", entity);
});

app.MapPut("/mantenimientos/{id}", [Authorize(Roles = "admin,biomedico")] async (Guid id, System.Text.Json.Nodes.JsonObject dto, MantDb db, HttpContext ctx) => {
    if (!CanUserEdit(ctx, "mantenimiento")) return Results.Forbid();
    var m = await db.Mantenimientos.FindAsync(id);
    if (m == null) return Results.NotFound();

    if (!IsUserGlobal(ctx)) {
        var sedesPermitidas = GetUserAllowedSedes(ctx);
        var a = await db.Activos.FindAsync(m.ActivoId);
        if (a != null) {
            var u = await db.Ubicaciones.FindAsync(a.UbicacionId);
            if (u == null || !sedesPermitidas.Contains((u.Sede ?? "").Trim().ToLower())) return Results.Forbid();
        }
    }

    if (dto.TryGetPropertyValue("estado", out var est) && est != null) m.Estado = est.ToString();
    if (dto.TryGetPropertyValue("descripcion", out var desc) && desc != null) m.Descripcion = desc.ToString();
    if (dto.TryGetPropertyValue("tipo", out var tipo) && tipo != null) m.Tipo = tipo.ToString();
    if (dto.TryGetPropertyValue("proxima_fecha", out var pf) && pf != null) m.ProximaFecha = pf.ToString();
    else if (dto.TryGetPropertyValue("proximaFecha", out var pf2) && pf2 != null) m.ProximaFecha = pf2.ToString();
    if (dto.TryGetPropertyValue("fecha", out var fecha) && fecha != null) m.Fecha = fecha.ToString();
    if (dto.TryGetPropertyValue("observaciones", out var obs) && obs != null) m.Observaciones = await ProcessObservacionesWithUploads(obs.ToString());
    if (dto.TryGetPropertyValue("proveedor", out var prov) && prov != null) m.Proveedor = prov.ToString();
    if (dto.TryGetPropertyValue("costo", out var costo) && costo != null && decimal.TryParse(costo.ToString(), out var cVal)) m.Costo = cVal;
    
    if (dto.TryGetPropertyValue("archivoBase64", out var arch) && arch != null) {
        var str = arch.ToString();
        if (str.StartsWith("data:")) m.ArchivoBase64 = await ProcessUpload(str);
        else m.ArchivoBase64 = str;
    }

    Guid? incId = null;
    if (dto.TryGetPropertyValue("incidencia_id", out var incVal) && incVal != null && Guid.TryParse(incVal.ToString(), out var gInc)) {
        incId = gInc;
    } else if (dto.TryGetPropertyValue("incidenciaId", out var incVal2) && incVal2 != null && Guid.TryParse(incVal2.ToString(), out var gInc2)) {
        incId = gInc2;
    } else if (m.IncidenciaId.HasValue) {
        incId = m.IncidenciaId;
    }

    if (incId.HasValue) {
        var inc = await db.Incidencias.FindAsync(incId.Value);
        if (inc != null) {
            if (m.Estado == "Completado" || m.Estado == "Finalizado" || m.Estado == "De baja") {
                inc.Estado = "Cerrada";
            } else if (m.Estado == "En progreso") {
                inc.Estado = "En revision";
            }
        }
    }

    // Synchronize equipment next maintenance date and state
    var activoTarget = await db.Activos.FindAsync(m.ActivoId);
    if (activoTarget != null) {
        if (!string.IsNullOrEmpty(m.ProximaFecha)) {
            activoTarget.ProximoMantenimiento = m.ProximaFecha;
        }
        if (m.Estado == "Completado" || m.Estado == "Finalizado") {
            activoTarget.Estado = "Operativo";
        } else if (m.Estado == "En progreso") {
            activoTarget.Estado = "En mantenimiento";
        }
    }

    await db.SaveChangesAsync();
    EventBus.Publish("mantenimientos_q", new { Action = "Updated", Data = m });
    return Results.NoContent();
});

app.MapGet("/incidencias", [Authorize] async (MantDb db, HttpContext ctx, int page = 1, int limit = 1000) => {
    var q = db.Incidencias.AsQueryable();
    if (!IsUserGlobal(ctx)) {
        var sedesPermitidas = GetUserAllowedSedes(ctx);
        var allUbicaciones = await db.Ubicaciones.ToListAsync();
        var allowedUbicaciones = allUbicaciones
            .Where(u => sedesPermitidas.Contains((u.Sede ?? "").Trim().ToLower()))
            .Select(u => u.Id)
            .ToList();
        var allowedActivos = await db.Activos.Where(a => allowedUbicaciones.Contains(a.UbicacionId)).Select(a => a.Id).ToListAsync();
        q = q.Where(i => allowedActivos.Contains(i.ActivoId));
    }
    var total = await q.CountAsync();
    var items = await q.Skip((page - 1) * limit).Take(limit).ToListAsync();
    return Results.Ok(new { incidencias = items, total, page, limit });
});

app.MapGet("/incidencias/{id}", [Authorize] async (Guid id, MantDb db, HttpContext ctx) => {
    var i = await db.Incidencias.FindAsync(id);
    if (i == null) return Results.NotFound();
    if (!IsUserGlobal(ctx)) {
        var sedesPermitidas = GetUserAllowedSedes(ctx);
        var a = await db.Activos.FindAsync(i.ActivoId);
        if (a != null) {
            var u = await db.Ubicaciones.FindAsync(a.UbicacionId);
            if (u == null || !sedesPermitidas.Contains((u.Sede ?? "").Trim().ToLower())) return Results.Forbid();
        }
    }
    return Results.Ok(new { incidencia = i });
});

app.MapPost("/incidencias", [Authorize] async (CreateIncidenciaDto dto, MantDb db, HttpContext ctx) => {
    if (!CanUserEdit(ctx, "incidencias")) return Results.Forbid();
    if (!IsUserGlobal(ctx)) {
        var sedesPermitidas = GetUserAllowedSedes(ctx);
        var a = await db.Activos.FindAsync(dto.ActivoId);
        if (a != null) {
            var u = await db.Ubicaciones.FindAsync(a.UbicacionId);
            if (u == null || !sedesPermitidas.Contains((u.Sede ?? "").Trim().ToLower())) return Results.Forbid();
        }
    }
    var userIdStr = ctx.User.FindFirst("id")?.Value;
    Guid userGuid = Guid.Empty;
    if (!string.IsNullOrEmpty(userIdStr)) Guid.TryParse(userIdStr, out userGuid);
    var entity = new Incidencia {
        Id = Guid.NewGuid(),
        ActivoId = dto.ActivoId,
        Titulo = dto.Titulo ?? "",
        Estado = "Abierta",
        RelacionadaId = dto.RelacionadaId,
        FechaOcurrencia = dto.FechaOcurrencia ?? DateTime.UtcNow.ToString("yyyy-MM-dd"),
        Descripcion = dto.Descripcion,
        Prioridad = dto.Prioridad ?? "Media",
        UsuarioId = userGuid != Guid.Empty ? userGuid : dto.UsuarioId,
        FechaCreacion = !string.IsNullOrEmpty(dto.FechaCreacion) ? dto.FechaCreacion : DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
    };
    db.Incidencias.Add(entity);
    await db.SaveChangesAsync();
    EventBus.Publish("incidencias_q", new { Action = "Created", Data = entity });
    return Results.Created($"/incidencias/{entity.Id}", entity);
});

app.MapPut("/incidencias/{id}", [Authorize(Roles = "admin,biomedico,asistencial")] async (Guid id, UpdateIncidenciaDto dto, MantDb db, HttpContext ctx) => {
    if (!CanUserEdit(ctx, "incidencias")) return Results.Forbid();
    var i = await db.Incidencias.FindAsync(id);
    if (i == null) return Results.NotFound();

    if (!IsUserGlobal(ctx)) {
        var sedesPermitidas = GetUserAllowedSedes(ctx);
        var a = await db.Activos.FindAsync(i.ActivoId);
        if (a != null) {
            var u = await db.Ubicaciones.FindAsync(a.UbicacionId);
            if (u == null || !sedesPermitidas.Contains((u.Sede ?? "").Trim().ToLower())) return Results.Forbid();
        }
    }

    var rol = (ctx.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "").Trim().ToLower();
    var userIdStr = ctx.User.FindFirst("id")?.Value;

    if (rol == "asistencial") {
        if (i.UsuarioId.HasValue && !string.IsNullOrEmpty(userIdStr) && Guid.TryParse(userIdStr, out var callerGuid)) {
            if (i.UsuarioId.Value != callerGuid) {
                return Results.Forbid();
            }
        }
        if (!string.IsNullOrEmpty(dto.Estado) && dto.Estado != i.Estado) {
            return Results.Forbid();
        }
    }

    if (!string.IsNullOrEmpty(dto.Estado)) i.Estado = dto.Estado;
    if (!string.IsNullOrEmpty(dto.Titulo)) i.Titulo = dto.Titulo;
    if (dto.RelacionadaId.HasValue) i.RelacionadaId = dto.RelacionadaId;
    if (!string.IsNullOrEmpty(dto.FechaOcurrencia)) i.FechaOcurrencia = dto.FechaOcurrencia;
    if (dto.Descripcion != null) i.Descripcion = dto.Descripcion;
    if (!string.IsNullOrEmpty(dto.Prioridad)) i.Prioridad = dto.Prioridad;
    await db.SaveChangesAsync();
    return Results.NoContent();
});

using (var scope = app.Services.CreateScope()) { 
    var dbContext = scope.ServiceProvider.GetRequiredService<MantDb>();
    try {
        var creator = (DatabaseFacade)dbContext.Database;
        var relationalCreator = creator.GetService<Microsoft.EntityFrameworkCore.Storage.IRelationalDatabaseCreator>();
        relationalCreator.EnsureCreated();
        relationalCreator.CreateTables();
    } catch {}
    
    // Auto-migrate new columns
    try {
        dbContext.Database.ExecuteSqlRaw(@"
            IF NOT EXISTS(SELECT * FROM sys.columns WHERE Name = N'Fecha' AND Object_ID = Object_ID(N'[mantenimiento].[Mantenimientos]'))
            BEGIN
                ALTER TABLE [mantenimiento].[Mantenimientos] ADD Fecha NVARCHAR(MAX) NULL
                ALTER TABLE [mantenimiento].[Mantenimientos] ADD Observaciones NVARCHAR(MAX) NULL
                ALTER TABLE [mantenimiento].[Mantenimientos] ADD ArchivoBase64 NVARCHAR(MAX) NULL
                ALTER TABLE [mantenimiento].[Mantenimientos] ADD IncidenciaId UNIQUEIDENTIFIER NULL
            END
            IF NOT EXISTS(SELECT * FROM sys.columns WHERE Name = N'Costo' AND Object_ID = Object_ID(N'[mantenimiento].[Mantenimientos]'))
            BEGIN
                ALTER TABLE [mantenimiento].[Mantenimientos] ADD Costo DECIMAL(18,2) NULL
                ALTER TABLE [mantenimiento].[Mantenimientos] ADD Proveedor NVARCHAR(100) NULL
            END
            IF NOT EXISTS(SELECT * FROM sys.columns WHERE Name = N'RelacionadaId' AND Object_ID = Object_ID(N'[mantenimiento].[Incidencias]'))
            BEGIN
                ALTER TABLE [mantenimiento].[Incidencias] ADD RelacionadaId UNIQUEIDENTIFIER NULL
            END
            IF NOT EXISTS(SELECT * FROM sys.columns WHERE Name = N'fecha_ocurrencia' AND Object_ID = Object_ID(N'[mantenimiento].[Incidencias]'))
            BEGIN
                ALTER TABLE [mantenimiento].[Incidencias] ADD fecha_ocurrencia NVARCHAR(MAX) NULL
                ALTER TABLE [mantenimiento].[Incidencias] ADD descripcion NVARCHAR(MAX) NULL
                ALTER TABLE [mantenimiento].[Incidencias] ADD prioridad NVARCHAR(50) NULL
                ALTER TABLE [mantenimiento].[Incidencias] ADD usuario_id UNIQUEIDENTIFIER NULL
                ALTER TABLE [mantenimiento].[Incidencias] ADD fecha_creacion NVARCHAR(MAX) NULL
            END
            UPDATE [mantenimiento].[Mantenimientos] SET Fecha = proxima_fecha WHERE Fecha IS NULL;
            UPDATE [mantenimiento].[Mantenimientos] SET Descripcion = 'Mantenimiento preventivo general' WHERE Descripcion IS NULL;
        ");
    } catch (Exception e) {
        Console.WriteLine(e);
    }
}
app.Run();

public class MantDb : DbContext {
    public MantDb(DbContextOptions<MantDb> options) : base(options) { }
    public DbSet<Mantenimiento> Mantenimientos => Set<Mantenimiento>();
    public DbSet<Incidencia> Incidencias => Set<Incidencia>();
    public DbSet<InvUbicacion> Ubicaciones => Set<InvUbicacion>();
    public DbSet<InvActivo> Activos => Set<InvActivo>();
    protected override void OnModelCreating(ModelBuilder modelBuilder) { 
        modelBuilder.HasDefaultSchema("mantenimiento"); 
        modelBuilder.Entity<InvUbicacion>().ToTable("Ubicaciones", "inventario");
        modelBuilder.Entity<InvActivo>().ToTable("Activos", "inventario");
    }
}

public class InvUbicacion { 
    [System.ComponentModel.DataAnnotations.Key] public Guid Id { get; set; } 
    public string Sede { get; set; } = ""; 
}

public class InvActivo { 
    [System.ComponentModel.DataAnnotations.Key] public Guid Id { get; set; } 
    public Guid UbicacionId { get; set; } 
    public string? Estado { get; set; }
    public string? ProximoMantenimiento { get; set; }
}

public class Mantenimiento {
    [Key] public Guid Id { get; set; } = Guid.NewGuid();
    [Column("activo_id"), JsonPropertyName("activo_id")] public Guid ActivoId { get; set; }
    [Column("biomedico_id"), JsonPropertyName("biomedico_id")] public Guid BiomedicoId { get; set; }
    public string Tipo { get; set; } = "";
    public string Estado { get; set; } = "";
    public string? Descripcion { get; set; } = "";
    [Column("proxima_fecha"), JsonPropertyName("proxima_fecha")] public string? ProximaFecha { get; set; }
    public string? Fecha { get; set; }
    public string? Observaciones { get; set; }
    public string? ArchivoBase64 { get; set; }
    [Column("IncidenciaId"), JsonPropertyName("incidencia_id")] public Guid? IncidenciaId { get; set; }
    public decimal? Costo { get; set; }
    public string? Proveedor { get; set; }
}

public class Incidencia {
    [Key] public Guid Id { get; set; } = Guid.NewGuid();
    [Column("activo_id"), JsonPropertyName("activo_id")] public Guid ActivoId { get; set; }
    public string Titulo { get; set; } = "";
    public string Estado { get; set; } = "";
    [Column("RelacionadaId"), JsonPropertyName("relacionada_id")] public Guid? RelacionadaId { get; set; }
    [Column("fecha_ocurrencia"), JsonPropertyName("fecha_ocurrencia")] public string? FechaOcurrencia { get; set; }
    [Column("descripcion"), JsonPropertyName("descripcion")] public string? Descripcion { get; set; }
    [Column("prioridad"), JsonPropertyName("prioridad")] public string? Prioridad { get; set; }
    [Column("usuario_id"), JsonPropertyName("usuario_id")] public Guid? UsuarioId { get; set; }
    [Column("fecha_creacion"), JsonPropertyName("fecha_creacion")] public string? FechaCreacion { get; set; }
}

public class CreateMantenimientoDto {
    [JsonPropertyName("activo_id")] public Guid ActivoId { get; set; }
    [JsonPropertyName("biomedico_id")] public Guid? BiomedicoId { get; set; }
    public string? Tipo { get; set; } = "Preventivo";
    public string? Estado { get; set; } = "Pendiente";
    public string? Descripcion { get; set; } = "";
    [JsonPropertyName("proxima_fecha")] public string? ProximaFecha { get; set; }
    public string? Fecha { get; set; }
    public string? Observaciones { get; set; }
    public string? ArchivoBase64 { get; set; }
    [JsonPropertyName("incidencia_id")] public Guid? IncidenciaId { get; set; }
    public decimal? Costo { get; set; }
    public string? Proveedor { get; set; }
}

public class UpdateMantenimientoDto {
    public string? Tipo { get; set; }
    public string? Estado { get; set; }
    public string? Descripcion { get; set; }
    [JsonPropertyName("proxima_fecha")] public string? ProximaFecha { get; set; }
    public string? Fecha { get; set; }
    public string? Observaciones { get; set; }
    public string? ArchivoBase64 { get; set; }
    [JsonPropertyName("incidencia_id")] public Guid? IncidenciaId { get; set; }
    public decimal? Costo { get; set; }
    public string? Proveedor { get; set; }
}

public class CreateIncidenciaDto {
    [JsonPropertyName("activo_id")] public Guid ActivoId { get; set; }
    public string Titulo { get; set; } = "";
    public string? Estado { get; set; } = "Abierta";
    [JsonPropertyName("relacionada_id")] public Guid? RelacionadaId { get; set; }
    [JsonPropertyName("fecha_ocurrencia")] public string? FechaOcurrencia { get; set; }
    [JsonPropertyName("descripcion")] public string? Descripcion { get; set; }
    [JsonPropertyName("prioridad")] public string? Prioridad { get; set; }
    [JsonPropertyName("usuario_id")] public Guid? UsuarioId { get; set; }
    [JsonPropertyName("fecha_creacion")] public string? FechaCreacion { get; set; }
}

public class UpdateIncidenciaDto {
    public string? Titulo { get; set; }
    public string? Estado { get; set; }
    [JsonPropertyName("relacionada_id")] public Guid? RelacionadaId { get; set; }
    [JsonPropertyName("fecha_ocurrencia")] public string? FechaOcurrencia { get; set; }
    [JsonPropertyName("descripcion")] public string? Descripcion { get; set; }
    [JsonPropertyName("prioridad")] public string? Prioridad { get; set; }
}

static class EventBus {
    private static IConnection? _connection;
    private static readonly object _lock = new object();

    private static IConnection GetConnection() {
        if (_connection != null && _connection.IsOpen) return _connection;
        lock (_lock) {
            if (_connection != null && _connection.IsOpen) return _connection;
            var factory = new ConnectionFactory() { 
                HostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "rabbitmq",
                AutomaticRecoveryEnabled = true,
                NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
            };
            _connection = factory.CreateConnection();
            return _connection;
        }
    }

    public static void Publish(string queue, object message) {
        try {
            var conn = GetConnection();
            using var channel = conn.CreateModel();
            channel.QueueDeclare(queue: queue, durable: false, exclusive: false, autoDelete: false, arguments: null);
            var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
            channel.BasicPublish(exchange: "", routingKey: queue, basicProperties: null, body: body);
        } catch (Exception e) {
            Console.WriteLine($"RabbitMQ Publish Error ({queue}): {e.Message}");
            lock (_lock) {
                try { _connection?.Dispose(); } catch {}
                _connection = null;
            }
        }
    }
}
