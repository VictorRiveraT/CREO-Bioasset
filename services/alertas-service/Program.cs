using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore.Infrastructure;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Authorization;
using System.Text;

using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Text.Json;
using System.Threading.Channels;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCors();
builder.Services.AddDbContext<AlertasDb>(o => o.UseSqlServer(
    builder.Configuration.GetConnectionString("Default"),
    sqlOpts => sqlOpts.EnableRetryOnFailure(5, TimeSpan.FromSeconds(10), null)
));

builder.Services.AddHostedService<RabbitMqListener>();
builder.Services.AddHostedService<DailyReportSchedulerService>();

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

app.MapGet("/alertas", [Authorize] async (AlertasDb db, HttpContext ctx) => {
    var q = db.Alertas.AsQueryable();
    if (!IsUserGlobal(ctx)) {
        var sedesPermitidas = GetUserAllowedSedes(ctx);
        var allUbicaciones = await db.Ubicaciones.ToListAsync();
        var allowedUbicaciones = allUbicaciones
            .Where(u => sedesPermitidas.Contains((u.Sede ?? "").Trim().ToLower()))
            .Select(u => u.Id)
            .ToList();
        var allowedActivos = await db.Activos.Where(a => allowedUbicaciones.Contains(a.UbicacionId)).Select(a => a.Id).ToListAsync();
        q = q.Where(a => allowedActivos.Contains(a.ActivoId));
    }

    var items = await q.ToListAsync();
    return Results.Ok(new { alertas = items });
});
app.MapMethods("/alertas/{id}", new[] { "PUT", "PATCH" }, [Authorize(Roles = "admin,biomedico")] async (Guid id, Alerta dto, AlertasDb db, HttpContext ctx) => {
    if (!CanUserEdit(ctx, "alertas")) return Results.Forbid();
    var alerta = await db.Alertas.FindAsync(id);
    if (alerta == null) return Results.NotFound();
    if (!IsUserGlobal(ctx)) {
        var sedesPermitidas = GetUserAllowedSedes(ctx);
        var a = await db.Activos.FindAsync(alerta.ActivoId);
        if (a != null) {
            var u = await db.Ubicaciones.FindAsync(a.UbicacionId);
            if (u == null || !sedesPermitidas.Contains((u.Sede ?? "").Trim().ToLower())) return Results.Forbid();
        }
    }
    alerta.Estado = dto.Estado;
    await db.SaveChangesAsync();
    return Results.Ok(alerta);
});

app.MapGet("/reportes-config", [Authorize(Roles = "admin,biomedico")] async (AlertasDb db, HttpContext ctx) => {
    try {
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();

        var usersList = new List<dynamic>();
        try {
            using (var cmd = conn.CreateCommand()) {
                cmd.CommandText = "SELECT Id, Nombre, Email, Rol, Sede, SedeTemporal, SedeTemporalHasta, Permisos, Activo FROM auth.Usuarios WHERE Activo = 1 ORDER BY Nombre ASC";
                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync()) {
                    usersList.Add(new {
                        Id = r.GetGuid(0),
                        Nombre = r.IsDBNull(1) ? "" : r.GetString(1),
                        Email = r.IsDBNull(2) ? "" : r.GetString(2),
                        Rol = r.IsDBNull(3) ? "" : r.GetString(3),
                        Sede = r.IsDBNull(4) ? "Todas" : r.GetString(4),
                        SedeTemporal = r.IsDBNull(5) ? "[]" : r.GetString(5),
                        SedeTemporalHasta = r.IsDBNull(6) ? (DateTime?)null : r.GetDateTime(6),
                        Permisos = r.IsDBNull(7) ? "{}" : r.GetString(7),
                        Activo = r.GetBoolean(8)
                    });
                }
            }
        } finally {
            if (conn.State == System.Data.ConnectionState.Open) await conn.CloseAsync();
        }

        var configs = await db.ConfiguracionesReportes.ToListAsync();

        bool isGlobal = IsUserGlobal(ctx);
        var sedesPermitidas = GetUserAllowedSedes(ctx);

        var filteredUsers = usersList.Where(u => {
            if (isGlobal) return true;
            var s = ((string)u.Sede).Trim().ToLower();
            return s == "todas" || sedesPermitidas.Contains(s);
        }).ToList();

        // Garantizar que cada usuario activo tenga su programación por defecto a las 5:00 a. m.
        bool needSave = false;
        foreach (var u in filteredUsers) {
            Guid uid = (Guid)u.Id;
            if (!configs.Any(c => c.UsuarioId == uid)) {
                var newCfg = new ConfiguracionReporte {
                    UsuarioId = uid,
                    Activo = true,
                    HoraEnvio = "05:00",
                    Frecuencia = "Diario",
                    DiaSemana = 1,
                    DiaMes = 1,
                    IncluirKpis = true,
                    IncluirAlertas = true,
                    IncluirMantenimientos = true,
                    FechaCreacion = DateTime.UtcNow,
                    FechaModificacion = DateTime.UtcNow
                };
                db.ConfiguracionesReportes.Add(newCfg);
                configs.Add(newCfg);
                needSave = true;
            }
        }
        if (needSave) {
            await db.SaveChangesAsync();
        }

        var resultConfigs = configs
            .Where(c => filteredUsers.Any(usr => (Guid)usr.Id == c.UsuarioId))
            .Select(c => {
                var u = filteredUsers.FirstOrDefault(usr => (Guid)usr.Id == c.UsuarioId);
                return new {
                    id = c.Id,
                    usuarioId = c.UsuarioId,
                    nombre = u != null ? (string)u.Nombre : "Usuario Desconocido",
                    email = u != null ? (string)u.Email : "",
                    rol = u != null ? (string)u.Rol : "",
                    sede = u != null ? (string)u.Sede : "",
                    sedeTemporal = u != null ? (string)u.SedeTemporal : "[]",
                    permisos = u != null ? (string)u.Permisos : "{}",
                    activo = c.Activo,
                    horaEnvio = c.HoraEnvio,
                    frecuencia = c.Frecuencia,
                    diaSemana = c.DiaSemana,
                    diaMes = c.DiaMes,
                    incluirKpis = c.IncluirKpis,
                    incluirAlertas = c.IncluirAlertas,
                    incluirMantenimientos = c.IncluirMantenimientos,
                    ultimoEnvio = c.UltimoEnvio,
                    fechaCreacion = c.FechaCreacion,
                    fechaModificacion = c.FechaModificacion
                };
            }).ToList();

        var availableUsers = filteredUsers.Select(u => new {
            id = (Guid)u.Id,
            nombre = (string)u.Nombre,
            email = (string)u.Email,
            rol = (string)u.Rol,
            sede = (string)u.Sede,
            permisos = (string)u.Permisos
        }).ToList();

        return Results.Ok(new { configuraciones = resultConfigs, usuariosDisponibles = availableUsers });
    } catch (Exception ex) {
        Console.WriteLine($"[get /reportes-config Error] {ex}");
        return Results.Problem(detail: ex.Message, statusCode: 500);
    }
});

app.MapGet("/reportes-config/usuario/{usuarioId}", [Authorize] async (Guid usuarioId, AlertasDb db, HttpContext ctx) => {
    try {
        var callerId = ctx.User.FindFirst("id")?.Value;
        var rol = (ctx.User.FindFirst(ClaimTypes.Role)?.Value ?? "").Trim().ToLower();
        if (callerId != usuarioId.ToString() && rol != "admin" && rol != "biomedico") {
            return Results.Forbid();
        }

        var config = await db.ConfiguracionesReportes.FirstOrDefaultAsync(c => c.UsuarioId == usuarioId);
        if (config == null) {
            config = new ConfiguracionReporte {
                UsuarioId = usuarioId,
                Activo = true,
                HoraEnvio = "05:00",
                Frecuencia = "Diario",
                DiaSemana = 1,
                DiaMes = 1,
                IncluirKpis = true,
                IncluirAlertas = true,
                IncluirMantenimientos = true,
                FechaCreacion = DateTime.UtcNow,
                FechaModificacion = DateTime.UtcNow
            };
            db.ConfiguracionesReportes.Add(config);
            await db.SaveChangesAsync();
        }
        return Results.Ok(config);
    } catch (Exception ex) {
        Console.WriteLine($"[get /reportes-config/usuario/{usuarioId} Error] {ex}");
        return Results.Problem(detail: ex.Message, statusCode: 500);
    }
});

app.MapPost("/reportes-config", [Authorize(Roles = "admin,biomedico")] async (SaveReporteConfigDto dto, AlertasDb db, HttpContext ctx) => {
    try {
        if (!CanUserEdit(ctx, "reportes")) return Results.Forbid();
        if (!IsUserGlobal(ctx)) {
            var sedesPermitidas = GetUserAllowedSedes(ctx);
            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Sede FROM auth.Usuarios WHERE Id = @uid";
            var p = cmd.CreateParameter();
            p.ParameterName = "@uid";
            p.Value = dto.UsuarioId;
            cmd.Parameters.Add(p);
            var targetSede = (await cmd.ExecuteScalarAsync())?.ToString() ?? "";
            if (!sedesPermitidas.Contains(targetSede.Trim().ToLower()) && targetSede.Trim().ToLower() != "todas") {
                return Results.Forbid();
            }
        }

        ConfiguracionReporte? config = null;
        if (dto.Id.HasValue && dto.Id.Value != Guid.Empty) {
            config = await db.ConfiguracionesReportes.FindAsync(dto.Id.Value);
        }
        if (config == null) {
            config = await db.ConfiguracionesReportes.FirstOrDefaultAsync(c => c.UsuarioId == dto.UsuarioId);
        }

        if (config == null) {
            config = new ConfiguracionReporte {
                UsuarioId = dto.UsuarioId,
                Activo = dto.Activo,
                HoraEnvio = string.IsNullOrWhiteSpace(dto.HoraEnvio) ? "05:00" : dto.HoraEnvio.Trim(),
                Frecuencia = string.IsNullOrWhiteSpace(dto.Frecuencia) ? "Diario" : dto.Frecuencia.Trim(),
                DiaSemana = dto.DiaSemana ?? 1,
                DiaMes = dto.DiaMes ?? 1,
                IncluirKpis = dto.IncluirKpis ?? true,
                IncluirAlertas = dto.IncluirAlertas ?? true,
                IncluirMantenimientos = dto.IncluirMantenimientos ?? true,
                FechaCreacion = DateTime.UtcNow,
                FechaModificacion = DateTime.UtcNow
            };
            db.ConfiguracionesReportes.Add(config);
        } else {
            config.Activo = dto.Activo;
            if (!string.IsNullOrWhiteSpace(dto.HoraEnvio)) config.HoraEnvio = dto.HoraEnvio.Trim();
            if (!string.IsNullOrWhiteSpace(dto.Frecuencia)) config.Frecuencia = dto.Frecuencia.Trim();
            if (dto.DiaSemana.HasValue) config.DiaSemana = dto.DiaSemana.Value;
            if (dto.DiaMes.HasValue) config.DiaMes = dto.DiaMes.Value;
            if (dto.IncluirKpis.HasValue) config.IncluirKpis = dto.IncluirKpis.Value;
            if (dto.IncluirAlertas.HasValue) config.IncluirAlertas = dto.IncluirAlertas.Value;
            if (dto.IncluirMantenimientos.HasValue) config.IncluirMantenimientos = dto.IncluirMantenimientos.Value;
            config.FechaModificacion = DateTime.UtcNow;
        }

        await db.SaveChangesAsync();
        return Results.Ok(config);
    } catch (Exception ex) {
        Console.WriteLine($"[post /reportes-config Error] {ex}");
        return Results.Problem(detail: ex.Message, statusCode: 500);
    }
});

app.MapPut("/reportes-config/{id}/toggle", [Authorize(Roles = "admin,biomedico")] async (Guid id, AlertasDb db, HttpContext ctx) => {
    if (!CanUserEdit(ctx, "reportes")) return Results.Forbid();
    var c = await db.ConfiguracionesReportes.FindAsync(id);
    if (c == null) return Results.NotFound();
    if (!IsUserGlobal(ctx)) {
        var sedesPermitidas = GetUserAllowedSedes(ctx);
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Sede FROM auth.Usuarios WHERE Id = @uid";
        var p = cmd.CreateParameter();
        p.ParameterName = "@uid";
        p.Value = c.UsuarioId;
        cmd.Parameters.Add(p);
        var targetSede = (await cmd.ExecuteScalarAsync())?.ToString() ?? "";
        if (!sedesPermitidas.Contains(targetSede.Trim().ToLower()) && targetSede.Trim().ToLower() != "todas") {
            return Results.Forbid();
        }
    }
    c.Activo = !c.Activo;
    c.FechaModificacion = DateTime.UtcNow;
    await db.SaveChangesAsync();
    return Results.Ok(new { id = c.Id, activo = c.Activo });
});

app.MapDelete("/reportes-config/{id}", [Authorize(Roles = "admin,biomedico")] async (Guid id, AlertasDb db, HttpContext ctx) => {
    if (!CanUserEdit(ctx, "reportes")) return Results.Forbid();
    var c = await db.ConfiguracionesReportes.FindAsync(id);
    if (c == null) return Results.NotFound();
    if (!IsUserGlobal(ctx)) {
        var sedesPermitidas = GetUserAllowedSedes(ctx);
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT Sede FROM auth.Usuarios WHERE Id = @uid";
        var p = cmd.CreateParameter();
        p.ParameterName = "@uid";
        p.Value = c.UsuarioId;
        cmd.Parameters.Add(p);
        var targetSede = (await cmd.ExecuteScalarAsync())?.ToString() ?? "";
        if (!sedesPermitidas.Contains(targetSede.Trim().ToLower()) && targetSede.Trim().ToLower() != "todas") {
            return Results.Forbid();
        }
    }
    db.ConfiguracionesReportes.Remove(c);
    await db.SaveChangesAsync();
    return Results.Ok(new { message = "Configuración eliminada exitosamente." });
});

app.MapPost("/reportes-config/trigger/{usuarioId}", [Authorize(Roles = "admin,biomedico")] async (Guid usuarioId, AlertasDb db, HttpContext ctx) => {
    try {
        if (!IsUserGlobal(ctx)) {
            var sedesPermitidas = GetUserAllowedSedes(ctx);
            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Sede FROM auth.Usuarios WHERE Id = @uid";
            var p = cmd.CreateParameter();
            p.ParameterName = "@uid";
            p.Value = usuarioId;
            cmd.Parameters.Add(p);
            var targetSede = (await cmd.ExecuteScalarAsync())?.ToString() ?? "";
            if (!sedesPermitidas.Contains(targetSede.Trim().ToLower()) && targetSede.Trim().ToLower() != "todas") {
                return Results.Forbid();
            }
        }
        var config = await db.ConfiguracionesReportes.FirstOrDefaultAsync(c => c.UsuarioId == usuarioId);
        await DailyReportTrigger.Trigger(db, usuarioId.ToString(), config);
        if (config != null) {
            config.UltimoEnvio = DateTime.UtcNow;
            await db.SaveChangesAsync();
        }
        return Results.Ok(new { message = "Reporte enviado exitosamente." });
    } catch (Exception ex) {
        Console.WriteLine($"[trigger /reportes-config Error] {ex}");
        return Results.Problem(detail: ex.Message, statusCode: 500);
    }
});

app.MapPost("/trigger-daily", [Authorize(Roles = "admin,biomedico")] async (AlertasDb db, HttpContext ctx) => {
    try {
    string? userIdStr = ctx.Request.Query["userId"].FirstOrDefault();
    
    if (string.IsNullOrEmpty(userIdStr) && ctx.User?.Identity?.IsAuthenticated == true) {
        userIdStr = ctx.User.Claims.FirstOrDefault(c => c.Type == "id" || c.Type == System.Security.Claims.ClaimTypes.NameIdentifier || c.Type.EndsWith("/id"))?.Value;
    }
    
    if (string.IsNullOrEmpty(userIdStr)) {
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT TOP 1 Id FROM auth.Usuarios";
        var result = await cmd.ExecuteScalarAsync();
        if (result != null) userIdStr = result.ToString();
    }
    
    if (!string.IsNullOrEmpty(userIdStr)) {
        var config = Guid.TryParse(userIdStr, out var uGuid) 
            ? await db.ConfiguracionesReportes.FirstOrDefaultAsync(c => c.UsuarioId == uGuid)
            : null;
        await DailyReportTrigger.Trigger(db, userIdStr, config);
        return Results.Ok(new { message = "Reporte diario enviado exitosamente.", userId = userIdStr });
    }
    
    return Results.BadRequest(new { error = "No se pudo determinar el usuario para enviar el reporte." });
    } catch (Exception ex) {
        Console.WriteLine($"[trigger-daily Error] {ex}");
        return Results.Problem(detail: ex.Message, statusCode: 500);
    }
});

using (var scope = app.Services.CreateScope()) { 
    var dbContext = scope.ServiceProvider.GetRequiredService<AlertasDb>();
    try {
        var creator = (DatabaseFacade)dbContext.Database;
        var relationalCreator = creator.GetService<Microsoft.EntityFrameworkCore.Storage.IRelationalDatabaseCreator>();
        relationalCreator.EnsureCreated();
        relationalCreator.CreateTables();
    } catch {}
    try {
        dbContext.Database.ExecuteSqlRaw(@"
            IF NOT EXISTS (SELECT * FROM sys.schemas WHERE name = 'alertas')
            BEGIN
                EXEC('CREATE SCHEMA [alertas]');
            END;
            IF NOT EXISTS (SELECT * FROM sys.tables t JOIN sys.schemas s ON t.schema_id = s.schema_id WHERE s.name = 'alertas' AND t.name = 'Alertas')
            BEGIN
                CREATE TABLE [alertas].[Alertas] (
                    [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWID(),
                    [activo_id] UNIQUEIDENTIFIER NOT NULL,
                    [Tipo] NVARCHAR(100) NOT NULL,
                    [Mensaje] NVARCHAR(MAX) NOT NULL,
                    [Severidad] NVARCHAR(50) NOT NULL,
                    [Estado] NVARCHAR(50) NOT NULL
                );
            END;
            IF NOT EXISTS (SELECT * FROM sys.tables t JOIN sys.schemas s ON t.schema_id = s.schema_id WHERE s.name = 'alertas' AND t.name = 'ConfiguracionReportes')
            BEGIN
                CREATE TABLE [alertas].[ConfiguracionReportes] (
                    [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWID(),
                    [UsuarioId] UNIQUEIDENTIFIER NOT NULL,
                    [Activo] BIT NOT NULL DEFAULT 1,
                    [HoraEnvio] NVARCHAR(10) NOT NULL DEFAULT '05:00',
                    [Frecuencia] NVARCHAR(50) NOT NULL DEFAULT 'Diario',
                    [DiaSemana] INT NULL DEFAULT 1,
                    [DiaMes] INT NULL DEFAULT 1,
                    [IncluirKpis] BIT NOT NULL DEFAULT 1,
                    [IncluirAlertas] BIT NOT NULL DEFAULT 1,
                    [IncluirMantenimientos] BIT NOT NULL DEFAULT 1,
                    [UltimoEnvio] DATETIME2 NULL,
                    [FechaCreacion] DATETIME2 NOT NULL DEFAULT GETDATE(),
                    [FechaModificacion] DATETIME2 NOT NULL DEFAULT GETDATE()
                );
            END;

            -- Auto-sembrar configuración por defecto para administradores y biomédicos si la tabla está vacía
            IF NOT EXISTS (SELECT 1 FROM [alertas].[ConfiguracionReportes])
            BEGIN
                INSERT INTO [alertas].[ConfiguracionReportes] (Id, UsuarioId, Activo, HoraEnvio, Frecuencia, DiaSemana, DiaMes, IncluirKpis, IncluirAlertas, IncluirMantenimientos, FechaCreacion, FechaModificacion)
                SELECT NEWID(), u.Id, 1, '05:00', 'Diario', 1, 1, 1, 1, 1, GETDATE(), GETDATE()
                FROM auth.Usuarios u
                WHERE u.Activo = 1 AND LOWER(u.Rol) IN ('admin', 'biomedico', 'administrador');
            END;
        ");
    } catch (Exception ex) {
        Console.WriteLine($"[AlertasDb Init Error]: {ex.Message}");
    }
}
app.Run();

public record SaveReporteConfigDto(
    Guid? Id,
    Guid UsuarioId,
    bool Activo,
    string? HoraEnvio,
    string? Frecuencia,
    int? DiaSemana,
    int? DiaMes,
    bool? IncluirKpis,
    bool? IncluirAlertas,
    bool? IncluirMantenimientos
);

[Table("ConfiguracionReportes", Schema = "alertas")]
public class ConfiguracionReporte {
    [Key] public Guid Id { get; set; } = Guid.NewGuid();
    [Column("UsuarioId")] public Guid UsuarioId { get; set; }
    public bool Activo { get; set; } = true;
    public string HoraEnvio { get; set; } = "05:00";
    public string Frecuencia { get; set; } = "Diario";
    public int? DiaSemana { get; set; } = 1;
    public int? DiaMes { get; set; } = 1;
    public bool IncluirKpis { get; set; } = true;
    public bool IncluirAlertas { get; set; } = true;
    public bool IncluirMantenimientos { get; set; } = true;
    public DateTime? UltimoEnvio { get; set; }
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime FechaModificacion { get; set; } = DateTime.UtcNow;
}

public class AlertasDb : DbContext {
    public AlertasDb(DbContextOptions<AlertasDb> options) : base(options) { }
    public DbSet<Alerta> Alertas => Set<Alerta>();
    public DbSet<InvUbicacion> Ubicaciones => Set<InvUbicacion>();
    public DbSet<InvActivo> Activos => Set<InvActivo>();
    public DbSet<ConfiguracionReporte> ConfiguracionesReportes => Set<ConfiguracionReporte>();
    protected override void OnModelCreating(ModelBuilder modelBuilder) { 
        modelBuilder.HasDefaultSchema("alertas"); 
        modelBuilder.Entity<InvUbicacion>().ToTable("Ubicaciones", "inventario");
        modelBuilder.Entity<InvActivo>().ToTable("Activos", "inventario");
        modelBuilder.Entity<ConfiguracionReporte>().ToTable("ConfiguracionReportes", "alertas");
    }
}
public class InvUbicacion { [System.ComponentModel.DataAnnotations.Key] public Guid Id { get; set; } public string Sede { get; set; } = ""; }
public class InvActivo { [System.ComponentModel.DataAnnotations.Key] public Guid Id { get; set; } public Guid UbicacionId { get; set; } }

public class Alerta {
    [Key] public Guid Id { get; set; } = Guid.NewGuid();
    [Column("activo_id"), JsonPropertyName("activo_id")] public Guid ActivoId { get; set; }
    public string Tipo { get; set; } = "";
    public string Mensaje { get; set; } = "";
    public string Severidad { get; set; } = "";
    public string Estado { get; set; } = "";
}

public class RabbitMqListener : BackgroundService {
    private readonly IServiceProvider _sp;
    private IConnection? _connection;
    private IModel? _channel;
    public RabbitMqListener(IServiceProvider sp) { _sp = sp; }
    
    protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
        while (!stoppingToken.IsCancellationRequested) {
            try {
                var factory = new ConnectionFactory() { 
                    HostName = Environment.GetEnvironmentVariable("RABBITMQ_HOST") ?? "rabbitmq",
                    AutomaticRecoveryEnabled = true,
                    NetworkRecoveryInterval = TimeSpan.FromSeconds(5)
                };
                _connection = factory.CreateConnection();
                _channel = _connection.CreateModel();
                
                var queues = new[] { "activos_q", "mantenimientos_q", "incidencias_q" };
                foreach(var q in queues) {
                    _channel.QueueDeclare(queue: q, durable: false, exclusive: false, autoDelete: false, arguments: null);
                    var consumer = new EventingBasicConsumer(_channel);
                    consumer.Received += (model, ea) => {
                        try {
                            var body = ea.Body.ToArray();
                            var message = Encoding.UTF8.GetString(body);
                            ProcessMessage(q, message);
                            _channel?.BasicAck(ea.DeliveryTag, multiple: false);
                        } catch (Exception ex) {
                            Console.WriteLine($"[RabbitMQ Alertas Process Error]: {ex.Message}");
                            try {
                                _channel?.BasicNack(ea.DeliveryTag, multiple: false, requeue: false);
                            } catch {}
                        }
                    };
                    _channel.BasicConsume(queue: q, autoAck: false, consumer: consumer);
                }
                Console.WriteLine("[RabbitMQ Alertas] Listener conectado y escuchando colas exitosamente.");
                break;
            } catch (Exception e) {
                Console.WriteLine($"[RabbitMQ Alertas Listener Init]: Reintentando conexión con RabbitMQ... ({e.Message})");
                try {
                    await Task.Delay(5000, stoppingToken);
                } catch (TaskCanceledException) {
                    break;
                }
            }
        }

        while (!stoppingToken.IsCancellationRequested) {
            try {
                await Task.Delay(10000, stoppingToken);
            } catch (TaskCanceledException) {
                break;
            }
        }
    }
    
    private void ProcessMessage(string queue, string message) {
        using var scope = _sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AlertasDb>();
        try {
            var doc = JsonDocument.Parse(message);
            var action = doc.RootElement.GetProperty("Action").GetString();
            var data = doc.RootElement.GetProperty("Data");
            
            if (queue == "activos_q" && action == "Updated") {
                var estado = data.GetProperty("Estado").GetString();
                if (estado == "De baja") {
                    var id = data.GetProperty("Id").GetGuid();
                    db.Alertas.Add(new Alerta {
                        ActivoId = id,
                        Tipo = "Equipo de baja",
                        Mensaje = "Un equipo ha sido dado de baja.",
                        Severidad = "Alta",
                        Estado = "No Leída"
                    });
                    db.SaveChanges();
                }
            }
            if (queue == "incidencias_q" && action == "Created") {
                var id = data.GetProperty("ActivoId").GetGuid();
                var titulo = data.GetProperty("Titulo").GetString();
                db.Alertas.Add(new Alerta {
                    ActivoId = id,
                    Tipo = "Incidencia Reportada",
                    Mensaje = $"Incidencia: {titulo}",
                    Severidad = "Media",
                    Estado = "No Leída"
                });
                db.SaveChanges();
            }
            if (queue == "mantenimientos_q" && action == "Created") {
                var tipo = data.GetProperty("Tipo").GetString();
                var frontendUrl = Environment.GetEnvironmentVariable("FRONTEND_URL") ?? "https://creo-bioasset-one.vercel.app";
                
                string targetEmail = Environment.GetEnvironmentVariable("ADMIN_ALERT_EMAIL") ?? "";
                string targetName = "Técnico Biomédico";

                if (data.TryGetProperty("BiomedicoId", out var bioIdProp) && bioIdProp.TryGetGuid(out var bioGuid) && bioGuid != Guid.Empty) {
                    try {
                        var conn = db.Database.GetDbConnection();
                        if (conn.State != System.Data.ConnectionState.Open) conn.Open();
                        using (var cmd = conn.CreateCommand()) {
                            cmd.CommandText = "SELECT Nombre, Email FROM auth.Usuarios WHERE Id = @uid";
                            var p = cmd.CreateParameter(); p.ParameterName = "@uid"; p.Value = bioGuid; cmd.Parameters.Add(p);
                            using var r = cmd.ExecuteReader();
                            if (r.Read()) {
                                targetName = r.IsDBNull(0) ? targetName : r.GetString(0);
                                if (string.IsNullOrEmpty(targetEmail)) {
                                    targetEmail = r.IsDBNull(1) ? targetEmail : r.GetString(1);
                                }
                            }
                        }
                    } catch {}
                }
                if (string.IsNullOrEmpty(targetEmail)) {
                    try {
                        var conn = db.Database.GetDbConnection();
                        if (conn.State != System.Data.ConnectionState.Open) conn.Open();
                        using var cmd = conn.CreateCommand();
                        cmd.CommandText = "SELECT TOP 1 Nombre, Email FROM auth.Usuarios WHERE Rol = 'admin' AND Activo = 1";
                        using var r = cmd.ExecuteReader();
                        if (r.Read()) {
                            targetName = r.IsDBNull(0) ? targetName : r.GetString(0);
                            targetEmail = r.IsDBNull(1) ? targetEmail : r.GetString(1);
                        }
                    } catch {}
                }

                if (string.IsNullOrEmpty(targetEmail)) targetEmail = Environment.GetEnvironmentVariable("ADMIN_EMAIL") ?? "admin@bioasset.pe";

                string html = $@"
                <div style='font-family: -apple-system, BlinkMacSystemFont, ""Segoe UI"", Roboto, Helvetica, Arial, sans-serif; max-width: 620px; margin: auto; background-color: #f1f5f9; padding: 24px 16px;'>
                    <div style='background-color: #ffffff; border: 1px solid #e2e8f0; border-radius: 12px; overflow: hidden; box-shadow: 0 4px 6px -1px rgba(0, 0, 0, 0.05);'>
                        
                        <!-- HEADER BANNER -->
                        <div style='background: linear-gradient(135deg, #0f172a 0%, #1e293b 100%); padding: 24px 28px; color: #ffffff;'>
                            <table width='100%' cellpadding='0' cellspacing='0' border='0'>
                                <tr>
                                    <td valign='middle'>
                                        <div style='background-color: #f59e0b; color: #0f172a; font-weight: 900; font-size: 16px; padding: 4px 10px; border-radius: 6px; display: inline-block; letter-spacing: -0.5px; vertical-align: middle;'>
                                            CREO<span style='font-weight: 400;'>+</span>
                                        </div>
                                        <span style='color: #94a3b8; font-size: 13px; font-weight: 700; margin-left: 8px; letter-spacing: 1px; vertical-align: middle;'>BIOASSET</span>
                                    </td>
                                    <td align='right' valign='middle'>
                                        <span style='background-color: rgba(255, 255, 255, 0.1); color: #e2e8f0; font-size: 11px; font-weight: 700; padding: 4px 10px; border-radius: 12px; text-transform: uppercase; letter-spacing: 0.5px;'>
                                            MANTENIMIENTO
                                        </span>
                                    </td>
                                </tr>
                            </table>
                            <div style='margin-top: 16px;'>
                                <h1 style='margin: 0; font-size: 20px; font-weight: 700; color: #ffffff;'>Actualización de Ticket de Mantenimiento</h1>
                                <p style='margin: 4px 0 0 0; color: #94a3b8; font-size: 12px;'>Notificación de servicio y orden de trabajo</p>
                            </div>
                        </div>

                        <!-- MAIN BODY -->
                        <div style='padding: 28px 24px;'>
                            <p style='color: #475569; font-size: 14px; line-height: 1.6; margin: 0 0 8px 0;'>Hola <strong>{targetName}</strong>,</p>
                            <p style='color: #475569; font-size: 14px; line-height: 1.6; margin: 0 0 20px 0;'>
                                Tu servicio ha cambiado de estado. Se ha registrado un nuevo procedimiento de mantenimiento en la plataforma institucional <strong>CREO+ BioAsset</strong>:
                            </p>
                            
                            <div style='background-color: #f8fafc; border: 1px solid #e2e8f0; border-radius: 8px; padding: 18px 20px; margin: 20px 0;'>
                                <div style='margin-bottom: 14px;'>
                                    <div style='color: #64748b; font-size: 11px; font-weight: 700; text-transform: uppercase;'>Tipo de Mantenimiento</div>
                                    <div style='color: #0f172a; font-size: 16px; font-weight: 700; margin-top: 2px;'>{tipo}</div>
                                </div>
                                <div>
                                    <div style='color: #64748b; font-size: 11px; font-weight: 700; text-transform: uppercase;'>Estado Actual</div>
                                    <div style='margin-top: 4px;'>
                                        <span style='display: inline-block; background-color: #f59e0b; color: #0f172a; padding: 4px 10px; border-radius: 6px; font-weight: 700; font-size: 13px;'>En progreso</span>
                                    </div>
                                </div>
                            </div>

                            <div style='text-align: center; margin: 28px 0 10px 0;'>
                                <a href='{frontendUrl}/mantenimiento' style='display: inline-block; background-color: #f59e0b; color: #0f172a; padding: 12px 28px; text-decoration: none; border-radius: 8px; font-weight: 700; font-size: 14px; box-shadow: 0 2px 4px rgba(0,0,0,0.08);'>
                                    Ver en Mantenimiento &rarr;
                                </a>
                            </div>
                        </div>

                        <!-- FOOTER -->
                        <div style='background-color: #f8fafc; padding: 20px; border-top: 1px solid #e2e8f0; text-align: center;'>
                            <p style='margin: 0; color: #64748b; font-size: 12px;'>
                                Este es un mensaje institucional automático del sistema <strong>CREO+ BioAsset</strong>.
                            </p>
                            <p style='margin: 4px 0 0 0; color: #94a3b8; font-size: 11px;'>
                                © 2026 CREO+ BioAsset • Plataforma de Gestión Biomédica Hospitalaria.
                            </p>
                        </div>
                    </div>
                </div>";
                
                _ = EmailSender.SendEmail(targetEmail, "Actualización de Ticket de Mantenimiento - BioAsset", html);
            }
        } catch (Exception e) {
            Console.WriteLine($"Error processing message: {e.Message}");
        }
    }
}

public class DailyReportSchedulerService : BackgroundService {
    private readonly IServiceProvider _sp;

    public DailyReportSchedulerService(IServiceProvider sp) {
        _sp = sp;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
        Console.WriteLine("[DailyReportScheduler] Motor dinámico de reportes programados iniciado.");

        while (!stoppingToken.IsCancellationRequested) {
            try {
                // Hora actual en Perú (UTC-5)
                var utcNow = DateTime.UtcNow;
                var peruNow = utcNow.AddHours(-5);
                string currentHm = peruNow.ToString("HH:mm");
                int currentDayOfWeek = peruNow.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)peruNow.DayOfWeek;
                int currentDayOfMonth = peruNow.Day;

                using (var scope = _sp.CreateScope()) {
                    var db = scope.ServiceProvider.GetRequiredService<AlertasDb>();
                    
                    var matchingConfigs = await db.ConfiguracionesReportes
                        .Where(c => c.Activo && c.HoraEnvio == currentHm)
                        .ToListAsync(stoppingToken);

                    foreach (var cfg in matchingConfigs) {
                        bool shouldSend = false;
                        var freq = (cfg.Frecuencia ?? "Diario").Trim().ToLowerInvariant();

                        if (freq == "diario") {
                            shouldSend = true;
                        } else if (freq == "laborables") {
                            shouldSend = peruNow.DayOfWeek >= DayOfWeek.Monday && peruNow.DayOfWeek <= DayOfWeek.Friday;
                        } else if (freq == "semanal") {
                            shouldSend = (cfg.DiaSemana ?? 1) == currentDayOfWeek;
                        } else if (freq == "mensual") {
                            shouldSend = (cfg.DiaMes ?? 1) == currentDayOfMonth;
                        }

                        // Evitar duplicar envíos en la misma fecha / hora Perú
                        if (shouldSend && cfg.UltimoEnvio.HasValue) {
                            var ultimoEnvioPeru = cfg.UltimoEnvio.Value.AddHours(-5);
                            if (ultimoEnvioPeru.Date == peruNow.Date && ultimoEnvioPeru.Hour == peruNow.Hour) {
                                shouldSend = false;
                            }
                        }

                        if (shouldSend) {
                            try {
                                await DailyReportTrigger.Trigger(db, cfg.UsuarioId.ToString(), cfg);
                                cfg.UltimoEnvio = DateTime.UtcNow;
                                await db.SaveChangesAsync(stoppingToken);
                                Console.WriteLine($"[DailyReportScheduler] Reporte programado enviado a usuario {cfg.UsuarioId} a las {currentHm}.");
                            } catch (Exception ex) {
                                Console.WriteLine($"[DailyReportScheduler] Error enviando reporte a {cfg.UsuarioId}: {ex.Message}");
                            }
                        }
                    }
                }
            } catch (TaskCanceledException) {
                break;
            } catch (Exception ex) {
                Console.WriteLine($"[DailyReportScheduler Error en ciclo]: {ex.Message}");
            }

            try {
                await Task.Delay(TimeSpan.FromSeconds(60), stoppingToken);
            } catch (TaskCanceledException) {
                break;
            }
        }
    }
}

public class DailyReportTrigger {
    private static uint ComputeChecksum(string key, ushort salt, byte[] data) {
        uint h = (uint)(salt ^ 0x811c9dc5);
        for (int i = 0; i < key.Length; i++) {
            h = (h ^ key[i]) * 16777619u;
        }
        for (int i = 0; i < data.Length; i++) {
            h = (h ^ data[i]) * 16777619u;
        }
        return h;
    }

    private static byte[] DeriveKeystream(string key, ushort salt, int length) {
        byte[] stream = new byte[length];
        uint h = (uint)(salt ^ 0x5a5a5a5a);
        for (int i = 0; i < key.Length; i++) {
            h = (h ^ key[i]) * 16777619u;
        }
        for (int i = 0; i < length; i++) {
            h = (h ^ (uint)(i + 1)) * 16777619u;
            stream[i] = (byte)((h >> ((i % 4) * 8)) & 0xff);
        }
        return stream;
    }

    private static string EncryptUrlParam(string text) {
        if (string.IsNullOrEmpty(text)) return "";
        string secretKey = Environment.GetEnvironmentVariable("VITE_URL_SECRET_KEY") ?? "BioAsset_Secret_Url_Key_2026_Secure!";
        byte[] data = System.Text.Encoding.UTF8.GetBytes(text);
        ushort salt = (ushort)Random.Shared.Next(1, 65535);
        byte[] keystream = DeriveKeystream(secretKey, salt, data.Length);
        byte[] cipher = new byte[data.Length];
        for (int i = 0; i < data.Length; i++) {
            cipher[i] = (byte)(data[i] ^ keystream[i]);
        }
        uint check = ComputeChecksum(secretKey, salt, data);
        byte[] packet = new byte[1 + 2 + 4 + data.Length];
        packet[0] = 0x02; // version
        packet[1] = (byte)((salt >> 8) & 0xff);
        packet[2] = (byte)(salt & 0xff);
        packet[3] = (byte)((check >> 24) & 0xff);
        packet[4] = (byte)((check >> 16) & 0xff);
        packet[5] = (byte)((check >> 8) & 0xff);
        packet[6] = (byte)(check & 0xff);
        Buffer.BlockCopy(cipher, 0, packet, 7, cipher.Length);
        return Convert.ToBase64String(packet).Replace("+", "-").Replace("/", "_").TrimEnd('=');
    }

    public static async Task Trigger(AlertasDb db, string userIdStr, ConfiguracionReporte? customConfig = null) {
        if (!Guid.TryParse(userIdStr, out var userId)) return;
        
        string frontendUrl = Environment.GetEnvironmentVariable("FRONTEND_URL") ?? "https://creo-bioasset-one.vercel.app";
        
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();

        // 1. Obtener detalles del usuario, sede, permisos y rol
        string userName = "Usuario";
        string userEmail = "";
        string userSedeRaw = "Todas";
        string sedeTemporal = "[]";
        string permisosRaw = "{}";
        string userRol = "admin";
        bool userActivo = true;

        bool isGlobal = false;
        var authorizedSedes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string primarySede = "Todas";

        bool showKpis = false;
        bool showAlertas = false;
        bool showMantenimiento = false;

        int totalEquipos = 0;
        int operativos = 0;
        int enMantenimiento = 0;
        int fueraDeServicio = 0;

        var alertsHtml = "";
        int totalAlertas = 0;
        int alertasAltas = 0;

        var mantHtml = "";
        int totalMantenimientos = 0;

        try {
            using (var cmdUser = conn.CreateCommand()) {
                cmdUser.CommandText = "SELECT Nombre, Email, Sede, SedeTemporal, Permisos, Rol, Activo FROM auth.Usuarios WHERE Id = @id";
                var pId = cmdUser.CreateParameter(); pId.ParameterName = "@id"; pId.Value = userId; cmdUser.Parameters.Add(pId);
                using var reader = await cmdUser.ExecuteReaderAsync();
                if (await reader.ReadAsync()) {
                    userName = reader.IsDBNull(0) ? "Usuario" : reader.GetString(0);
                    userEmail = reader.IsDBNull(1) ? "" : reader.GetString(1);
                    userSedeRaw = reader.IsDBNull(2) ? "Todas" : reader.GetString(2);
                    sedeTemporal = reader.IsDBNull(3) ? "[]" : reader.GetString(3);
                    permisosRaw = reader.IsDBNull(4) ? "{}" : reader.GetString(4);
                    userRol = reader.IsDBNull(5) ? "admin" : reader.GetString(5);
                    userActivo = reader.IsDBNull(6) ? true : reader.GetBoolean(6);
                } else {
                    return;
                }
            }

            if (!userActivo || string.IsNullOrEmpty(userEmail)) return;

            // 2. Determinar Sedes Autorizadas
            primarySede = (userSedeRaw ?? "").Trim();
            if (primarySede.Equals("surco", StringComparison.OrdinalIgnoreCase)) primarySede = "Santiago de Surco";

            isGlobal = (userRol.Equals("admin", StringComparison.OrdinalIgnoreCase) && (string.IsNullOrEmpty(primarySede) || primarySede.Equals("Todas", StringComparison.OrdinalIgnoreCase)))
                || primarySede.Equals("Todas", StringComparison.OrdinalIgnoreCase)
                || primarySede.Contains("Todas", StringComparison.OrdinalIgnoreCase);

            if (!string.IsNullOrEmpty(primarySede) && !isGlobal) {
                authorizedSedes.Add(primarySede);
                if (primarySede.Equals("Santiago de Surco", StringComparison.OrdinalIgnoreCase)) authorizedSedes.Add("Surco");
                if (primarySede.Equals("Surco", StringComparison.OrdinalIgnoreCase)) authorizedSedes.Add("Santiago de Surco");
            }

        if (!string.IsNullOrEmpty(sedeTemporal) && sedeTemporal != "[]" && sedeTemporal != "Ninguna") {
            try {
                using var doc = JsonDocument.Parse(sedeTemporal);
                if (doc.RootElement.ValueKind == JsonValueKind.Array) {
                    var todayDate = DateTime.UtcNow.AddHours(-5).Date;
                    foreach (var el in doc.RootElement.EnumerateArray()) {
                        string? s = null;
                        string? hasta = null;
                        if (el.ValueKind == JsonValueKind.String) s = el.GetString();
                        else if (el.ValueKind == JsonValueKind.Object) {
                            if (el.TryGetProperty("sede", out var sp)) s = sp.GetString();
                            if (el.TryGetProperty("hasta", out var hp)) hasta = hp.GetString();
                        }
                        if (!string.IsNullOrWhiteSpace(s) && s != "Ninguna") {
                            bool expired = false;
                            if (!string.IsNullOrWhiteSpace(hasta) && DateTime.TryParse(hasta, out var dH)) {
                                if (dH.Date < todayDate) expired = true;
                            }
                            if (!expired) {
                                if (s.Contains("Todas", StringComparison.OrdinalIgnoreCase)) {
                                    isGlobal = true;
                                } else {
                                    var trimmed = s.Trim();
                                    authorizedSedes.Add(trimmed);
                                    if (trimmed.Equals("Surco", StringComparison.OrdinalIgnoreCase)) authorizedSedes.Add("Santiago de Surco");
                                    if (trimmed.Equals("Santiago de Surco", StringComparison.OrdinalIgnoreCase)) authorizedSedes.Add("Surco");
                                }
                            }
                        }
                    }
                }
            } catch {}
        }

        // 3. Evaluar Permisos Granulares
        bool canViewInventario = true;
        bool canViewAlertas = true;
        bool canViewMantenimiento = true;

        var rolLower = userRol.ToLowerInvariant();
        if (rolLower == "asistencial") {
            canViewAlertas = false;
            canViewMantenimiento = false;
        } else if (rolLower == "estudiante") {
            canViewAlertas = false;
        }

        if (!string.IsNullOrEmpty(permisosRaw) && permisosRaw != "{}") {
            try {
                using var permDoc = JsonDocument.Parse(permisosRaw);
                var root = permDoc.RootElement;
                if (root.TryGetProperty("inventario", out var pInv)) {
                    if (pInv.ValueKind == JsonValueKind.True || pInv.ValueKind == JsonValueKind.False) canViewInventario = pInv.GetBoolean();
                    else if (pInv.TryGetProperty("view", out var v)) canViewInventario = v.GetBoolean();
                }
                if (root.TryGetProperty("alertas", out var pAlt)) {
                    if (pAlt.ValueKind == JsonValueKind.True || pAlt.ValueKind == JsonValueKind.False) canViewAlertas = pAlt.GetBoolean();
                    else if (pAlt.TryGetProperty("view", out var v)) canViewAlertas = v.GetBoolean();
                }
                if (root.TryGetProperty("mantenimiento", out var pMan)) {
                    if (pMan.ValueKind == JsonValueKind.True || pMan.ValueKind == JsonValueKind.False) canViewMantenimiento = pMan.GetBoolean();
                    else if (pMan.TryGetProperty("view", out var v)) canViewMantenimiento = v.GetBoolean();
                }
            } catch {}
        }

        showKpis = canViewInventario && (customConfig == null || customConfig.IncluirKpis);
        showAlertas = canViewAlertas && (customConfig == null || customConfig.IncluirAlertas);
        showMantenimiento = canViewMantenimiento && (customConfig == null || customConfig.IncluirMantenimientos);

        string sedeClause = "";
        Action<System.Data.Common.DbCommand> addSedeParams = (cmd) => {};

        if (!isGlobal) {
            if (authorizedSedes.Count == 0) {
                sedeClause = " AND 1=0 ";
            } else {
                var paramNames = new List<string>();
                int idx = 0;
                var sedesList = authorizedSedes.ToList();
                foreach (var s in sedesList) {
                    paramNames.Add($"@sd_{idx}");
                    idx++;
                }
                sedeClause = $" AND u.Sede IN ({string.Join(",", paramNames)}) ";
                addSedeParams = (cmd) => {
                    for (int i = 0; i < sedesList.Count; i++) {
                        var p = cmd.CreateParameter();
                        p.ParameterName = $"@sd_{i}";
                        p.Value = sedesList[i];
                        cmd.Parameters.Add(p);
                    }
                };
            }
        }

        // 4. Query Equipment Statistics (KPI Badges)
        totalEquipos = 0;
        operativos = 0;
        enMantenimiento = 0;
        fueraDeServicio = 0;
        
        if (showKpis) {
            try {
                using var cmdStats = conn.CreateCommand();
                cmdStats.CommandText = @"
                    SELECT 
                        COUNT(e.Id) AS TotalEquipos,
                        SUM(CASE WHEN e.Estado = 'Operativo' THEN 1 ELSE 0 END) AS Operativos,
                        SUM(CASE WHEN e.Estado = 'En Mantenimiento' THEN 1 ELSE 0 END) AS EnMantenimiento,
                        SUM(CASE WHEN e.Estado NOT IN ('Operativo', 'En Mantenimiento') THEN 1 ELSE 0 END) AS FueraDeServicio
                    FROM inventario.Activos e
                    JOIN inventario.Ubicaciones u ON e.UbicacionId = u.Id
                    WHERE 1=1 " + sedeClause;
                
                addSedeParams(cmdStats);
                
                using var rStats = await cmdStats.ExecuteReaderAsync();
                if (await rStats.ReadAsync()) {
                    totalEquipos = rStats.IsDBNull(0) ? 0 : rStats.GetInt32(0);
                    operativos = rStats.IsDBNull(1) ? 0 : rStats.GetInt32(1);
                    enMantenimiento = rStats.IsDBNull(2) ? 0 : rStats.GetInt32(2);
                    fueraDeServicio = rStats.IsDBNull(3) ? 0 : rStats.GetInt32(3);
                }
            } catch (Exception ex) {
                Console.WriteLine($"Error fetching equipment stats: {ex.Message}");
            }
        }

        // 5. Query Active Alerts
        alertsHtml = "";
        totalAlertas = 0;
        alertasAltas = 0;

        if (showAlertas) {
            try {
                using var cmdAlerts = conn.CreateCommand();
                cmdAlerts.CommandText = @"
                    SELECT a.Mensaje, a.Severidad, e.Nombre, u.Nombre, e.Id, a.Tipo
                    FROM alertas.Alertas a
                    JOIN inventario.Activos e ON a.activo_id = e.Id
                    JOIN inventario.Ubicaciones u ON e.UbicacionId = u.Id
                    WHERE a.Estado = 'Activa' " + sedeClause +
                    " ORDER BY CASE WHEN a.Severidad = 'Alta' THEN 1 WHEN a.Severidad = 'Media' THEN 2 ELSE 3 END";
                    
                addSedeParams(cmdAlerts);
                
                using (var reader = await cmdAlerts.ExecuteReaderAsync()) {
                    while (await reader.ReadAsync()) {
                        totalAlertas++;
                        var msg = reader.GetString(0);
                        var sev = reader.GetString(1);
                        var eq = reader.GetString(2);
                        var ubi = reader.GetString(3);
                        var activoId = reader.GetGuid(4);
                        var tipoAlert = reader.IsDBNull(5) ? "Mantenimiento" : reader.GetString(5);
                        
                        if (sev == "Alta") alertasAltas++;
                        
                        var eqUrl = $"{frontendUrl}/equipos/{EncryptUrlParam(activoId.ToString())}";
                        
                        var isAlta = sev == "Alta";
                        var isBaja = sev == "Baja";
                        var color = isAlta ? "#ef4444" : (isBaja ? "#3b82f6" : "#f59e0b");
                        var badgeBg = isAlta ? "#fee2e2" : (isBaja ? "#dbeafe" : "#fef3c7");
                        
                        alertsHtml += $@"
                        <div style='background-color: #ffffff; border: 1px solid #e5e7eb; border-left: 4px solid {color}; border-radius: 8px; padding: 16px; margin-bottom: 14px; box-shadow: 0 1px 3px rgba(0,0,0,0.05);'>
                            <table width='100%' cellpadding='0' cellspacing='0' border='0'>
                                <tr>
                                    <td valign='top'>
                                        <div style='margin-bottom: 6px;'>
                                            <a href='{eqUrl}' style='color: #111827; text-decoration: none; font-size: 15px; font-weight: 700;'>
                                                {eq}
                                            </a>
                                        </div>
                                        <p style='margin: 0 0 10px 0; color: #4b5563; font-size: 13px; line-height: 1.5;'>{msg}</p>
                                        <div>
                                            <span style='background-color: #f3f4f6; color: #374151; padding: 3px 8px; border-radius: 12px; font-size: 11px; font-weight: 500; margin-right: 6px;'>Ubicación: {ubi}</span>
                                            <span style='background-color: #f3f4f6; color: #374151; padding: 3px 8px; border-radius: 12px; font-size: 11px; font-weight: 500;'>Categoría: {tipoAlert}</span>
                                        </div>
                                    </td>
                                    <td valign='top' align='right' width='110'>
                                        <span style='background-color: {badgeBg}; color: {color}; padding: 4px 10px; border-radius: 12px; font-size: 11px; font-weight: 800; text-transform: uppercase; display: inline-block; margin-bottom: 10px;'>
                                            {sev}
                                        </span>
                                        <div>
                                            <a href='{eqUrl}' style='display: inline-block; background-color: #f9fafb; border: 1px solid #d1d5db; color: #2563eb; text-decoration: none; font-size: 11px; font-weight: 600; padding: 5px 10px; border-radius: 4px;'>
                                                Ver Equipo &rarr;
                                            </a>
                                        </div>
                                    </td>
                                </tr>
                            </table>
                        </div>";
                    }
                }
            } catch (Exception ex) {
                Console.WriteLine($"Error fetching active alerts: {ex.Message}");
            }
            
            if (totalAlertas == 0) {
                alertsHtml = @"
                <div style='text-align: center; padding: 24px; background-color: #f0fdf4; border-radius: 8px; border: 1px solid #bbf7d0;'>
                    <p style='margin: 0; color: #166534; font-size: 14px; font-weight: 600;'>No hay alertas activas registradas en tus sedes autorizadas.</p>
                    <p style='margin: 4px 0 0 0; color: #15803d; font-size: 12px;'>Todos los equipos están operando dentro de los parámetros esperados.</p>
                </div>";
            }
        }

        // 6. Query Upcoming / Pending Maintenances
        mantHtml = "";
        totalMantenimientos = 0;
        if (showMantenimiento) {
            try {
                using var cmdMant = conn.CreateCommand();
                cmdMant.CommandText = @"
                    SELECT TOP 5 m.Tipo, m.Estado, m.proxima_fecha, e.Nombre, u.Nombre, e.Id
                    FROM mantenimiento.Mantenimientos m
                    JOIN inventario.Activos e ON m.activo_id = e.Id
                    JOIN inventario.Ubicaciones u ON e.UbicacionId = u.Id
                    WHERE (m.Estado = 'Pendiente' OR m.Estado = 'Programado' OR m.Estado IS NULL) " + sedeClause +
                    " ORDER BY m.proxima_fecha ASC";

                addSedeParams(cmdMant);

                using var rMant = await cmdMant.ExecuteReaderAsync();
                while (await rMant.ReadAsync()) {
                    totalMantenimientos++;
                    var tipo = rMant.IsDBNull(0) ? "Mantenimiento" : rMant.GetString(0);
                    var estado = rMant.IsDBNull(1) ? "Pendiente" : rMant.GetString(1);
                    var proxFecha = rMant.IsDBNull(2) ? "Por programar" : rMant.GetString(2);
                    var eqNombre = rMant.GetString(3);
                    var ubiNombre = rMant.GetString(4);
                    var activoId = rMant.GetGuid(5);
                    var eqUrl = $"{frontendUrl}/equipos/{EncryptUrlParam(activoId.ToString())}";

                    mantHtml += $@"
                    <tr style='border-bottom: 1px solid #f3f4f6;'>
                        <td style='padding: 10px 8px; font-size: 13px;'>
                            <a href='{eqUrl}' style='color: #111827; text-decoration: none; font-weight: 600;'>{eqNombre}</a>
                            <div style='color: #6b7280; font-size: 11px;'>{ubiNombre}</div>
                        </td>
                        <td style='padding: 10px 8px; font-size: 12px; color: #4b5563;'>{tipo}</td>
                        <td style='padding: 10px 8px; font-size: 12px; color: #1e40af; font-weight: 600;'>{proxFecha}</td>
                        <td style='padding: 10px 8px; font-size: 12px;' align='right'>
                            <a href='{eqUrl}' style='color: #2563eb; text-decoration: none; font-weight: 600; font-size: 11px;'>Ver &rarr;</a>
                        </td>
                    </tr>";
                }
            } catch (Exception ex) {
                Console.WriteLine($"Error fetching upcoming maintenances: {ex.Message}");
            }

            if (totalMantenimientos == 0) {
                mantHtml = @"
                <tr>
                    <td colspan='4' style='padding: 16px; text-align: center; color: #6b7280; font-size: 13px;'>
                        No hay mantenimientos pendientes programados próximamente.
                    </td>
                </tr>";
            }
        }
        } finally {
            if (conn.State == System.Data.ConnectionState.Open) await conn.CloseAsync();
        }

        string fechaHoy = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
        int pctOperativos = totalEquipos > 0 ? (int)Math.Round((double)operativos / totalEquipos * 100) : 100;
        
        string displaySede = isGlobal ? "TODAS LAS SEDES" : string.Join(", ", authorizedSedes.Where(s => !s.Equals("Surco", StringComparison.OrdinalIgnoreCase)).DefaultIfEmpty(primarySede).Distinct()).ToUpper();
        if (string.IsNullOrWhiteSpace(displaySede)) displaySede = "SEDE NO ASIGNADA";

        // Secciones dinámicas según permisos
        string kpisSectionHtml = "";
        if (showKpis) {
            kpisSectionHtml = $@"
            <div style='margin: 24px 0;'>
                <table width='100%' cellpadding='0' cellspacing='6' border='0'>
                    <tr>
                        <td width='25%' style='background-color: #f8fafc; border: 1px solid #e2e8f0; border-radius: 8px; padding: 12px; text-align: center;'>
                            <div style='color: #64748b; font-size: 10px; font-weight: 700; text-transform: uppercase;'>Total Equipos</div>
                            <div style='color: #0f172a; font-size: 22px; font-weight: 800; margin-top: 2px;'>{totalEquipos}</div>
                        </td>
                        <td width='25%' style='background-color: #f0fdf4; border: 1px solid #bbf7d0; border-radius: 8px; padding: 12px; text-align: center;'>
                            <div style='color: #166534; font-size: 10px; font-weight: 700; text-transform: uppercase;'>Operativos</div>
                            <div style='color: #15803d; font-size: 22px; font-weight: 800; margin-top: 2px;'>{operativos}</div>
                            <div style='color: #166534; font-size: 10px;'>({pctOperativos}%)</div>
                        </td>
                        <td width='25%' style='background-color: {(totalAlertas > 0 ? "#fef2f2" : "#f8fafc")}; border: 1px solid {(totalAlertas > 0 ? "#fecaca" : "#e2e8f0")}; border-radius: 8px; padding: 12px; text-align: center;'>
                            <div style='color: {(totalAlertas > 0 ? "#991b1b" : "#64748b")}; font-size: 10px; font-weight: 700; text-transform: uppercase;'>Alertas</div>
                            <div style='color: {(totalAlertas > 0 ? "#dc2626" : "#0f172a")}; font-size: 22px; font-weight: 800; margin-top: 2px;'>{totalAlertas}</div>
                            <div style='color: #dc2626; font-size: 10px;'>{(alertasAltas > 0 ? $"{alertasAltas} Críticas" : "Sin Críticas")}</div>
                        </td>
                        <td width='25%' style='background-color: #eff6ff; border: 1px solid #bfdbfe; border-radius: 8px; padding: 12px; text-align: center;'>
                            <div style='color: #1e40af; font-size: 10px; font-weight: 700; text-transform: uppercase;'>Mant. Pend.</div>
                            <div style='color: #2563eb; font-size: 22px; font-weight: 800; margin-top: 2px;'>{totalMantenimientos}</div>
                        </td>
                    </tr>
                </table>
            </div>";
        }

        string alertsSectionHtml = "";
        if (showAlertas) {
            alertsSectionHtml = $@"
            <div style='margin-top: 28px;'>
                <table width='100%' cellpadding='0' cellspacing='0' border='0' style='margin-bottom: 12px;'>
                    <tr>
                        <td>
                            <h3 style='margin: 0; color: #0f172a; font-size: 16px; font-weight: 700;'>
                                Alertas Activas ({totalAlertas})
                            </h3>
                        </td>
                        <td align='right'>
                            <a href='{frontendUrl}/alertas' style='color: #2563eb; text-decoration: none; font-size: 12px; font-weight: 600;'>
                                Ver todas en el sistema &rarr;
                            </a>
                        </td>
                    </tr>
                </table>
                {alertsHtml}
            </div>";
        }

        string mantSectionHtml = "";
        if (showMantenimiento) {
            mantSectionHtml = $@"
            <div style='margin-top: 28px;'>
                <table width='100%' cellpadding='0' cellspacing='0' border='0' style='margin-bottom: 12px;'>
                    <tr>
                        <td>
                            <h3 style='margin: 0; color: #0f172a; font-size: 16px; font-weight: 700;'>
                                Mantenimientos Programados
                            </h3>
                        </td>
                        <td align='right'>
                            <a href='{frontendUrl}/mantenimiento' style='color: #2563eb; text-decoration: none; font-size: 12px; font-weight: 600;'>
                                Ir a Mantenimiento &rarr;
                            </a>
                        </td>
                    </tr>
                </table>
                <div style='background-color: #ffffff; border: 1px solid #e5e7eb; border-radius: 8px; overflow: hidden;'>
                    <table width='100%' cellpadding='0' cellspacing='0' border='0'>
                        <thead>
                            <tr style='background-color: #f8fafc; border-bottom: 1px solid #e2e8f0; text-align: left;'>
                                <th style='padding: 8px; font-size: 11px; color: #64748b; font-weight: 700;'>EQUIPO / UBICACIÓN</th>
                                <th style='padding: 8px; font-size: 11px; color: #64748b; font-weight: 700;'>TIPO</th>
                                <th style='padding: 8px; font-size: 11px; color: #64748b; font-weight: 700;'>FECHA</th>
                                <th style='padding: 8px; font-size: 11px; color: #64748b; font-weight: 700;' align='right'>ACCIÓN</th>
                            </tr>
                        </thead>
                        <tbody>
                            {mantHtml}
                        </tbody>
                    </table>
                </div>
            </div>";
        }

        string actionButtonsHtml = "";
        if (showAlertas) {
            actionButtonsHtml += $"<a href='{frontendUrl}/alertas' style='display: inline-block; background-color: #dc2626; color: #ffffff; text-decoration: none; font-size: 13px; font-weight: 700; padding: 10px 18px; border-radius: 6px; margin: 4px;'>Ver Panel de Alertas</a> ";
        }
        if (showMantenimiento) {
            actionButtonsHtml += $"<a href='{frontendUrl}/mantenimiento' style='display: inline-block; background-color: #2563eb; color: #ffffff; text-decoration: none; font-size: 13px; font-weight: 700; padding: 10px 18px; border-radius: 6px; margin: 4px;'>Ver Mantenimientos</a> ";
        }
        actionButtonsHtml += $"<a href='{frontendUrl}' style='display: inline-block; background-color: #0f172a; color: #ffffff; text-decoration: none; font-size: 13px; font-weight: 700; padding: 10px 18px; border-radius: 6px; margin: 4px;'>Abrir Dashboard BioAsset</a>";

        string html = $@"
        <div style='font-family: -apple-system, BlinkMacSystemFont, ""Segoe UI"", Roboto, Helvetica, Arial, sans-serif; max-width: 650px; margin: auto; background-color: #f4f6f8; padding: 20px;'>
            <div style='background-color: #ffffff; border: 1px solid #e5e7eb; border-radius: 12px; overflow: hidden; box-shadow: 0 10px 15px -3px rgba(0, 0, 0, 0.05);'>
                
                <!-- HEADER BANNER -->
                <div style='background: linear-gradient(135deg, #0f172a 0%, #1e293b 100%); padding: 24px 30px; color: #ffffff;'>
                    <table width='100%' cellpadding='0' cellspacing='0' border='0'>
                        <tr>
                            <td valign='middle'>
                                <div style='background-color: #f59e0b; color: #0f172a; font-weight: 900; font-size: 18px; padding: 5px 12px; border-radius: 6px; display: inline-block; letter-spacing: -0.5px;'>
                                    CREO<span style='font-weight: 400;'>+</span>
                                </div>
                                <span style='color: #94a3b8; font-size: 14px; font-weight: 600; margin-left: 8px; letter-spacing: 0.5px;'>BIOASSET</span>
                            </td>
                            <td align='right' valign='middle'>
                                <span style='background-color: rgba(255, 255, 255, 0.1); color: #e2e8f0; font-size: 11px; font-weight: 700; padding: 4px 10px; border-radius: 12px; text-transform: uppercase; letter-spacing: 0.5px;'>
                                    SEDE: {displaySede}
                                </span>
                            </td>
                        </tr>
                    </table>
                    <div style='margin-top: 16px;'>
                        <h1 style='margin: 0; font-size: 20px; font-weight: 700; color: #ffffff;'>Reporte Operativo Personalizado</h1>
                        <p style='margin: 4px 0 0 0; color: #94a3b8; font-size: 12px;'>Emitido el {fechaHoy} hrs (Hora Perú)</p>
                    </div>
                </div>

                <!-- MAIN BODY -->
                <div style='padding: 28px;'>
                    <p style='margin-top: 0; color: #1e293b; font-size: 15px; line-height: 1.5;'>
                        Hola <strong>{userName}</strong>, aquí tienes el resumen operativo de tu sede configurada en <strong>CREO+ BioAsset</strong>:
                    </p>
                    
                    {kpisSectionHtml}
                    {alertsSectionHtml}
                    {mantSectionHtml}

                    <!-- ACTION BUTTONS -->
                    <div style='margin-top: 32px; padding-top: 20px; border-top: 1px solid #e5e7eb; text-align: center;'>
                        {actionButtonsHtml}
                    </div>
                </div>

                <!-- FOOTER -->
                <div style='background-color: #f8fafc; padding: 20px; border-top: 1px solid #e2e8f0; text-align: center;'>
                    <p style='margin: 0; color: #64748b; font-size: 12px;'>
                        Este es un reporte automático programado del sistema <strong>CREO+ BioAsset</strong> configurado para tu cuenta.
                    </p>
                    <p style='margin: 4px 0 0 0; color: #94a3b8; font-size: 11px;'>
                        © 2026 CREO+ BioAsset • Plataforma de Gestión Biomédica Hospitalaria.
                    </p>
                </div>
            </div>
        </div>";
        
        await EmailSender.SendEmail(userEmail, $"Reporte BioAsset - Sede {displaySede}", html);
    }
}
