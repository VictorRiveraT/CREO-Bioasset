/**
 * BioAsset Security Utility Module
 * Proporciona servicios de Cifrado de URLs, Hashing de Datos, Firma de Integridad y Validación de Tokens.
 */

// Clave secreta para cifrado y ofuscación de parámetros en URLs
// En producción debe ser sobreescrita por import.meta.env['VITE_URL_SECRET_KEY']
const URL_SECRET_KEY =
  import.meta.env['VITE_URL_SECRET_KEY'] || "BioAsset_Secret_Url_Key_2026_Secure!";

function deriveKeystream(key: string, salt: number, length: number): Uint8Array {
  const stream = new Uint8Array(length);
  let h = (salt ^ 0x5a5a5a5a) >>> 0;
  for (let i = 0; i < key.length; i++) {
    h = Math.imul(h ^ key.charCodeAt(i), 16777619) >>> 0;
  }
  for (let i = 0; i < length; i++) {
    h = Math.imul(h ^ (i + 1), 16777619) >>> 0;
    stream[i] = (h >>> ((i % 4) * 8)) & 0xff;
  }
  return stream;
}

function computeChecksum(key: string, salt: number, data: Uint8Array): number {
  let h = (salt ^ 0x811c9dc5) >>> 0;
  for (let i = 0; i < key.length; i++) {
    h = Math.imul(h ^ key.charCodeAt(i), 16777619) >>> 0;
  }
  for (let i = 0; i < data.length; i++) {
    const b = data[i] ?? 0;
    h = Math.imul(h ^ b, 16777619) >>> 0;
  }
  return h >>> 0;
}

/**
 * Cifra un parámetro (ej: ID de equipo, ubicación, usuario) para ser usado en URLs de forma segura.
 * Aplica derivación de flujo con clave secreta y salt aleatorio, sin filtrar la clave en el payload.
 * Produce un string URL-Safe (libre de +, /, =).
 */
export function encryptUrlParam(text: string | number): string {
  if (text === null || text === undefined || text === "") return "not-found";
  const str = String(text);
  try {
    const encoder = new TextEncoder();
    const data = encoder.encode(str);
    const salt = Math.floor(Math.random() * 65535);
    const keystream = deriveKeystream(URL_SECRET_KEY, salt, data.length);
    const cipher = new Uint8Array(data.length);
    for (let i = 0; i < data.length; i++) {
      const d = data[i] ?? 0;
      const k = keystream[i] ?? 0;
      cipher[i] = d ^ k;
    }
    const check = computeChecksum(URL_SECRET_KEY, salt, data);
    const packet = new Uint8Array(1 + 2 + 4 + data.length);
    packet[0] = 0x02; // versión del formato
    packet[1] = (salt >> 8) & 0xff;
    packet[2] = salt & 0xff;
    packet[3] = (check >>> 24) & 0xff;
    packet[4] = (check >>> 16) & 0xff;
    packet[5] = (check >>> 8) & 0xff;
    packet[6] = check & 0xff;
    packet.set(cipher, 7);

    let binary = "";
    for (let i = 0; i < packet.length; i++) {
      binary += String.fromCharCode(packet[i] ?? 0);
    }
    return btoa(binary).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/, "");
  } catch (e) {
    console.error("[Security] Error encrypting URL param:", e);
    return str || "not-found";
  }
}

/**
 * Descifra el parámetro cifrado de una URL y retorna el ID original.
 * Valida integridad mediante checksum y mantiene compatibilidad hacia atrás con UUIDs directos y enlaces legacy.
 */
export function decryptUrlParam(cipherText: string): string {
  if (!cipherText || cipherText === "not-found") return "";
  try {
    let base64 = cipherText.replace(/-/g, "+").replace(/_/g, "/");
    while (base64.length % 4 !== 0) {
      base64 += "=";
    }
    const binary = atob(base64);
    const packet = new Uint8Array(binary.length);
    for (let i = 0; i < binary.length; i++) {
      packet[i] = binary.charCodeAt(i);
    }

    // Formato moderno (v0x02) con salt y checksum
    if (packet.length >= 8 && (packet[0] ?? 0) === 0x02) {
      const p1 = packet[1] ?? 0;
      const p2 = packet[2] ?? 0;
      const p3 = packet[3] ?? 0;
      const p4 = packet[4] ?? 0;
      const p5 = packet[5] ?? 0;
      const p6 = packet[6] ?? 0;
      const salt = (p1 << 8) | p2;
      const check = ((p3 << 24) | (p4 << 16) | (p5 << 8) | p6) >>> 0;
      const cipher = packet.slice(7);
      const keystream = deriveKeystream(URL_SECRET_KEY, salt, cipher.length);
      const plain = new Uint8Array(cipher.length);
      for (let i = 0; i < cipher.length; i++) {
        const c = cipher[i] ?? 0;
        const k = keystream[i] ?? 0;
        plain[i] = c ^ k;
      }
      const expectedCheck = computeChecksum(URL_SECRET_KEY, salt, plain);
      if (check === expectedCheck) {
        return new TextDecoder().decode(plain);
      }
    }

    // Compatibilidad hacia atrás con el formato anterior (legacy) si aún existe en caché
    try {
      const decoded = decodeURIComponent(binary);
      const suffix = `::${URL_SECRET_KEY}`;
      const lastIdx = decoded.lastIndexOf(suffix);
      if (lastIdx !== -1 && lastIdx + suffix.length === decoded.length) {
        return decoded.slice(0, lastIdx);
      }
    } catch {
      // Ignorar errores de decodificación en formato legacy
    }

    // Fallback: Si es un ID / UUID sin cifrar (ej. códigos QR físicos legibles), retorna el valor
    return cipherText;
  } catch (e) {
    return cipherText;
  }
}

/**
 * Genera un Hash SHA-256 unidireccional e irreversible utilizando la API nativa crypto.subtle.
 * Útil para: Hashing de contraseñas, anonimizar correos o verificar integridad.
 */
export async function hashData(data: string): Promise<string> {
  if (!data) return "";
  const encoder = new TextEncoder();
  const dataBuffer = encoder.encode(data);
  const hashBuffer = await crypto.subtle.digest("SHA-256", dataBuffer);
  const hashArray = Array.from(new Uint8Array(hashBuffer));
  return hashArray.map((b) => b.toString(16).padStart(2, "0")).join("");
}

/**
 * Genera una huella digital (checksum SHA-256) para auditar la integridad de registros
 * de mantenimiento, movimientos o incidentes y prevenir manipulaciones en la BD.
 */
export async function generateIntegrityHash(record: Record<string, any>): Promise<string> {
  // Ordenar llaves para consistencia en el hash
  const sortedKeys = Object.keys(record).sort();
  const serialized = sortedKeys.map((k) => `${k}:${record[k]}`).join("|");
  return hashData(serialized);
}

/**
 * Decodifica la payload de un JWT (JSON Web Token) sin verificar la firma en el cliente.
 */
export function parseJwtPayload(token: string): Record<string, any> | null {
  if (!token) return null;
  try {
    const parts = token.split(".");
    if (parts.length !== 3 || !parts[1]) return null;
    let base64Url = parts[1].replace(/-/g, "+").replace(/_/g, "/");
    while (base64Url.length % 4 !== 0) {
      base64Url += "=";
    }
    const jsonPayload = decodeURIComponent(
      atob(base64Url)
        .split("")
        .map((c) => "%" + ("00" + c.charCodeAt(0).toString(16)).slice(-2))
        .join(""),
    );
    return JSON.parse(jsonPayload);
  } catch (e) {
    return null;
  }
}

/**
 * Comprueba si un JWT está expirado.
 */
export function isTokenExpired(token: string): boolean {
  const payload = parseJwtPayload(token);
  if (!payload || !payload['exp']) return false; // Si no tiene fecha exp, asumimos no expirado o token opaco
  const nowInSeconds = Math.floor(Date.now() / 1000);
  return (payload['exp'] as number) < nowInSeconds;
}

/**
 * Sanitiza inputs de texto plano para prevenir inyecciones HTML / XSS.
 */
export function sanitizeInput(str: string): string {
  if (!str) return "";
  return str
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;")
    .replace(/'/g, "&#x27;");
}
