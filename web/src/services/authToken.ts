// Access tokens are deliberately kept in memory. Persisting bearer tokens in
// localStorage would let any successful XSS read and exfiltrate them. Session
// restoration uses the HttpOnly refresh-token cookie instead.
let accessToken: string | null = null;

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
