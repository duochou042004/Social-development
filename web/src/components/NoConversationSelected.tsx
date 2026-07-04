import React from 'react';
import { Menu, MessageSquare } from 'lucide-react';

interface NoConversationSelectedProps {
  onOpenSidebar: () => void;
}

// Empty state shown in the chat area when no conversation is selected.
// Extracted from ChatPage; purely presentational.
export const NoConversationSelected: React.FC<NoConversationSelectedProps> = ({ onOpenSidebar }) => (
  <div className="flex-1 flex flex-col items-center justify-center p-4">
    {/* Menu button when no conversation selected - helps users find sidebar */}
    <button
      onClick={onOpenSidebar}
      className="brutal-btn-primary px-6 py-3 mb-8 flex items-center gap-3"
      title="Open sidebar to view chats"
    >
      <Menu size={24} strokeWidth={2.5} />
      <span>Open Chats</span>
    </button>
    <div className="text-center">
      <div className="flex justify-center mb-4">
        <MessageSquare size={80} strokeWidth={2.5} className="text-gray-400" />
      </div>
      <h2 className="text-2xl sm:text-3xl font-black mb-2">Select a chat</h2>
      <p className="text-base sm:text-lg font-bold text-gray-600">Choose a conversation to start messaging</p>
    </div>
  </div>
);
