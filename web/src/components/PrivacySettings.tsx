import React, { useState, useEffect } from 'react';
import { Eye, EyeOff, Bell, BellOff, Shield } from 'lucide-react';
import { apiService } from '../services';

interface PrivacySettings {
  readReceipts: boolean;
  typingIndicators: boolean;
  lastSeen: boolean;
}

interface PrivacySettingsProps {
  onClose: () => void;
}

export const PrivacySettings: React.FC<PrivacySettingsProps> = ({ onClose }) => {
  const [settings, setSettings] = useState<PrivacySettings>({
    readReceipts: true,
    typingIndicators: true,
    lastSeen: true,
  });
  const [loading, setLoading] = useState(false);

  useEffect(() => {
    loadSettings();
  }, []);

  const loadSettings = async () => {
    // Local fallback for typingIndicators (client-only)
    try {
      const savedSettings = localStorage.getItem('privacySettings');
      const local = savedSettings ? JSON.parse(savedSettings) : null;

      const me = await apiService.getCurrentUser();
      setSettings({
        readReceipts: me.showReadReceipts ?? true,
        lastSeen: me.showLastSeen ?? true,
        typingIndicators: local?.typingIndicators ?? true,
      });
    } catch (error) {
      console.error('Failed to load privacy settings:', error);
    }
  };

  const saveSettings = async (newSettings: PrivacySettings) => {
    setLoading(true);
    try {
      // typingIndicators is client-side only
      localStorage.setItem('privacySettings', JSON.stringify(newSettings));
      setSettings(newSettings);

      await apiService.updatePrivacy({
        showReadReceipts: newSettings.readReceipts,
        showLastSeen: newSettings.lastSeen,
      });
    } catch (error) {
      console.error('Failed to save privacy settings:', error);
    } finally {
      setLoading(false);
    }
  };

  const toggleSetting = (key: keyof PrivacySettings) => {
    const newSettings = { ...settings, [key]: !settings[key] };
    saveSettings(newSettings);
  };

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/50">
      <div className="brutal-card bg-white w-full max-w-md">
        <div className="flex items-center justify-between mb-6">
          <div className="flex items-center gap-2">
            <Shield size={24} strokeWidth={2.5} />
            <h2 className="text-2xl font-black">Privacy Settings</h2>
          </div>
          <button
            onClick={onClose}
            className="brutal-btn-white px-3 py-2"
            disabled={loading}
          >
            Close
          </button>
        </div>

        <div className="space-y-4">
          {/* Read Receipts */}
          <div className="flex items-center justify-between p-4 rounded-xl border-2 border-black">
            <div className="flex items-center gap-3 flex-1">
              {settings.readReceipts ? (
                <Eye size={20} strokeWidth={2.5} className="text-blue-500" />
              ) : (
                <EyeOff size={20} strokeWidth={2.5} className="text-gray-400" />
              )}
              <div>
                <p className="font-bold">Read Receipts</p>
                <p className="text-sm text-gray-600">
                  {settings.readReceipts
                    ? 'Others can see when you read their messages'
                    : "You won't see others' read receipts either"}
                </p>
              </div>
            </div>
            <button
              onClick={() => toggleSetting('readReceipts')}
              className={`relative w-12 h-6 rounded-full transition-colors ${
                settings.readReceipts ? 'bg-blue-500' : 'bg-gray-300'
              }`}
              disabled={loading}
            >
              <span
                className={`absolute top-0.5 left-0.5 w-5 h-5 bg-white rounded-full transition-transform ${
                  settings.readReceipts ? 'translate-x-6' : ''
                }`}
              />
            </button>
          </div>

          {/* Typing Indicators */}
          <div className="flex items-center justify-between p-4 rounded-xl border-2 border-black">
            <div className="flex items-center gap-3 flex-1">
              {settings.typingIndicators ? (
                <Bell size={20} strokeWidth={2.5} className="text-green-500" />
              ) : (
                <BellOff size={20} strokeWidth={2.5} className="text-gray-400" />
              )}
              <div>
                <p className="font-bold">Typing Indicators</p>
                <p className="text-sm text-gray-600">
                  {settings.typingIndicators
                    ? 'Show when you are typing'
                    : 'Hide typing status from others'}
                </p>
              </div>
            </div>
            <button
              onClick={() => toggleSetting('typingIndicators')}
              className={`relative w-12 h-6 rounded-full transition-colors ${
                settings.typingIndicators ? 'bg-green-500' : 'bg-gray-300'
              }`}
              disabled={loading}
            >
              <span
                className={`absolute top-0.5 left-0.5 w-5 h-5 bg-white rounded-full transition-transform ${
                  settings.typingIndicators ? 'translate-x-6' : ''
                }`}
              />
            </button>
          </div>

          {/* Last Seen */}
          <div className="flex items-center justify-between p-4 rounded-xl border-2 border-black">
            <div className="flex items-center gap-3 flex-1">
              {settings.lastSeen ? (
                <Eye size={20} strokeWidth={2.5} className="text-purple-500" />
              ) : (
                <EyeOff size={20} strokeWidth={2.5} className="text-gray-400" />
              )}
              <div>
                <p className="font-bold">Last Seen</p>
                <p className="text-sm text-gray-600">
                  {settings.lastSeen
                    ? 'Show your last active time'
                    : 'Hide last seen status'}
                </p>
              </div>
            </div>
            <button
              onClick={() => toggleSetting('lastSeen')}
              className={`relative w-12 h-6 rounded-full transition-colors ${
                settings.lastSeen ? 'bg-purple-500' : 'bg-gray-300'
              }`}
              disabled={loading}
            >
              <span
                className={`absolute top-0.5 left-0.5 w-5 h-5 bg-white rounded-full transition-transform ${
                  settings.lastSeen ? 'translate-x-6' : ''
                }`}
              />
            </button>
          </div>
        </div>

        <div className="mt-6 p-4 bg-yellow-100 border-2 border-black rounded-xl">
          <p className="text-sm font-medium text-gray-700">
            <strong>Note:</strong> If you disable read receipts, you won't be able to see when
            others read your messages either.
          </p>
        </div>
      </div>
    </div>
  );
};

export default PrivacySettings;

// Hook to access privacy settings
export const usePrivacySettings = () => {
  const [settings, setSettings] = useState<PrivacySettings>({
    readReceipts: true,
    typingIndicators: true,
    lastSeen: true,
  });

  useEffect(() => {
    const loadSettings = () => {
      try {
        const saved = localStorage.getItem('privacySettings');
        if (saved) {
          setSettings(JSON.parse(saved));
        }
      } catch (error) {
        console.error('Failed to load privacy settings:', error);
      }
    };

    loadSettings();

    // Listen for storage changes
    const handleStorageChange = () => {
      loadSettings();
    };

    window.addEventListener('storage', handleStorageChange);
    return () => window.removeEventListener('storage', handleStorageChange);
  }, []);

  return settings;
};
