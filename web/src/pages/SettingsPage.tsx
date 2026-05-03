import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { Settings as SettingsIcon, Construction, List, Bell, Palette, Lock, MessageSquare, Globe, User } from 'lucide-react';
import { PrivacySettings } from '../components';

const SettingsPage: React.FC = () => {
  const navigate = useNavigate();
  const [showPrivacySettings, setShowPrivacySettings] = useState(false);

  return (
    <div className="min-h-screen bg-[#FDE68A] flex items-center justify-center p-4">
      <div className="w-full max-w-2xl">
        {/* Header */}
        <div className="flex flex-col sm:flex-row items-center justify-between mb-6 gap-4">
          <button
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

        {/* Main Card */}
        <div className="brutal-card-primary p-4 sm:p-8">
          {/* Coming Soon Section */}
          <div className="text-center py-12">
            <div className="mb-6">
              <Construction size={96} strokeWidth={2.5} className="mx-auto text-gray-700" />
            </div>
            <h2 className="text-3xl font-black mb-4">Coming Soon!</h2>
            <p className="text-xl font-bold text-gray-700 mb-8">
              Settings features will be available in future updates
            </p>

            {/* Planned Features */}
            <div className="brutal-card-secondary p-6 text-left">
              <h3 className="text-xl font-black mb-4 flex items-center gap-2">
                <List size={24} strokeWidth={3} />
                Planned Features:
              </h3>
              <ul className="space-y-3">
                <li className="flex items-start gap-3">
                  <div className="mt-1">
                    <Bell size={24} strokeWidth={2.5} />
                  </div>
                  <div>
                    <p className="font-bold">Notifications</p>
                    <p className="text-sm text-gray-600">Manage notification preferences</p>
                  </div>
                </li>
                <li className="flex items-start gap-3">
                  <div className="mt-1">
                    <Palette size={24} strokeWidth={2.5} />
                  </div>
                  <div>
                    <p className="font-bold">Themes</p>
                    <p className="text-sm text-gray-600">Customize app appearance</p>
                  </div>
                </li>
                <li 
                  className="flex items-start gap-3 cursor-pointer hover:bg-yellow-200 rounded-lg p-2 -m-2 transition-colors"
                  onClick={() => setShowPrivacySettings(true)}
                >
                  <div className="mt-1">
                    <Lock size={24} strokeWidth={2.5} />
                  </div>
                  <div className="flex-1">
                    <p className="font-bold">Privacy</p>
                    <p className="text-sm text-gray-600">Control read receipts, typing indicators (Click to open)</p>
                  </div>
                </li>
                <li className="flex items-start gap-3">
                  <div className="mt-1">
                    <MessageSquare size={24} strokeWidth={2.5} />
                  </div>
                  <div>
                    <p className="font-bold">Chat Settings</p>
                    <p className="text-sm text-gray-600">Message display preferences</p>
                  </div>
                </li>
                <li className="flex items-start gap-3">
                  <div className="mt-1">
                    <Globe size={24} strokeWidth={2.5} />
                  </div>
                  <div>
                    <p className="font-bold">Language</p>
                    <p className="text-sm text-gray-600">Choose your preferred language</p>
                  </div>
                </li>
              </ul>
            </div>

            {/* Quick Actions */}
            <div className="mt-8 space-y-3">
              <button
                onClick={() => navigate('/profile')}
                className="brutal-btn-primary w-full py-4 text-lg flex items-center justify-center gap-3"
              >
                <User size={24} strokeWidth={2.5} />
                Go to Profile
              </button>
              <button
                onClick={() => navigate('/chat')}
                className="brutal-btn-white w-full py-3"
              >
                Back to Chat
              </button>
            </div>
          </div>
        </div>

        {/* Footer */}
        <div className="text-center mt-6">
          <p className="text-sm font-bold text-gray-700">
            ChatApp MVP - Phase 2
          </p>
        </div>
      </div>
      
      {/* Privacy Settings Modal */}
      {showPrivacySettings && (
        <PrivacySettings onClose={() => setShowPrivacySettings(false)} />
      )}
    </div>
  );
};

export default SettingsPage;
