import React, { useEffect, useState } from 'react';
import { Bell, BellOff, Loader } from 'lucide-react';
import {
  browserNotifications,
  type BrowserNotificationStatus,
} from '../services/browserNotifications';

const NotificationSettings: React.FC = () => {
  const [status, setStatus] = useState<BrowserNotificationStatus | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    browserNotifications.getStatus()
      .then(setStatus)
      .catch(() => {
        setError('Could not load notification settings.');
      });
  }, []);

  const update = async (enabled: boolean) => {
    setBusy(true);
    setError(null);
    try {
      const next = enabled
        ? await browserNotifications.enable()
        : await browserNotifications.disable();
      setStatus(next);
    } catch {
      setError('Could not update browser notifications. Please try again.');
    } finally {
      setBusy(false);
    }
  };

  const description = (() => {
    if (!status) return 'Checking browser support…';
    if (!status.supported) {
      return 'This browser or connection does not support secure Web Push.';
    }
    if (!status.configured) {
      return 'Web Push is not configured on this server.';
    }
    if (status.permission === 'denied') {
      return 'Notifications are blocked in your browser settings.';
    }
    if (status.enabled) {
      return 'This browser can notify you when ChatApp is closed.';
    }
    return 'Enable notifications for messages received while ChatApp is closed.';
  })();

  const canEnable = status?.supported
    && status.configured
    && status.permission !== 'denied';

  return (
    <section className="brutal-card-secondary p-5 text-left">
      <div className="flex items-start gap-3">
        <div className="mt-1">
          {status?.enabled
            ? <Bell size={28} strokeWidth={2.5} />
            : <BellOff size={28} strokeWidth={2.5} />}
        </div>
        <div className="flex-1">
          <h2 className="text-xl font-black">Browser notifications</h2>
          <p className="text-sm text-gray-700 mt-1" aria-live="polite">
            {description}
          </p>
          {error && (
            <p className="text-sm font-bold text-red-700 mt-2" role="alert">
              {error}
            </p>
          )}
          <div className="mt-4">
            {!status ? (
              <Loader
                className="animate-spin"
                aria-label="Loading notification settings"
              />
            ) : status.enabled ? (
              <button
                type="button"
                onClick={() => void update(false)}
                disabled={busy}
                className="brutal-btn-white px-4 py-2 flex items-center gap-2"
              >
                {busy && <Loader size={16} className="animate-spin" />}
                Disable notifications
              </button>
            ) : (
              <button
                type="button"
                onClick={() => void update(true)}
                disabled={busy || !canEnable}
                className="brutal-btn-primary px-4 py-2 flex items-center gap-2 disabled:opacity-50"
              >
                {busy && <Loader size={16} className="animate-spin" />}
                Enable notifications
              </button>
            )}
          </div>
        </div>
      </div>
    </section>
  );
};

export default NotificationSettings;
