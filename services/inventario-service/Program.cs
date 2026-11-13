using System;
using System.Linq;
using System.Text;
using System.Drawing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using System.ComponentModel.DataAnnotations.Schema;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore.Infrastructure;
using QRCoder;
using RabbitMQ.Client;
using System.Text.Json;
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDbContext<InvDb>(o => o.UseSqlServer(builder.Configuration.GetConnectionString("Default")));
builder.Services.AddCors();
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

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapGet("/ubicaciones", [Authorize] async (InvDb db, HttpContext ctx) => {
    var sede = ctx.User.FindFirst("sede")?.Value;
    var rol = ctx.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
    bool isGlobal = string.IsNullOrEmpty(sede) || sede.Trim().ToLower() == "todas" || sede.ToLower().Contains("todas");

    var list = await db.Ubicaciones.ToListAsync();
    if (!isGlobal && !string.IsNullOrEmpty(sede)) {
        var sedeTemporal = ctx.User.FindFirst("sedeTemporal")?.Value;
        var sedesPermitidas = new List<string> { sede.Trim().ToLower() };
        if (sede.Trim().ToLower() == "surco") sedesPermitidas.Add("santiago de surco");
        if (sede.Trim().ToLower() == "santiago de surco") sedesPermitidas.Add("surco");
        if (!string.IsNullOrEmpty(sedeTemporal) && sedeTemporal != "[]" && sedeTemporal != "Ninguna") {
            try {
                var temp = System.Text.Json.JsonSerializer.Deserialize<List<string>>(sedeTemporal);
                if (temp != null) {
                    foreach (var s in temp) {
                        var sl = s.Trim().ToLower();
                        sedesPermitidas.Add(sl);
                        if (sl == "surco") sedesPermitidas.Add("santiago de surco");
                        if (sl == "santiago de surco") sedesPermitidas.Add("surco");
                    }
                }
            } catch {}
            try {
                var temp = System.Text.Json.JsonSerializer.Deserialize<List<System.Text.Json.JsonElement>>(sedeTemporal);
                foreach(var t in temp ?? new List<System.Text.Json.JsonElement>()) {
                    if (t.TryGetProperty("sede", out var s) && s.GetString() != null) {
                        var sl = s.GetString()!.Trim().ToLower();
                        sedesPermitidas.Add(sl);
                        if (sl == "surco") sedesPermitidas.Add("santiago de surco");
                        if (sl == "santiago de surco") sedesPermitidas.Add("surco");
                    }
                }
            } catch {}
        }
        list = list.Where(u => sedesPermitidas.Contains((u.Sede ?? "").Trim().ToLower())).ToList();
    }
    return Results.Ok(new { ubicaciones = list });
});

app.MapPost("/ubicaciones", [Authorize] async (Ubicacion dto, InvDb db, HttpContext ctx) => {
    var sede = ctx.User.FindFirst("sede")?.Value;
    var rol = ctx.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
    var rolNorm = (rol ?? "").Trim().ToLower();
    bool isAdminRole = rolNorm == "admin" || rolNorm == "administrador";
    bool isBiomedicoRole = rolNorm == "biomedico";
    bool isGlobalAdmin = isAdminRole && (string.IsNullOrEmpty(sede) || sede.Trim().ToLower() == "todas" || sede.ToLower().Contains("todas"));

    var cleanNom = (dto.Nombre ?? "").Trim();
    var cleanSede = (dto.Sede ?? "").Trim();
    if (cleanSede.ToLower() == "surco") cleanSede = "Santiago de Surco";
    var cleanPiso = (dto.Piso ?? "").Trim();

    if (string.IsNullOrEmpty(cleanSede)) {
        return Results.BadRequest(new { error = "La sede es obligatoria." });
    }

    // Creación de una NUEVA SEDE (placeholder ___EMPTY___)
    if (cleanNom == "___EMPTY___") {
        if (!isGlobalAdmin) {
            return Results.Forbid();
        }
    } else {
        // Creación de un ÁREA dentro de una sede
        if (!isAdminRole && !isBiomedicoRole) {
            return Results.Forbid();
        }
        if (!isGlobalAdmin) {
            var sedeTemporal = ctx.User.FindFirst("sedeTemporal")?.Value;
            var sedesPermitidas = new List<string>();
            if (!string.IsNullOrEmpty(sede)) {
                var sl = sede.Trim().ToLower();
                sedesPermitidas.Add(sl);
                if (sl == "surco") sedesPermitidas.Add("santiago de surco");
                if (sl == "santiago de surco") sedesPermitidas.Add("surco");
            }
            if (!string.IsNullOrEmpty(sedeTemporal) && sedeTemporal != "[]" && sedeTemporal != "Ninguna") {
                try {
                    var temp = System.Text.Json.JsonSerializer.Deserialize<List<string>>(sedeTemporal);
                    if (temp != null) {
                        foreach (var s in temp) {
                            var sl = s.Trim().ToLower();
                            sedesPermitidas.Add(sl);
                            if (sl == "surco") sedesPermitidas.Add("santiago de surco");
                            if (sl == "santiago de surco") sedesPermitidas.Add("surco");
                        }
                    }
                } catch {}
                try {
                    var temp = System.Text.Json.JsonSerializer.Deserialize<List<System.Text.Json.JsonElement>>(sedeTemporal);
                    foreach(var t in temp ?? new List<System.Text.Json.JsonElement>()) {
                        if (t.TryGetProperty("sede", out var s) && s.GetString() != null) {
                            var sl = s.GetString()!.Trim().ToLower();
                            sedesPermitidas.Add(sl);
                            if (sl == "surco") sedesPermitidas.Add("santiago de surco");
                            if (sl == "santiago de surco") sedesPermitidas.Add("surco");
                        }
                    }
                } catch {}
            }
            if (!sedesPermitidas.Contains(cleanSede.ToLower())) {
                return Results.Forbid();
            }
        }
    }

    var existing = await db.Ubicaciones.AnyAsync(u => u.Nombre.Trim().ToLower() == cleanNom.ToLower() && u.Sede.Trim().ToLower() == cleanSede.ToLower() && u.Piso.Trim().ToLower() == cleanPiso.ToLower() && u.Nombre != "___EMPTY___");
    if (existing) {
        return Results.BadRequest(new { error = $"Ya existe el área '{cleanNom}' en {cleanSede}, {cleanPiso}." });
    }

    dto.Id = dto.Id != Guid.Empty ? dto.Id : Guid.NewGuid();
    dto.Nombre = cleanNom;
    dto.Sede = cleanSede;
    dto.Piso = cleanPiso;
    db.Ubicaciones.Add(dto);
    await db.SaveChangesAsync();
    return Results.Created($"/ubicaciones/{dto.Id}", dto);
});

app.MapPut("/ubicaciones/{id}", [Authorize] async (Guid id, Ubicacion dto, InvDb db, HttpContext ctx) => {
    var sede = ctx.User.FindFirst("sede")?.Value;
    var rol = ctx.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
    var rolNorm = (rol ?? "").Trim().ToLower();
    bool isAdminRole = rolNorm == "admin" || rolNorm == "administrador";
    bool isBiomedicoRole = rolNorm == "biomedico";
    bool isGlobalAdmin = isAdminRole && (string.IsNullOrEmpty(sede) || sede.Trim().ToLower() == "todas" || sede.ToLower().Contains("todas"));

    var u = await db.Ubicaciones.FindAsync(id);
    if (u == null) return Results.NotFound(new { error = "Ubicación no encontrada." });

    if (!isGlobalAdmin) {
        if (!isAdminRole && !isBiomedicoRole) return Results.Forbid();

        var sedeTemporal = ctx.User.FindFirst("sedeTemporal")?.Value;
        var sedesPermitidas = new List<string>();
        if (!string.IsNullOrEmpty(sede)) {
            var sl = sede.Trim().ToLower();
            sedesPermitidas.Add(sl);
            if (sl == "surco") sedesPermitidas.Add("santiago de surco");
            if (sl == "santiago de surco") sedesPermitidas.Add("surco");
        }
        if (!string.IsNullOrEmpty(sedeTemporal) && sedeTemporal != "[]" && sedeTemporal != "Ninguna") {
            try {
                var temp = System.Text.Json.JsonSerializer.Deserialize<List<string>>(sedeTemporal);
                if (temp != null) {
                    foreach (var s in temp) {
                        var sl = s.Trim().ToLower();
                        sedesPermitidas.Add(sl);
                        if (sl == "surco") sedesPermitidas.Add("santiago de surco");
                        if (sl == "santiago de surco") sedesPermitidas.Add("surco");
                    }
                }
            } catch {}
            try {
                var temp = System.Text.Json.JsonSerializer.Deserialize<List<System.Text.Json.JsonElement>>(sedeTemporal);
                foreach(var t in temp ?? new List<System.Text.Json.JsonElement>()) {
                    if (t.TryGetProperty("sede", out var s) && s.GetString() != null) {
                        var sl = s.GetString()!.Trim().ToLower();
                        sedesPermitidas.Add(sl);
                        if (sl == "surco") sedesPermitidas.Add("santiago de surco");
                        if (sl == "santiago de surco") sedesPermitidas.Add("surco");
                    }
                }
            } catch {}
        }
        if (!sedesPermitidas.Contains(u.Sede.Trim().ToLower()) || 
            (!string.IsNullOrEmpty(dto.Sede) && !sedesPermitidas.Contains(dto.Sede.Trim().ToLower()))) {
            return Results.Forbid();
        }
    }

    var cleanNom = (dto.Nombre ?? "").Trim();
    var cleanSede = (dto.Sede ?? u.Sede).Trim();
    if (cleanSede.ToLower() == "surco") cleanSede = "Santiago de Surco";
    var cleanPiso = (dto.Piso ?? u.Piso).Trim();

    var conflict = await db.Ubicaciones.AnyAsync(x => x.Id != id && x.Nombre.Trim().ToLower() == cleanNom.ToLower() && x.Sede.Trim().ToLower() == cleanSede.ToLower() && x.Piso.Trim().ToLower() == cleanPiso.ToLower() && x.Nombre != "___EMPTY___");
    if (conflict) {
        return Results.BadRequest(new { error = $"Ya existe el área '{cleanNom}' en {cleanSede}, {cleanPiso}." });
    }
    
    u.Nombre = cleanNom; 
    u.Descripcion = dto.Descripcion; 
    u.Activo = dto.Activo; 
    u.Sede = cleanSede; 
    u.Piso = cleanPiso; 
    await db.SaveChangesAsync();
    return Results.Ok(u);
});

app.MapDelete("/ubicaciones/{id}", [Authorize] async (Guid id, InvDb db, HttpContext ctx) => {
    var sede = ctx.User.FindFirst("sede")?.Value;
    var rol = ctx.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
    var rolNorm = (rol ?? "").Trim().ToLower();
    bool isAdminRole = rolNorm == "admin" || rolNorm == "administrador";
    bool isGlobalAdmin = isAdminRole && (string.IsNullOrEmpty(sede) || sede.Trim().ToLower() == "todas" || sede.ToLower().Contains("todas"));

    var u = await db.Ubicaciones.FindAsync(id);
    if (u == null) return Results.NotFound();

    if (!isGlobalAdmin) {
        if (!isAdminRole) return Results.Forbid();

        var sedeTemporal = ctx.User.FindFirst("sedeTemporal")?.Value;
        var sedesPermitidas = new List<string>();
        if (!string.IsNullOrEmpty(sede)) {
            var sl = sede.Trim().ToLower();
            sedesPermitidas.Add(sl);
            if (sl == "surco") sedesPermitidas.Add("santiago de surco");
            if (sl == "santiago de surco") sedesPermitidas.Add("surco");
        }
        if (!string.IsNullOrEmpty(sedeTemporal) && sedeTemporal != "[]" && sedeTemporal != "Ninguna") {
            try {
                var temp = System.Text.Json.JsonSerializer.Deserialize<List<string>>(sedeTemporal);
                if (temp != null) {
                    foreach (var s in temp) {
                        var sl = s.Trim().ToLower();
                        sedesPermitidas.Add(sl);
                        if (sl == "surco") sedesPermitidas.Add("santiago de surco");
                        if (sl == "santiago de surco") sedesPermitidas.Add("surco");
                    }
                }
            } catch {}
            try {
                var temp = System.Text.Json.JsonSerializer.Deserialize<List<System.Text.Json.JsonElement>>(sedeTemporal);
                foreach(var t in temp ?? new List<System.Text.Json.JsonElement>()) {
                    if (t.TryGetProperty("sede", out var s) && s.GetString() != null) {
                        var sl = s.GetString()!.Trim().ToLower();
                        sedesPermitidas.Add(sl);
                        if (sl == "surco") sedesPermitidas.Add("santiago de surco");
                        if (sl == "santiago de surco") sedesPermitidas.Add("surco");
                    }
                }
            } catch {}
        }
        if (!sedesPermitidas.Contains(u.Sede.Trim().ToLower())) {
            return Results.Forbid();
        }
    }

    var hasActivos = await db.Activos.AnyAsync(a => a.UbicacionId == id);
    if (hasActivos) {
        return Results.BadRequest(new { error = "No se puede eliminar la ubicación porque tiene equipos asignados." });
    }
    db.Ubicaciones.Remove(u); 
    await db.SaveChangesAsync();
    return Results.Ok();
});

app.MapGet("/marcas", [Authorize] async (InvDb db) => Results.Ok(new { marcas = await db.Marcas.ToListAsync() }));
app.MapPost("/marcas", [Authorize(Roles = "admin,biomedico")] async (Marca dto, InvDb db) => { db.Marcas.Add(dto); await db.SaveChangesAsync(); return Results.Created("", dto); });
app.MapPut("/marcas/{id}", [Authorize(Roles = "admin,biomedico")] async (Guid id, Marca dto, InvDb db) => {
    var m = await db.Marcas.FindAsync(id);
    if(m!=null) { m.Nombre = dto.Nombre; m.ModelosJson = dto.ModelosJson; await db.SaveChangesAsync(); }
    return Results.Ok();
});
app.MapDelete("/marcas/{id}", [Authorize(Roles = "admin,biomedico")] async (Guid id, InvDb db) => {
    var m = await db.Marcas.FindAsync(id);
    if(m!=null) {
        var hasActivos = await db.Activos.AnyAsync(a => a.Marca == m.Nombre);
        if (hasActivos) {
            return Results.BadRequest(new { error = "No se puede eliminar la marca porque tiene equipos asignados." });
        }
        db.Marcas.Remove(m); 
        await db.SaveChangesAsync(); 
    }
    return Results.Ok();
});

// ==================== CATÁLOGOS / OPCIONES DEL SISTEMA ====================
app.MapGet("/opciones", [Authorize] async (InvDb db, string? tipo, string? sede) => {
    var q = db.OpcionesCatalogo.AsQueryable();
    if (!string.IsNullOrEmpty(tipo)) {
        q = q.Where(o => o.Tipo == tipo.ToLower());
    }
    if (!string.IsNullOrEmpty(sede) && sede != "todas") {
        q = q.Where(o => o.Sede == null || o.Sede == "" || o.Sede == "Todas" || o.Sede == sede);
    }
    var list = await q.OrderBy(o => o.Tipo).ThenBy(o => o.Orden).ThenBy(o => o.Valor).ToListAsync();
    return Results.Ok(new { opciones = list });
});

app.MapPost("/opciones", [Authorize(Roles = "admin,biomedico")] async (OpcionCatalogo dto, InvDb db) => {
    if (string.IsNullOrWhiteSpace(dto.Tipo) || string.IsNullOrWhiteSpace(dto.Valor)) {
        return Results.BadRequest(new { error = "El tipo y el valor son obligatorios." });
    }
    dto.Tipo = dto.Tipo.Trim().ToLowerInvariant();
    dto.Valor = dto.Valor.Trim();

    var exists = await db.OpcionesCatalogo.AnyAsync(o => o.Tipo == dto.Tipo && o.Valor.ToLower() == dto.Valor.ToLower());
    if (exists) {
        return Results.BadRequest(new { error = $"Ya existe una opción con el valor '{dto.Valor}' para esta categoría." });
    }

    if (dto.Id == Guid.Empty) dto.Id = Guid.NewGuid();
    db.OpcionesCatalogo.Add(dto);
    await db.SaveChangesAsync();
    return Results.Created($"/opciones/{dto.Id}", dto);
});

app.MapPut("/opciones/{id}", [Authorize(Roles = "admin,biomedico")] async (Guid id, OpcionCatalogo dto, InvDb db) => {
    var op = await db.OpcionesCatalogo.FindAsync(id);
    if (op == null) return Results.NotFound(new { error = "Opción no encontrada." });

    if (!string.IsNullOrWhiteSpace(dto.Valor)) op.Valor = dto.Valor.Trim();
    if (dto.Descripcion != null) op.Descripcion = dto.Descripcion.Trim();
    op.Activo = dto.Activo;
    op.Orden = dto.Orden;
    if (dto.Sede != null) op.Sede = dto.Sede;

    await db.SaveChangesAsync();
    return Results.Ok(op);
});

app.MapDelete("/opciones/{id}", [Authorize(Roles = "admin,biomedico")] async (Guid id, InvDb db) => {
    var op = await db.OpcionesCatalogo.FindAsync(id);
    if (op == null) return Results.NotFound(new { error = "Opción no encontrada." });

    if (op.Tipo == "categoria_equipo") {
        var used = await db.Activos.AnyAsync(a => a.Categoria.ToLower() == op.Valor.ToLower());
        if (used) return Results.BadRequest(new { error = "No se puede eliminar la categoría porque hay equipos asociados a ella. Puede desactivarla en su lugar." });
    } else if (op.Tipo == "estado_equipo") {
        var used = await db.Activos.AnyAsync(a => a.Estado.ToLower() == op.Valor.ToLower());
        if (used) return Results.BadRequest(new { error = "No se puede eliminar el estado porque hay equipos con este estado. Puede desactivarlo en su lugar." });
    } else if (op.Tipo == "motivo_traslado") {
        var used = await db.Movimientos.AnyAsync(m => m.Motivo.ToLower() == op.Valor.ToLower());
        if (used) return Results.BadRequest(new { error = "No se puede eliminar el motivo porque hay registros de movimientos asociados." });
    }

    db.OpcionesCatalogo.Remove(op);
    await db.SaveChangesAsync();
    return Results.Ok(new { message = "Opción eliminada exitosamente." });
});

app.MapGet("/activos", [Authorize] async (InvDb db, string? ubicacion, string? estado, int page = 1, int limit = 1000) => {
    var q = db.Activos.AsQueryable();
    if(!string.IsNullOrEmpty(ubicacion) && ubicacion != "todas") q = q.Where(a => a.UbicacionId.ToString() == ubicacion);
    if(!string.IsNullOrEmpty(estado) && estado != "todos") q = q.Where(a => a.Estado == estado);
    var total = await q.CountAsync();
    var items = await q.Skip((page - 1) * limit).Take(limit).ToListAsync();
    return Results.Ok(new { activos = items, total, page, limit });
});

app.MapGet("/activos/{id}", [Authorize] async (string id, InvDb db) => {
    Activo? a = null;
    if (Guid.TryParse(id, out var guidId)) {
        a = await db.Activos.FindAsync(guidId);
    }
    if (a == null) {
        a = await db.Activos.FirstOrDefaultAsync(x => x.Codigo == id || x.Serie == id);
    }
    return a != null ? Results.Ok(new { activo = a }) : Results.NotFound();
});

app.MapGet("/activos/public/{id}", async (string id, InvDb db) => {
    Activo? a = null;
    if (Guid.TryParse(id, out var guidId)) {
        a = await db.Activos.FindAsync(guidId);
    }
    if (a == null) {
        a = await db.Activos.FirstOrDefaultAsync(x => x.Codigo == id || x.Serie == id);
    }
    if (a == null) return Results.NotFound();
    
    var ubicacion = await db.Ubicaciones.FindAsync(a.UbicacionId);
    var ubicacionNombre = ubicacion != null ? ubicacion.Nombre : "Desconocida";

    // Only return basic info
    return Results.Ok(new {
        activo = new {
            a.Id,
            a.Codigo,
            a.Nombre,
            a.Categoria,
            a.Marca,
            a.Modelo,
            a.Serie,
            UbicacionNombre = ubicacionNombre,
            a.Estado,
            a.Criticidad
        }
    });
});

app.MapPut("/activos/{id}", [Authorize(Roles = "admin,inventario,biomedico")] async (Guid id, Activo dto, InvDb db, HttpContext ctx) => {
    var sede = ctx.User.FindFirst("sede")?.Value;
    var rol = ctx.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
    var a = await db.Activos.FindAsync(id);
    if (a == null) return Results.NotFound(new { error = "Activo no encontrado." });
    if (rol != "admin" && sede != "Todas") {
        var oldU = await db.Ubicaciones.FindAsync(a.UbicacionId);
        var newU = await db.Ubicaciones.FindAsync(dto.UbicacionId);
        if((oldU != null && oldU.Sede != sede) || (newU != null && newU.Sede != sede)) return Results.Forbid();
    }
    var cleanCodigo = (dto.Codigo ?? "").Trim();
    var cleanSerie = (dto.Serie ?? "").Trim();
    if (!string.IsNullOrEmpty(cleanCodigo) && await db.Activos.AnyAsync(x => x.Id != id && x.Codigo.Trim().ToLower() == cleanCodigo.ToLower())) {
        return Results.BadRequest(new { error = $"Ya existe un equipo registrado con el código patrimonial '{cleanCodigo}'." });
    }
    if (!string.IsNullOrEmpty(cleanSerie) && await db.Activos.AnyAsync(x => x.Id != id && x.Serie.Trim().ToLower() == cleanSerie.ToLower())) {
        return Results.BadRequest(new { error = $"Ya existe un equipo registrado con el número de serie '{cleanSerie}'." });
    }
    a.Codigo = cleanCodigo;
    a.Nombre = (dto.Nombre ?? "").Trim(); 
    a.Categoria = dto.Categoria; 
    a.Marca = dto.Marca;
    a.Modelo = dto.Modelo;
    a.Serie = cleanSerie;
    a.Estado = dto.Estado;
    a.UbicacionId = dto.UbicacionId;
    a.FechaAdquisicion = dto.FechaAdquisicion;
    a.ProximoMantenimiento = dto.ProximoMantenimiento;
    await db.SaveChangesAsync(); 
    EventBus.Publish("activos_q", new { Action = "Updated", Data = a });
    return Results.Ok(new { activo = a });
});

app.MapPost("/activos", [Authorize(Roles = "admin,inventario,biomedico")] async (Activo dto, InvDb db, HttpContext ctx) => {
    var sede = ctx.User.FindFirst("sede")?.Value;
    var rol = ctx.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
    if (rol != "admin" && sede != "Todas") {
        var u = await db.Ubicaciones.FindAsync(dto.UbicacionId);
        if (u == null || u.Sede != sede) return Results.Forbid();
    }
    var cleanCodigo = (dto.Codigo ?? "").Trim();
    var cleanSerie = (dto.Serie ?? "").Trim();
    if (await db.Activos.AnyAsync(a => a.Codigo.Trim().ToLower() == cleanCodigo.ToLower())) {
        return Results.BadRequest(new { error = $"Ya existe un equipo registrado con el código patrimonial '{cleanCodigo}'." });
    }
    if (!string.IsNullOrEmpty(cleanSerie) && await db.Activos.AnyAsync(a => a.Serie.Trim().ToLower() == cleanSerie.ToLower())) {
        return Results.BadRequest(new { error = $"Ya existe un equipo registrado con el número de serie '{cleanSerie}'." });
    }
    dto.Codigo = cleanCodigo;
    dto.Serie = cleanSerie;
    dto.Id = Guid.NewGuid();
    db.Activos.Add(dto);
    await db.SaveChangesAsync();
    EventBus.Publish("activos_q", new { Action = "Created", Data = dto });
    
    var rawOrigin = ctx.Request.Headers["Origin"].FirstOrDefault() ?? ctx.Request.Headers["Referer"].FirstOrDefault();
    string origin = "https://creo-bioasset-one.vercel.app";
    if (!string.IsNullOrEmpty(rawOrigin) && !rawOrigin.Contains("localhost")) {
        try {
            var uri = new Uri(rawOrigin);
            origin = $"{uri.Scheme}://{uri.Authority}";
        } catch {}
    } else {
        var envUrl = Environment.GetEnvironmentVariable("FRONTEND_URL");
        if (!string.IsNullOrEmpty(envUrl) && !envUrl.Contains("localhost")) {
            origin = envUrl.TrimEnd('/');
        }
    }
    var qrGenerator = new QRCodeGenerator();
    var qrData = qrGenerator.CreateQrCode(origin + "/qr/" + dto.Id, QRCodeGenerator.ECCLevel.Q);
    var qrCode = new PngByteQRCode(qrData);
    var qrBytes = qrCode.GetGraphic(20);
    var qrBase64 = "data:image/png;base64," + Convert.ToBase64String(qrBytes);
    
    return Results.Created("", new { activo = dto, qrImage = qrBase64 });
});

app.MapMethods("/activos/{id}", new[]{"PATCH"}, [Authorize(Roles = "admin,inventario,biomedico")] async (Guid id, System.Text.Json.Nodes.JsonObject patch, InvDb db) => {
    var a = await db.Activos.FindAsync(id);
    if(a==null) return Results.NotFound();
    
    if (patch.TryGetPropertyValue("codigo", out var codigo) && codigo != null) {
        var cleanCod = codigo.ToString().Trim();
        if (await db.Activos.AnyAsync(x => x.Id != id && x.Codigo.Trim().ToLower() == cleanCod.ToLower())) {
            return Results.BadRequest(new { error = $"Ya existe un equipo registrado con el código patrimonial '{cleanCod}'." });
        }
        a.Codigo = cleanCod;
    }
    if (patch.TryGetPropertyValue("nombre", out var nombre) && nombre != null) a.Nombre = nombre.ToString().Trim();
    if (patch.TryGetPropertyValue("categoria", out var cat) && cat != null) a.Categoria = cat.ToString().Trim();
    if (patch.TryGetPropertyValue("marca", out var marca) && marca != null) a.Marca = marca.ToString().Trim();
    if (patch.TryGetPropertyValue("modelo", out var modelo) && modelo != null) a.Modelo = modelo.ToString().Trim();
    if (patch.TryGetPropertyValue("serie", out var serie) && serie != null) {
        var cleanSer = serie.ToString().Trim();
        if (!string.IsNullOrEmpty(cleanSer) && await db.Activos.AnyAsync(x => x.Id != id && x.Serie.Trim().ToLower() == cleanSer.ToLower())) {
            return Results.BadRequest(new { error = $"Ya existe un equipo registrado con el número de serie '{cleanSer}'." });
        }
        a.Serie = cleanSer;
    }
    if (patch.TryGetPropertyValue("estado", out var est) && est != null) a.Estado = est.ToString();
    if (patch.TryGetPropertyValue("ubicacionId", out var ubi) && ubi != null) {
        if (Guid.TryParse(ubi.ToString(), out var guid)) a.UbicacionId = guid;
    }
    if (patch.TryGetPropertyValue("fechaAdquisicion", out var fa) && fa != null) a.FechaAdquisicion = fa.ToString();
    if (patch.TryGetPropertyValue("proximoMantenimiento", out var pm) && pm != null) a.ProximoMantenimiento = pm.ToString();
    if (patch.TryGetPropertyValue("criticidad", out var crit) && crit != null) a.Criticidad = crit.ToString();

    await db.SaveChangesAsync();
    EventBus.Publish("activos_q", new { Action = "Updated", Data = a });
    return Results.Ok(new { activo = a });
});

app.MapGet("/movimientos", [Authorize] async (InvDb db, HttpContext ctx, int page = 1, int limit = 1000) => {
    var sede = ctx.User.FindFirst("sede")?.Value;
    var rol = ctx.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
    var sedeTemporal = ctx.User.FindFirst("sedeTemporal")?.Value;
    var sedes = new List<string>();
    if(sede != null) sedes.Add(sede);
    if(!string.IsNullOrEmpty(sedeTemporal) && sedeTemporal != "[]" && sedeTemporal != "Ninguna") {
        try { var temp = System.Text.Json.JsonSerializer.Deserialize<List<string>>(sedeTemporal); if(temp != null) sedes.AddRange(temp); } catch {}
        try { var temp = System.Text.Json.JsonSerializer.Deserialize<List<System.Text.Json.JsonElement>>(sedeTemporal); foreach(var t in temp) { if(t.TryGetProperty("sede", out var s)) sedes.Add(s.GetString()); } } catch {}
    }
    var q = db.Movimientos.AsQueryable();
    if (rol != "admin" && sede != "Todas") {
        var allowedUbicaciones = await db.Ubicaciones.Where(u => sedes.Contains(u.Sede)).Select(u => u.Id).ToListAsync();
        var allowedActivos = await db.Activos.Where(a => allowedUbicaciones.Contains(a.UbicacionId)).Select(a => a.Id).ToListAsync();
        q = q.Where(m => allowedActivos.Contains(m.EquipoId));
    }
    var total = await q.CountAsync();
    var items = await q.OrderByDescending(m => m.Fecha).Skip((page - 1) * limit).Take(limit).ToListAsync();
    return Results.Ok(new { movimientos = items, total, page, limit });
});
app.MapPost("/movimientos", [Authorize] async (Movimiento dto, InvDb db) => {
    db.Movimientos.Add(dto);
    var activo = await db.Activos.FindAsync(dto.EquipoId);
    if (activo != null) {
        activo.UbicacionId = dto.DestinoId;
    }
    await db.SaveChangesAsync();
    EventBus.Publish("movimientos_q", new { Action = "Created", Data = dto });
    return Results.Created("", dto);
});

using (var scope = app.Services.CreateScope()) { 
    var dbContext = scope.ServiceProvider.GetRequiredService<InvDb>();

    // 1. Schema inventario
    try {
        dbContext.Database.ExecuteSqlRaw(@"
            IF NOT EXISTS (SELECT * FROM sys.schemas WHERE name = 'inventario')
            BEGIN
                EXEC('CREATE SCHEMA [inventario]');
            END;
        ");
    } catch (Exception e) {
        Console.WriteLine($"[Inventario Init Schema Error]: {e.Message}");
    }

    // 2. Tabla Ubicaciones y columnas
    try {
        dbContext.Database.ExecuteSqlRaw(@"
            IF NOT EXISTS (SELECT * FROM sys.tables t JOIN sys.schemas s ON t.schema_id = s.schema_id WHERE s.name = 'inventario' AND t.name = 'Ubicaciones')
            BEGIN
                CREATE TABLE [inventario].[Ubicaciones] (
                    [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWID(),
                    [Nombre] NVARCHAR(255) NOT NULL,
                    [Descripcion] NVARCHAR(MAX) NULL,
                    [Activo] BIT NOT NULL DEFAULT 1,
                    [Sede] NVARCHAR(100) NOT NULL DEFAULT 'Sede Principal',
                    [Piso] NVARCHAR(100) NOT NULL DEFAULT 'Piso 1'
                );
            END;
        ");
        dbContext.Database.ExecuteSqlRaw(@"
            IF EXISTS (SELECT * FROM sys.tables t JOIN sys.schemas s ON t.schema_id = s.schema_id WHERE s.name = 'inventario' AND t.name = 'Ubicaciones')
            BEGIN
                IF COL_LENGTH('[inventario].[Ubicaciones]', 'Sede') IS NULL
                    ALTER TABLE [inventario].[Ubicaciones] ADD [Sede] NVARCHAR(100) NOT NULL DEFAULT 'Sede Principal';
                IF COL_LENGTH('[inventario].[Ubicaciones]', 'Piso') IS NULL
                    ALTER TABLE [inventario].[Ubicaciones] ADD [Piso] NVARCHAR(100) NOT NULL DEFAULT 'Piso 1';
            END;
        ");
    } catch (Exception e) {
        Console.WriteLine($"[Inventario Init Ubicaciones Error]: {e.Message}");
    }

    // 3. Tabla Activos y columnas
    try {
        dbContext.Database.ExecuteSqlRaw(@"
            IF NOT EXISTS (SELECT * FROM sys.tables t JOIN sys.schemas s ON t.schema_id = s.schema_id WHERE s.name = 'inventario' AND t.name = 'Activos')
            BEGIN
                CREATE TABLE [inventario].[Activos] (
                    [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWID(),
                    [Codigo] NVARCHAR(100) NOT NULL,
                    [Nombre] NVARCHAR(255) NOT NULL,
                    [Categoria] NVARCHAR(100) NOT NULL,
                    [Marca] NVARCHAR(100) NOT NULL,
                    [Modelo] NVARCHAR(100) NOT NULL,
                    [Serie] NVARCHAR(100) NOT NULL,
                    [UbicacionId] UNIQUEIDENTIFIER NOT NULL,
                    [Estado] NVARCHAR(50) NOT NULL,
                    [FechaAdquisicion] NVARCHAR(50) NULL,
                    [ProximoMantenimiento] NVARCHAR(50) NULL,
                    [Criticidad] NVARCHAR(50) NOT NULL DEFAULT 'Media',
                    [activo] BIT NOT NULL DEFAULT 1
                );
            END;
        ");
        dbContext.Database.ExecuteSqlRaw(@"
            IF EXISTS (SELECT * FROM sys.tables t JOIN sys.schemas s ON t.schema_id = s.schema_id WHERE s.name = 'inventario' AND t.name = 'Activos')
            BEGIN
                IF COL_LENGTH('[inventario].[Activos]', 'Criticidad') IS NULL
                    ALTER TABLE [inventario].[Activos] ADD [Criticidad] NVARCHAR(50) NOT NULL DEFAULT 'Media';
                IF COL_LENGTH('[inventario].[Activos]', 'activo') IS NULL
                    ALTER TABLE [inventario].[Activos] ADD [activo] BIT NOT NULL DEFAULT 1;
            END;
        ");
    } catch (Exception e) {
        Console.WriteLine($"[Inventario Init Activos Error]: {e.Message}");
    }

    // 4. Tabla Movimientos
    try {
        dbContext.Database.ExecuteSqlRaw(@"
            IF NOT EXISTS (SELECT * FROM sys.tables t JOIN sys.schemas s ON t.schema_id = s.schema_id WHERE s.name = 'inventario' AND t.name = 'Movimientos')
            BEGIN
                CREATE TABLE [inventario].[Movimientos] (
                    [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWID(),
                    [EquipoId] UNIQUEIDENTIFIER NOT NULL,
                    [OrigenId] UNIQUEIDENTIFIER NULL,
                    [DestinoId] UNIQUEIDENTIFIER NOT NULL,
                    [Fecha] NVARCHAR(50) NOT NULL,
                    [UsuarioId] UNIQUEIDENTIFIER NOT NULL,
                    [Motivo] NVARCHAR(255) NOT NULL,
                    [Observaciones] NVARCHAR(MAX) NULL
                );
            END;
        ");
    } catch (Exception e) {
        Console.WriteLine($"[Inventario Init Movimientos Error]: {e.Message}");
    }

    // 5. Tabla Marcas y seed
    try {
        dbContext.Database.ExecuteSqlRaw(@"
            IF NOT EXISTS (SELECT * FROM sys.tables t JOIN sys.schemas s ON t.schema_id = s.schema_id WHERE s.name = 'inventario' AND t.name = 'Marcas')
            BEGIN
                CREATE TABLE [inventario].[Marcas] (
                    [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY DEFAULT NEWID(),
                    [Nombre] NVARCHAR(MAX) NOT NULL,
                    [ModelosJson] NVARCHAR(MAX) NOT NULL
                );
            END;
        ");
        if (!dbContext.Marcas.Any()) {
            dbContext.Marcas.Add(new Marca { Nombre = "Philips", ModelosJson = "[\"IntelliVue MX400\", \"IntelliVue MX450\", \"Efficia CM100\", \"Epiq 7\", \"Sparq\"]" });
            dbContext.Marcas.Add(new Marca { Nombre = "Mindray", ModelosJson = "[\"BeneVision N12\", \"BeneHeart D3\", \"PM-8000\", \"Resona 7\", \"SV300\"]" });
            dbContext.Marcas.Add(new Marca { Nombre = "Drager", ModelosJson = "[\"Evita V500\", \"Savina 300\", \"Fabius Plus\", \"Infinity Delta\"]" });
            dbContext.Marcas.Add(new Marca { Nombre = "Zoll", ModelosJson = "[\"R Series\", \"X Series\", \"AED Plus\"]" });
            dbContext.Marcas.Add(new Marca { Nombre = "B. Braun", ModelosJson = "[\"Infusomat Space\", \"Perfusor Space\"]" });
            dbContext.Marcas.Add(new Marca { Nombre = "Baxter", ModelosJson = "[\"Sigma Spectrum\", \"Colleague 3 CX\"]" });
            dbContext.Marcas.Add(new Marca { Nombre = "Puritan Bennett", ModelosJson = "[\"980\", \"840\"]" });
            dbContext.Marcas.Add(new Marca { Nombre = "GE Healthcare", ModelosJson = "[\"CARESCAPE B450\", \"Vivid T8\", \"MAC 2000\", \"LOGIQ E9\"]" });
            dbContext.Marcas.Add(new Marca { Nombre = "Nihon Kohden", ModelosJson = "[\"Life Scope TR\", \"Cardiofax S\"]" });
            dbContext.Marcas.Add(new Marca { Nombre = "Medtronic", ModelosJson = "[\"PB 980\", \"Lifepak 15\"]" });
            dbContext.SaveChanges();
        }
    } catch (Exception e) {
        Console.WriteLine($"[Inventario Init Marcas Error]: {e.Message}");
    }

    // 6. Tabla OpcionesCatalogo
    try {
        dbContext.Database.ExecuteSqlRaw(@"
            IF NOT EXISTS (SELECT * FROM sys.tables t JOIN sys.schemas s ON t.schema_id = s.schema_id WHERE s.name = 'inventario' AND t.name = 'OpcionesCatalogo')
            BEGIN
                CREATE TABLE [inventario].[OpcionesCatalogo] (
                    Id UNIQUEIDENTIFIER PRIMARY KEY DEFAULT NEWID(),
                    Tipo NVARCHAR(50) NOT NULL,
                    Valor NVARCHAR(100) NOT NULL,
                    Descripcion NVARCHAR(255) NULL,
                    Activo BIT NOT NULL DEFAULT 1,
                    Orden INT NOT NULL DEFAULT 0,
                    Sede NVARCHAR(100) NULL,
                    FechaCreacion DATETIME2 NOT NULL DEFAULT GETUTCDATE()
                );
            END;
        ");
    } catch (Exception e) {
        Console.WriteLine($"[Inventario Init OpcionesCatalogo Error]: {e.Message}");
    }

    // 7. Seed de Ubicaciones iniciales si está vacío
    try {
        if (!dbContext.Ubicaciones.Any()) {
            dbContext.Ubicaciones.AddRange(new[] {
                new Ubicacion { Nombre = "Emergencia", Descripcion = "Sala de Triaje y Emergencias", Sede = "Miraflores", Piso = "Piso 1", Activo = true },
                new Ubicacion { Nombre = "UCI Adultos", Descripcion = "Unidad de Cuidados Intensivos", Sede = "Miraflores", Piso = "Piso 2", Activo = true },
                new Ubicacion { Nombre = "Laboratorio", Descripcion = "Análisis clínicos", Sede = "San Isidro", Piso = "Piso 1", Activo = true },
                new Ubicacion { Nombre = "Quirófano A", Descripcion = "Centro Quirúrgico Principal", Sede = "San Isidro", Piso = "Piso 3", Activo = true },
                new Ubicacion { Nombre = "Imagenología", Descripcion = "Rayos X, RM y Tomografía", Sede = "Santiago de Surco", Piso = "Sótano 1", Activo = true },
                new Ubicacion { Nombre = "Pediatría", Descripcion = "Hospitalización Infantil", Sede = "Santiago de Surco", Piso = "Piso 2", Activo = true },
                new Ubicacion { Nombre = "Cardiología", Descripcion = "Pabellón de Cardiología", Sede = "Lima Centro", Piso = "Piso 4", Activo = true },
                new Ubicacion { Nombre = "Almacén Central", Descripcion = "Almacén de equipos de reserva", Sede = "Lima Centro", Piso = "Sótano 2", Activo = true }
            });
            dbContext.SaveChanges();
        }
    } catch (Exception e) {
        Console.WriteLine($"[Inventario Init Ubicaciones Seed Error]: {e.Message}");
    }
}
app.Run();

public class InvDb : DbContext {
    public InvDb(DbContextOptions<InvDb> options) : base(options) {}
    public DbSet<Ubicacion> Ubicaciones { get; set; }
    public DbSet<Activo> Activos { get; set; }
    public DbSet<Movimiento> Movimientos { get; set; }
    public DbSet<Marca> Marcas { get; set; }
    public DbSet<OpcionCatalogo> OpcionesCatalogo { get; set; }
    protected override void OnModelCreating(ModelBuilder modelBuilder) { modelBuilder.HasDefaultSchema("inventario"); }
}
public class Ubicacion { [Key] public Guid Id { get; set; } = Guid.NewGuid(); public string Nombre { get; set; } = ""; public string? Descripcion { get; set; } public bool Activo { get; set; } = true; public string Sede { get; set; } = "Sede Principal"; public string Piso { get; set; } = "Piso 1"; }
public class Marca { [Key] public Guid Id { get; set; } = Guid.NewGuid(); public string Nombre { get; set; } = ""; public string ModelosJson { get; set; } = "[]"; }
public class OpcionCatalogo {
    [Key] public Guid Id { get; set; } = Guid.NewGuid();
    public string Tipo { get; set; } = "";
    public string Valor { get; set; } = "";
    public string? Descripcion { get; set; }
    public bool Activo { get; set; } = true;
    public int Orden { get; set; } = 0;
    public string? Sede { get; set; }
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
}
public class Activo { 
    [Key] public Guid Id { get; set; } = Guid.NewGuid(); 
    public string Codigo { get; set; } = ""; public string Nombre { get; set; } = ""; public string Categoria { get; set; } = ""; 
    public string Marca { get; set; } = ""; public string Modelo { get; set; } = ""; public string Serie { get; set; } = ""; 
    public Guid UbicacionId { get; set; } public string Estado { get; set; } = ""; public string? FechaAdquisicion { get; set; } 
    public string? ProximoMantenimiento { get; set; } public string Criticidad { get; set; } = "Media"; 
    [Column("activo"), JsonPropertyName("activo")] public bool IsActivo { get; set; } = true; 
}
public class Movimiento { [Key] public Guid Id { get; set; } = Guid.NewGuid(); public Guid EquipoId { get; set; } public Guid? OrigenId { get; set; } public Guid DestinoId { get; set; } public string Fecha { get; set; } = ""; public Guid UsuarioId { get; set; } public string Motivo { get; set; } = ""; public string? Observaciones { get; set; } }

static class EventBus {
    public static void Publish(string queue, object message) {
        try {
            var factory = new ConnectionFactory() { HostName = "rabbitmq" };
            using var connection = factory.CreateConnection();
            using var channel = connection.CreateModel();
            channel.QueueDeclare(queue: queue, durable: false, exclusive: false, autoDelete: false, arguments: null);
            var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
            channel.BasicPublish(exchange: "", routingKey: queue, basicProperties: null, body: body);
        } catch (Exception e) {
            Console.WriteLine($"RabbitMQ Publish Error: {e.Message}");
        }
    }
}
