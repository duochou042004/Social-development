import React, { useState } from 'react';
import { Reply, Copy, Forward, Pencil, Trash2, Smile, Pin } from 'lucide-react';
import type { EmojiClickData, Theme } from 'emoji-picker-react';
import { LazyEmojiPicker } from './LazyEmojiPicker';
import type { Message } from '../types';

interface MessageContextMenuProps {
  message: Message;
  isOwnMessage: boolean;
  position: { x: number; y: number };
  onClose: () => void;
  onReply: () => void;
  onEdit: () => void;
  onDelete: (deleteForEveryone: boolean) => void;
  onForward: () => void;
  onReact: (emoji: string) => void;
  onCopy: () => void;
  onPin?: () => void;
  canPin?: boolean;
}

const QUICK_REACTIONS = ['❤️', '👍', '😂', '😮', '😢', '🙏'];

export const MessageContextMenu: React.FC<MessageContextMenuProps> = ({
  message,
  isOwnMessage,
  position,
  onClose,
  onReply,
  onEdit,
  onDelete,
  onForward,
  onReact,
  onCopy,
  onPin,
  canPin = false,
}) => {
  const [showDeleteConfirm, setShowDeleteConfirm] = useState(false);
  const [showFullReactionPicker, setShowFullReactionPicker] = useState(false);

  // Check if within edit window (15 minutes)
  const canEdit = isOwnMessage && 
    message.type === 'text' && 
    !message.isDeletedForEveryone &&
    (Date.now() - new Date(message.createdAt).getTime()) < 15 * 60 * 1000;

  // Check if can delete for everyone (1 hour for own messages)
  const canDeleteForEveryone = isOwnMessage && 
    !message.isDeletedForEveryone &&
    (Date.now() - new Date(message.createdAt).getTime()) < 60 * 60 * 1000;

  return (
    <>
      {/* Backdrop */}
      <div
        className="fixed inset-0 z-40"
        onClick={onClose}
      />

      {/* Context Menu */}
      <div
        className="fixed z-50 bg-white border-3 border-black rounded-xl shadow-brutal-sm p-2 min-w-[180px]"
        style={{
          left: Math.min(position.x, window.innerWidth - 200),
          top: Math.min(position.y, window.innerHeight - 350),
        }}
      >
        {/* Quick Reactions */}
        <div className="flex gap-1 p-2 border-b-2 border-gray-200 mb-2">
          {QUICK_REACTIONS.map((emoji) => (
            <button
              key={emoji}
              onClick={() => {
                onReact(emoji);
                onClose();
              }}
              className="text-xl p-1 hover:bg-yellow-100 rounded-lg transition-colors"
            >
              {emoji}
            </button>
          ))}
          <button
            onClick={() => setShowFullReactionPicker(true)}
            className="p-1 hover:bg-gray-100 rounded-lg transition-colors text-gray-500"
            title="More reactions"
          >
            <Smile size={18} />
          </button>
        </div>

        {showFullReactionPicker && (
          <div className="mb-2 border-b-2 border-gray-200 pb-2">
            <LazyEmojiPicker
              onEmojiClick={(emojiData: EmojiClickData) => {
                onReact(emojiData.emoji);
                onClose();
              }}
              theme={'light' as Theme}
              width={320}
              height={360}
              searchPlaceholder="Search emoji..."
              previewConfig={{ showPreview: false }}
            />
          </div>
        )}

        {/* Menu Items */}
        <div className="space-y-1">
          <MenuItem
            icon={<Reply size={16} />}
            label="Reply"
            onClick={() => {
              onReply();
              onClose();
            }}
          />

          {message.type === 'text' && message.content && (
            <MenuItem
              icon={<Copy size={16} />}
              label="Copy"
              onClick={() => {
                onCopy();
                onClose();
              }}
            />
          )}

          <MenuItem
            icon={<Forward size={16} />}
            label="Forward"
            onClick={() => {
              onForward();
              onClose();
            }}
          />

          {canPin && onPin && (
            <MenuItem
              icon={<Pin size={16} />}
              label={message.isPinned ? 'Pinned' : 'Pin message'}
              onClick={() => {
                onPin();
                onClose();
              }}
            />
          )}

          {canEdit && (
            <MenuItem
              icon={<Pencil size={16} />}
              label="Edit"
              onClick={() => {
                onEdit();
                onClose();
              }}
            />
          )}

          <div className="border-t-2 border-gray-200 my-1" />

          {showDeleteConfirm ? (
            <div className="p-2 space-y-2">
              <p className="text-sm text-gray-600">Delete message?</p>
              <button
                onClick={() => {
                  onDelete(false);
                  onClose();
                }}
                className="w-full text-left px-3 py-2 text-sm bg-gray-100 hover:bg-gray-200 rounded-lg"
              >
                Delete for me
              </button>
              {canDeleteForEveryone && (
                <button
                  onClick={() => {
                    onDelete(true);
                    onClose();
                  }}
                  className="w-full text-left px-3 py-2 text-sm bg-red-100 hover:bg-red-200 text-red-600 rounded-lg"
                >
                  Delete for everyone
                </button>
              )}
              <button
                onClick={() => setShowDeleteConfirm(false)}
                className="w-full text-center px-3 py-1 text-sm text-gray-500"
              >
                Cancel
              </button>
            </div>
          ) : (
            <MenuItem
              icon={<Trash2 size={16} />}
              label="Delete"
              danger
              onClick={() => setShowDeleteConfirm(true)}
            />
          )}
        </div>
      </div>
    </>
  );
};

interface MenuItemProps {
  icon: React.ReactNode;
  label: string;
  danger?: boolean;
  onClick: () => void;
}

const MenuItem: React.FC<MenuItemProps> = ({ icon, label, danger, onClick }) => (
  <button
    onClick={onClick}
    className={`w-full flex items-center gap-2 px-3 py-2 rounded-lg transition-colors ${
      danger
        ? 'text-red-600 hover:bg-red-50'
        : 'text-gray-700 hover:bg-gray-100'
    }`}
  >
    <span className="flex-shrink-0">{icon}</span>
    <span className="text-sm font-medium">{label}</span>
  </button>
);

export default MessageContextMenu;
