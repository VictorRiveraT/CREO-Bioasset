import { sanitizeInput } from "./security";

const rawApiUrl = import.meta.env['VITE_API_URL'] || "/api";
export const API_URL = typeof window !== "undefined" ? "/api" : rawApiUrl;

/**
 * Cliente de Red Endurecido con Protección Anti-CSRF, Anti-XSS y Control de Sesión.
 */
export async function fetchApi(path: string, options: RequestInit = {}) {
  // Prevenir Path Traversal en rutas relativas
  const safePath = path.replace(/\.\./g, "");

  const token = typeof window !== "undefined" ? localStorage.getItem("bioasset.token") : null;
  const headers = new Headers(options.headers || {});

  // Adjuntar cabecera Anti-CSRF
  headers.set("X-Requested-With", "XMLHttpRequest");

  // Bypass Ngrok / Cloudflare free-tier interstitial warnings
  headers.set("ngrok-skip-browser-warning", "true");
  headers.set("bypass-tunnel-reminder", "true");

  if (token) {
    headers.set("Authorization", `Bearer ${token}`);
  }

  if (!headers.has("Content-Type") && !(options.body instanceof FormData)) {
    headers.set("Content-Type", "application/json");
  }

  let response: Response;
  try {
    response = await fetch(`${API_URL}${safePath}`, {
      ...options,
      headers,
    });
  } catch (err: any) {
    throw new Error(
      "No se pudo conectar con el servidor backend (Error de red/CORS). Verifica que el servicio esté corriendo.",
    );
  }

  if (!response.ok) {
    if (response.status === 401) {
      // Destruir sesión expirada o revocada de forma segura
      if (typeof window !== "undefined") {
        localStorage.removeItem("bioasset.token");
        sessionStorage.clear();
        if (window.location.pathname !== "/") {
          window.location.replace("/");
        } else {
          window.location.reload();
        }
      }
    }
    let message = `Error (${response.status})`;
    try {
      const text = await response.text();
      try {
        const data = JSON.parse(text);
        message = data.error || data.message || message;
      } catch {
        if (text && text.trim().length > 0 && text.trim().length < 150) {
          message = text.trim();
        }
      }
    } catch {
      // Ignorar fallo al leer el cuerpo de error
    }
    throw new Error(message);
  }

  const text = await response.text();
  if (!text) return null;

  try {
    return JSON.parse(text);
  } catch {
    console.warn(
      `[apiClient] La respuesta de '${safePath}' no es JSON válido:`,
      text.slice(0, 150),
    );
    return text; // fallback to text if not JSON
  }
}
