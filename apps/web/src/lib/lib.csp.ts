import { resolveWebBaseUrl } from "./lib.config";

const DEFAULT_API_BASE_URL = "http://localhost:5001";

/** Request header that carries the per-response CSP nonce into the App Router render. */
export const NONCE_HEADER = "x-nonce";

export type ContentSecurityPolicyOptions = {
  nonce: string;
  isDev: boolean;
  apiBaseUrl?: string;
  webBaseUrl?: string;
};

/** Fresh nonce for one HTML response. Next.js reads it from the request CSP header. */
export function createCspNonce(): string {
  return Buffer.from(crypto.randomUUID()).toString("base64");
}

/** API origin the browser may call, including SignalR websockets. */
export function resolveApiOrigin(value: string | undefined = process.env.NEXT_PUBLIC_API_BASE_URL): string {
  const candidate = value?.trim() || DEFAULT_API_BASE_URL;
  try {
    const url = new URL(candidate);
    if (url.protocol !== "http:" && url.protocol !== "https:") return new URL(DEFAULT_API_BASE_URL).origin;
    return url.origin;
  } catch {
    return new URL(DEFAULT_API_BASE_URL).origin;
  }
}

function websocketOrigin(apiOrigin: string): string {
  const url = new URL(apiOrigin);
  url.protocol = url.protocol === "https:" ? "wss:" : "ws:";
  return url.origin;
}

/**
 * Browser policy for the Next.js app. Production keeps `unsafe-eval` off.
 * `style-src` allows inline styles because the current UI sets React `style` attributes.
 */
export function buildContentSecurityPolicy({
  nonce,
  isDev,
  apiBaseUrl,
  webBaseUrl,
}: ContentSecurityPolicyOptions): string {
  const trimmedNonce = nonce.trim();
  if (trimmedNonce.length === 0) {
    throw new Error("CSP nonce is required");
  }

  const apiOrigin = resolveApiOrigin(apiBaseUrl);
  const scriptSrc = [`'self'`, `'nonce-${trimmedNonce}'`, `'strict-dynamic'`];
  if (isDev) scriptSrc.push(`'unsafe-eval'`);

  const directives = [
    "default-src 'self'",
    `script-src ${scriptSrc.join(" ")}`,
    "style-src 'self' 'unsafe-inline'",
    "img-src 'self' blob: data:",
    "font-src 'self'",
    `connect-src 'self' ${apiOrigin} ${websocketOrigin(apiOrigin)}`,
    "worker-src 'self'",
    "object-src 'none'",
    "frame-src 'none'",
    "base-uri 'self'",
    "form-action 'self'",
    "frame-ancestors 'none'",
  ];
  // HTTP local previews would break if the browser upgraded them to HTTPS.
  if (!isDev && resolveWebBaseUrl(webBaseUrl).startsWith("https:")) {
    directives.push("upgrade-insecure-requests");
  }
  return directives.join("; ");
}
