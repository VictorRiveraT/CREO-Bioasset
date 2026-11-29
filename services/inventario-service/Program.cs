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
builder.Services.AddDbContext<InvDb>(o => o.UseSqlServer(
    builder.Configuration.GetConnectionString("Default"),
    sqlOpts => sqlOpts.EnableRetryOnFailure(5, TimeSpan.FromSeconds(10), null)
));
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

static List<string> GetUserAllowedSedes(HttpContext ctx) {
    var list = new List<string>();
    var sede = ctx.User.FindFirst("sede")?.Value;
    if (!string.IsNullOrEmpty(sede)) {
        var sl = sede.Trim().ToLower();
        list.Add(sl);
        if (sl == "surco") list.Add("santiago de surco");
        if (sl == "santiago de surco") list.Add("surco");
    }
    var sedeTemporal = ctx.User.FindFirst("sedeTemporal")?.Value;
    if (!string.IsNullOrEmpty(sedeTemporal) && sedeTemporal != "[]" && sedeTemporal != "Ninguna") {
        var today = DateTime.UtcNow.AddHours(-5).Date;
        try {
            var temp = System.Text.Json.JsonSerializer.Deserialize<List<string>>(sedeTemporal);
            if (temp != null) {
                foreach (var s in temp) {
                    var sl = s.Trim().ToLower();
                    list.Add(sl);
                    if (sl == "surco") list.Add("santiago de surco");
                    if (sl == "santiago de surco") list.Add("surco");
                }
            }
        } catch {}
        try {
            var temp = System.Text.Json.JsonSerializer.Deserialize<List<System.Text.Json.JsonElement>>(sedeTemporal);
            foreach(var t in temp ?? new List<System.Text.Json.JsonElement>()) {
                if (t.TryGetProperty("sede", out var s) && s.GetString() != null) {
                    bool expired = false;
                    if (t.TryGetProperty("hasta", out var h) && h.GetString() != null) {
                        if (DateTime.TryParse(h.GetString(), out var dH) && dH.Date < today) {
                            expired = true;
                        }
                    }
                    if (!expired) {
                        var sl = s.GetString()!.Trim().ToLower();
                        list.Add(sl);
                        if (sl == "surco") list.Add("santiago de surco");
                        if (sl == "santiago de surco") list.Add("surco");
                    }
                }
            }
        } catch {}
    }
    return list.Distinct().ToList();
}

static bool IsUserGlobal(HttpContext ctx) {
    var sede = ctx.User.FindFirst("sede")?.Value;
    var rol = ctx.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
    var rolNorm = (rol ?? "").Trim().ToLower();
    return (rolNorm == "admin" || rolNorm == "administrador") && (string.IsNullOrEmpty(sede) || sede.Trim().ToLower() == "todas" || sede.ToLower().Contains("todas"));
}

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapGet("/ubicaciones", [Authorize] async (InvDb db, HttpContext ctx) => {
    var list = await db.Ubicaciones.ToListAsync();
    if (!IsUserGlobal(ctx)) {
        var sedesPermitidas = GetUserAllowedSedes(ctx);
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
app.MapGet("/opciones", [Authorize] async (InvDb db, HttpContext ctx, string? tipo, string? sede) => {
    var userSede = ctx.User.FindFirst("sede")?.Value;
    var isGlobal = string.IsNullOrEmpty(userSede) || userSede.Trim().ToLower() == "todas" || userSede.ToLower().Contains("todas");
    
    var sedesPermitidas = new List<string>();
    if (!string.IsNullOrEmpty(userSede)) {
        var sl = userSede.Trim().ToLower();
        sedesPermitidas.Add(sl);
        if (sl == "surco") sedesPermitidas.Add("santiago de surco");
        if (sl == "santiago de surco") sedesPermitidas.Add("surco");
    }
    var sedeTemporal = ctx.User.FindFirst("sedeTemporal")?.Value;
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

    var q = db.OpcionesCatalogo.AsQueryable();
    if (!string.IsNullOrEmpty(tipo)) {
        q = q.Where(o => o.Tipo == tipo.ToLower());
    }
    if (!string.IsNullOrEmpty(sede) && sede != "todas") {
        q = q.Where(o => o.Sede == null || o.Sede == "" || o.Sede == "Todas" || o.Sede == sede);
    }
    if (!isGlobal) {
        q = q.Where(o => o.Sede == null || o.Sede == "" || o.Sede == "Todas" || sedesPermitidas.Contains(o.Sede.ToLower()));
    }

    var list = await q.OrderBy(o => o.Tipo).ThenBy(o => o.Orden).ThenBy(o => o.Valor).ToListAsync();
    return Results.Ok(new { opciones = list });
});

app.MapPost("/opciones", [Authorize(Roles = "admin,biomedico")] async (OpcionCatalogo dto, InvDb db, HttpContext ctx) => {
    if (string.IsNullOrWhiteSpace(dto.Tipo) || string.IsNullOrWhiteSpace(dto.Valor)) {
        return Results.BadRequest(new { error = "El tipo y el valor son obligatorios." });
    }
    dto.Tipo = dto.Tipo.Trim().ToLowerInvariant();
    dto.Valor = dto.Valor.Trim();

    var userSede = ctx.User.FindFirst("sede")?.Value;
    var isGlobal = string.IsNullOrEmpty(userSede) || userSede.Trim().ToLower() == "todas" || userSede.ToLower().Contains("todas");
    var sedesPermitidas = new List<string>();
    if (!string.IsNullOrEmpty(userSede)) {
        var sl = userSede.Trim().ToLower();
        sedesPermitidas.Add(sl);
        if (sl == "surco") sedesPermitidas.Add("santiago de surco");
        if (sl == "santiago de surco") sedesPermitidas.Add("surco");
    }
    var sedeTemporal = ctx.User.FindFirst("sedeTemporal")?.Value;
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

    if (!isGlobal) {
        if (string.IsNullOrEmpty(dto.Sede) || dto.Sede == "Todas") {
            dto.Sede = userSede;
        } else if (!sedesPermitidas.Contains(dto.Sede.Trim().ToLower())) {
            return Results.Forbid();
        }
    } else {
        if (string.IsNullOrEmpty(dto.Sede)) dto.Sede = "Todas";
    }

    var exists = await db.OpcionesCatalogo.AnyAsync(o => 
        o.Tipo == dto.Tipo && 
        o.Valor.ToLower() == dto.Valor.ToLower() && 
        ((o.Sede ?? "Todas").ToLower() == (dto.Sede ?? "Todas").ToLower() || (o.Sede ?? "Todas").ToLower() == "todas" || (dto.Sede ?? "Todas").ToLower() == "todas"));
    if (exists) {
        return Results.BadRequest(new { error = $"Ya existe una opción con el valor '{dto.Valor}' para este catálogo en el ámbito institucional seleccionado." });
    }

    if (dto.Id == Guid.Empty) dto.Id = Guid.NewGuid();
    db.OpcionesCatalogo.Add(dto);
    await db.SaveChangesAsync();
    return Results.Created($"/opciones/{dto.Id}", dto);
});

app.MapPut("/opciones/{id}", [Authorize(Roles = "admin,biomedico")] async (Guid id, OpcionCatalogo dto, InvDb db, HttpContext ctx) => {
    var op = await db.OpcionesCatalogo.FindAsync(id);
    if (op == null) return Results.NotFound(new { error = "Opción no encontrada." });

    var userSede = ctx.User.FindFirst("sede")?.Value;
    var isGlobal = string.IsNullOrEmpty(userSede) || userSede.Trim().ToLower() == "todas" || userSede.ToLower().Contains("todas");
    if (!isGlobal) {
        var sedesPermitidas = new List<string>();
        if (!string.IsNullOrEmpty(userSede)) {
            var sl = userSede.Trim().ToLower();
            sedesPermitidas.Add(sl);
            if (sl == "surco") sedesPermitidas.Add("santiago de surco");
            if (sl == "santiago de surco") sedesPermitidas.Add("surco");
        }
        var sedeTemporal = ctx.User.FindFirst("sedeTemporal")?.Value;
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

        // Si la opción actual es global ("Todas"), los administradores de sede única no pueden alterarla
        if (string.IsNullOrEmpty(op.Sede) || op.Sede == "Todas" || !sedesPermitidas.Contains(op.Sede.Trim().ToLower())) {
            return Results.Forbid();
        }
        if (!string.IsNullOrEmpty(dto.Sede) && (dto.Sede == "Todas" || !sedesPermitidas.Contains(dto.Sede.Trim().ToLower()))) {
            return Results.Forbid();
        }
    }

    if (!string.IsNullOrWhiteSpace(dto.Valor)) op.Valor = dto.Valor.Trim();
    if (dto.Descripcion != null) op.Descripcion = dto.Descripcion.Trim();
    op.Activo = dto.Activo;
    op.Orden = dto.Orden;
    if (dto.Sede != null) op.Sede = dto.Sede;

    await db.SaveChangesAsync();
    return Results.Ok(op);
});

app.MapDelete("/opciones/{id}", [Authorize(Roles = "admin,biomedico")] async (Guid id, InvDb db, HttpContext ctx) => {
    var op = await db.OpcionesCatalogo.FindAsync(id);
    if (op == null) return Results.NotFound(new { error = "Opción no encontrada." });

    var userSede = ctx.User.FindFirst("sede")?.Value;
    var isGlobal = string.IsNullOrEmpty(userSede) || userSede.Trim().ToLower() == "todas" || userSede.ToLower().Contains("todas");
    if (!isGlobal) {
        var sedesPermitidas = new List<string>();
        if (!string.IsNullOrEmpty(userSede)) {
            var sl = userSede.Trim().ToLower();
            sedesPermitidas.Add(sl);
            if (sl == "surco") sedesPermitidas.Add("santiago de surco");
            if (sl == "santiago de surco") sedesPermitidas.Add("surco");
        }
        var sedeTemporal = ctx.User.FindFirst("sedeTemporal")?.Value;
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

        if (string.IsNullOrEmpty(op.Sede) || op.Sede == "Todas" || !sedesPermitidas.Contains(op.Sede.Trim().ToLower())) {
            return Results.Forbid();
        }
    }

    if (op.Tipo == "categoria_equipo") {
        var used = await db.Activos.AnyAsync(a => a.Categoria.ToLower() == op.Valor.ToLower());
        if (used) return Results.BadRequest(new { error = "No se puede eliminar la categoría porque hay equipos asociados a ella. Puede desactivarla en su lugar." });
    } else if (op.Tipo == "clase_activo") {
        var used = await db.Activos.AnyAsync(a => a.ClaseActivo != null && a.ClaseActivo.ToLower() == op.Valor.ToLower());
        if (used) return Results.BadRequest(new { error = "No se puede eliminar la clase de activo (UPSS) porque hay equipos asociados a ella. Puede desactivarla en su lugar." });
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

app.MapGet("/activos", [Authorize] async (InvDb db, HttpContext ctx, string? ubicacion, string? estado, int page = 1, int limit = 1000) => {
    var q = db.Activos.AsQueryable();
    if (!IsUserGlobal(ctx)) {
        var allowedSedes = GetUserAllowedSedes(ctx);
        var allowedUbicaciones = await db.Ubicaciones
            .Where(u => u.Sede != null && allowedSedes.Contains(u.Sede.Trim().ToLower()))
            .Select(u => u.Id)
            .ToListAsync();
        q = q.Where(a => allowedUbicaciones.Contains(a.UbicacionId));
    }
    if(!string.IsNullOrEmpty(ubicacion) && ubicacion != "todas") q = q.Where(a => a.UbicacionId.ToString() == ubicacion);
    if(!string.IsNullOrEmpty(estado) && estado != "todos") q = q.Where(a => a.Estado == estado);
    var total = await q.CountAsync();
    var items = await q.Skip((page - 1) * limit).Take(limit).ToListAsync();
    return Results.Ok(new { activos = items, total, page, limit });
});

app.MapGet("/activos/{id}", [Authorize] async (string id, InvDb db, HttpContext ctx) => {
    Activo? a = null;
    if (Guid.TryParse(id, out var guidId)) {
        a = await db.Activos.FindAsync(guidId);
    }
    if (a == null) {
        a = await db.Activos.FirstOrDefaultAsync(x => x.Codigo == id || x.Serie == id);
    }
    if (a == null) return Results.NotFound();
    if (!IsUserGlobal(ctx)) {
        var u = await db.Ubicaciones.FindAsync(a.UbicacionId);
        if (u != null) {
            var allowedSedes = GetUserAllowedSedes(ctx);
            if (!allowedSedes.Contains((u.Sede ?? "").Trim().ToLower())) return Results.Forbid();
        }
    }
    return Results.Ok(new { activo = a });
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
            a.ClaseActivo,
            UbicacionNombre = ubicacionNombre,
            a.Estado,
            a.Criticidad
        }
    });
});

app.MapPut("/activos/{id}", [Authorize(Roles = "admin,inventario,biomedico")] async (Guid id, Activo dto, InvDb db, HttpContext ctx) => {
    var a = await db.Activos.FindAsync(id);
    if (a == null) return Results.NotFound(new { error = "Activo no encontrado." });
    if (!IsUserGlobal(ctx)) {
        var allowedSedes = GetUserAllowedSedes(ctx);
        var oldU = await db.Ubicaciones.FindAsync(a.UbicacionId);
        var newU = await db.Ubicaciones.FindAsync(dto.UbicacionId);
        if ((oldU != null && !allowedSedes.Contains((oldU.Sede ?? "").Trim().ToLower())) || 
            (newU != null && !allowedSedes.Contains((newU.Sede ?? "").Trim().ToLower()))) {
            return Results.Forbid();
        }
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
    if (dto.ClaseActivo != null) a.ClaseActivo = dto.ClaseActivo.Trim();
    await db.SaveChangesAsync(); 
    EventBus.Publish("activos_q", new { Action = "Updated", Data = a });
    return Results.Ok(new { activo = a });
});

app.MapPost("/activos", [Authorize(Roles = "admin,inventario,biomedico")] async (Activo dto, InvDb db, HttpContext ctx) => {
    if (!IsUserGlobal(ctx)) {
        var allowedSedes = GetUserAllowedSedes(ctx);
        var u = await db.Ubicaciones.FindAsync(dto.UbicacionId);
        if (u == null || !allowedSedes.Contains((u.Sede ?? "").Trim().ToLower())) return Results.Forbid();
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

app.MapPost("/activos/bulk", [Authorize(Roles = "admin,inventario,biomedico")] async (BulkActivosDto dto, InvDb db, HttpContext ctx) => {
    if (dto?.items == null || dto.items.Count == 0) {
        return Results.BadRequest(new { error = "No se recibieron equipos para registrar." });
    }

    if (dto.items.Count > 500) {
        return Results.BadRequest(new { error = "El límite máximo de carga masiva por archivo es de 500 equipos." });
    }

    bool isGlobal = IsUserGlobal(ctx);
    var allowedSedes = GetUserAllowedSedes(ctx);

    var allUbicaciones = await db.Ubicaciones.ToListAsync();
    var existingCodigos = await db.Activos.Select(a => a.Codigo.Trim().ToLower()).ToListAsync();
    var existingSeries = await db.Activos.Where(a => !string.IsNullOrEmpty(a.Serie)).Select(a => a.Serie.Trim().ToLower()).ToListAsync();

    var existingCodigoSet = new HashSet<string>(existingCodigos);
    var existingSerieSet = new HashSet<string>(existingSeries);

    var batchCodigoSet = new HashSet<string>();
    var batchSerieSet = new HashSet<string>();

    var activosToInsert = new List<Activo>();
    var movimientosToInsert = new List<Movimiento>();

    var userIdStr = ctx.User.FindFirst("id")?.Value ?? ctx.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
    Guid usuarioId = Guid.Empty;
    if (!string.IsNullOrEmpty(userIdStr)) Guid.TryParse(userIdStr, out usuarioId);

    var errors = new List<string>();

    for (int i = 0; i < dto.items.Count; i++) {
        var item = dto.items[i];
        int rowNum = i + 1;
        var cleanCodigo = (item.codigo ?? "").Trim();
        var cleanNombre = (item.nombre ?? "").Trim();
        var cleanSerie = (item.serie ?? "").Trim();

        if (string.IsNullOrEmpty(cleanCodigo)) {
            errors.Add($"Fila #{rowNum}: El código patrimonial es obligatorio.");
            continue;
        }

        if (string.IsNullOrEmpty(cleanNombre)) {
            errors.Add($"Fila #{rowNum} ({cleanCodigo}): El nombre del equipo es obligatorio.");
            continue;
        }

        var lowerCodigo = cleanCodigo.ToLowerInvariant();
        if (batchCodigoSet.Contains(lowerCodigo)) {
            errors.Add($"Fila #{rowNum}: El código patrimonial '{cleanCodigo}' está duplicado dentro del mismo lote.");
            continue;
        }
        if (existingCodigoSet.Contains(lowerCodigo)) {
            errors.Add($"Fila #{rowNum}: Ya existe un equipo registrado con el código patrimonial '{cleanCodigo}'.");
            continue;
        }
        batchCodigoSet.Add(lowerCodigo);

        if (!string.IsNullOrEmpty(cleanSerie)) {
            var lowerSerie = cleanSerie.ToLowerInvariant();
            if (batchSerieSet.Contains(lowerSerie)) {
                errors.Add($"Fila #{rowNum}: El número de serie '{cleanSerie}' está duplicado dentro del mismo lote.");
                continue;
            }
            if (existingSerieSet.Contains(lowerSerie)) {
                errors.Add($"Fila #{rowNum}: Ya existe un equipo registrado con el número de serie '{cleanSerie}'.");
                continue;
            }
            batchSerieSet.Add(lowerSerie);
        }

        Ubicacion? ubicacion = null;
        if (item.ubicacionId.HasValue && item.ubicacionId.Value != Guid.Empty) {
            ubicacion = allUbicaciones.FirstOrDefault(u => u.Id == item.ubicacionId.Value);
        }

        if (ubicacion == null && !string.IsNullOrWhiteSpace(item.ubicacionNombre)) {
            var cleanUbiNombre = item.ubicacionNombre.Trim().ToLowerInvariant();
            var cleanSede = (item.sede ?? "").Trim().ToLowerInvariant();
            if (!string.IsNullOrEmpty(cleanSede)) {
                ubicacion = allUbicaciones.FirstOrDefault(u => 
                    u.Nombre.Trim().ToLowerInvariant() == cleanUbiNombre && 
                    u.Sede.Trim().ToLowerInvariant() == cleanSede
                );
            }
            if (ubicacion == null) {
                ubicacion = allUbicaciones.FirstOrDefault(u => u.Nombre.Trim().ToLowerInvariant() == cleanUbiNombre);
            }
        }

        if (ubicacion == null && !string.IsNullOrWhiteSpace(item.sede)) {
            var cleanSede = item.sede.Trim().ToLowerInvariant();
            ubicacion = allUbicaciones.FirstOrDefault(u => u.Sede.Trim().ToLowerInvariant() == cleanSede && u.Activo);
        }

        if (ubicacion == null) {
            ubicacion = allUbicaciones.FirstOrDefault(u => u.Activo) ?? allUbicaciones.FirstOrDefault();
        }

        if (ubicacion == null) {
            errors.Add($"Fila #{rowNum} ({cleanCodigo}): No se encontró una ubicación válida para asignar al equipo.");
            continue;
        }

        if (!isGlobal) {
            var ubiSedeNorm = (ubicacion.Sede ?? "").Trim().ToLowerInvariant();
            if (!allowedSedes.Contains(ubiSedeNorm)) {
                errors.Add($"Fila #{rowNum} ({cleanCodigo}): No tienes permisos para registrar equipos en la sede '{ubicacion.Sede}'.");
                continue;
            }
        }

        var newActivo = new Activo {
            Id = Guid.NewGuid(),
            Codigo = cleanCodigo,
            Nombre = cleanNombre,
            Categoria = string.IsNullOrWhiteSpace(item.categoria) ? "General" : item.categoria.Trim(),
            Marca = item.marca?.Trim() ?? "",
            Modelo = item.modelo?.Trim() ?? "",
            Serie = cleanSerie,
            UbicacionId = ubicacion.Id,
            Estado = string.IsNullOrWhiteSpace(item.estado) ? "Operativo" : item.estado.Trim(),
            Criticidad = string.IsNullOrWhiteSpace(item.criticidad) ? "Media" : item.criticidad.Trim(),
            ClaseActivo = string.IsNullOrWhiteSpace(item.claseActivo) ? "Equipo Biomédico" : item.claseActivo.Trim(),
            FechaAdquisicion = string.IsNullOrWhiteSpace(item.fechaAdquisicion) ? DateTime.UtcNow.ToString("yyyy-MM-dd") : item.fechaAdquisicion.Trim(),
            ProximoMantenimiento = string.IsNullOrWhiteSpace(item.proximoMantenimiento) ? DateTime.UtcNow.AddMonths(6).ToString("yyyy-MM-dd") : item.proximoMantenimiento.Trim(),
            IsActivo = true
        };

        activosToInsert.Add(newActivo);

        movimientosToInsert.Add(new Movimiento {
            Id = Guid.NewGuid(),
            EquipoId = newActivo.Id,
            OrigenId = null,
            DestinoId = newActivo.UbicacionId,
            Fecha = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"),
            UsuarioId = usuarioId,
            Motivo = "Alta inicial",
            Observaciones = "Carga masiva Excel"
        });
    }

    if (errors.Count > 0) {
        return Results.BadRequest(new { 
            error = "Se encontraron errores lógicos en el lote de equipos.", 
            details = errors,
            failedCount = errors.Count,
            validCount = activosToInsert.Count
        });
    }

    if (activosToInsert.Count == 0) {
        return Results.BadRequest(new { error = "No se encontraron equipos válidos para registrar." });
    }

    db.Activos.AddRange(activosToInsert);
    db.Movimientos.AddRange(movimientosToInsert);
    await db.SaveChangesAsync();

    foreach (var a in activosToInsert) {
        EventBus.Publish("activos_q", new { Action = "Created", Data = a });
    }

    return Results.Ok(new { 
        count = activosToInsert.Count, 
        message = $"Se registraron {activosToInsert.Count} equipos exitosamente.",
        items = activosToInsert 
    });
});

app.MapMethods("/activos/{id}", new[]{"PATCH"}, [Authorize(Roles = "admin,inventario,biomedico,asistencial,tecnico")] async (Guid id, System.Text.Json.Nodes.JsonObject patch, InvDb db, HttpContext ctx) => {
    var a = await db.Activos.FindAsync(id);
    if(a==null) return Results.NotFound();

    var rol = ctx.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value?.ToLower() ?? "";
    bool isStaffOnly = (rol == "asistencial" || rol == "tecnico");

    if (!IsUserGlobal(ctx)) {
        var allowedSedes = GetUserAllowedSedes(ctx);
        var u = await db.Ubicaciones.FindAsync(a.UbicacionId);
        if (u != null && !allowedSedes.Contains((u.Sede ?? "").Trim().ToLower())) return Results.Forbid();
    }

    if (isStaffOnly) {
        if (patch.TryGetPropertyValue("estado", out var est) && est != null) {
            a.Estado = est.ToString();
            await db.SaveChangesAsync();
            EventBus.Publish("activos_q", new { Action = "Updated", Data = a });
            return Results.Ok(new { activo = a });
        }
        return Results.Forbid();
    }
    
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
    if (patch.TryGetPropertyValue("estado", out var estVal) && estVal != null) a.Estado = estVal.ToString();
    if (patch.TryGetPropertyValue("ubicacionId", out var ubi) && ubi != null) {
        if (Guid.TryParse(ubi.ToString(), out var guid)) {
            if (!IsUserGlobal(ctx)) {
                var newU = await db.Ubicaciones.FindAsync(guid);
                var allowedSedes = GetUserAllowedSedes(ctx);
                if (newU == null || !allowedSedes.Contains((newU.Sede ?? "").Trim().ToLower())) return Results.Forbid();
            }
            a.UbicacionId = guid;
        }
    }
    if (patch.TryGetPropertyValue("fechaAdquisicion", out var fa) && fa != null) a.FechaAdquisicion = fa.ToString();
    if (patch.TryGetPropertyValue("proximoMantenimiento", out var pm) && pm != null) a.ProximoMantenimiento = pm.ToString();
    if (patch.TryGetPropertyValue("criticidad", out var crit) && crit != null) a.Criticidad = crit.ToString();
    if (patch.TryGetPropertyValue("claseActivo", out var claseAct) && claseAct != null) a.ClaseActivo = claseAct.ToString().Trim();

    await db.SaveChangesAsync();
    EventBus.Publish("activos_q", new { Action = "Updated", Data = a });
    return Results.Ok(new { activo = a });
});

app.MapGet("/movimientos", [Authorize] async (InvDb db, HttpContext ctx, int page = 1, int limit = 1000) => {
    var q = db.Movimientos.AsQueryable();
    if (!IsUserGlobal(ctx)) {
        var allowedSedes = GetUserAllowedSedes(ctx);
        var allowedUbicaciones = await db.Ubicaciones
            .Where(u => u.Sede != null && allowedSedes.Contains(u.Sede.Trim().ToLower()))
            .Select(u => u.Id)
            .ToListAsync();
        var allowedActivos = await db.Activos.Where(a => allowedUbicaciones.Contains(a.UbicacionId)).Select(a => a.Id).ToListAsync();
        q = q.Where(m => allowedActivos.Contains(m.EquipoId));
    }
    var total = await q.CountAsync();
    var items = await q.OrderByDescending(m => m.Fecha).Skip((page - 1) * limit).Take(limit).ToListAsync();
    return Results.Ok(new { movimientos = items, total, page, limit });
});

app.MapPost("/movimientos", [Authorize(Roles = "admin,inventario,biomedico")] async (Movimiento dto, InvDb db, HttpContext ctx) => {
    var activo = await db.Activos.FindAsync(dto.EquipoId);
    if (activo == null) return Results.NotFound(new { error = "Equipo no encontrado." });

    var destino = await db.Ubicaciones.FindAsync(dto.DestinoId);
    if (destino == null) return Results.BadRequest(new { error = "La ubicación de destino especificada no existe." });

    if (!IsUserGlobal(ctx)) {
        var allowedSedes = GetUserAllowedSedes(ctx);
        var origen = await db.Ubicaciones.FindAsync(activo.UbicacionId);
        if ((origen != null && !allowedSedes.Contains((origen.Sede ?? "").Trim().ToLower())) ||
            !allowedSedes.Contains((destino.Sede ?? "").Trim().ToLower())) {
            return Results.Forbid();
        }
    }

    dto.Id = Guid.NewGuid();
    dto.OrigenId = activo.UbicacionId;
    if (string.IsNullOrEmpty(dto.Fecha)) dto.Fecha = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss");

    var userIdStr = ctx.User.FindFirst("id")?.Value;
    if (Guid.TryParse(userIdStr, out var uGuid)) dto.UsuarioId = uGuid;

    db.Movimientos.Add(dto);
    activo.UbicacionId = dto.DestinoId;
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
                    [ClaseActivo] NVARCHAR(150) NULL,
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
                IF COL_LENGTH('[inventario].[Activos]', 'ClaseActivo') IS NULL
                    ALTER TABLE [inventario].[Activos] ADD [ClaseActivo] NVARCHAR(150) NULL;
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

    // 6. Tabla OpcionesCatalogo y Seed de UPSS (Clase de Activo)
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

        if (!dbContext.OpcionesCatalogo.Any(o => o.Tipo == "clase_activo")) {
            dbContext.OpcionesCatalogo.AddRange(new[] {
                new OpcionCatalogo { Tipo = "clase_activo", Valor = "Equipo Biomédico", Descripcion = "[BM] Equipos médicos y electromédicos de uso clínico y asistencial", Sede = "Todas", Orden = 1, Activo = true },
                new OpcionCatalogo { Tipo = "clase_activo", Valor = "Equipo Tecnológico / TI", Descripcion = "[TI] Equipos de cómputo, servidores, redes y tecnología hospitalaria", Sede = "Todas", Orden = 2, Activo = true },
                new OpcionCatalogo { Tipo = "clase_activo", Valor = "Mobiliario", Descripcion = "[MO] Camas clínicas, camillas, vitrinas y mobiliario hospitalario", Sede = "Todas", Orden = 3, Activo = true },
                new OpcionCatalogo { Tipo = "clase_activo", Valor = "Instrumental", Descripcion = "[IN] Cajas quirúrgicas, instrumental quirúrgico y accesorios médicos esterilizables", Sede = "Todas", Orden = 4, Activo = true }
            });
            dbContext.SaveChanges();
        }

        if (!dbContext.OpcionesCatalogo.Any(o => o.Tipo == "categoria")) {
            dbContext.OpcionesCatalogo.AddRange(new[] {
                new OpcionCatalogo { Tipo = "categoria", Valor = "Diagnóstico por imagen", Descripcion = "Rayos X, ecografía, resonancia y tomografía", Sede = "Todas", Orden = 1, Activo = true },
                new OpcionCatalogo { Tipo = "categoria", Valor = "Monitoreo", Descripcion = "Monitores multiparámetro, signos vitales y fetales", Sede = "Todas", Orden = 2, Activo = true },
                new OpcionCatalogo { Tipo = "categoria", Valor = "Soporte vital", Descripcion = "Ventiladores, desfibriladores y anestesia", Sede = "Todas", Orden = 3, Activo = true },
                new OpcionCatalogo { Tipo = "categoria", Valor = "Terapia", Descripcion = "Bombas de infusión, electrobisturí y fototerapia", Sede = "Todas", Orden = 4, Activo = true },
                new OpcionCatalogo { Tipo = "categoria", Valor = "Laboratorio", Descripcion = "Analizadores clínicos, centrífugas y microscopios", Sede = "Todas", Orden = 5, Activo = true },
                new OpcionCatalogo { Tipo = "categoria", Valor = "Odontología", Descripcion = "Sillones dentales, compresoras y piezas de mano", Sede = "Todas", Orden = 6, Activo = true },
                new OpcionCatalogo { Tipo = "categoria", Valor = "Rehabilitación", Descripcion = "Equipos de terapia física y estimulación", Sede = "Todas", Orden = 7, Activo = true },
                new OpcionCatalogo { Tipo = "categoria", Valor = "Tecnológico / TI", Descripcion = "Servidores, estaciones de trabajo y switches", Sede = "Todas", Orden = 8, Activo = true }
            });
            dbContext.SaveChanges();
        }

        if (!dbContext.OpcionesCatalogo.Any(o => o.Tipo == "estado_equipo")) {
            dbContext.OpcionesCatalogo.AddRange(new[] {
                new OpcionCatalogo { Tipo = "estado_equipo", Valor = "Operativo", Descripcion = "Equipo en funcionamiento normal y apto para uso clínico", Sede = "Todas", Orden = 1, Activo = true },
                new OpcionCatalogo { Tipo = "estado_equipo", Valor = "En mantenimiento", Descripcion = "Equipo en intervención técnica o ronda preventiva", Sede = "Todas", Orden = 2, Activo = true },
                new OpcionCatalogo { Tipo = "estado_equipo", Valor = "Fuera de servicio", Descripcion = "Equipo con falla crítica retirado de atención", Sede = "Todas", Orden = 3, Activo = true },
                new OpcionCatalogo { Tipo = "estado_equipo", Valor = "De baja", Descripcion = "Equipo desincorporado del parque biomédico", Sede = "Todas", Orden = 4, Activo = true }
            });
            dbContext.SaveChanges();
        }

        if (!dbContext.OpcionesCatalogo.Any(o => o.Tipo == "motivo_traslado")) {
            dbContext.OpcionesCatalogo.AddRange(new[] {
                new OpcionCatalogo { Tipo = "motivo_traslado", Valor = "Mantenimiento preventivo", Descripcion = "Traslado a taller para calibración o ronda", Sede = "Todas", Orden = 1, Activo = true },
                new OpcionCatalogo { Tipo = "motivo_traslado", Valor = "Mantenimiento correctivo", Descripcion = "Traslado por avería o reemplazo de componentes", Sede = "Todas", Orden = 2, Activo = true },
                new OpcionCatalogo { Tipo = "motivo_traslado", Valor = "Calibración", Descripcion = "Envío a metrología o calibración certificada", Sede = "Todas", Orden = 3, Activo = true },
                new OpcionCatalogo { Tipo = "motivo_traslado", Valor = "Préstamo inter-áreas", Descripcion = "Cesión temporal a otro servicio clínico", Sede = "Todas", Orden = 4, Activo = true },
                new OpcionCatalogo { Tipo = "motivo_traslado", Valor = "Reubicación permanente", Descripcion = "Cambio definitivo de área o servicio", Sede = "Todas", Orden = 5, Activo = true },
                new OpcionCatalogo { Tipo = "motivo_traslado", Valor = "Baja temporal", Descripcion = "Almacenamiento temporal por desuso", Sede = "Todas", Orden = 6, Activo = true },
                new OpcionCatalogo { Tipo = "motivo_traslado", Valor = "Actualización tecnológica", Descripcion = "Mejora de hardware o software", Sede = "Todas", Orden = 7, Activo = true },
                new OpcionCatalogo { Tipo = "motivo_traslado", Valor = "Evaluación técnica", Descripcion = "Inspección de seguridad eléctrica o peritaje", Sede = "Todas", Orden = 8, Activo = true }
            });
            dbContext.SaveChanges();
        }

        if (!dbContext.OpcionesCatalogo.Any(o => o.Tipo == "tipo_mantenimiento")) {
            dbContext.OpcionesCatalogo.AddRange(new[] {
                new OpcionCatalogo { Tipo = "tipo_mantenimiento", Valor = "Preventivo", Descripcion = "Mantenimiento programado periódico y limpieza", Sede = "Todas", Orden = 1, Activo = true },
                new OpcionCatalogo { Tipo = "tipo_mantenimiento", Valor = "Correctivo", Descripcion = "Reparación ante falla o avería imprevista", Sede = "Todas", Orden = 2, Activo = true },
                new OpcionCatalogo { Tipo = "tipo_mantenimiento", Valor = "Calibración", Descripcion = "Ajuste metrológico según patrones trazables", Sede = "Todas", Orden = 3, Activo = true },
                new OpcionCatalogo { Tipo = "tipo_mantenimiento", Valor = "Predictivo", Descripcion = "Análisis de tendencias y desgaste de componentes", Sede = "Todas", Orden = 4, Activo = true },
                new OpcionCatalogo { Tipo = "tipo_mantenimiento", Valor = "Instalación / Puesta en marcha", Descripcion = "Comisionamiento inicial de equipo nuevo", Sede = "Todas", Orden = 5, Activo = true }
            });
            dbContext.SaveChanges();
        }

        if (!dbContext.OpcionesCatalogo.Any(o => o.Tipo == "resultado_mantenimiento")) {
            dbContext.OpcionesCatalogo.AddRange(new[] {
                new OpcionCatalogo { Tipo = "resultado_mantenimiento", Valor = "Completado / Operativo", Descripcion = "Equipo verificado y entregado conforme", Sede = "Todas", Orden = 1, Activo = true },
                new OpcionCatalogo { Tipo = "resultado_mantenimiento", Valor = "Pendiente de repuestos", Descripcion = "En espera de repuestos o insumos críticos", Sede = "Todas", Orden = 2, Activo = true },
                new OpcionCatalogo { Tipo = "resultado_mantenimiento", Valor = "Requiere evaluación adicional", Descripcion = "Derivado a soporte técnico especializado", Sede = "Todas", Orden = 3, Activo = true },
                new OpcionCatalogo { Tipo = "resultado_mantenimiento", Valor = "No superó pruebas / Fuera de servicio", Descripcion = "Rechazado en control de calidad técnica", Sede = "Todas", Orden = 4, Activo = true }
            });
            dbContext.SaveChanges();
        }

        if (!dbContext.OpcionesCatalogo.Any(o => o.Tipo == "falla_frecuente")) {
            dbContext.OpcionesCatalogo.AddRange(new[] {
                new OpcionCatalogo { Tipo = "falla_frecuente", Valor = "Falla de encendido / No inicia", Descripcion = "{\"categoria\":\"Todas\",\"marca\":\"Todas\",\"modelo\":\"Todos\",\"detalle\":\"Problema en cable poder o circuito fuente\"}", Sede = "Todas", Orden = 1, Activo = true },
                new OpcionCatalogo { Tipo = "falla_frecuente", Valor = "Falla en sensor SpO2 / Cables ECG", Descripcion = "{\"categoria\":\"Monitoreo\",\"marca\":\"Todas\",\"modelo\":\"Todos\",\"detalle\":\"Sensor desconectado o cable roto\"}", Sede = "Todas", Orden = 2, Activo = true },
                new OpcionCatalogo { Tipo = "falla_frecuente", Valor = "Fuga de aire / presión en manguera NIBP", Descripcion = "{\"categoria\":\"Monitoreo\",\"marca\":\"Todas\",\"modelo\":\"Todos\",\"detalle\":\"Manguito o conector rápido agrietado\"}", Sede = "Todas", Orden = 3, Activo = true },
                new OpcionCatalogo { Tipo = "falla_frecuente", Valor = "Error de calibración en celda de O2", Descripcion = "{\"categoria\":\"Soporte vital\",\"marca\":\"Todas\",\"modelo\":\"Todos\",\"detalle\":\"Celda de oxígeno agotada o desajustada\"}", Sede = "Todas", Orden = 4, Activo = true },
                new OpcionCatalogo { Tipo = "falla_frecuente", Valor = "Batería degradada / no retiene carga", Descripcion = "{\"categoria\":\"Soporte vital\",\"marca\":\"Todas\",\"modelo\":\"Todos\",\"detalle\":\"Batería de litio superó ciclos de vida\"}", Sede = "Todas", Orden = 5, Activo = true },
                new OpcionCatalogo { Tipo = "falla_frecuente", Valor = "Pantalla táctil o perilla no responde", Descripcion = "{\"categoria\":\"Monitoreo\",\"marca\":\"Todas\",\"modelo\":\"Todos\",\"detalle\":\"Encoder rotativo o digitalizador descalibrado\"}", Sede = "Todas", Orden = 6, Activo = true },
                new OpcionCatalogo { Tipo = "falla_frecuente", Valor = "Alarma persistente sin causa aparente", Descripcion = "{\"categoria\":\"Todas\",\"marca\":\"Todas\",\"modelo\":\"Todos\",\"detalle\":\"Sensor sucio o umbral desajustado\"}", Sede = "Todas", Orden = 7, Activo = true },
                new OpcionCatalogo { Tipo = "falla_frecuente", Valor = "Fallo de palas / descarga de desfibrilador", Descripcion = "{\"categoria\":\"Reanimación\",\"marca\":\"Todas\",\"modelo\":\"Todos\",\"detalle\":\"Error de sincronismo o impedancia alta\"}", Sede = "Todas", Orden = 8, Activo = true },
                new OpcionCatalogo { Tipo = "falla_frecuente", Valor = "Descalibración o lectura errónea en cartucho", Descripcion = "{\"categoria\":\"Laboratorio\",\"marca\":\"Todas\",\"modelo\":\"Todos\",\"detalle\":\"Error de temperatura o pines sucios\"}", Sede = "Todas", Orden = 9, Activo = true },
                new OpcionCatalogo { Tipo = "falla_frecuente", Valor = "Problema de conexión / red / impresión", Descripcion = "{\"categoria\":\"Tecnológico / TI\",\"marca\":\"Todas\",\"modelo\":\"Todos\",\"detalle\":\"Falla en tarjeta de red o puerto de comunicación\"}", Sede = "Todas", Orden = 10, Activo = true }
            });
            dbContext.SaveChanges();
        }

        // Normalizar activos existentes que no tengan asignada su Clase de Activo
        var unassignedActivos = dbContext.Activos.Where(a => string.IsNullOrEmpty(a.ClaseActivo)).ToList();
        if (unassignedActivos.Any()) {
            foreach (var a in unassignedActivos) {
                var cat = (a.Categoria ?? "").ToLower();
                var cod = (a.Codigo ?? "").ToUpper();

                if (cod.StartsWith("TI-") || cat.Contains("tecnológico") || cat.Contains("tecnologico") || cat.Contains("ti")) {
                    a.ClaseActivo = "Equipo Tecnológico / TI";
                } else if (cod.StartsWith("MO-") || cod.StartsWith("MB-") || cat.Contains("mobiliario")) {
                    a.ClaseActivo = "Mobiliario";
                } else if (cat.Contains("instrumental")) {
                    a.ClaseActivo = "Instrumental";
                } else {
                    a.ClaseActivo = "Equipo Biomédico";
                }
            }
            dbContext.SaveChanges();
        }
    } catch (Exception e) {
        Console.WriteLine($"[Inventario Init OpcionesCatalogo / UPSS Error]: {e.Message}");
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
    public string? ClaseActivo { get; set; }
    [Column("activo"), JsonPropertyName("activo")] public bool IsActivo { get; set; } = true; 
}
public class Movimiento { [Key] public Guid Id { get; set; } = Guid.NewGuid(); public Guid EquipoId { get; set; } public Guid? OrigenId { get; set; } public Guid DestinoId { get; set; } public string Fecha { get; set; } = ""; public Guid UsuarioId { get; set; } public string Motivo { get; set; } = ""; public string? Observaciones { get; set; } }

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

public record BulkActivoItem(
    string codigo,
    string nombre,
    string? categoria = null,
    string? marca = null,
    string? modelo = null,
    string? serie = null,
    Guid? ubicacionId = null,
    string? ubicacionNombre = null,
    string? sede = null,
    string? estado = null,
    string? criticidad = null,
    string? claseActivo = null,
    string? fechaAdquisicion = null,
    string? proximoMantenimiento = null
);

public record BulkActivosDto(
    List<BulkActivoItem> items
);
