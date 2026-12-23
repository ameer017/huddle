/** A fetch Response with a JSON body, as the API would send it. */
export function buildJsonResponse(status: number, body: unknown, contentType = "application/json"): Response {
  return new Response(JSON.stringify(body), { status, headers: { "Content-Type": contentType } });
}

/** A fetch Response with an HTML body, like a proxy or gateway error page. */
export function buildHtmlResponse(status: number, html = "<html>proxy error</html>"): Response {
  return new Response(html, { status, headers: { "Content-Type": "text/html" } });
}

/** A fetch that never reaches the server, like the browser does when the API is down. */
export function buildNetworkFailure(): () => Promise<never> {
  return () => Promise.reject(new TypeError("Failed to fetch"));
}
