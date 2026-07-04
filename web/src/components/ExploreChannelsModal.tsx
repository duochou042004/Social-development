import React from 'react';
import { Radio, X } from 'lucide-react';
import type { Channel } from '../types';

interface ExploreChannelsModalProps {
  open: boolean;
  query: string;
  onQueryChange: (value: string) => void;
  channels: Channel[];
  onSearch: () => void;
  onSubscribe: (channel: Channel) => void;
  onClose: () => void;
}

// "Explore channels" modal, extracted from ChatPage. Presentational; state owned
// by the parent. Renders null when closed.
export const ExploreChannelsModal: React.FC<ExploreChannelsModalProps> = ({
  open,
  query,
  onQueryChange,
  channels,
  onSearch,
  onSubscribe,
  onClose,
}) => {
  if (!open) return null;

  return (
    <div className="fixed inset-0 z-50 bg-black/50 flex items-center justify-center p-4">
      <div className="brutal-card bg-white w-full max-w-lg max-h-[90vh] overflow-hidden flex flex-col">
        <div className="flex items-center justify-between mb-4">
          <h3 className="font-black text-xl flex items-center gap-2"><Radio size={22} /> Explore channels</h3>
          <button onClick={onClose}><X size={24} /></button>
        </div>
        <div className="flex gap-2 mb-3">
          <input value={query} onChange={(event) => onQueryChange(event.target.value)} placeholder="Search public channels..." className="brutal-input flex-1" />
          <button onClick={onSearch} className="brutal-btn-primary px-4">Search</button>
        </div>
        <div className="space-y-2 overflow-y-auto">
          {channels.length === 0 ? (
            <p className="font-bold text-gray-500 text-center py-8">No public channels found</p>
          ) : channels.map((channel) => (
            <div key={channel.id} className="border-2 border-black rounded-xl p-3 flex items-center justify-between gap-3">
              <div className="min-w-0">
                <p className="font-black truncate">{channel.name}</p>
                <p className="text-xs font-bold text-gray-600 truncate">{channel.subscriberCount} subscribers · {channel.category || 'General'}</p>
                {channel.description && <p className="text-xs text-gray-500 truncate">{channel.description}</p>}
              </div>
              <button
                onClick={() => onSubscribe(channel)}
                disabled={channel.isSubscribed}
                className="brutal-btn-primary text-xs px-3 py-2 disabled:opacity-50"
              >
                {channel.isSubscribed ? 'Subscribed' : 'Subscribe'}
              </button>
            </div>
          ))}
        </div>
      </div>
    </div>
  );
};
