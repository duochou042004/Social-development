// Access tokens are deliberately kept in memory. Persisting bearer tokens in
// localStorage would let any successful XSS read and exfiltrate them. Session
// restoration uses the HttpOnly refresh-token cookie instead.
let accessToken: string | null = null;

// True when the token has expired or is about to. Unreadable tokens are left to the server.
export function isTokenExpiring(token: string, now = Date.now()): boolean {
  try {
    const payload = JSON.parse(atob(token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/'))) as { exp?: number };
    return payload.exp !== undefined && payload.exp * 1000 - now < 10_000;
  } catch {
    return false;
  }
}

export const authTokenStore = {
  get(): string | null {
    return accessToken;
  },

  set(token: string): void {
    accessToken = token;
  },

  clear(): void {
    accessToken = null;
  },
};
