import React, { type Dispatch, type SetStateAction } from 'react';
import { useNavigate } from 'react-router-dom';
import { Archive, MessageSquare, Settings, X, Users, Radio } from 'lucide-react';
import Avatar from './Avatar';
import { ConversationListSkeleton } from './LoadingSkeleton';
import { ConnectionBanner } from './ConnectionBanner';
import { SwipeableConversation } from './SwipeableConversation';
import type { ConversationListItem, User } from '../types';

interface ConversationSidebarProps {
  user: User | null;
  conversations: ConversationListItem[];
  currentConversationId: string | null;
  searchQuery: string;
  searchResults: User[];
  showSearch: boolean;
  loadingConversations: boolean;
  isSidebarCollapsed: boolean;
  isMobileSidebarOpen: boolean;
  setIsMobileSidebarOpen: Dispatch<SetStateAction<boolean>>;
  setIsSidebarCollapsed: Dispatch<SetStateAction<boolean>>;
  setShowSearch: Dispatch<SetStateAction<boolean>>;
  setShowCreateGroup: Dispatch<SetStateAction<boolean>>;
  setShowCreateChannel: Dispatch<SetStateAction<boolean>>;
  handleLogout: () => void;
  handleExploreChannels: () => void;
  handleSearch: (query: string) => void;
  handleStartConversation: (user: User) => void;
  archiveConversation: (id: string) => Promise<void>;
  setCurrentConversation: (id: string | null) => Promise<void>;
  conversationUser: (conv: ConversationListItem) => User | null | undefined;
}

// Left conversation sidebar (header, user info, search, create buttons, and the
// conversation/search-result list), extracted verbatim from ChatPage. State stays
// owned by the parent; navigation is local via useNavigate.
export const ConversationSidebar: React.FC<ConversationSidebarProps> = ({
  user,
  conversations,
  currentConversationId,
  searchQuery,
  searchResults,
  showSearch,
  loadingConversations,
  isSidebarCollapsed,
  isMobileSidebarOpen,
  setIsMobileSidebarOpen,
  setIsSidebarCollapsed,
  setShowSearch,
  setShowCreateGroup,
  setShowCreateChannel,
  handleLogout,
  handleExploreChannels,
  handleSearch,
  handleStartConversation,
  archiveConversation,
  setCurrentConversation,
  conversationUser,
}) => {
  const navigate = useNavigate();

  const confirmArchive = (conversation: ConversationListItem) => {
    const displayName = conversationUser(conversation)?.displayName
      || 'this conversation';
    if (window.confirm(
      `Hide ${displayName} from your chat list? It will return when a new message arrives.`
    )) {
      void archiveConversation(conversation.id);
    }
  };

  return (
      <div className={`
        w-full border-r-4 border-black bg-white flex flex-col
        fixed inset-y-0 left-0 z-50
        transition-all duration-300 ease-in-out
        ${isMobileSidebarOpen ? 'translate-x-0' : '-translate-x-full'}
        ${isSidebarCollapsed 
          ? 'sm:-translate-x-full sm:w-0 sm:border-0 sm:opacity-0 sm:pointer-events-none' 
          : 'sm:translate-x-0 sm:w-80 lg:sm:w-96 sm:opacity-100 sm:relative sm:z-auto'}
      `}>
        {/* On a phone the open list covers the banner of the chat area */}
        {isMobileSidebarOpen && <div className="sm:hidden"><ConnectionBanner /></div>}
        <div className="p-3 sm:p-4 flex flex-col flex-1 min-h-0">
          {/* Header */}
          <div className="mb-3 sm:mb-4">
            <div className="flex items-center justify-between mb-3 sm:mb-4">
              <h2 className="text-xl sm:text-2xl lg:text-3xl font-black flex items-center gap-2 sm:gap-3">
                <MessageSquare size={24} strokeWidth={3} className="sm:w-8 sm:h-8" />
                Chats
              </h2>
              <div className="flex gap-1.5 sm:gap-2">
                <button
                  onClick={() => navigate('/settings')}
                  className="brutal-btn-white p-1.5 sm:p-2"
                  title="Settings"
                >
                  <Settings size={18} strokeWidth={2.5} className="sm:w-5 sm:h-5" />
                </button>
                <button
                  onClick={handleLogout}
                  className="brutal-btn-danger text-xs sm:text-sm px-2 sm:px-3 py-1.5 sm:py-2"
                >
                  Logout
                </button>
                {/* Close sidebar button - Works for both mobile overlay and desktop sidebar */}
                <button
                  onClick={() => {
                    setIsMobileSidebarOpen(false);
                    setIsSidebarCollapsed(true);
                  }}
                  className="brutal-btn-white p-1.5 sm:p-2"
                  title="Close"
                >
                  <X size={18} strokeWidth={2.5} />
                </button>
              </div>
            </div>

          {/* User Info */}
          <div 
            onClick={() => navigate('/profile')}
            className="brutal-card-secondary p-2.5 sm:p-3 mb-3 sm:mb-4 cursor-pointer hover:shadow-brutal-hover transition-all"
            title="View Profile"
          >
            <div className="flex items-center gap-2 sm:gap-3">
              <Avatar user={user} size="md" />
              <div className="flex-1 min-w-0">
                <p className="font-bold text-base sm:text-lg truncate">{user?.displayName}</p>
                <p className="text-sm text-gray-600 font-medium">{user?.phoneNumber}</p>
              </div>
            </div>
          </div>

          {/* Search Button */}
          <button
            onClick={() => setShowSearch(!showSearch)}
            className="brutal-btn-primary w-full mb-3 sm:mb-4 text-sm sm:text-base py-2.5 sm:py-3"
          >
            {showSearch ? '← Back to Chats' : '+ New Chat'}
          </button>
          {!showSearch && (
            <div className="grid grid-cols-2 gap-2 mb-3 sm:mb-4">
              <button onClick={() => setShowCreateGroup(true)} className="brutal-btn-white text-xs sm:text-sm py-2 flex items-center justify-center gap-2">
                <Users size={16} /> Group
              </button>
              <button onClick={() => setShowCreateChannel(true)} className="brutal-btn-white text-xs sm:text-sm py-2 flex items-center justify-center gap-2">
                <Radio size={16} /> Channel
              </button>
              <button onClick={handleExploreChannels} className="brutal-btn-white col-span-2 text-xs sm:text-sm py-2">
                Explore channels
              </button>
            </div>
          )}

          {/* Search */}
          {showSearch && (
            <div className="mb-3 sm:mb-4">
              <input
                type="text"
                value={searchQuery}
                onChange={(e) => handleSearch(e.target.value)}
                placeholder="Search users..."
                className="brutal-input w-full text-sm sm:text-base"
              />
            </div>
          )}
          </div>

        {/* Conversations or Search Results */}
        <div className="flex-1 overflow-y-auto">
          {showSearch ? (
            <div>
              {searchResults.length > 0 ? (
                searchResults.map((result) => (
                  <div
                    key={result.id}
                    onClick={() => handleStartConversation(result)}
                    className="conversation-item"
                  >
                    <div className="flex items-center gap-2.5 sm:gap-3">
                      <Avatar user={result} size="md" />
                      <div className="flex-1 min-w-0">
                        <p className="font-bold text-base sm:text-lg truncate">{result.displayName}</p>
                        <p className="text-xs sm:text-sm text-gray-600 font-medium truncate">{result.phoneNumber}</p>
                      </div>
                    </div>
                  </div>
                ))
              ) : searchQuery.length >= 2 ? (
                <p className="text-center text-gray-500 font-bold">No users found</p>
              ) : (
                <p className="text-center text-gray-500 font-bold">Type to search...</p>
              )}
            </div>
          ) : loadingConversations ? (
            <ConversationListSkeleton />
          ) : conversations.length > 0 ? (
            conversations.map((conv) => (
              <SwipeableConversation
                key={conv.id}
                onArchive={() => confirmArchive(conv)}
              >
                <div
                  onClick={() => {
                    setCurrentConversation(conv.id);
                    setIsMobileSidebarOpen(false);
                  }}
                  className={`conversation-item group ${conv.id === currentConversationId ? 'active' : ''}`}
                >
                  <div className="flex items-center gap-2.5 sm:gap-3">
                    <Avatar user={conversationUser(conv)} size="md" fallbackColor={conv.type === 'Channel' ? '#BFDBFE' : conv.type === 'Group' ? '#BBF7D0' : '#FCA5A5'} />
                  <div className="flex-1 min-w-0">
                    <div className="flex items-center justify-between gap-2 mb-0.5 sm:mb-1">
                      <p className="font-bold text-base sm:text-lg truncate">{conversationUser(conv)?.displayName}</p>
                      <div className="flex items-center gap-2">
                        {conv.unreadCount > 0 && (
                          <span className="brutal-badge-danger text-xs px-1.5 sm:px-2">
                            {conv.unreadCount}
                          </span>
                        )}
                        <button
                          type="button"
                          aria-label={`Hide conversation with ${conversationUser(conv)?.displayName || 'this conversation'}`}
                          title="Hide conversation"
                          onClick={(event) => {
                            event.stopPropagation();
                            confirmArchive(conv);
                          }}
                          className="hidden sm:inline-flex p-1 border-2 border-black bg-amber-300 opacity-0 group-hover:opacity-100 focus:opacity-100 transition-opacity"
                        >
                          <Archive size={16} strokeWidth={2.5} />
                        </button>
                      </div>
                    </div>
                    {conv.lastMessage && (
                      <p className="text-xs sm:text-sm text-gray-600 font-medium truncate">
                        {conv.lastMessage.senderId === user?.id ? 'You: ' : ''}
                        {conv.lastMessage.isDeletedForEveryone
                          ? <span className="italic">Tin nhắn đã thu hồi</span>
                          : conv.lastMessage.content
                            ? conv.lastMessage.content
                            : conv.lastMessage.type === 'image' ? '[Hình ảnh]'
                            : conv.lastMessage.type === 'video' ? '[Video]'
                            : conv.lastMessage.type === 'voice' ? '[Tin nhắn thoại]'
                            : conv.lastMessage.type === 'sticker' ? '[Sticker]'
                            : conv.lastMessage.type === 'gif' ? '[GIF]'
                            : conv.lastMessage.type === 'file' ? `[Tệp] ${conv.lastMessage.metadata?.fileName || ''}`
                            : ''}
                      </p>
                    )}
                  </div>
                </div>
                </div>
              </SwipeableConversation>
            ))
          ) : (
            <div className="text-center py-8">
              <div className="flex justify-center mb-2">
                <MessageSquare size={48} strokeWidth={2.5} className="text-gray-400" />
              </div>
              <p className="font-bold text-gray-600">No conversations yet</p>
              <p className="text-sm text-gray-500 font-medium">Start a new chat!</p>
            </div>
          )}
        </div>
        </div>
      </div>
  );
};
