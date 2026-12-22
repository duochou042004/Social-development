// Access tokens are deliberately kept in memory. Persisting bearer tokens in
// localStorage would let any successful XSS read and exfiltrate them. Session
// restoration uses the HttpOnly refresh-token cookie instead.
let accessToken: string | null = null;

// Unreadable tokens are left to the server.
function payloadOf(token: string): { exp?: number; nameid?: string } {
  try {
    return JSON.parse(atob(token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/')));
  } catch {
    return {};
  }
}

// True when the token has expired or is about to.
export function isTokenExpiring(token: string, now = Date.now()): boolean {
  const { exp } = payloadOf(token);
  return exp !== undefined && exp * 1000 - now < 10_000;
}

export function tokenUserId(token: string): string | undefined {
  return payloadOf(token).nameid;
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
