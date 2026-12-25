/** The web addresses for rooms. */
export const roomPath = (publicId: string) => `/rooms/${encodeURIComponent(publicId)}`;
export const joinPath = (token: string) => `/join/${encodeURIComponent(token)}`;

/** The shareable address for a public room. Opening it joins the room. */
export const roomLink = (publicId: string, origin: string = typeof window === "undefined" ? "" : window.location.origin) => `${origin}${roomPath(publicId)}`;
