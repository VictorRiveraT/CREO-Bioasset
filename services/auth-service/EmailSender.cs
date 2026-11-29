using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

public static class EmailSender {
    private static readonly HttpClient _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };

    public static async Task SendEmail(string to, string subject, string bodyHtml) {
        var sendGridKey = Environment.GetEnvironmentVariable("SENDGRID_API_KEY") ?? "";
        var resendKey = Environment.GetEnvironmentVariable("RESEND_API_KEY") ?? "";
        var senderEmail = Environment.GetEnvironmentVariable("SENDGRID_FROM_EMAIL") 
                       ?? Environment.GetEnvironmentVariable("SENDER_EMAIL") 
                       ?? "lauvic1831@gmail.com";

        // 1. Intentar envío ultrarrápido con SendGrid (Proveedor principal con dominio/identidad verificada)
        if (!string.IsNullOrWhiteSpace(sendGridKey)) {
            try {
                var payload = new {
                    personalizations = new[] {
                        new {
                            to = new[] { new { email = to } },
                            subject = subject
                        }
                    },
                    from = new { email = senderEmail, name = "BioAsset Services" },
                    content = new[] {
                        new { type = "text/html", value = bodyHtml }
                    }
                };

                var json = JsonSerializer.Serialize(payload);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.sendgrid.com/v3/mail/send") {
                    Content = content
                };
                request.Headers.Add("Authorization", $"Bearer {sendGridKey}");

                var response = await _httpClient.SendAsync(request);

                if (response.IsSuccessStatusCode) {
                    Console.WriteLine($"[SendGrid] Email enviado exitosamente a {to} desde {senderEmail}");
                    return;
                } else {
                    var error = await response.Content.ReadAsStringAsync();
                    Console.WriteLine($"[SendGrid] Error enviando email ({response.StatusCode}): {error}. Intentando fallback con Resend...");
                }
            } catch (Exception e) {
                Console.WriteLine($"[SendGrid] Excepción al enviar: {e.Message}. Intentando fallback con Resend...");
            }
        }

        // 2. Fallback con Resend
        if (!string.IsNullOrWhiteSpace(resendKey)) {
            try {
                var resendPayload = new {
                    from = "BioAsset Services <onboarding@resend.dev>",
                    to = new[] { to },
                    subject = subject,
                    html = bodyHtml
                };

                var resendJson = JsonSerializer.Serialize(resendPayload);
                var resendContent = new StringContent(resendJson, Encoding.UTF8, "application/json");

                using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails") {
                    Content = resendContent
                };
                request.Headers.Add("Authorization", $"Bearer {resendKey}");

                var resendResponse = await _httpClient.SendAsync(request);

                if (resendResponse.IsSuccessStatusCode) {
                    Console.WriteLine($"[Resend Fallback] Email enviado exitosamente a {to} en tiempo real.");
                    return;
                } else {
                    var error = await resendResponse.Content.ReadAsStringAsync();
                    Console.WriteLine($"[Resend Fallback] No se pudo enviar por Resend: {error}");
                }
            } catch (Exception ex) {
                Console.WriteLine($"[Resend Fallback] Excepción al enviar: {ex.Message}");
            }
        }
    }
}
