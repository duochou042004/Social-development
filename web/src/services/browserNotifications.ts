import { apiService } from './api';

export interface BrowserNotificationStatus {
  supported: boolean;
  configured: boolean;
  permission: NotificationPermission | 'unsupported';
  enabled: boolean;
}

function urlBase64ToUint8Array(value: string): Uint8Array<ArrayBuffer> {
  const padding = '='.repeat((4 - value.length % 4) % 4);
  const base64 = (value + padding).replace(/-/g, '+').replace(/_/g, '/');
  const raw = atob(base64);
  const bytes = new Uint8Array(new ArrayBuffer(raw.length));
  for (let index = 0; index < raw.length; index += 1) {
    bytes[index] = raw.charCodeAt(index);
  }
  return bytes;
}

function subscriptionInput(subscription: PushSubscription) {
  const json = subscription.toJSON();
  if (!json.endpoint || !json.keys?.p256dh || !json.keys.auth) {
    throw new Error('The browser returned an incomplete push subscription.');
  }

  return {
    endpoint: json.endpoint,
    p256dh: json.keys.p256dh,
    auth: json.keys.auth,
    deviceName: navigator.userAgent.slice(0, 200),
  };
}

async function getExistingSubscription(): Promise<PushSubscription | null> {
  const registration = await navigator.serviceWorker.getRegistration('/');
  return registration?.pushManager.getSubscription() ?? null;
}

function usesApplicationServerKey(
  subscription: PushSubscription,
  publicKey: string,
): boolean {
  const current = subscription.options.applicationServerKey;
  if (!current) return false;
  const expected = urlBase64ToUint8Array(publicKey);
  const actual = new Uint8Array(current);
  return actual.length === expected.length
    && actual.every((value, index) => value === expected[index]);
}

export const browserNotifications = {
  isSupported(): boolean {
    return typeof window !== 'undefined'
      && window.isSecureContext
      && 'Notification' in window
      && 'serviceWorker' in navigator
      && 'PushManager' in window;
  },

  permission(): NotificationPermission | 'unsupported' {
    if (!this.isSupported()) return 'unsupported';
    return Notification.permission;
  },

  async getStatus(): Promise<BrowserNotificationStatus> {
    if (!this.isSupported()) {
      return {
        supported: false,
        configured: false,
        permission: 'unsupported',
        enabled: false,
      };
    }

    const [configuration, subscription] = await Promise.all([
      apiService.getWebPushConfiguration(),
      getExistingSubscription(),
    ]);
    return {
      supported: true,
      configured: configuration.isConfigured,
      permission: Notification.permission,
      enabled: subscription != null,
    };
  },

  async enable(): Promise<BrowserNotificationStatus> {
    if (!this.isSupported()) {
      return this.getStatus();
    }

    const configuration = await apiService.getWebPushConfiguration();
    if (!configuration.isConfigured || !configuration.publicKey) {
      return {
        supported: true,
        configured: false,
        permission: Notification.permission,
        enabled: false,
      };
    }

    const permission = await Notification.requestPermission();
    if (permission !== 'granted') {
      return {
        supported: true,
        configured: true,
        permission,
        enabled: false,
      };
    }

    const registration = await navigator.serviceWorker.register(
      '/service-worker.js',
      { scope: '/' },
    );
    let subscription = await registration.pushManager.getSubscription();
    let created = false;
    if (
      subscription
      && !usesApplicationServerKey(subscription, configuration.publicKey)
    ) {
      await apiService.unregisterWebPushSubscription(subscription.endpoint)
        .catch(() => undefined);
      await subscription.unsubscribe();
      subscription = null;
    }
    if (!subscription) {
      subscription = await registration.pushManager.subscribe({
        userVisibleOnly: true,
        applicationServerKey: urlBase64ToUint8Array(configuration.publicKey),
      });
      created = true;
    }

    try {
      await apiService.registerWebPushSubscription(
        subscriptionInput(subscription),
      );
    } catch (error) {
      if (created) {
        await subscription.unsubscribe().catch(() => false);
      }
      throw error;
    }

    return {
      supported: true,
      configured: true,
      permission,
      enabled: true,
    };
  },

  async syncExistingSubscription(): Promise<void> {
    if (!this.isSupported() || Notification.permission !== 'granted') {
      return;
    }

    let subscription = await getExistingSubscription();
    if (!subscription) return;
    const configuration = await apiService.getWebPushConfiguration();
    if (!configuration.isConfigured) return;
    if (
      configuration.publicKey
      && !usesApplicationServerKey(subscription, configuration.publicKey)
    ) {
      await apiService.unregisterWebPushSubscription(subscription.endpoint)
        .catch(() => undefined);
      await subscription.unsubscribe();
      const registration = await navigator.serviceWorker.register(
        '/service-worker.js',
        { scope: '/' },
      );
      subscription = await registration.pushManager.subscribe({
        userVisibleOnly: true,
        applicationServerKey: urlBase64ToUint8Array(configuration.publicKey),
      });
    }
    await apiService.registerWebPushSubscription(
      subscriptionInput(subscription),
    );
  },

  async disable(): Promise<BrowserNotificationStatus> {
    if (!this.isSupported()) {
      return this.getStatus();
    }

    const subscription = await getExistingSubscription();
    if (subscription) {
      let unregisterError: unknown;
      try {
        await apiService.unregisterWebPushSubscription(subscription.endpoint);
      } catch (error) {
        unregisterError = error;
      }
      await subscription.unsubscribe();
      if (unregisterError) {
        throw unregisterError;
      }
    }
    return this.getStatus();
  },

  show(
    title: string,
    body: string,
    options?: { icon?: string; tag?: string; onClick?: () => void },
  ): void {
    if (!this.isSupported() || Notification.permission !== 'granted') return;
    if (document.visibilityState === 'visible') return;

    try {
      const notification = new Notification(title, {
        body,
        icon: options?.icon,
        tag: options?.tag,
        silent: false,
      });
      if (options?.onClick) {
        notification.onclick = () => {
          window.focus();
          options.onClick?.();
          notification.close();
        };
      }
    } catch {
      // Background and mobile delivery is handled by the service worker.
    }
  },
};
