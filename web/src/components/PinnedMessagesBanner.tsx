import React from 'react';
import { Pin } from 'lucide-react';
import type { Message, PinnedMessage } from '../types';

interface PinnedMessagesBannerProps {
  conversationType?: string;
  pinnedMessages: PinnedMessage[];
  messages: Message[];
  onJumpToMessage: (messageId: string) => void;
}

// Banner (groups/channels) showing the latest pinned message; click jumps to it.
// Extracted from ChatPage; renders null when not applicable.
export const PinnedMessagesBanner: React.FC<PinnedMessagesBannerProps> = ({
  conversationType,
  pinnedMessages,
  messages,
  onJumpToMessage,
}) => {
  const isGroupOrChannel = conversationType === 'Group' || conversationType === 'Channel';
  if (!isGroupOrChannel || pinnedMessages.length === 0) return null;

  const latest = pinnedMessages[0];

  return (
    <div
      className="border-b-2 border-black bg-yellow-50 px-3 sm:px-4 py-2 flex items-start gap-2 cursor-pointer hover:bg-yellow-100 transition-colors"
      onClick={() => {
        if (latest) onJumpToMessage(latest.messageId);
      }}
      title="Click to jump to pinned message"
    >
      <Pin size={16} className="text-yellow-700 flex-shrink-0 mt-0.5" />
      <div className="flex-1 min-w-0">
        <p className="text-xs font-black text-yellow-800">
          {pinnedMessages.length === 1 ? 'Tin nhắn đã ghim' : `${pinnedMessages.length} tin nhắn đã ghim`}
        </p>
        {(() => {
          if (!latest) return null;
          const pinned = messages.find((m) => m.id === latest.messageId);
          return (
            <p className="text-xs font-medium text-gray-700 truncate">
              {pinned?.content
                || (pinned?.type === 'image' ? 'Photo'
                  : pinned?.type === 'video' ? 'Video'
                  : pinned?.type === 'voice' ? 'Voice message'
                  : pinned?.type === 'file' ? (pinned.metadata?.fileName || 'File')
                  : 'Pinned message')}
            </p>
          );
        })()}
      </div>
    </div>
  );
};
