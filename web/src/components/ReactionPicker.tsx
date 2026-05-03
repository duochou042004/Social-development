import React, { useState, useRef, useEffect } from 'react';
import EmojiPicker, { Theme } from 'emoji-picker-react';
import type { EmojiClickData } from 'emoji-picker-react';
import { Smile } from 'lucide-react';
import type { MessageReaction } from '../types';

// Quick reactions - these are commonly used in messaging apps
const QUICK_REACTIONS = ['❤️', '👍', '😂', '😮', '😢', '🙏'];

interface ReactionPickerProps {
  onSelect: (emoji: string) => void;
  onClose: () => void;
  showFullPicker?: boolean;
}

export const ReactionPicker: React.FC<ReactionPickerProps> = ({ 
  onSelect, 
  onClose,
  showFullPicker = false 
}) => {
  const [showEmojiPicker, setShowEmojiPicker] = useState(showFullPicker);
  const pickerRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const handleClickOutside = (event: MouseEvent) => {
      if (pickerRef.current && !pickerRef.current.contains(event.target as Node)) {
        onClose();
      }
    };

    document.addEventListener('mousedown', handleClickOutside);
    return () => document.removeEventListener('mousedown', handleClickOutside);
  }, [onClose]);

  const handleEmojiClick = (emojiData: EmojiClickData) => {
    onSelect(emojiData.emoji);
    onClose();
  };

  const handleQuickReaction = (emoji: string) => {
    onSelect(emoji);
    onClose();
  };

  return (
    <div 
      ref={pickerRef}
      className="absolute bottom-full mb-2 left-0 z-50 bg-white border-3 border-black rounded-xl shadow-brutal-sm overflow-hidden"
    >
      {showEmojiPicker ? (
        <EmojiPicker
          onEmojiClick={handleEmojiClick}
          theme={Theme.LIGHT}
          width={320}
          height={400}
          searchPlaceholder="Search emoji..."
          previewConfig={{ showPreview: false }}
        />
      ) : (
        <div className="p-2">
          {/* Quick reactions */}
          <div className="flex gap-1 items-center">
            {QUICK_REACTIONS.map((emoji) => (
              <button
                key={emoji}
                onClick={() => handleQuickReaction(emoji)}
                className="text-xl p-2 hover:bg-yellow-100 rounded-lg transition-colors"
              >
                {emoji}
              </button>
            ))}
            {/* More emoji button */}
            <button
              onClick={() => setShowEmojiPicker(true)}
              className="p-2 hover:bg-gray-100 rounded-lg transition-colors text-gray-500"
              title="More emojis"
            >
              <Smile size={20} />
            </button>
          </div>
        </div>
      )}
    </div>
  );
};

interface ReactionsDisplayProps {
  reactions: MessageReaction[];
  currentUserId: string;
  onReactionClick: (emoji: string) => void;
}

export const ReactionsDisplay: React.FC<ReactionsDisplayProps> = ({
  reactions,
  currentUserId,
  onReactionClick,
}) => {
  const [openEmoji, setOpenEmoji] = useState<string | null>(null);

  if (!reactions || reactions.length === 0) return null;

  // Group reactions by emoji
  const grouped = reactions.reduce((acc, reaction) => {
    if (!acc[reaction.emoji]) {
      acc[reaction.emoji] = [];
    }
    acc[reaction.emoji].push(reaction);
    return acc;
  }, {} as Record<string, MessageReaction[]>);

  return (
    <div className="flex flex-wrap gap-1 mt-1">
      {Object.entries(grouped).map(([emoji, emojiReactions]) => {
        const hasReacted = emojiReactions.some(reaction => reaction.userId === currentUserId);
        return (
          <div key={emoji} className="relative">
            <button
              onClick={(event) => {
                if (event.detail === 2) {
                  onReactionClick(emoji);
                  setOpenEmoji(null);
                  return;
                }

                setOpenEmoji(openEmoji === emoji ? null : emoji);
              }}
              className={`flex items-center gap-1 px-1.5 py-0.5 rounded-full text-xs border-2 transition-colors ${
                hasReacted
                  ? 'bg-blue-100 border-blue-400'
                  : 'bg-gray-100 border-gray-300 hover:bg-gray-200'
              }`}
              title="Click to view reactions, double-click to toggle yours"
            >
              <span>{emoji}</span>
              {emojiReactions.length > 1 && <span className="text-gray-600">{emojiReactions.length}</span>}
            </button>

            {openEmoji === emoji && (
              <div className="absolute left-0 bottom-full mb-1 z-40 w-56 rounded-xl border-2 border-black bg-white p-2 shadow-brutal-sm">
                <div className="mb-1 flex items-center justify-between border-b border-gray-200 pb-1">
                  <span className="font-bold">{emoji}</span>
                  <span className="text-xs font-bold text-gray-500">{emojiReactions.length} reaction{emojiReactions.length > 1 ? 's' : ''}</span>
                </div>
                <div className="max-h-40 overflow-y-auto space-y-1">
                  {emojiReactions.map((reaction) => (
                    <div key={`${reaction.userId}-${reaction.createdAt}`} className="truncate text-xs font-medium text-gray-700">
                      {reaction.userId === currentUserId ? 'You' : reaction.userDisplayName || 'Unknown user'}
                    </div>
                  ))}
                </div>
                <button
                  onClick={() => {
                    onReactionClick(emoji);
                    setOpenEmoji(null);
                  }}
                  className="mt-2 w-full rounded-lg border-2 border-black bg-yellow-100 px-2 py-1 text-xs font-bold hover:bg-yellow-200"
                >
                  {hasReacted ? 'Remove my reaction' : 'Add my reaction'}
                </button>
              </div>
            )}
          </div>
        );
      })}
    </div>
  );
};

export default ReactionPicker;
