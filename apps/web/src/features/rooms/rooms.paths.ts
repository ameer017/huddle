/** The web addresses for rooms. */
export const roomPath = (publicId: string) => `/rooms/${encodeURIComponent(publicId)}`;
export const joinPath = (token: string) => `/join/${encodeURIComponent(token)}`;
