import React from 'react';
import { X } from 'lucide-react';
import Avatar from './Avatar';
import type { ConversationListItem } from '../types';

interface ForwardMessageModalProps {
  open: boolean;
  conversations: ConversationListItem[];
  currentConversationId: string | null;
  comment: string;
  onCommentChange: (value: string) => void;
  selectedTargets: Set<string>;
  onToggleTarget: (id: string) => void;
  onClose: () => void;
  onSubmit: () => void;
}

// "Forward message" modal, extracted from ChatPage as a presentational component
// (all state is owned by the parent). Renders null when closed.
export const ForwardMessageModal: React.FC<ForwardMessageModalProps> = ({
  open,
  conversations,
  currentConversationId,
  comment,
  onCommentChange,
  selectedTargets,
  onToggleTarget,
  onClose,
  onSubmit,
}) => {
  if (!open) return null;

  return (
    <div className="fixed inset-0 z-50 bg-black/50 flex items-center justify-center p-4">
      <div className="brutal-card bg-white w-full max-w-md max-h-[80vh] overflow-hidden flex flex-col">
        <div className="p-4 border-b-4 border-black flex items-center justify-between">
          <h3 className="font-bold text-lg">Forward message</h3>
          <button onClick={onClose} className="text-gray-500 hover:text-black">
            <X size={24} />
          </button>
        </div>
        <div className="p-4 border-b-4 border-black space-y-3">
          <textarea
            value={comment}
            onChange={(e) => onCommentChange(e.target.value)}
            placeholder="Add a comment (optional)..."
            className="brutal-input w-full resize-none min-h-[76px] text-sm"
            maxLength={1000}
          />
          <p className="text-xs font-bold text-gray-500">Select one or more conversations</p>
        </div>
        <div className="flex-1 overflow-y-auto p-4 space-y-2">
          {conversations.filter((c) => c.id !== currentConversationId).map((conv) => (
            <button
              key={conv.id}
              onClick={() => onToggleTarget(conv.id)}
              className={`w-full flex items-center gap-3 p-3 rounded-xl border-2 border-black transition-colors ${
                selectedTargets.has(conv.id) ? 'bg-yellow-200' : 'hover:bg-yellow-100'
              }`}
            >
              <span className={`w-5 h-5 border-2 border-black rounded flex items-center justify-center ${
                selectedTargets.has(conv.id) ? 'bg-green-400' : 'bg-white'
              }`}>
                {selectedTargets.has(conv.id) ? '✓' : ''}
              </span>
              <Avatar user={conv.otherUser} size="md" />
              <span className="font-bold">{conv.otherUser?.displayName}</span>
            </button>
          ))}
        </div>
        <div className="p-4 border-t-4 border-black flex items-center justify-between gap-3">
          <span className="text-sm font-bold text-gray-600">{selectedTargets.size} selected</span>
          <button
            onClick={onSubmit}
            disabled={selectedTargets.size === 0}
            className="brutal-btn-primary px-5 py-2 disabled:opacity-50"
          >
            Forward
          </button>
        </div>
      </div>
    </div>
  );
};
