import React, { useEffect, useState, useRef, useCallback } from 'react';
import { useAuth, useChat } from '../contexts';
import { useNavigate } from 'react-router-dom';
import { Menu, Settings, X, MessageSquare, Send, Loader, Image, Mic, Clock, Check, CheckCheck, Reply as ReplyIcon, Pencil, ImageIcon, Video, FileText, Music, Forward, Search as SearchIcon, Smile, Sticker as StickerIcon, Users, Radio } from 'lucide-react';
import { apiService } from '../services';
import { 
  Avatar, 
  DateSeparator, 
  MessageContextMenu, 
  ReactionsDisplay, 
  MediaPicker, 
  VoiceRecorder, 
  ImageViewer,
  MediaMessageBubble,
  ConversationListSkeleton,
  MessageListSkeleton,
  ErrorToast,
  MessageSearch,
  SwipeableMessage,
  SwipeableConversation,
  GifPicker,
  StickerPicker
} from '../components';
import { groupMessagesByDate, formatMessageTime } from '../utils';
import type { User, Message, MessageMetadata, Channel } from '../types';

const ChatPage: React.FC = () => {
  const navigate = useNavigate();
  const { user, logout } = useAuth();
  const {
    conversations,
    currentConversationId,
    messages,
    typingUsers,
    loadingConversations,
    loadingMessages,
    loadConversations,
    replyingTo,
    error,
    setCurrentConversation,
    sendMessage,
    sendMediaMessage,
    sendTypingIndicator,
    createConversation,
    loadMoreMessages,
    editMessage,
    deleteMessage,
    addReaction,
    removeReaction,
    replyToMessage,
    cancelReply,
    forwardMessage,
    clearError,
  } = useChat();

  const [messageInput, setMessageInput] = useState('');
  const [searchQuery, setSearchQuery] = useState('');
  const [searchResults, setSearchResults] = useState<User[]>([]);
  const [showSearch, setShowSearch] = useState(false);
  const messagesEndRef = useRef<HTMLDivElement>(null);
  const messagesContainerRef = useRef<HTMLDivElement>(null);
  const typingTimeoutRef = useRef<number | undefined>(undefined);
  const [loadingMoreMessages, setLoadingMoreMessages] = useState(false);
  const [hasMoreMessages, setHasMoreMessages] = useState(true);
  const [isMobileSidebarOpen, setIsMobileSidebarOpen] = useState(false);
  const [isSidebarCollapsed, setIsSidebarCollapsed] = useState(true);
  const [showMoreOptions, setShowMoreOptions] = useState(false);

  // Initialize sidebar state based on screen size
  useEffect(() => {
    const handleResize = () => {
      if (window.innerWidth >= 640) {
        // Desktop - sidebar can be toggled, starts collapsed
        // Keep current isSidebarCollapsed state
      } else {
        // Mobile - always use overlay (isMobileSidebarOpen)
        // Ensure desktop collapse state is false on mobile
        setIsSidebarCollapsed(false);
      }
    };
    
    handleResize();
    window.addEventListener('resize', handleResize);
    return () => window.removeEventListener('resize', handleResize);
  }, []);
  
  // Phase 2 states
  const [contextMenu, setContextMenu] = useState<{ x: number; y: number; message: Message } | null>(null);
  const [showMediaPicker, setShowMediaPicker] = useState(false);
  const [showVoiceRecorder, setShowVoiceRecorder] = useState(false);
  const [showGifPicker, setShowGifPicker] = useState(false);
  const [showStickerPicker, setShowStickerPicker] = useState(false);
  const [viewingImage, setViewingImage] = useState<Message | null>(null);
  const [editingMessage, setEditingMessage] = useState<Message | null>(null);
  const [forwardingMessage, setForwardingMessage] = useState<Message | null>(null);
  const [toastMessage, setToastMessage] = useState<string | null>(null);
  const [showMessageSearch, setShowMessageSearch] = useState(false);
  const [searchHighlightedMessages, setSearchHighlightedMessages] = useState<Set<string>>(new Set());
  const [currentSearchQuery, setCurrentSearchQuery] = useState('');
  const [lastTap, setLastTap] = useState<{ messageId: string; time: number } | null>(null);
  const [forwardTargets, setForwardTargets] = useState<Set<string>>(new Set());
  const [forwardComment, setForwardComment] = useState('');
  const [showCreateGroup, setShowCreateGroup] = useState(false);
  const [showCreateChannel, setShowCreateChannel] = useState(false);
  const [showExploreChannels, setShowExploreChannels] = useState(false);
  const [groupName, setGroupName] = useState('');
  const [groupDescription, setGroupDescription] = useState('');
  const [selectedGroupMembers, setSelectedGroupMembers] = useState<User[]>([]);
  const [memberSearchQuery, setMemberSearchQuery] = useState('');
  const [memberSearchResults, setMemberSearchResults] = useState<User[]>([]);
  const [channelName, setChannelName] = useState('');
  const [channelDescription, setChannelDescription] = useState('');
  const [channelCategory, setChannelCategory] = useState('');
  const [channelIsPublic, setChannelIsPublic] = useState(true);
  const [channels, setChannels] = useState<Channel[]>([]);

  // Auto scroll to bottom when new messages arrive
  useEffect(() => {
    messagesEndRef.current?.scrollIntoView({ behavior: 'smooth' });
  }, [messages]);

  // Reset hasMoreMessages when conversation changes
  useEffect(() => {
    setHasMoreMessages(true);
  }, [currentConversationId]);

  // Infinite scroll handler
  const handleScroll = useCallback(async () => {
    const container = messagesContainerRef.current;
    if (!container || !currentConversationId || loadingMoreMessages || !hasMoreMessages) return;

    // Check if scrolled to top (with 50px threshold)
    if (container.scrollTop < 50) {
      setLoadingMoreMessages(true);
      const previousScrollHeight = container.scrollHeight;
      const previousScrollTop = container.scrollTop;

      const hasMore = await loadMoreMessages(currentConversationId);
      setHasMoreMessages(hasMore);

      // Maintain scroll position
      setTimeout(() => {
        if (container) {
          const newScrollHeight = container.scrollHeight;
          container.scrollTop = previousScrollTop + (newScrollHeight - previousScrollHeight);
        }
        setLoadingMoreMessages(false);
      }, 100);
    }
  }, [currentConversationId, loadingMoreMessages, hasMoreMessages, loadMoreMessages]);

  const handleSearch = async (query: string) => {
    setSearchQuery(query);
    if (query.length >= 2) {
      try {
        const results = await apiService.searchUsers(query);
        setSearchResults(results);
      } catch (error) {
        console.error('Search failed:', error);
      }
    } else {
      setSearchResults([]);
    }
  };

  const handleStartConversation = async (otherUser: User) => {
    try {
      // Use the createConversation from context which handles real-time updates
      const conversationId = await createConversation(otherUser.id);
      setCurrentConversation(conversationId);
      setShowSearch(false);
      setSearchQuery('');
      setSearchResults([]);
    } catch (error) {
      console.error('Failed to create conversation:', error);
    }
  };

  const conversationUser = (conv: typeof conversations[number] | undefined): User | null => {
    if (!conv) return null;
    if (conv.type === 'Group' || conv.type === 'Channel') {
      return {
        id: conv.groupId || conv.id,
        phoneNumber: conv.type === 'Channel' ? `${conv.memberCount || 0} subscribers` : `${conv.memberCount || 0} members`,
        displayName: conv.groupName || (conv.type === 'Channel' ? 'Channel' : 'Group'),
        avatarUrl: conv.groupAvatarUrl,
        createdAt: conv.createdAt
      };
    }

    return conv.otherUser || null;
  };

  const getMessageSender = (message: Message): User | undefined => {
    if (!message.senderDisplayName && !message.senderAvatarUrl) return undefined;
    return {
      id: message.senderId,
      phoneNumber: '',
      displayName: message.senderDisplayName || 'Member',
      avatarUrl: message.senderAvatarUrl,
      createdAt: message.createdAt
    };
  };

  const handleMemberSearch = async (query: string) => {
    setMemberSearchQuery(query);
    if (query.length < 2) {
      setMemberSearchResults([]);
      return;
    }

    const results = await apiService.searchUsers(query);
    setMemberSearchResults(results.filter(result => result.id !== user?.id && !selectedGroupMembers.some(member => member.id === result.id)));
  };

  const handleCreateGroup = async () => {
    if (!groupName.trim()) return;
    const group = await apiService.createGroup({
      name: groupName.trim(),
      description: groupDescription.trim() || undefined,
      memberIds: selectedGroupMembers.map(member => member.id)
    });
    await loadConversations();
    await setCurrentConversation(group.conversationId);
    setShowCreateGroup(false);
    setGroupName('');
    setGroupDescription('');
    setSelectedGroupMembers([]);
    setMemberSearchQuery('');
    setMemberSearchResults([]);
  };

  const handleCreateChannel = async () => {
    if (!channelName.trim()) return;
    const channel = await apiService.createChannel({
      name: channelName.trim(),
      description: channelDescription.trim() || undefined,
      category: channelCategory.trim() || undefined,
      isPublic: channelIsPublic
    });
    await loadConversations();
    await setCurrentConversation(channel.conversationId);
    setShowCreateChannel(false);
    setChannelName('');
    setChannelDescription('');
    setChannelCategory('');
    setChannelIsPublic(true);
  };

  const handleExploreChannels = async () => {
    const result = await apiService.exploreChannels();
    setChannels(result);
    setShowExploreChannels(true);
  };

  const handleSubscribeChannel = async (channel: Channel) => {
    await apiService.subscribeChannel(channel.id);
    await loadConversations();
    setChannels(prev => prev.map(item => item.id === channel.id ? { ...item, isSubscribed: true, subscriberCount: item.subscriberCount + 1 } : item));
  };

  const handleSendMessage = async (e?: React.FormEvent) => {
    e?.preventDefault();
    if (!messageInput.trim() || !currentConversationId) return;

    try {
      if (editingMessage) {
        await editMessage(editingMessage.id, messageInput);
        setEditingMessage(null);
      } else {
        const mentions = await buildMentions(messageInput);
        await sendMessage(currentConversationId, messageInput, replyingTo?.id, mentions);
      }
      setMessageInput('');
    } catch (error) {
      console.error('Failed to send message:', error);
    }
  };

  const buildMentions = async (content: string): Promise<string[]> => {
    if (!currentConversation?.groupId || !/@/i.test(content)) return [];

    const members = await apiService.getGroupMembers(currentConversation.groupId, 0, 100);
    if (content.toLowerCase().includes('@all')) {
      return members.map(member => member.userId).filter(id => id !== user?.id);
    }

    const lowerContent = content.toLowerCase();
    return members
      .filter(member => lowerContent.includes(`@${member.displayName.toLowerCase()}`))
      .map(member => member.userId);
  };

  const handleKeyDown = (e: React.KeyboardEvent<HTMLTextAreaElement>) => {
    if (e.key === 'Enter' && !e.shiftKey) {
      e.preventDefault();
      handleSendMessage();
    }
  };

  const handleTyping = () => {
    if (!currentConversationId) return;

    sendTypingIndicator(currentConversationId, true);

    if (typingTimeoutRef.current) {
      clearTimeout(typingTimeoutRef.current);
    }

    typingTimeoutRef.current = setTimeout(() => {
      sendTypingIndicator(currentConversationId, false);
    }, 3000);
  };

  const handleLogout = async () => {
    await logout();
    navigate('/login');
  };

  // Phase 2 handlers
  const handleContextMenu = (e: React.MouseEvent, message: Message) => {
    e.preventDefault();
    setContextMenu({ x: e.clientX, y: e.clientY, message });
  };

  const handleCloseContextMenu = () => {
    setContextMenu(null);
  };

  const handleReply = (message: Message) => {
    replyToMessage(message);
    handleCloseContextMenu();
  };

  const handleEdit = (message: Message) => {
    setEditingMessage(message);
    setMessageInput(message.content || '');
    handleCloseContextMenu();
  };

  const handleCancelEdit = () => {
    setEditingMessage(null);
    setMessageInput('');
  };

  const handleForward = (message: Message) => {
    setForwardingMessage(message);
    setForwardTargets(new Set());
    setForwardComment('');
    handleCloseContextMenu();
  };

  const toggleForwardTarget = (conversationId: string) => {
    setForwardTargets((prev) => {
      const next = new Set(prev);
      if (next.has(conversationId)) {
        next.delete(conversationId);
      } else {
        next.add(conversationId);
      }
      return next;
    });
  };

  const handleSubmitForward = async () => {
    if (!forwardingMessage || forwardTargets.size === 0) return;

    try {
      await forwardMessage(forwardingMessage.id, Array.from(forwardTargets), forwardComment.trim() || undefined);
      setToastMessage(`Message forwarded to ${forwardTargets.size} conversation${forwardTargets.size > 1 ? 's' : ''}`);
      setForwardingMessage(null);
      setForwardTargets(new Set());
      setForwardComment('');
      setTimeout(() => setToastMessage(null), 3000);
    } catch {
      setToastMessage('Failed to forward message');
      setTimeout(() => setToastMessage(null), 3000);
    }
  };

  const handleMessageSearchResults = (results: Message[], query: string) => {
    setSearchHighlightedMessages(new Set(results.map(m => m.id)));
    setCurrentSearchQuery(query);
  };

  const escapeRegExp = (value: string) => {
    return value.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  };

  const handleJumpToMessage = (messageId: string) => {
    const messageElement = document.getElementById(`message-${messageId}`);
    if (messageElement) {
      messageElement.scrollIntoView({ behavior: 'smooth', block: 'center' });
      // Flash highlight
      messageElement.classList.add('flash-highlight');
      setTimeout(() => messageElement.classList.remove('flash-highlight'), 2000);
    }
  };

  const highlightText = (text: string, query: string): React.ReactNode => {
    if (!query) return text;
    const parts = text.split(new RegExp(`(${escapeRegExp(query)})`, 'gi'));
    return parts.map((part, index) => 
      part.toLowerCase() === query.toLowerCase() 
        ? <mark key={index} className="bg-yellow-300 font-bold">{part}</mark>
        : <React.Fragment key={index}>{part}</React.Fragment>
    );
  };

  const renderMessageText = (message: Message): React.ReactNode => {
    const content = message.content || '';
    if (searchHighlightedMessages.has(message.id) && currentSearchQuery) {
      return highlightText(content, currentSearchQuery);
    }

    if (message.mentions?.includes(user?.id || '') || content.toLowerCase().includes('@all')) {
      const parts = content.split(/(@all|@[^\s]+)/gi);
      return parts.map((part, index) => part.startsWith('@')
        ? <mark key={index} className="bg-blue-200 text-blue-900 font-black rounded px-1">{part}</mark>
        : <React.Fragment key={index}>{part}</React.Fragment>
      );
    }

    return content;
  };

  const handleReaction = async (messageId: string, emoji: string) => {
    // Check if user already reacted with this emoji
    const message = messages.find(m => m.id === messageId);
    const existingReaction = message?.reactions?.find(r => r.userId === user?.id && r.emoji === emoji);
    
    if (existingReaction) {
      await removeReaction(messageId, emoji);
    } else {
      await addReaction(messageId, emoji);
    }
  };

  const handleDoubleTap = (messageId: string) => {
    const now = Date.now();
    
    if (lastTap && lastTap.messageId === messageId && now - lastTap.time < 300) {
      // Double tap detected - quick react with ❤️
      handleReaction(messageId, '❤️');
      setLastTap(null);
      
      // Show visual feedback
      setToastMessage('Quick reacted with ❤️');
      setTimeout(() => setToastMessage(null), 1500);
    } else {
      setLastTap({ messageId, time: now });
    }
  };

  const handleMediaSelected = async (type: string, mediaUrl: string, thumbnailUrl?: string, metadata?: MessageMetadata) => {
    if (!currentConversationId) return;
    await sendMediaMessage(currentConversationId, type, mediaUrl, thumbnailUrl, metadata);
    setShowMediaPicker(false);
  };

  const handleVoiceRecorded = async (mediaUrl: string, metadata: MessageMetadata) => {
    if (!currentConversationId) return;
    await sendMediaMessage(currentConversationId, 'voice', mediaUrl, undefined, metadata);
    setShowVoiceRecorder(false);
  };

  const handleGifSelected = async (gifUrl: string) => {
    if (!currentConversationId) return;
    await sendMediaMessage(currentConversationId, 'gif', gifUrl);
    setShowGifPicker(false);
  };

  const handleStickerSelected = async (stickerUrl: string) => {
    if (!currentConversationId) return;
    await sendMediaMessage(currentConversationId, 'sticker', stickerUrl);
    setShowStickerPicker(false);
  };

  const currentConversation = conversations.find((c) => c.id === currentConversationId);
  const canSendInCurrentConversation = currentConversation?.type !== 'Channel' || currentConversation.currentUserRole === 'Owner' || currentConversation.currentUserRole === 'Admin';
  const typingUsersInCurrentConv = currentConversationId
    ? typingUsers.get(currentConversationId) || []
    : [];

  return (
    <div className="min-h-screen flex relative">
      {/* Mobile Overlay */}
      {isMobileSidebarOpen && (
        <div 
          className="fixed inset-0 bg-black bg-opacity-50 z-40"
          onClick={() => setIsMobileSidebarOpen(false)}
        />
      )}

      {/* Sidebar - Conversations List */}
      <div className={`
        w-full border-r-4 border-black bg-white flex flex-col
        fixed inset-y-0 left-0 z-50
        transition-all duration-300 ease-in-out
        ${isMobileSidebarOpen ? 'translate-x-0' : '-translate-x-full'}
        ${isSidebarCollapsed 
          ? 'sm:-translate-x-full sm:w-0 sm:border-0 sm:opacity-0 sm:pointer-events-none' 
          : 'sm:translate-x-0 sm:w-80 lg:sm:w-96 sm:opacity-100 sm:relative sm:z-auto'}
      `}>
        <div className="p-3 sm:p-4 flex flex-col h-full">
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
                conversationId={conv.id}
                onSwipeLeft={() => {
                  if (window.confirm(`Delete conversation with ${conversationUser(conv)?.displayName}?`)) {
                    // TODO: Implement delete conversation API
                    console.log('Delete conversation:', conv.id);
                  }
                }}
              >
                <div
                  onClick={() => {
                    setCurrentConversation(conv.id);
                    setIsMobileSidebarOpen(false);
                  }}
                  className={`conversation-item ${conv.id === currentConversationId ? 'active' : ''}`}
                >
                  <div className="flex items-center gap-2.5 sm:gap-3">
                    <Avatar user={conversationUser(conv)} size="md" fallbackColor={conv.type === 'Channel' ? '#BFDBFE' : conv.type === 'Group' ? '#BBF7D0' : '#FCA5A5'} />
                  <div className="flex-1 min-w-0">
                    <div className="flex items-center justify-between mb-0.5 sm:mb-1">
                      <p className="font-bold text-base sm:text-lg truncate">{conversationUser(conv)?.displayName}</p>
                      {conv.unreadCount > 0 && (
                        <span className="brutal-badge-danger text-xs px-1.5 sm:px-2">
                          {conv.unreadCount}
                        </span>
                      )}
                    </div>
                    {conv.lastMessage && (
                      <p className="text-xs sm:text-sm text-gray-600 font-medium truncate">
                        {conv.lastMessage.senderId === user?.id ? 'You: ' : ''}
                        {conv.lastMessage.content}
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

      {/* Main Chat Area */}
      <div className="flex-1 flex flex-col w-full h-screen">
        {currentConversationId && currentConversation ? (
          <>
            {/* Chat Header - Sticky at top */}
            <div className="border-b-4 border-black bg-[#FDE68A] p-3 sm:p-4 flex-shrink-0">
              <div className="flex items-center gap-2 sm:gap-3">
                {/* Menu button - Always visible for both mobile and desktop */}
                <button
                  onClick={() => {
                    if (window.innerWidth >= 640) {
                      // Desktop: toggle sidebar
                      setIsSidebarCollapsed(!isSidebarCollapsed);
                    } else {
                      // Mobile: open overlay
                      setIsMobileSidebarOpen(true);
                    }
                  }}
                  className="brutal-btn-white px-2.5 py-2"
                  title="Menu"
                >
                  <Menu size={20} strokeWidth={2.5} />
                </button>
                <div 
                  onClick={() => currentConversation.otherUser && navigate(`/profile/${currentConversation.otherUser.id}`)}
                  className="flex items-center gap-2 sm:gap-3 cursor-pointer hover:bg-[#FCD34D] transition-colors rounded-lg p-1.5 sm:p-2 -m-1.5 sm:-m-2 flex-1 min-w-0"
                >
                  <Avatar user={conversationUser(currentConversation)} size="md" fallbackColor={currentConversation.type === 'Channel' ? '#BFDBFE' : currentConversation.type === 'Group' ? '#BBF7D0' : '#FCA5A5'} />
                  <div className="flex-1 min-w-0">
                    <p className="font-bold text-base sm:text-xl truncate">{conversationUser(currentConversation)?.displayName}</p>
                    <p className="text-xs sm:text-sm font-medium text-gray-600 truncate">
                      {currentConversation.type === 'Group' || currentConversation.type === 'Channel'
                        ? `${currentConversation.memberCount || 0} ${currentConversation.type === 'Channel' ? 'subscribers' : 'members'} · ${currentConversation.currentUserRole || 'Member'}`
                        : currentConversation.otherUser?.phoneNumber}
                    </p>
                  </div>
                </div>
                <button
                  onClick={() => setShowMessageSearch(!showMessageSearch)}
                  className="brutal-btn-white px-2.5 py-2 sm:px-3 sm:py-2 flex-shrink-0"
                  title="Search Messages"
                >
                  <SearchIcon size={18} strokeWidth={2.5} className="sm:w-5 sm:h-5" />
                </button>
              </div>
            </div>

            {/* Message Search Bar */}
            {showMessageSearch && (
              <MessageSearch
                conversationId={currentConversationId}
                messages={messages}
                onSearchResults={handleMessageSearchResults}
                onJumpToMessage={handleJumpToMessage}
                onClose={() => {
                  setShowMessageSearch(false);
                  setSearchHighlightedMessages(new Set());
                  setCurrentSearchQuery('');
                }}
              />
            )}

            {/* Messages - Scrollable area */}
            <div 
              ref={messagesContainerRef}
              onScroll={handleScroll}
              className="flex-1 overflow-y-auto p-3 sm:p-6 space-y-4"
            >
              {loadingMoreMessages && (
                <div className="text-center">
                  <div className="brutal-badge-warning inline-block">Loading more...</div>
                </div>
              )}
              
              {loadingMessages ? (
                <MessageListSkeleton />
              ) : messages.length > 0 ? (
                <>
                  {groupMessagesByDate(messages).map((group, groupIndex) => (
                    <React.Fragment key={`group-${groupIndex}`}>
                      <DateSeparator date={group.date} />
                      {group.messages.map((message: Message) => {
                        const isOwn = message.senderId === user?.id;
                        const isDeleted = message.deletedForUsers?.includes(user?.id || '');
                        
                        if (isDeleted) {
                          return (
                            <div key={message.id} className={`flex ${isOwn ? 'justify-end' : 'justify-start'}`}>
                              <div className="message-bubble-deleted max-w-md italic text-gray-500">
                                This message was deleted
                              </div>
                            </div>
                          );
                        }

                        return (
                          <SwipeableMessage
                            key={message.id}
                            onSwipeRight={() => {
                              replyToMessage(message);
                              setToastMessage('Swipe to reply');
                              setTimeout(() => setToastMessage(null), 1500);
                            }}
                            onSwipeLeft={() => {
                              if (isOwn) {
                                if (window.confirm('Delete this message?')) {
                                  deleteMessage(message.id, false);
                                }
                              }
                            }}
                            enableRightSwipe={true}
                            enableLeftSwipe={isOwn}
                            isOwn={isOwn}
                          >
                          <div
                            id={`message-${message.id}`}
                            className={`flex ${isOwn ? 'justify-end' : 'justify-start'} group ${searchHighlightedMessages.has(message.id) ? 'search-highlight' : ''}`}
                            onContextMenu={(e) => handleContextMenu(e, message)}
                            onClick={() => handleDoubleTap(message.id)}
                          >
                            {!isOwn && (
                              <Avatar user={currentConversation.type === 'Group' || currentConversation.type === 'Channel' ? getMessageSender(message) : currentConversation.otherUser} size="sm" className="mr-2 mt-1" />
                            )}
                            <div className="relative">
                              <div
                                className={`${
                                  isOwn
                                    ? 'message-bubble-sent max-w-md'
                                    : 'message-bubble-received max-w-md'
                                } cursor-pointer select-none`}
                              >
                                {/* Forward indicator */}
                                {!isOwn && (currentConversation.type === 'Group' || currentConversation.type === 'Channel') && (
                                  <p className="text-xs font-black mb-1 text-blue-700">
                                    {getMessageSender(message)?.displayName || 'Member'}
                                  </p>
                                )}

                                {message.isSystemMessage && (
                                  <p className="text-center text-xs font-bold opacity-75 italic">{message.content}</p>
                                )}

                                {message.isForwarded && (
                                  <div className="flex items-center gap-1 mb-1 text-xs opacity-60 italic">
                                    <Forward size={12} />
                                    <span>Forwarded</span>
                                  </div>
                                )}
                                
                                {/* Reply indicator - inside bubble */}
                                {message.replyToMessageId && message.replyToMessage && (
                                  <button
                                    type="button"
                                    onClick={(e) => {
                                      e.stopPropagation();
                                      if (message.replyToMessageId) {
                                        handleJumpToMessage(message.replyToMessageId);
                                      }
                                    }}
                                    className={`block w-full text-left mb-2 pb-2 border-l-3 pl-2 hover:opacity-90 transition-opacity ${
                                    isOwn 
                                      ? 'border-white/40' 
                                      : 'border-gray-400'
                                  }`}>
                                    <div className="flex items-start gap-1.5 opacity-75">
                                      <ReplyIcon size={14} className="mt-0.5 flex-shrink-0" />
                                      <div className="flex-1 min-w-0">
                                        <p className="font-bold text-xs">
                                          {message.replyToMessage.senderId === user?.id ? 'You' : currentConversation.otherUser?.displayName}
                                        </p>
                                        <div className="flex items-center gap-1 mt-0.5">
                                          {message.replyToMessage.type === 'image' && (
                                            <>
                                              <ImageIcon size={12} className="flex-shrink-0" />
                                              <p className="truncate text-xs opacity-90">Photo</p>
                                            </>
                                          )}
                                          {message.replyToMessage.type === 'video' && (
                                            <>
                                              <Video size={12} className="flex-shrink-0" />
                                              <p className="truncate text-xs opacity-90">Video</p>
                                            </>
                                          )}
                                          {message.replyToMessage.type === 'voice' && (
                                            <>
                                              <Music size={12} className="flex-shrink-0" />
                                              <p className="truncate text-xs opacity-90">Voice message</p>
                                            </>
                                          )}
                                          {message.replyToMessage.type === 'file' && (
                                            <>
                                              <FileText size={12} className="flex-shrink-0" />
                                              <p className="truncate text-xs opacity-90">
                                                {message.replyToMessage.metadata?.fileName || 'File'}
                                              </p>
                                            </>
                                          )}
                                          {message.replyToMessage.type === 'text' && (
                                            <p className="truncate text-xs opacity-90">
                                              {message.replyToMessage.content || 'Message'}
                                            </p>
                                          )}
                                        </div>
                                      </div>
                                    </div>
                                  </button>
                                )}
                                
                                {/* Media content */}
                                {message.type !== 'text' && message.mediaUrl && (
                                  <div className="mb-2">
                                    <MediaMessageBubble 
                                      message={message} 
                                      isOwn={isOwn}
                                      onImageClick={(msg) => setViewingImage(msg)}
                                    />
                                  </div>
                                )}
                                
                                {/* Text content */}
                                {message.content && !message.isSystemMessage && (
                                  <p className="break-words">
                                    {renderMessageText(message)}
                                  </p>
                                )}
                                
                                <div className="flex items-center justify-between gap-2 mt-1">
                                  <p className="text-xs opacity-70 font-bold">
                                    {formatMessageTime(message.createdAt)}
                                    {message.isEdited && <span className="ml-1">(edited)</span>}
                                  </p>
                                  {isOwn && (
                                    <span className="text-xs font-bold flex items-center" title={
                                      message.status === 'pending' ? 'Pending' :
                                      message.status === 'sending' ? 'Đang gửi' :
                                      message.status === 'sent' ? 'Đã gửi' :
                                      message.status === 'delivered' ? 'Đã nhận' :
                                      message.status === 'read' ? 'Đã xem' : ''
                                    }>
                                      {message.status === 'pending' && <Clock size={12} className="text-orange-500" />}
                                      {message.status === 'sending' && <Clock size={12} className="text-gray-400" />}
                                      {message.status === 'sent' && <Check size={12} className="text-gray-400" />}
                                      {message.status === 'delivered' && <CheckCheck size={12} className="text-gray-600" />}
                                      {message.status === 'read' && <CheckCheck size={12} className="text-blue-500" />}
                                      {currentConversation.type === 'Channel' && typeof message.viewCount === 'number' && (
                                        <span className="ml-1 text-gray-600">{message.viewCount} views</span>
                                      )}
                                    </span>
                                  )}
                                </div>
                              </div>
                              
                              {/* Reactions */}
                              {message.reactions && message.reactions.length > 0 && (
                                <ReactionsDisplay
                                  reactions={message.reactions}
                                  currentUserId={user?.id || ''}
                                  onReactionClick={(emoji) => handleReaction(message.id, emoji)}
                                />
                              )}
                            </div>
                          </div>
                          </SwipeableMessage>
                        );
                      })}
                    </React.Fragment>
                  ))}
                </>
              ) : (
                <div className="text-center py-12">
                  <div className="flex justify-center mb-2">
                    <MessageSquare size={64} strokeWidth={2.5} className="text-gray-400" />
                  </div>
                  <p className="font-bold text-xl text-gray-700">Start the conversation!</p>
                  <p className="text-sm text-gray-500 font-medium">Send your first message</p>
                </div>
              )}

              {/* Typing Indicator */}
              {typingUsersInCurrentConv.length > 0 && (
                <div className="flex justify-start">
                  <div className="brutal-badge-warning flex items-center gap-2">
                    <Loader size={16} strokeWidth={2.5} className="animate-spin" />
                    typing...
                  </div>
                </div>
              )}

              <div ref={messagesEndRef} />
            </div>

            {/* Message Input - Sticky at bottom */}
            <div className="border-t-4 border-black bg-white p-3 sm:p-4 flex-shrink-0">
              {/* Reply Preview */}
              {!canSendInCurrentConversation && (
                <div className="brutal-badge-warning w-full text-center mb-2">
                  Only channel admins can publish posts.
                </div>
              )}

              {replyingTo && (
                <div className="flex items-center gap-2 mb-2 p-2 bg-blue-50 border-l-4 border-blue-500 rounded-r-lg">
                  <span className="text-sm text-gray-600 flex-1 truncate flex items-center gap-1">
                    <ReplyIcon size={14} /> Replying to: {replyingTo.content || 'Media message'}
                  </span>
                  <button onClick={cancelReply} className="text-gray-400 hover:text-gray-600">
                    <X size={16} />
                  </button>
                </div>
              )}
              
              {/* Edit Mode Indicator */}
              {editingMessage && (
                <div className="flex items-center gap-2 mb-2 p-2 bg-yellow-50 border-l-4 border-yellow-500 rounded-r-lg">
                  <span className="text-sm text-gray-600 flex-1 flex items-center gap-1">
                    <Pencil size={14} /> Editing message
                  </span>
                  <button onClick={handleCancelEdit} className="text-gray-400 hover:text-gray-600">
                    <X size={16} />
                  </button>
                </div>
              )}
              
              {/* Voice Recorder */}
              {showVoiceRecorder ? (
                <VoiceRecorder
                  onRecordingComplete={handleVoiceRecorded}
                  onCancel={() => setShowVoiceRecorder(false)}
                />
              ) : (
                <form onSubmit={handleSendMessage} className="flex gap-2 items-end">
                  {/* Media Picker Button */}
                  <div className="relative">
                    <button
                      type="button"
                      onClick={() => setShowMediaPicker(!showMediaPicker)}
                      disabled={!canSendInCurrentConversation}
                      className="brutal-btn-white p-2 sm:p-3"
                      title="Attach media"
                    >
                      <Image size={18} strokeWidth={2.5} className="sm:w-5 sm:h-5" />
                    </button>
                    {showMediaPicker && (
                      <MediaPicker
                        onMediaSelected={handleMediaSelected}
                        onClose={() => setShowMediaPicker(false)}
                      />
                    )}
                  </div>
                  
                  {/* More Options Dropdown - Mobile only */}
                  <div className="relative sm:hidden">
                    <button
                      type="button"
                      onClick={() => setShowMoreOptions(!showMoreOptions)}
                      disabled={!canSendInCurrentConversation}
                      className="brutal-btn-white p-2"
                      title="More options"
                    >
                      <div className="flex items-center gap-0.5">
                        <div className="w-1 h-1 rounded-full bg-black"></div>
                        <div className="w-1 h-1 rounded-full bg-black"></div>
                        <div className="w-1 h-1 rounded-full bg-black"></div>
                      </div>
                    </button>
                    {showMoreOptions && (
                      <>
                        <div 
                          className="fixed inset-0 z-40" 
                          onClick={() => setShowMoreOptions(false)}
                        />
                        <div className="absolute bottom-full left-0 mb-2 bg-white border-[3px] border-black rounded-xl shadow-lg z-50 min-w-[160px]">
                          <button
                            type="button"
                            onClick={() => {
                              setShowGifPicker(true);
                              setShowMoreOptions(false);
                            }}
                            className="w-full flex items-center gap-3 px-4 py-3 hover:bg-gray-100 transition-colors border-b-2 border-black"
                          >
                            <Smile size={20} strokeWidth={2.5} />
                            <span className="font-bold text-sm">Send GIF</span>
                          </button>
                          <button
                            type="button"
                            onClick={() => {
                              setShowStickerPicker(true);
                              setShowMoreOptions(false);
                            }}
                            className="w-full flex items-center gap-3 px-4 py-3 hover:bg-gray-100 transition-colors border-b-2 border-black"
                          >
                            <StickerIcon size={20} strokeWidth={2.5} />
                            <span className="font-bold text-sm">Sticker</span>
                          </button>
                          <button
                            type="button"
                            onClick={() => {
                              setShowVoiceRecorder(true);
                              setShowMoreOptions(false);
                            }}
                            className="w-full flex items-center gap-3 px-4 py-3 hover:bg-gray-100 transition-colors rounded-b-lg"
                          >
                            <Mic size={20} strokeWidth={2.5} />
                            <span className="font-bold text-sm">Voice</span>
                          </button>
                        </div>
                      </>
                    )}
                  </div>
                  
                  {/* Desktop buttons - Always visible on tablet and up */}
                  <button
                    type="button"
                    onClick={() => setShowGifPicker(true)}
                    disabled={!canSendInCurrentConversation}
                    className="brutal-btn-white p-3 hidden sm:flex"
                    title="Send GIF"
                  >
                    <Smile size={20} strokeWidth={2.5} />
                  </button>
                  
                  <button
                    type="button"
                    onClick={() => setShowStickerPicker(true)}
                    disabled={!canSendInCurrentConversation}
                    className="brutal-btn-white p-3 hidden sm:flex"
                    title="Send Sticker"
                  >
                    <StickerIcon size={20} strokeWidth={2.5} />
                  </button>
                  
                  <button
                    type="button"
                    onClick={() => setShowVoiceRecorder(true)}
                    disabled={!canSendInCurrentConversation}
                    className="brutal-btn-white p-3 hidden sm:flex"
                    title="Voice message"
                  >
                    <Mic size={20} strokeWidth={2.5} />
                  </button>
                  
                  <textarea
                    value={messageInput}
                    onChange={(e) => {
                      setMessageInput(e.target.value);
                      handleTyping();
                    }}
                    onKeyDown={handleKeyDown}
                    disabled={!canSendInCurrentConversation}
                    placeholder={editingMessage ? "Edit..." : "Message..."}
                    className="brutal-input flex-1 resize-none min-h-[42px] max-h-[200px] py-2.5 sm:py-3 text-sm sm:text-base"
                    rows={1}
                    style={{
                      height: 'auto',
                      overflowY: messageInput.split('\n').length > 3 ? 'auto' : 'hidden'
                    }}
                    onInput={(e) => {
                      const target = e.target as HTMLTextAreaElement;
                      target.style.height = 'auto';
                      target.style.height = Math.min(target.scrollHeight, 200) + 'px';
                    }}
                  />
                  <button
                    type="submit"
                    disabled={!messageInput.trim() || !canSendInCurrentConversation}
                    className="brutal-btn-primary px-4 sm:px-8 flex items-center gap-1.5 sm:gap-2 h-[42px] sm:h-[48px] text-sm sm:text-base flex-shrink-0"
                  >
                    <span className="hidden sm:inline">{editingMessage ? 'Save' : 'Send'}</span>
                    <Send size={16} strokeWidth={2.5} className="sm:w-[18px] sm:h-[18px]" />
                  </button>
                </form>
              )}
            </div>
          </>
        ) : (
          <div className="flex-1 flex flex-col items-center justify-center p-4">
            {/* Menu button when no conversation selected - helps users find sidebar */}
            <button
              onClick={() => {
                if (window.innerWidth >= 640) {
                  // Desktop: open sidebar
                  setIsSidebarCollapsed(false);
                } else {
                  // Mobile: open overlay
                  setIsMobileSidebarOpen(true);
                }
              }}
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
        )}
      </div>

      {/* Context Menu */}
      {contextMenu && (
        <MessageContextMenu
          position={{ x: contextMenu.x, y: contextMenu.y }}
          message={contextMenu.message}
          isOwnMessage={contextMenu.message.senderId === user?.id}
          onClose={handleCloseContextMenu}
          onReply={() => handleReply(contextMenu.message)}
          onEdit={() => handleEdit(contextMenu.message)}
          onDelete={(deleteForEveryone) => {
            deleteMessage(contextMenu.message.id, deleteForEveryone);
            handleCloseContextMenu();
          }}
          onForward={() => handleForward(contextMenu.message)}
          onReact={(emoji) => {
            handleReaction(contextMenu.message.id, emoji);
            handleCloseContextMenu();
          }}
          onCopy={() => {
            if (contextMenu.message.content) {
              navigator.clipboard.writeText(contextMenu.message.content);
            }
          }}
        />
      )}

      {/* Image Viewer */}
      {viewingImage && (
        <ImageViewer
          imageUrl={viewingImage.mediaUrl!}
          fileName={viewingImage.metadata?.fileName || 'image'}
          onClose={() => setViewingImage(null)}
        />
      )}

      {/* GIF Picker Modal */}
      {showGifPicker && (
        <GifPicker
          onSelect={handleGifSelected}
          onClose={() => setShowGifPicker(false)}
        />
      )}

      {/* Sticker Picker Modal */}
      {showStickerPicker && (
        <StickerPicker
          onSelect={handleStickerSelected}
          onClose={() => setShowStickerPicker(false)}
        />
      )}

      {/* Error Toast */}
      {error && (
        <ErrorToast
          message={error}
          onClose={clearError}
          onRetry={loadingConversations ? undefined : () => {
            clearError();
            if (!currentConversationId) {
              window.location.reload();
            }
          }}
          autoClose={true}
          duration={5000}
        />
      )}

      {/* Toast Notification */}
      {toastMessage && (
        <div className="fixed top-20 left-1/2 transform -translate-x-1/2 z-[60] animate-fade-in">
          <div className="brutal-card bg-green-500 text-white px-6 py-3 shadow-brutal">
            <p className="font-bold">{toastMessage}</p>
          </div>
        </div>
      )}

      {/* Forward Message Modal */}
      {forwardingMessage && (
        <div className="fixed inset-0 z-50 bg-black/50 flex items-center justify-center p-4">
          <div className="brutal-card bg-white w-full max-w-md max-h-[80vh] overflow-hidden flex flex-col">
            <div className="p-4 border-b-4 border-black flex items-center justify-between">
              <h3 className="font-bold text-lg">Forward message</h3>
              <button
                onClick={() => {
                  setForwardingMessage(null);
                  setForwardTargets(new Set());
                  setForwardComment('');
                }}
                className="text-gray-500 hover:text-black"
              >
                <X size={24} />
              </button>
            </div>
            <div className="p-4 border-b-4 border-black space-y-3">
              <textarea
                value={forwardComment}
                onChange={(e) => setForwardComment(e.target.value)}
                placeholder="Add a comment (optional)..."
                className="brutal-input w-full resize-none min-h-[76px] text-sm"
                maxLength={1000}
              />
              <p className="text-xs font-bold text-gray-500">Select one or more conversations</p>
            </div>
            <div className="flex-1 overflow-y-auto p-4 space-y-2">
              {conversations.filter(c => c.id !== currentConversationId).map(conv => (
                <button
                  key={conv.id}
                  onClick={() => toggleForwardTarget(conv.id)}
                  className={`w-full flex items-center gap-3 p-3 rounded-xl border-2 border-black transition-colors ${
                    forwardTargets.has(conv.id) ? 'bg-yellow-200' : 'hover:bg-yellow-100'
                  }`}
                >
                  <span className={`w-5 h-5 border-2 border-black rounded flex items-center justify-center ${
                    forwardTargets.has(conv.id) ? 'bg-green-400' : 'bg-white'
                  }`}>
                    {forwardTargets.has(conv.id) ? '✓' : ''}
                  </span>
                  <Avatar user={conv.otherUser} size="md" />
                  <span className="font-bold">{conv.otherUser?.displayName}</span>
                </button>
              ))}
            </div>
            <div className="p-4 border-t-4 border-black flex items-center justify-between gap-3">
              <span className="text-sm font-bold text-gray-600">
                {forwardTargets.size} selected
              </span>
              <button
                onClick={handleSubmitForward}
                disabled={forwardTargets.size === 0}
                className="brutal-btn-primary px-5 py-2 disabled:opacity-50"
              >
                Forward
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Create Group Modal */}
      {showCreateGroup && (
        <div className="fixed inset-0 z-50 bg-black/50 flex items-center justify-center p-4">
          <div className="brutal-card bg-white w-full max-w-lg max-h-[90vh] overflow-y-auto">
            <div className="flex items-center justify-between mb-4">
              <h3 className="font-black text-xl flex items-center gap-2"><Users size={22} /> Create group</h3>
              <button onClick={() => setShowCreateGroup(false)}><X size={24} /></button>
            </div>
            <div className="space-y-3">
              <input value={groupName} onChange={(e) => setGroupName(e.target.value)} placeholder="Group name" className="brutal-input w-full" maxLength={120} />
              <textarea value={groupDescription} onChange={(e) => setGroupDescription(e.target.value)} placeholder="Description (optional)" className="brutal-input w-full resize-none" rows={3} maxLength={1000} />
              <div>
                <p className="font-bold mb-2">Initial members</p>
                <input value={memberSearchQuery} onChange={(e) => handleMemberSearch(e.target.value)} placeholder="Search users to add..." className="brutal-input w-full" />
                <div className="mt-2 flex flex-wrap gap-2">
                  {selectedGroupMembers.map(member => (
                    <button key={member.id} onClick={() => setSelectedGroupMembers(prev => prev.filter(item => item.id !== member.id))} className="brutal-badge-warning">
                      {member.displayName} ×
                    </button>
                  ))}
                </div>
                <div className="mt-2 space-y-2 max-h-48 overflow-y-auto">
                  {memberSearchResults.map(result => (
                    <button
                      key={result.id}
                      onClick={() => {
                        setSelectedGroupMembers(prev => [...prev, result]);
                        setMemberSearchResults(prev => prev.filter(item => item.id !== result.id));
                      }}
                      className="w-full conversation-item text-left"
                    >
                      <div className="flex items-center gap-3">
                        <Avatar user={result} size="sm" />
                        <span className="font-bold">{result.displayName}</span>
                      </div>
                    </button>
                  ))}
                </div>
              </div>
              <button onClick={handleCreateGroup} disabled={!groupName.trim()} className="brutal-btn-primary w-full disabled:opacity-50">
                Create group
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Create Channel Modal */}
      {showCreateChannel && (
        <div className="fixed inset-0 z-50 bg-black/50 flex items-center justify-center p-4">
          <div className="brutal-card bg-white w-full max-w-lg">
            <div className="flex items-center justify-between mb-4">
              <h3 className="font-black text-xl flex items-center gap-2"><Radio size={22} /> Create channel</h3>
              <button onClick={() => setShowCreateChannel(false)}><X size={24} /></button>
            </div>
            <div className="space-y-3">
              <input value={channelName} onChange={(e) => setChannelName(e.target.value)} placeholder="Channel name" className="brutal-input w-full" maxLength={120} />
              <textarea value={channelDescription} onChange={(e) => setChannelDescription(e.target.value)} placeholder="Description (optional)" className="brutal-input w-full resize-none" rows={3} maxLength={1000} />
              <input value={channelCategory} onChange={(e) => setChannelCategory(e.target.value)} placeholder="Category (optional)" className="brutal-input w-full" maxLength={80} />
              <label className="flex items-center gap-2 font-bold">
                <input type="checkbox" checked={channelIsPublic} onChange={(e) => setChannelIsPublic(e.target.checked)} />
                Public discoverable channel
              </label>
              <button onClick={handleCreateChannel} disabled={!channelName.trim()} className="brutal-btn-primary w-full disabled:opacity-50">
                Create channel
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Explore Channels Modal */}
      {showExploreChannels && (
        <div className="fixed inset-0 z-50 bg-black/50 flex items-center justify-center p-4">
          <div className="brutal-card bg-white w-full max-w-lg max-h-[90vh] overflow-hidden flex flex-col">
            <div className="flex items-center justify-between mb-4">
              <h3 className="font-black text-xl flex items-center gap-2"><Radio size={22} /> Explore channels</h3>
              <button onClick={() => setShowExploreChannels(false)}><X size={24} /></button>
            </div>
            <div className="space-y-2 overflow-y-auto">
              {channels.length === 0 ? (
                <p className="font-bold text-gray-500 text-center py-8">No public channels found</p>
              ) : channels.map(channel => (
                <div key={channel.id} className="border-2 border-black rounded-xl p-3 flex items-center justify-between gap-3">
                  <div className="min-w-0">
                    <p className="font-black truncate">{channel.name}</p>
                    <p className="text-xs font-bold text-gray-600 truncate">{channel.subscriberCount} subscribers · {channel.category || 'General'}</p>
                    {channel.description && <p className="text-xs text-gray-500 truncate">{channel.description}</p>}
                  </div>
                  <button
                    onClick={() => handleSubscribeChannel(channel)}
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
      )}
    </div>
  );
};

export default ChatPage;
