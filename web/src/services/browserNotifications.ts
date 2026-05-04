import { apiService } from './api';

const TOKEN_STORAGE_KEY = 'web_push_device_token';

function getOrCreateDeviceToken(): string {
  let token = localStorage.getItem(TOKEN_STORAGE_KEY);
  if (!token) {
    token = `web_${crypto.randomUUID()}`;
    localStorage.setItem(TOKEN_STORAGE_KEY, token);
  }
  return token;
}

export const browserNotifications = {
  isSupported(): boolean {
    return typeof window !== 'undefined' && 'Notification' in window;
  },

  permission(): NotificationPermission | 'unsupported' {
    if (!this.isSupported()) return 'unsupported';
    return Notification.permission;
  },

  async requestAndRegister(): Promise<NotificationPermission | 'unsupported'> {
    if (!this.isSupported()) return 'unsupported';
    let perm = Notification.permission;
    if (perm === 'default') {
      perm = await Notification.requestPermission();
    }
    if (perm === 'granted') {
      try {
        const token = getOrCreateDeviceToken();
        await apiService.registerPushToken(token, 'web', navigator.userAgent.slice(0, 80));
      } catch {
        // best-effort registration; ignore failures so UX isn't blocked
      }
    }
    return perm;
  },

  async unregister(): Promise<void> {
    const token = localStorage.getItem(TOKEN_STORAGE_KEY);
    if (!token) return;
    try {
      await apiService.unregisterPushToken(token);
    } catch {
      // ignore
    }
    localStorage.removeItem(TOKEN_STORAGE_KEY);
  },

  show(title: string, body: string, options?: { icon?: string; tag?: string; onClick?: () => void }): void {
    if (!this.isSupported() || Notification.permission !== 'granted') return;
    if (typeof document !== 'undefined' && document.visibilityState === 'visible') {
      // Tab is active, no need to surface a system notification.
      return;
    }
    try {
      const n = new Notification(title, {
        body,
        icon: options?.icon,
        tag: options?.tag,
        silent: false
      });
      if (options?.onClick) {
        n.onclick = () => {
          window.focus();
          options.onClick?.();
          n.close();
        };
      }
    } catch {
      // Some browsers throw if invoked outside user gesture; ignore.
    }
  }
};
