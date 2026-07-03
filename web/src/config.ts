// Central runtime configuration. The API server origin is configurable at
// build/dev time via VITE_SERVER_URL and falls back to the local dev server,
// so no deployment requires editing source.
export const SERVER_URL: string =
  import.meta.env.VITE_SERVER_URL?.replace(/\/$/, '') ?? 'http://localhost:5071';

export const API_BASE_URL = `${SERVER_URL}/api`;
export const HUB_URL = `${SERVER_URL}/hubs/chat`;
