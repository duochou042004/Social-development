import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import {
  Globe,
  Lock,
  MessageSquare,
  Palette,
  Settings as SettingsIcon,
  User,
} from 'lucide-react';
import { NotificationSettings, PrivacySettings } from '../components';

const SettingsPage: React.FC = () => {
  const navigate = useNavigate();
  const [showPrivacySettings, setShowPrivacySettings] = useState(false);

  return (
    <div className="min-h-screen bg-[#FDE68A] flex items-center justify-center p-4">
      <div className="w-full max-w-2xl">
        <div className="flex flex-col sm:flex-row items-center justify-between mb-6 gap-4">
          <button
            type="button"
            onClick={() => navigate('/chat')}
            className="brutal-btn-white px-4 sm:px-6 py-2 sm:py-3 w-full sm:w-auto"
          >
            ← Back to Chat
          </button>
          <h1 className="text-3xl sm:text-4xl font-black flex items-center gap-3">
            <SettingsIcon size={36} strokeWidth={3} />
            Settings
          </h1>
        </div>

        <div className="brutal-card-primary p-4 sm:p-8 space-y-5">
          <NotificationSettings />

          <button
            type="button"
            className="brutal-card-secondary p-5 text-left w-full hover:bg-yellow-200 transition-colors"
            onClick={() => setShowPrivacySettings(true)}
          >
            <span className="flex items-start gap-3">
              <Lock size={28} strokeWidth={2.5} className="mt-1" />
              <span>
                <span className="block text-xl font-black">Privacy</span>
                <span className="block text-sm text-gray-700 mt-1">
                  Control read receipts and last-seen visibility.
                </span>
              </span>
            </span>
          </button>

          <section className="brutal-card-secondary p-5 text-left">
            <h2 className="text-xl font-black mb-4">Planned settings</h2>
            <ul className="space-y-3 text-gray-700">
              <li className="flex items-center gap-3">
                <Palette size={22} />
                <span>Themes and appearance</span>
              </li>
              <li className="flex items-center gap-3">
                <MessageSquare size={22} />
                <span>Message display preferences</span>
              </li>
              <li className="flex items-center gap-3">
                <Globe size={22} />
                <span>Language</span>
              </li>
            </ul>
          </section>

          <button
            type="button"
            onClick={() => navigate('/profile')}
            className="brutal-btn-white w-full py-3 flex items-center justify-center gap-3"
          >
            <User size={22} strokeWidth={2.5} />
            Profile settings
          </button>
        </div>
      </div>

      {showPrivacySettings && (
        <PrivacySettings onClose={() => setShowPrivacySettings(false)} />
      )}
    </div>
  );
};

export default SettingsPage;
