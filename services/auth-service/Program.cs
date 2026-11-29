using System;


using System.Security.Cryptography;


using System.IdentityModel.Tokens.Jwt;


using System.Security.Claims;


using System.Text;


using Microsoft.AspNetCore.Builder;


using Microsoft.AspNetCore.Http;


using Microsoft.EntityFrameworkCore;


using Microsoft.Extensions.DependencyInjection;


using Microsoft.IdentityModel.Tokens;


using Microsoft.AspNetCore.Authentication.JwtBearer;


using Microsoft.AspNetCore.Authorization;


using System.ComponentModel.DataAnnotations.Schema;


using System.ComponentModel.DataAnnotations;


using System.Linq;





var builder = WebApplication.CreateBuilder(args);

var configuredSecret = Environment.GetEnvironmentVariable("JWT_SECRET");
if (!string.IsNullOrEmpty(configuredSecret)) {
    builder.Configuration["Jwt:Secret"] = configuredSecret;
}


builder.Services.AddDbContext<AuthDb>(o => o.UseSqlServer(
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

static bool IsSuperAdmin(HttpContext ctx) {
    var rol = (ctx.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value ?? "").Trim().ToLower();
    bool isAdmin = rol == "admin" || rol == "administrador";
    return isAdmin && IsUserGlobal(ctx);
}





string HashPassword(string password) => PasswordSecurity.Hash(password);
bool CheckPasswordWithLegacy(string providedPassword, string hash, out bool isLegacyHash) => PasswordSecurity.Verify(providedPassword, hash, out isLegacyHash);
bool VerifyPassword(string providedPassword, string hash) => PasswordSecurity.Verify(providedPassword, hash);

string GenerateResetToken(string email, string secret, int minutes = 1440) {
    var tokenHandler = new JwtSecurityTokenHandler();
    var key = Encoding.UTF8.GetBytes(secret);
    var tokenDescriptor = new SecurityTokenDescriptor {
        Subject = new ClaimsIdentity(new[] {
            new Claim("email", email),
            new Claim("purpose", "password_reset")
        }),
        Expires = DateTime.UtcNow.AddMinutes(minutes),
        SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
    };
    var token = tokenHandler.CreateToken(tokenDescriptor);
    return tokenHandler.WriteToken(token);
}

string BuildResetLink(string origin, string email, string secret, int minutes = 1440) {
    var resetToken = GenerateResetToken(email, secret, minutes);
    return $"{origin}/?reset_email={Uri.EscapeDataString(email)}&reset_token={Uri.EscapeDataString(resetToken)}";
}

string BuildEmailHtml(string title, string subtitle, string categoryBadge, string bodyHtml) {
    return $@"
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
                                {categoryBadge}
                            </span>
                        </td>
                    </tr>
                </table>
                <div style='margin-top: 16px;'>
                    <h1 style='margin: 0; font-size: 20px; font-weight: 700; color: #ffffff;'>{title}</h1>
                    <p style='margin: 4px 0 0 0; color: #94a3b8; font-size: 12px;'>{subtitle}</p>
                </div>
            </div>

            <!-- MAIN BODY -->
            <div style='padding: 28px 24px;'>
                {bodyHtml}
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
}

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "auth-service" }));





app.MapPost("/login", async (LoginDto req, AuthDb db) => {


    var user = await db.Usuarios.FirstOrDefaultAsync(u => u.Email == req.email);


    if(user == null) return Results.BadRequest(new { error = "Correo no registrado" });


    if(!CheckPasswordWithLegacy(req.password, user.Password, out bool isLegacyHash)) return Results.BadRequest(new { error = "Contraseña incorrecta" });

    // Migración automática transparente: Si el usuario tenía hash legacy SHA256, se actualiza a BCrypt
    if (isLegacyHash) {
        try {
            user.Password = HashPassword(req.password);
            await db.SaveChangesAsync();
        } catch (Exception ex) {
            Console.WriteLine($"[Auth] Error al migrar contraseña a BCrypt: {ex.Message}");
        }
    }


    if(!user.Activo) return Results.BadRequest(new { error = "Cuenta inactiva" });


    if(user.AccesoHasta.HasValue && user.AccesoHasta.Value.Date < DateTime.UtcNow.Date) return Results.BadRequest(new { error = "Acceso expirado" });


    


    if(!string.IsNullOrEmpty(user.Permisos) && user.Permisos.Contains("\"forzarReset\":true")) {


        return Results.BadRequest(new { error = "Por seguridad, un administrador ha solicitado que cambies tu contraseña. Revisa tu correo electrónico para restablecerla." });


    }





    var tokenHandler = new JwtSecurityTokenHandler();


    var key = Encoding.UTF8.GetBytes(app.Configuration["Jwt:Secret"]);


    var tokenDescriptor = new SecurityTokenDescriptor {


        Subject = new ClaimsIdentity(new[] { 


            new Claim("id", user.Id.ToString()), 


            new Claim(ClaimTypes.Role, user.Rol),


            new Claim("sede", user.Sede ?? "Todas"),


            new Claim("sedeTemporal", user.SedeTemporal ?? "[]"),


            new Claim("permisos", user.Permisos ?? "{}")


        }),


        Expires = DateTime.UtcNow.AddDays(7),


        SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)


    };


    var token = tokenHandler.CreateToken(tokenDescriptor);


    return Results.Ok(new { token = tokenHandler.WriteToken(token), user = new { id = user.Id, nombre = user.Nombre, email = user.Email, rol = user.Rol, activo = user.Activo, permisos = user.Permisos, sede = user.Sede ?? "Todas", accesoHasta = user.AccesoHasta, sedeTemporal = user.SedeTemporal, sedeTemporalHasta = user.SedeTemporalHasta }});


});








static string GetFrontendOrigin(HttpContext ctx) {
    var rawOrigin = ctx.Request.Headers["Origin"].FirstOrDefault() ?? ctx.Request.Headers["Referer"].FirstOrDefault();
    if (!string.IsNullOrEmpty(rawOrigin) && !rawOrigin.Contains("localhost")) {
        try {
            var uri = new Uri(rawOrigin);
            return $"{uri.Scheme}://{uri.Authority}";
        } catch {}
    }
    var envUrl = Environment.GetEnvironmentVariable("FRONTEND_URL");
    if (!string.IsNullOrEmpty(envUrl) && !envUrl.Contains("localhost")) {
        return envUrl.TrimEnd('/');
    }
    return "https://creo-bioasset-one.vercel.app";
}

app.MapPost("/recover", async (RecoverDto req, HttpContext ctx, AuthDb db) => {
    try {
        var user = await db.Usuarios.FirstOrDefaultAsync(u => u.Email == req.email);
        if(user == null) return Results.BadRequest(new { error = "Correo no registrado" });

        var origin = GetFrontendOrigin(ctx);

        // Generate signed JWT recovery token with 15-minute expiration
        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(app.Configuration["Jwt:Secret"]);
        var tokenDescriptor = new SecurityTokenDescriptor {
            Subject = new ClaimsIdentity(new[] {
                new Claim("email", user.Email),
                new Claim("purpose", "password_reset")
            }),
            Expires = DateTime.UtcNow.AddMinutes(15),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
        };
        var token = tokenHandler.CreateToken(tokenDescriptor);
        var resetToken = tokenHandler.WriteToken(token);

        var resetLink = $"{origin}/?reset_email={Uri.EscapeDataString(user.Email)}&reset_token={Uri.EscapeDataString(resetToken)}";

        var bodyHtml = $@"
            <div style='background: #fffbeb; border: 1px solid #fef3c7; border-left: 4px solid #f59e0b; border-radius: 6px; padding: 12px 16px; margin-bottom: 20px;'>
                <p style='color: #92400e; font-size: 13px; font-weight: 600; margin: 0;'>
                    ⏱️ Este enlace es de un solo uso y <strong>expirará en 15 minutos</strong> por motivos de seguridad.
                </p>
            </div>

            <p style='color: #475569; font-size: 14px; line-height: 1.6; margin: 0 0 8px 0;'>Hola <strong>{user.Nombre}</strong>,</p>
            <p style='color: #475569; font-size: 14px; line-height: 1.6; margin: 0 0 20px 0;'>
                Hemos recibido una solicitud para cambiar la contraseña de tu cuenta institucional <strong>{user.Email}</strong>. Haz clic en el botón de abajo para asignar tu nueva clave:
            </p>

            <div style='text-align: center; margin: 28px 0;'>
                <a href='{resetLink}' style='display: inline-block; background-color: #f59e0b; color: #0f172a; padding: 14px 28px; text-decoration: none; border-radius: 8px; font-weight: 700; font-size: 14px; box-shadow: 0 2px 4px rgba(0,0,0,0.08);'>
                    Restablecer Contraseña
                </a>
            </div>

            <p style='color: #64748b; font-size: 12px; margin: 24px 0 8px 0;'>Si el botón no abre directamente, copia y pega el siguiente enlace en tu navegador:</p>
            <div style='background-color: #f8fafc; border: 1px solid #e2e8f0; border-radius: 6px; padding: 10px 12px; word-break: break-all; font-family: monospace; font-size: 11px; color: #334155;'>
                {resetLink}
            </div>

            <hr style='border: none; border-top: 1px solid #e2e8f0; margin: 24px 0 16px 0;' />
            <p style='color: #94a3b8; font-size: 11px; text-align: center; margin: 0; line-height: 1.4;'>
                Si tú no realizaste esta solicitud, puedes ignorar este mensaje de forma segura. Tu contraseña actual no cambiará.
            </p>
        ";

        var html = BuildEmailHtml("Restablecimiento de Contraseña", "Solicitud de acceso institucional seguro", "SEGURIDAD", bodyHtml);
        _ = Task.Run(async () => {
            try {
                await EmailSender.SendEmail(user.Email, "Recuperación de Contraseña (15 min) - BioAsset", html);
            } catch (Exception ex) {
                Console.WriteLine($"[Recover Background Error] {ex.Message}");
            }
        });
        return Results.Ok(new { message = "Correo de recuperación enviado exitosamente con enlace de 15 minutos de vigencia." });
    } catch (Exception ex) {
        Console.WriteLine($"[Recover] Error: {ex}");
        return Results.BadRequest(new { error = "No se pudo procesar la solicitud de recuperación: " + ex.Message });
    }
});

app.MapPost("/reset", async (ResetDto req, AuthDb db) => {
    try {
        var user = await db.Usuarios.FirstOrDefaultAsync(u => u.Email == req.email);
        if(user == null) return Results.BadRequest(new { error = "Usuario no encontrado" });

        // Validate recovery token and expiration
        if (string.IsNullOrWhiteSpace(req.token)) {
            return Results.BadRequest(new { error = "El enlace de recuperación no es válido o carece de token de seguridad. Por favor solicita un nuevo enlace desde el inicio de sesión." });
        }

        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(app.Configuration["Jwt:Secret"]);
        ClaimsPrincipal principal;
        try {
            principal = tokenHandler.ValidateToken(req.token, new TokenValidationParameters {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(key),
                ValidateIssuer = false,
                ValidateAudience = false,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromMinutes(1)
            }, out _);
        } catch (SecurityTokenExpiredException) {
            return Results.BadRequest(new { error = "El enlace de recuperación ha expirado (validez de 15 minutos superada). Por favor solicita uno nuevo." });
        } catch (Exception) {
            return Results.BadRequest(new { error = "El enlace de recuperación es inválido o ha sido alterado. Por favor solicita uno nuevo." });
        }

        var tokenEmail = principal.FindFirst("email")?.Value ?? principal.FindFirst(ClaimTypes.Email)?.Value;
        var purpose = principal.FindFirst("purpose")?.Value;
        if (purpose != "password_reset" || !string.Equals(tokenEmail, req.email, StringComparison.OrdinalIgnoreCase)) {
            return Results.BadRequest(new { error = "El token de recuperación no coincide con la cuenta solicitada." });
        }
        // Enforce password strength
        if (string.IsNullOrWhiteSpace(req.newPassword) || req.newPassword.Length < 9 ||
            !req.newPassword.Any(char.IsUpper) || !req.newPassword.Any(char.IsLower) ||
            !req.newPassword.Any(char.IsDigit) || !req.newPassword.Any(ch => !char.IsLetterOrDigit(ch))) {
            return Results.BadRequest(new { error = "La nueva contraseña debe tener al menos 9 caracteres, 1 mayúscula, 1 número y 1 carácter especial." });
        }

        // Check if new password is same as current password (using safe helper to avoid crash on SHA256 base64 or BCrypt)
        try {
            if (VerifyPassword(req.newPassword, user.Password)) {
                return Results.BadRequest(new { error = "La nueva contraseña no puede ser igual a la actual" });
            }
        } catch (Exception ex) {
            Console.WriteLine($"[Reset] Warning al verificar coincidencia de contraseña: {ex.Message}");
        }

        // Update password with BCrypt hash
        user.Password = BCrypt.Net.BCrypt.HashPassword(req.newPassword);

        // Clear forzarReset if present
        if(!string.IsNullOrEmpty(user.Permisos) && user.Permisos.Contains("\"forzarReset\":true")) {
            user.Permisos = user.Permisos.Replace("\"forzarReset\":true", "\"forzarReset\":false");
        }

        await db.SaveChangesAsync();
        return Results.Ok(new { message = "Contraseña restablecida exitosamente" });
    } catch (Exception ex) {
        Console.WriteLine($"[Reset] Exception: {ex}");
        return Results.BadRequest(new { error = "Error al restablecer la contraseña: " + ex.Message });
    }
});





app.MapGet("/me", [Authorize] (HttpContext ctx, AuthDb db) => {
    var idClaim = ctx.User.FindFirst("id")?.Value;
    if (string.IsNullOrEmpty(idClaim) || !Guid.TryParse(idClaim, out var id)) return Results.Unauthorized();
    var user = db.Usuarios.Find(id);
    if(user == null) return Results.NotFound();
    if(!user.Activo) return Results.Unauthorized();

    if(user.AccesoHasta.HasValue && user.AccesoHasta.Value.Date < DateTime.UtcNow.Date) return Results.Unauthorized();

    var tokenRole = ctx.User.FindFirst(ClaimTypes.Role)?.Value;
    var tokenPermisos = ctx.User.FindFirst("permisos")?.Value;
    var tokenSede = ctx.User.FindFirst("sede")?.Value;
    var tokenSedeTemporal = ctx.User.FindFirst("sedeTemporal")?.Value;
    bool permisosChanged = !string.Equals(tokenPermisos ?? "{}", user.Permisos ?? "{}", StringComparison.Ordinal);
    bool sedeChanged = !string.Equals(tokenSede ?? "Todas", user.Sede ?? "Todas", StringComparison.OrdinalIgnoreCase);
    bool sedeTempChanged = !string.Equals(tokenSedeTemporal ?? "[]", user.SedeTemporal ?? "[]", StringComparison.Ordinal);
    string? freshToken = null;
    if ((tokenRole != null && !string.Equals(tokenRole, user.Rol, StringComparison.OrdinalIgnoreCase)) || permisosChanged || sedeChanged || sedeTempChanged || tokenPermisos == null) {
        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(app.Configuration["Jwt:Secret"]);
        var tokenDescriptor = new SecurityTokenDescriptor {
            Subject = new ClaimsIdentity(new[] { 
                new Claim("id", user.Id.ToString()), 
                new Claim(ClaimTypes.Role, user.Rol),
                new Claim("sede", user.Sede ?? "Todas"),
                new Claim("sedeTemporal", user.SedeTemporal ?? "[]"),
                new Claim("permisos", user.Permisos ?? "{}")
            }),
            Expires = DateTime.UtcNow.AddDays(7),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
        };
        var token = tokenHandler.CreateToken(tokenDescriptor);
        freshToken = tokenHandler.WriteToken(token);
    }

    return Results.Ok(new { 
        user = new { id = user.Id, nombre = user.Nombre, email = user.Email, rol = user.Rol, activo = user.Activo, permisos = user.Permisos, sede = user.Sede ?? "Todas", accesoHasta = user.AccesoHasta, sedeTemporal = user.SedeTemporal, sedeTemporalHasta = user.SedeTemporalHasta },
        token = freshToken
    });
});





app.MapGet("/usuarios", [Authorize] async (AuthDb db, HttpContext ctx) => {
    var rol = ctx.User.FindFirst(ClaimTypes.Role)?.Value?.ToLower() ?? "";
    bool isGlobal = IsUserGlobal(ctx);
    var allowedSedes = GetUserAllowedSedes(ctx);

    if (rol == "admin" || rol == "auditor") {
        var q = db.Usuarios.AsQueryable();
        if (!isGlobal) {
            q = q.Where(u => u.Sede != null && allowedSedes.Contains(u.Sede.Trim().ToLower()));
        }

        var all = await q.Select(u => new { 
            id = u.Id, 
            nombre = u.Nombre, 
            email = u.Email, 
            rol = u.Rol, 
            activo = u.Activo, 
            permisos = u.Permisos, 
            sede = u.Sede, 
            accesoHasta = u.AccesoHasta, 
            sedeTemporal = u.SedeTemporal, 
            sedeTemporalHasta = u.SedeTemporalHasta,
            clase = u.Clase
        }).ToListAsync();
        return Results.Ok(new { usuarios = all });
    } else {
        // Staff/asistencial/biomedico: return active staff from their own authorized sedes with sanitized fields (no sensitive permissions/email)
        var q = db.Usuarios.Where(u => u.Activo);
        if (!isGlobal) {
            q = q.Where(u => u.Sede != null && allowedSedes.Contains(u.Sede.Trim().ToLower()));
        }

        var sanitized = await q.Select(u => new { 
            id = u.Id, 
            nombre = u.Nombre, 
            email = "", 
            rol = u.Rol, 
            activo = u.Activo, 
            permisos = "{}", 
            sede = u.Sede, 
            accesoHasta = (DateTime?)null, 
            sedeTemporal = "[]", 
            sedeTemporalHasta = (DateTime?)null,
            clase = u.Clase
        }).ToListAsync();
        return Results.Ok(new { usuarios = sanitized });
    }
});

app.MapPost("/usuarios", [Authorize(Roles="admin")] async (UsuarioDto req, AuthDb db, HttpContext ctx) => {


        if (await db.Usuarios.AnyAsync(u => u.Email == req.email)) return Results.BadRequest(new { error = "El correo ya está registrado en otra cuenta" });

    if (!IsSuperAdmin(ctx)) {
        var allowed = GetUserAllowedSedes(ctx);
        var targetSede = (req.sede ?? "").Trim().ToLower();
        if (string.IsNullOrEmpty(targetSede) || targetSede == "todas" || targetSede.Contains("todas") || !allowed.Contains(targetSede)) {
            return Results.Forbid();
        }
        if (!string.IsNullOrEmpty(req.sedeTemporal) && (req.sedeTemporal.ToLower() == "todas" || req.sedeTemporal.ToLower().Contains("todas"))) {
            return Results.Forbid();
        }
        if (req.rol == "admin") {
            return Results.Forbid();
        }
    }


    


    // Inject forzarReset into permisos


    var permisosStr = req.permisos ?? "{}";


    if(permisosStr == "{}") {


        permisosStr = "{\"forzarReset\":true}";


    } else if(!permisosStr.Contains("\"forzarReset\":true")) {


        permisosStr = permisosStr.TrimEnd('}') + ",\"forzarReset\":true}";


    }





    var user = new Usuario {


        Id = Guid.NewGuid(),


        Nombre = req.nombre,


        Email = req.email,


        Password = HashPassword(req.password),


        Rol = req.rol,


        Activo = true,


        Permisos = permisosStr,


        Sede = string.IsNullOrWhiteSpace(req.sede) ? "Todas" : req.sede,


        AccesoHasta = req.accesoHasta,


        SedeTemporal = req.sedeTemporal,


        SedeTemporalHasta = req.sedeTemporalHasta,

        Clase = string.IsNullOrWhiteSpace(req.clase) ? null : req.clase.Trim()


    };


    db.Usuarios.Add(user);


    await db.SaveChangesAsync();





    var origin = GetFrontendOrigin(ctx);
    var resetLink = BuildResetLink(origin, user.Email, app.Configuration["Jwt:Secret"], 1440);

    var bodyHtml = $@"
        <div style='background: #fffbeb; border: 1px solid #fef3c7; border-left: 4px solid #f59e0b; border-radius: 6px; padding: 12px 16px; margin-bottom: 20px;'>
            <p style='color: #92400e; font-size: 13px; font-weight: 600; margin: 0;'>
                ⏱️ Este enlace es de un solo uso y <strong>expirará en 24 horas</strong> por motivos de seguridad.
            </p>
        </div>

        <p style='color: #475569; font-size: 14px; line-height: 1.6; margin: 0 0 8px 0;'>Hola <strong>{user.Nombre}</strong>,</p>
        <p style='color: #475569; font-size: 14px; line-height: 1.6; margin: 0 0 16px 0;'>
            Un administrador ha creado una cuenta institucional para ti en la plataforma con las siguientes credenciales temporales:
        </p>

        <div style='background-color: #f8fafc; border: 1px solid #e2e8f0; border-radius: 8px; padding: 16px 20px; margin-bottom: 20px;'>
            <p style='margin: 4px 0; color: #334155; font-size: 14px;'><strong>Correo:</strong> {user.Email}</p>
            <p style='margin: 4px 0; color: #334155; font-size: 14px;'><strong>Contraseña Temporal:</strong> <code>{req.password}</code></p>
        </div>

        <p style='color: #475569; font-size: 14px; line-height: 1.6; margin: 0 0 24px 0;'>
            Por motivos de seguridad, es obligatorio configurar tu nueva contraseña personal haciendo clic a continuación:
        </p>

        <div style='text-align: center; margin: 28px 0;'>
            <a href='{resetLink}' style='display: inline-block; background-color: #f59e0b; color: #0f172a; padding: 14px 28px; text-decoration: none; border-radius: 8px; font-weight: 700; font-size: 14px; box-shadow: 0 2px 4px rgba(0,0,0,0.08);'>
                Configurar Mi Contraseña
            </a>
        </div>

        <p style='color: #64748b; font-size: 12px; margin: 24px 0 8px 0;'>Si el botón no abre directamente, copia y pega el siguiente enlace en tu navegador:</p>
        <div style='background-color: #f8fafc; border: 1px solid #e2e8f0; border-radius: 6px; padding: 10px 12px; word-break: break-all; font-family: monospace; font-size: 11px; color: #334155;'>
            {resetLink}
        </div>
    ";

    var html = BuildEmailHtml("Bienvenido a Creo+ BioAsset", "Configuración inicial de cuenta institucional", "NUEVA CUENTA", bodyHtml);
    await EmailSender.SendEmail(user.Email, "Bienvenido a Creo+ BioAsset - Configura tu cuenta", html);





    return Results.Ok(new { user = new { id = user.Id, nombre = user.Nombre, email = user.Email, rol = user.Rol, activo = user.Activo, permisos = user.Permisos, sede = user.Sede, accesoHasta = user.AccesoHasta, sedeTemporal = user.SedeTemporal, sedeTemporalHasta = user.SedeTemporalHasta, clase = user.Clase }});


});





app.MapPut("/usuarios/{id}/toggle", [Authorize(Roles = "admin")] async (Guid id, AuthDb db, HttpContext ctx) => {
    var callerIdStr = ctx.User.FindFirst("id")?.Value;
    if (Guid.TryParse(callerIdStr, out var callerId) && callerId == id) {
        return Results.BadRequest(new { error = "No puedes desactivar tu propia cuenta de administrador." });
    }

    var user = await db.Usuarios.FindAsync(id);
    if(user != null) {
        bool isCallerGlobal = IsSuperAdmin(ctx);
        var allowedSedes = GetUserAllowedSedes(ctx);
        bool isTargetGlobal = string.IsNullOrEmpty(user.Sede) || user.Sede == "Todas" || user.Sede.ToLower().Contains("todas");

        if (isTargetGlobal && user.Rol == "admin" && !isCallerGlobal) {
            return Results.Forbid();
        }
        if (!isCallerGlobal && (user.Sede != null && !allowedSedes.Contains(user.Sede.Trim().ToLower()))) {
            return Results.Forbid();
        }

        user.Activo = !user.Activo;
        await db.SaveChangesAsync();
    }

    return Results.Ok();
});








app.MapPost("/usuarios/{id}/force-reset", [Authorize(Roles="admin")] async (Guid id, HttpContext ctx, AuthDb db) => {


    var user = await db.Usuarios.FindAsync(id);


    if(user == null) return Results.NotFound();


    bool isCallerGlobal = IsSuperAdmin(ctx);
    var allowedSedes = GetUserAllowedSedes(ctx);
    if (!isCallerGlobal && (user.Sede != null && !allowedSedes.Contains(user.Sede.Trim().ToLower()))) {
        return Results.Forbid();
    }


    


    // Set forzarReset to true


    if(string.IsNullOrEmpty(user.Permisos) || user.Permisos == "{}") {


        user.Permisos = "{\"forzarReset\":true}";


    } else if(!user.Permisos.Contains("\"forzarReset\":true")) {


        if(user.Permisos.Contains("\"forzarReset\":false")) {


            user.Permisos = user.Permisos.Replace("\"forzarReset\":false", "\"forzarReset\":true");


        } else {


            // Append to existing JSON object


            user.Permisos = user.Permisos.TrimEnd('}') + ",\"forzarReset\":true}";


        }


    }


    await db.SaveChangesAsync();





    var origin = GetFrontendOrigin(ctx);
    var resetLink = BuildResetLink(origin, user.Email, app.Configuration["Jwt:Secret"], 1440);

    var bodyHtml = $@"
        <div style='background: #fffbeb; border: 1px solid #fef3c7; border-left: 4px solid #f59e0b; border-radius: 6px; padding: 12px 16px; margin-bottom: 20px;'>
            <p style='color: #92400e; font-size: 13px; font-weight: 600; margin: 0;'>
                ⏱️ Este enlace es de un solo uso y <strong>expirará en 24 horas</strong> por motivos de seguridad.
            </p>
        </div>

        <p style='color: #475569; font-size: 14px; line-height: 1.6; margin: 0 0 8px 0;'>Hola <strong>{user.Nombre}</strong>,</p>
        <p style='color: #475569; font-size: 14px; line-height: 1.6; margin: 0 0 24px 0;'>
            Por motivos de seguridad institucional, un administrador ha solicitado que restablezcas tu contraseña. No podrás acceder al sistema hasta configurar una nueva clave personal usando el siguiente enlace:
        </p>

        <div style='text-align: center; margin: 28px 0;'>
            <a href='{resetLink}' style='display: inline-block; background-color: #f59e0b; color: #0f172a; padding: 14px 28px; text-decoration: none; border-radius: 8px; font-weight: 700; font-size: 14px; box-shadow: 0 2px 4px rgba(0,0,0,0.08);'>
                Configurar Nueva Contraseña
            </a>
        </div>

        <p style='color: #64748b; font-size: 12px; margin: 24px 0 8px 0;'>Si el botón no abre directamente, copia y pega el siguiente enlace en tu navegador:</p>
        <div style='background-color: #f8fafc; border: 1px solid #e2e8f0; border-radius: 6px; padding: 10px 12px; word-break: break-all; font-family: monospace; font-size: 11px; color: #334155;'>
            {resetLink}
        </div>
    ";

    var html = BuildEmailHtml("Restablecimiento Requerido", "Acción administrativa requerida para tu cuenta", "SEGURIDAD", bodyHtml);
    await EmailSender.SendEmail(user.Email, "Restablecimiento de contraseña requerido - BioAsset", html);





    return Results.Ok(new { message = "Se ha forzado el restablecimiento de contraseña y se envió el correo." });


});





app.MapPut("/usuarios/{id}", [Authorize(Roles="admin")] async (Guid id, UsuarioDto req, AuthDb db, HttpContext ctx) => {


    var user = await db.Usuarios.FindAsync(id);


    if(user == null) return Results.NotFound();


    if (req.email != user.Email && await db.Usuarios.AnyAsync(u => u.Email == req.email)) return Results.BadRequest(new { error = "El correo ya está registrado en otra cuenta" });

    var adminSede = ctx.User.FindFirst("sede")?.Value;
    bool isCallerGlobal = IsSuperAdmin(ctx);
    var allowedSedes = GetUserAllowedSedes(ctx);
    bool isTargetGlobal = string.IsNullOrEmpty(user.Sede) || user.Sede == "Todas" || user.Sede.ToLower().Contains("todas");

    if (isTargetGlobal && user.Rol == "admin" && !isCallerGlobal) return Results.Forbid();
    if (!isCallerGlobal) {
        if (user.Sede != null && !allowedSedes.Contains(user.Sede.Trim().ToLower())) return Results.Forbid();
        if (!string.IsNullOrEmpty(req.sede) && (req.sede.Equals("Todas", StringComparison.OrdinalIgnoreCase) || !allowedSedes.Contains(req.sede.Trim().ToLower()))) return Results.Forbid();
        if (req.rol == "admin") return Results.Forbid();
    }


    


    user.Nombre = req.nombre ?? user.Nombre;


    user.Email = req.email ?? user.Email;


    if(!string.IsNullOrEmpty(req.password)) {


        user.Password = HashPassword(req.password);


        // Clear forzarReset since admin gave them a new one


        if(!string.IsNullOrEmpty(user.Permisos) && user.Permisos.Contains("\"forzarReset\":true")) {


            user.Permisos = user.Permisos.Replace("\"forzarReset\":true", "\"forzarReset\":false");


        }


        


        var origin = GetFrontendOrigin(ctx);
        var resetLink = BuildResetLink(origin, user.Email, app.Configuration["Jwt:Secret"], 1440);

        var bodyHtml = $@"
            <div style='background: #fffbeb; border: 1px solid #fef3c7; border-left: 4px solid #f59e0b; border-radius: 6px; padding: 12px 16px; margin-bottom: 20px;'>
                <p style='color: #92400e; font-size: 13px; font-weight: 600; margin: 0;'>
                    ⏱️ Este enlace es de un solo uso y <strong>expirará en 24 horas</strong> por motivos de seguridad.
                </p>
            </div>

            <p style='color: #475569; font-size: 14px; line-height: 1.6; margin: 0 0 8px 0;'>Hola <strong>{user.Nombre}</strong>,</p>
            <p style='color: #475569; font-size: 14px; line-height: 1.6; margin: 0 0 16px 0;'>
                Un administrador ha actualizado tu contraseña manualmente. Tu nueva clave temporal es:
            </p>

            <div style='background-color: #f8fafc; border: 1px solid #e2e8f0; border-radius: 8px; padding: 16px 20px; margin-bottom: 20px;'>
                <p style='margin: 4px 0; color: #334155; font-size: 14px;'><strong>Contraseña temporal:</strong> <code>{req.password}</code></p>
            </div>

            <p style='color: #475569; font-size: 14px; line-height: 1.6; margin: 0 0 24px 0;'>
                Puedes iniciar sesión directamente con esta clave o personalizarla haciendo clic en el siguiente enlace:
            </p>

            <div style='text-align: center; margin: 28px 0;'>
                <a href='{resetLink}' style='display: inline-block; background-color: #f59e0b; color: #0f172a; padding: 14px 28px; text-decoration: none; border-radius: 8px; font-weight: 700; font-size: 14px; box-shadow: 0 2px 4px rgba(0,0,0,0.08);'>
                    Personalizar Mi Contraseña
                </a>
            </div>

            <p style='color: #64748b; font-size: 12px; margin: 24px 0 8px 0;'>Si el botón no abre directamente, copia y pega el siguiente enlace en tu navegador:</p>
            <div style='background-color: #f8fafc; border: 1px solid #e2e8f0; border-radius: 6px; padding: 10px 12px; word-break: break-all; font-family: monospace; font-size: 11px; color: #334155;'>
                {resetLink}
            </div>
        ";

        var html = BuildEmailHtml("Actualización de Contraseña", "Credenciales institucionales actualizadas", "SEGURIDAD", bodyHtml);
        await EmailSender.SendEmail(user.Email, "Tu contraseña ha sido actualizada por un admin - BioAsset", html);


    }


    user.Rol = req.rol ?? user.Rol;


    user.Permisos = req.permisos ?? user.Permisos;


    user.Sede = string.IsNullOrWhiteSpace(req.sede) ? (user.Sede ?? "Todas") : req.sede;


    user.AccesoHasta = req.accesoHasta;


    user.SedeTemporal = req.sedeTemporal;


    user.SedeTemporalHasta = req.sedeTemporalHasta;

    user.Clase = string.IsNullOrWhiteSpace(req.clase) ? null : req.clase.Trim();


    


    await db.SaveChangesAsync();


    return Results.Ok();


});





// DELETE user endpoint removed to enforce Soft Delete (toggle)





// Auto-migrate and seed


using (var scope = app.Services.CreateScope()) {


    var db = scope.ServiceProvider.GetRequiredService<AuthDb>();


    try {
        db.Database.EnsureCreated();
    } catch (Exception ex) {
        Console.WriteLine($"[EnsureCreated Warning]: {ex.Message}");
    }


    try {


        db.Database.ExecuteSqlRaw("IF COL_LENGTH('auth.Usuarios', 'Permisos') IS NULL ALTER TABLE auth.Usuarios ADD Permisos NVARCHAR(MAX) DEFAULT '{{}}'");


        db.Database.ExecuteSqlRaw("IF COL_LENGTH('auth.Usuarios', 'Sede') IS NULL ALTER TABLE auth.Usuarios ADD Sede NVARCHAR(MAX) NULL");


        db.Database.ExecuteSqlRaw("IF COL_LENGTH('auth.Usuarios', 'AccesoHasta') IS NULL ALTER TABLE auth.Usuarios ADD AccesoHasta DATETIME2 NULL");


        db.Database.ExecuteSqlRaw("IF COL_LENGTH('auth.Usuarios', 'SedeTemporal') IS NULL ALTER TABLE auth.Usuarios ADD SedeTemporal NVARCHAR(MAX) NULL");


        db.Database.ExecuteSqlRaw("IF COL_LENGTH('auth.Usuarios', 'SedeTemporalHasta') IS NULL ALTER TABLE auth.Usuarios ADD SedeTemporalHasta DATETIME2 NULL");

        db.Database.ExecuteSqlRaw("IF COL_LENGTH('auth.Usuarios', 'Clase') IS NULL ALTER TABLE auth.Usuarios ADD Clase NVARCHAR(255) NULL");


    } catch (Exception ex) { Console.WriteLine("SQL ERROR: " + ex.ToString()); }


    if (!db.Usuarios.Any(u => u.Email == "admin@bioasset.pe")) {
        db.Usuarios.Add(new Usuario { Id = Guid.NewGuid(), Nombre = "Administrador del Sistema", Email = "admin@bioasset.pe", Password = HashPassword("bioasset"), Rol = "admin", Activo = true, Sede = "Todas" });
        db.SaveChanges();
    }
    if (!db.Usuarios.Any(u => u.Email == "biomedico@bioasset.pe")) {
        db.Usuarios.Add(new Usuario { Id = Guid.NewGuid(), Nombre = "Ingeniero Biomédico", Email = "biomedico@bioasset.pe", Password = HashPassword("bioasset"), Rol = "biomedico", Activo = true, Sede = "Todas" });
        db.SaveChanges();
    }
}

app.MapDelete("/usuarios/{id}", [Authorize(Roles = "admin")] async (Guid id, AuthDb db, HttpContext ctx) => {
    var callerIdStr = ctx.User.FindFirst("id")?.Value;
    if (Guid.TryParse(callerIdStr, out var callerId) && callerId == id) {
        return Results.BadRequest(new { error = "No puedes eliminar tu propia cuenta de administrador." });
    }
    
    var user = await db.Usuarios.FindAsync(id);
    if(user == null) return Results.NotFound(new { error = "Usuario no encontrado." });
    
    bool isCallerGlobal = IsSuperAdmin(ctx);
    var allowedSedes = GetUserAllowedSedes(ctx);
    bool isTargetGlobal = string.IsNullOrEmpty(user.Sede) || user.Sede == "Todas" || user.Sede.ToLower().Contains("todas");

    if (isTargetGlobal && !isCallerGlobal) {
        return Results.Forbid();
    }
    if(!isCallerGlobal && (user.Sede != null && !allowedSedes.Contains(user.Sede.Trim().ToLower()))) {
        return Results.Forbid();
    }
    
    // Validar integridad referencial histórica (trazabilidad hospitalaria)
    try {
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT 
                (SELECT COUNT(1) FROM inventario.Movimientos WHERE UsuarioId = @uid) +
                (SELECT COUNT(1) FROM mantenimiento.Mantenimientos WHERE biomedico_id = @uid) +
                (SELECT COUNT(1) FROM mantenimiento.Incidencias WHERE usuario_id = @uid)";
        var p = cmd.CreateParameter(); p.ParameterName = "@uid"; p.Value = id; cmd.Parameters.Add(p);
        var totalLinks = Convert.ToInt32(await cmd.ExecuteScalarAsync());
        if (totalLinks > 0) {
            return Results.BadRequest(new { error = "No se puede eliminar físicamente este usuario porque posee registros históricos de trazabilidad, incidencias o mantenimientos clínicos asociados. Desactive su cuenta en su lugar para mantener la pista de auditoría hospitalaria." });
        }
    } catch (Exception ex) {
        Console.WriteLine($"[Delete User Check Warning]: {ex.Message}");
    }

    db.Usuarios.Remove(user);
    await db.SaveChangesAsync();
    return Results.Ok(new { message = "Usuario eliminado exitosamente." });
});

app.MapPost("/usuarios/bulk", [Authorize(Roles = "admin")] async (BulkRegisterDto req, AuthDb db, HttpContext ctx) => {
    if (req.usuarios == null || req.usuarios.Count == 0) {
        return Results.BadRequest(new { error = "No se proporcionaron usuarios para registrar." });
    }
    if (req.usuarios.Count > 100) {
        return Results.BadRequest(new { error = "El límite máximo por lote es de 100 usuarios." });
    }

    bool isCallerGlobal = IsSuperAdmin(ctx);
    var allowedSedes = GetUserAllowedSedes(ctx);
    var callerSede = ctx.User.FindFirst("sede")?.Value ?? "Todas";

    var existingEmails = (await db.Usuarios.Select(u => u.Email.ToLower()).ToListAsync()).ToHashSet();
    var seenInBatch = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    var createdUsers = new List<Usuario>();
    var skippedExisting = new List<string>();
    var skippedInvalid = new List<string>();

    var defaultRol = string.IsNullOrWhiteSpace(req.defaultRol) ? "estudiante" : req.defaultRol.Trim().ToLower();
    var defaultClase = string.IsNullOrWhiteSpace(req.defaultClase) ? null : req.defaultClase.Trim();
    var defaultPassword = string.IsNullOrWhiteSpace(req.defaultPassword) ? "Bioasset2026!" : req.defaultPassword.Trim();

    string defaultSede = "Todas";
    if (!isCallerGlobal) {
        defaultSede = (!string.IsNullOrWhiteSpace(req.defaultSede) && allowedSedes.Contains(req.defaultSede.Trim().ToLower()))
            ? req.defaultSede.Trim()
            : callerSede;
    } else {
        defaultSede = !string.IsNullOrWhiteSpace(req.defaultSede) ? req.defaultSede.Trim() : "Todas";
    }

    foreach (var item in req.usuarios) {
        var rawEmail = item.email?.Trim();
        if (string.IsNullOrWhiteSpace(rawEmail) || !rawEmail.Contains("@") || !rawEmail.Contains(".")) {
            skippedInvalid.Add(rawEmail ?? "(vacío)");
            continue;
        }

        var emailLower = rawEmail.ToLower();
        if (existingEmails.Contains(emailLower) || seenInBatch.Contains(emailLower)) {
            skippedExisting.Add(rawEmail);
            continue;
        }
        seenInBatch.Add(emailLower);

        // Derive name if missing
        string nombre = item.nombre?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(nombre)) {
            var parts = emailLower.Split('@')[0].Split(new[] { '.', '_', '-' }, StringSplitOptions.RemoveEmptyEntries);
            nombre = string.Join(" ", parts.Select(p => char.ToUpper(p[0]) + (p.Length > 1 ? p.Substring(1) : "")));
            if (string.IsNullOrWhiteSpace(nombre)) nombre = rawEmail.Split('@')[0];
        }

        // Role
        string rol = string.IsNullOrWhiteSpace(item.rol) ? defaultRol : item.rol.Trim().ToLower();
        if (!isCallerGlobal && rol == "admin") {
            rol = "estudiante";
        }

        // Sede
        string itemSede = defaultSede;
        if (!string.IsNullOrWhiteSpace(item.sede)) {
            var candidate = item.sede.Trim();
            if (!isCallerGlobal) {
                if (allowedSedes.Contains(candidate.ToLower()) && !candidate.Equals("Todas", StringComparison.OrdinalIgnoreCase)) {
                    itemSede = candidate;
                }
            } else {
                itemSede = candidate;
            }
        }

        // Clase
        string? clase = !string.IsNullOrWhiteSpace(item.clase) ? item.clase.Trim() : defaultClase;

        // Password
        string pwd = !string.IsNullOrWhiteSpace(item.password) ? item.password.Trim() : defaultPassword;

        var user = new Usuario {
            Id = Guid.NewGuid(),
            Nombre = nombre,
            Email = rawEmail,
            Password = HashPassword(pwd),
            Rol = rol,
            Activo = true,
            Permisos = "{\"forzarReset\":true}",
            Sede = itemSede,
            Clase = clase
        };

        createdUsers.Add(user);
    }

    if (createdUsers.Count > 0) {
        await db.Usuarios.AddRangeAsync(createdUsers);
        await db.SaveChangesAsync();

        var origin = GetFrontendOrigin(ctx);
        var jwtSecret = app.Configuration["Jwt:Secret"];
        _ = Task.Run(async () => {
            foreach (var u in createdUsers) {
                try {
                    var resetLink = BuildResetLink(origin, u.Email, jwtSecret, 1440);
                    var bodyHtml = $@"
                        <div style='background: #fffbeb; border: 1px solid #fef3c7; border-left: 4px solid #f59e0b; border-radius: 6px; padding: 12px 16px; margin-bottom: 20px;'>
                            <p style='color: #92400e; font-size: 13px; font-weight: 600; margin: 0;'>
                                ⏱️ Este enlace es de un solo uso y <strong>expirará en 24 horas</strong> por motivos de seguridad.
                            </p>
                        </div>
                        <p style='color: #475569; font-size: 14px; line-height: 1.6; margin: 0 0 8px 0;'>Hola <strong>{u.Nombre}</strong>,</p>
                        <p style='color: #475569; font-size: 14px; line-height: 1.6; margin: 0 0 16px 0;'>
                            Se ha creado tu cuenta institucional en Creo+ BioAsset. Para activar tu cuenta y configurar tu contraseña personal, haz clic en el siguiente enlace:
                        </p>
                        <div style='text-align: center; margin: 28px 0;'>
                            <a href='{resetLink}' style='display: inline-block; background-color: #f59e0b; color: #0f172a; padding: 14px 28px; text-decoration: none; border-radius: 8px; font-weight: 700; font-size: 14px; box-shadow: 0 2px 4px rgba(0,0,0,0.08);'>
                                Configurar Mi Contraseña
                            </a>
                        </div>
                        <p style='color: #64748b; font-size: 12px; margin: 24px 0 8px 0;'>Si el botón no abre directamente, copia y pega el siguiente enlace en tu navegador:</p>
                        <div style='background-color: #f8fafc; border: 1px solid #e2e8f0; border-radius: 6px; padding: 10px 12px; word-break: break-all; font-family: monospace; font-size: 11px; color: #334155;'>
                            {resetLink}
                        </div>
                    ";
                    var html = BuildEmailHtml("Bienvenido a Creo+ BioAsset", "Configuración inicial de cuenta institucional", "NUEVA CUENTA", bodyHtml);
                    await EmailSender.SendEmail(u.Email, "Bienvenido a Creo+ BioAsset - Configura tu cuenta", html);
                } catch (Exception ex) {
                    Console.WriteLine($"[Bulk Email Error] {u.Email}: {ex.Message}");
                }
            }
        });
    }

    return Results.Ok(new {
        totalProcesados = req.usuarios.Count,
        creados = createdUsers.Count,
        existentes = skippedExisting,
        invalidos = skippedInvalid,
        usuarios = createdUsers.Select(u => new {
            id = u.Id,
            nombre = u.Nombre,
            email = u.Email,
            rol = u.Rol,
            activo = u.Activo,
            sede = u.Sede,
            clase = u.Clase
        }).ToList()
    });
});

app.MapPost("/usuarios/bulk-delete", [Authorize(Roles = "admin")] async (BulkDeleteDto req, AuthDb db, HttpContext ctx) => {
    if (req.ids == null || req.ids.Count == 0) {
        return Results.BadRequest(new { error = "No se seleccionaron usuarios para eliminar." });
    }

    var callerIdStr = ctx.User.FindFirst("id")?.Value;
    Guid.TryParse(callerIdStr, out var callerId);

    bool isCallerGlobal = IsSuperAdmin(ctx);
    var allowedSedes = GetUserAllowedSedes(ctx);

    var usersToDelete = await db.Usuarios.Where(u => req.ids.Contains(u.Id)).ToListAsync();

    int hardDeleted = 0;
    int softDeleted = 0;
    int skippedForbidden = 0;
    int skippedSelf = 0;

    var userIdsWithHistory = new HashSet<Guid>();
    try {
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT DISTINCT UsuarioId AS uid FROM inventario.Movimientos WHERE UsuarioId IS NOT NULL
            UNION
            SELECT DISTINCT biomedico_id AS uid FROM mantenimiento.Mantenimientos WHERE biomedico_id IS NOT NULL
            UNION
            SELECT DISTINCT usuario_id AS uid FROM mantenimiento.Incidencias WHERE usuario_id IS NOT NULL";
        using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) {
            if (!reader.IsDBNull(0)) {
                userIdsWithHistory.Add(reader.GetGuid(0));
            }
        }
    } catch (Exception ex) {
        Console.WriteLine($"[Bulk Delete History Check Warning]: {ex.Message}");
    }

    foreach (var user in usersToDelete) {
        if (user.Id == callerId) {
            skippedSelf++;
            continue;
        }

        bool isTargetGlobal = string.IsNullOrEmpty(user.Sede) || user.Sede == "Todas" || user.Sede.ToLower().Contains("todas");
        if (isTargetGlobal && !isCallerGlobal) {
            skippedForbidden++;
            continue;
        }
        if (!isCallerGlobal && (user.Sede != null && !allowedSedes.Contains(user.Sede.Trim().ToLower()))) {
            skippedForbidden++;
            continue;
        }

        if (userIdsWithHistory.Contains(user.Id)) {
            user.Activo = false;
            softDeleted++;
        } else {
            db.Usuarios.Remove(user);
            hardDeleted++;
        }
    }

    await db.SaveChangesAsync();

    return Results.Ok(new {
        eliminados = hardDeleted,
        desactivadosPorHistorial = softDeleted,
        omitidosPropiaCuenta = skippedSelf,
        omitidosSinPermiso = skippedForbidden,
        totalAfectados = hardDeleted + softDeleted
    });
});
app.Run();





public class AuthDb : DbContext {


    public AuthDb(DbContextOptions<AuthDb> options) : base(options) {}


    public DbSet<Usuario> Usuarios { get; set; }


    protected override void OnModelCreating(ModelBuilder modelBuilder) { modelBuilder.HasDefaultSchema("auth"); }


}


public class Usuario {


    [Key] public Guid Id { get; set; } = Guid.NewGuid();


    public string Nombre { get; set; } = "";


    public string Email { get; set; } = "";


    public string Password { get; set; } = "";


    public string Rol { get; set; } = "";


    public bool Activo { get; set; } = true;


    public string? Permisos { get; set; } = "{}";


    public string? Sede { get; set; }


    public string? SedeTemporal { get; set; }


    public DateTime? AccesoHasta { get; set; }


    public DateTime? SedeTemporalHasta { get; set; }


    public string? Clase { get; set; }


}


public record RecoverDto(string email);


public record ResetDto(string email, string newPassword, string? token = null);


public record LoginDto(string email, string password);


public record UsuarioDto(string nombre, string email, string? password, string rol, string permisos, string? sede, DateTime? accesoHasta, string? sedeTemporal, DateTime? sedeTemporalHasta, string? clase = null);

public record BulkUserItem(string email, string? nombre = null, string? rol = null, string? sede = null, string? clase = null, string? password = null);
public record BulkRegisterDto(List<BulkUserItem>? usuarios = null, string? defaultRol = null, string? defaultSede = null, string? defaultClase = null, string? defaultPassword = null);
public record BulkDeleteDto(List<Guid>? ids = null);

public static class PasswordSecurity {
    public static string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password);

    public static bool Verify(string providedPassword, string hash, out bool isLegacyHash) {
        isLegacyHash = false;
        if (string.IsNullOrWhiteSpace(hash) || string.IsNullOrWhiteSpace(providedPassword)) return false;

        // Check if it's the old SHA256 base64 hash format (length 44)
        if (hash.Length == 44 && hash.EndsWith("=")) {
            try {
                using var sha256 = SHA256.Create();
                var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(providedPassword));
                var base64 = Convert.ToBase64String(bytes);
                if (base64 == hash) {
                    isLegacyHash = true;
                    return true;
                }
                return false;
            } catch {
                return false;
            }
        }

        try {
            return BCrypt.Net.BCrypt.Verify(providedPassword, hash);
        } catch {
            return false;
        }
    }

    public static bool Verify(string providedPassword, string hash) => Verify(providedPassword, hash, out _);
}











