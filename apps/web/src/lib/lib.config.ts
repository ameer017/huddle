const DEFAULT_API_BASE_URL = "http://localhost:5001";

/** Base URL of the Huddle API, without a trailing slash. */
export const apiBaseUrl: string = (process.env.NEXT_PUBLIC_API_BASE_URL?.trim() || DEFAULT_API_BASE_URL).replace(/\/+$/, "");

/**
 * The developer status chip is a development tool. It shows by default outside production
 * builds; NEXT_PUBLIC_DEV_STATUS=true or false overrides that, e.g. to show it on a test deployment.
 */
export function isDevStatusEnabled(
  flag: string | undefined = process.env.NEXT_PUBLIC_DEV_STATUS,
  nodeEnv: string | undefined = process.env.NODE_ENV,
): boolean {
  if (flag === "true") return true;
  if (flag === "false") return false;
  return nodeEnv !== "production";
}

/** Which build is running, shown (translated) in the developer status panel. */
export const environment: "development" | "production" = process.env.NODE_ENV === "production" ? "production" : "development";
