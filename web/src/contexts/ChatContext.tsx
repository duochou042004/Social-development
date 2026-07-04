import React, { createContext, useContext, useState, useEffect, type ReactNode } from 'react';
import type { ConversationListItem, Message, MessageMetadata } from '../types';
import { apiService, signalRService, offlineQueueService, indexedDBService, browserNotifications } from '../services';
import { useAuth } from './AuthContext';
import { useOfflineSync } from '../hooks/useOfflineSync';
import { useSignalRChatEvents } from '../hooks/useSignalRChatEvents';
import { useUiStore } from '../stores/uiStore';

interface ChatContextType {
  conversations: ConversationListItem[];
  currentConversationId: string | null;
  messages: Message[];
  typingUsers: Map<string, string[]>; // conversationId -> userId[]
  loadingConversations: boolean;
  loadingMessages: boolean;
  replyingTo: Message | null;
  setCurrentConversation: (id: string | null) => Promise<void>;
  loadConversations: () => Promise<void>;
  loadMessages: (conversationId: string, skip?: number) => Promise<void>;
  loadMoreMessages: (conversationId: string) => Promise<boolean>;
  sendMessage: (conversationId: string, content: string, replyToMessageId?: string, mentions?: string[]) => Promise<void>;
  sendMediaMessage: (conversationId: string, type: string, mediaUrl: string, thumbnailUrl?: string, metadata?: MessageMetadata) => Promise<void>;
  sendImageFiles: (conversationId: string, files: File[]) => Promise<void>;
  editMessage: (messageId: string, newContent: string) => Promise<void>;
  deleteMessage: (messageId: string, deleteForEveryone: boolean) => Promise<void>;
  addReaction: (messageId: string, emoji: string) => Promise<void>;
  removeReaction: (messageId: string, emoji: string) => Promise<void>;
  sendTypingIndicator: (conversationId: string, isTyping: boolean) => void;
  markAsRead: (messageId: string, conversationId: string) => void;
  createConversation: (participantUserId: string) => Promise<string>;
  searchMessages: (conversationId: string, query: string) => Promise<Message[]>;
  replyToMessage: (message: Message) => void;
  cancelReply: () => void;
  forwardMessage: (messageId: string, toConversationIds: string[], comment?: string) => Promise<void>;
  pinnedChangeSignal: number;
}

const ChatContext = createContext<ChatContextType | undefined>(undefined);

export const ChatProvider: React.FC<{ children: ReactNode }> = ({ children }) => {
  const { isAuthenticated, user } = useAuth();
  const [conversations, setConversations] = useState<ConversationListItem[]>([]);
  const [currentConversationId, setCurrentConversationId] = useState<string | null>(null);
  const [messages, setMessages] = useState<Message[]>([]);
  const [typingUsers, setTypingUsers] = useState<Map<string, string[]>>(new Map());
  const [loadingConversations, setLoadingConversations] = useState(false);
  const [loadingMessages, setLoadingMessages] = useState(false);
  const [replyingTo, setReplyingTo] = useState<Message | null>(null);
  // Error/toast state lives in the UI store (Zustand), decoupled from chat data.
  const setError = useUiStore((s) => s.setError);
  const [pinnedChangeSignal, setPinnedChangeSignal] = useState(0);

  // Load conversations when authenticated
  useEffect(() => {
    if (isAuthenticated) {
      // Initialize IndexedDB
      indexedDBService.init().catch(console.error);
      loadConversations();
      // Best-effort browser notification permission + token registration.
      browserNotifications.requestAndRegister().catch(() => undefined);
    } else {
      console.log('User logged out - clearing chat state');
      browserNotifications.unregister().catch(() => undefined);
      setConversations([]);
      setCurrentConversationId(null);
      setMessages([]);
      setTypingUsers(new Map());
      setReplyingTo(null);
      // Error state is now global (Zustand), so clear it explicitly on logout
      // (previously reset by the provider remount).
      setError(null);
    }
    // Intentionally keyed only on auth state; loaders are stable enough here.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [isAuthenticated]);

  // Monitor online/offline status and sync pending messages
  useOfflineSync(isAuthenticated);


  const loadConversations = async () => {
    setLoadingConversations(true);
    setError(null);
    try {
      const data = await apiService.getConversations();
      setConversations(data);
      data
        .filter(conv => conv.groupId && (conv.type === 'Group' || conv.type === 'Channel'))
        .forEach(conv => signalRService.joinGroup(conv.groupId!));
    } catch (error) {
      console.error('Failed to load conversations:', error);
      setError('Failed to load conversations. Please try again.');
    } finally {
      setLoadingConversations(false);
    }
  };

  const loadMessages = async (conversationId: string, skip = 0) => {
    setLoadingMessages(true);
    setError(null);
    try {
      const data = await apiService.getMessages(conversationId, skip, 50);
      if (skip === 0) {
        setMessages(data);
      } else {
        setMessages(prev => [...data, ...prev]);
      }
    } catch (error) {
      console.error('Failed to load messages:', error);
      setError('Failed to load messages. Please try again.');
    } finally {
      setLoadingMessages(false);
    }
  };

  const loadMoreMessages = async (conversationId: string): Promise<boolean> => {
    try {
      const currentCount = messages.length;
      const olderMessages = await apiService.getMessages(conversationId, currentCount, 50);
      
      if (olderMessages.length > 0) {
        setMessages(prev => [...olderMessages, ...prev]);
        return olderMessages.length === 50;
      }
      return false;
    } catch (error) {
      console.error('Failed to load more messages:', error);
      return false;
    }
  };

  const setCurrentConversation = async (id: string | null) => {
    setCurrentConversationId(id);
    setReplyingTo(null);
    if (id) {
      await loadMessages(id);
      
      const conv = conversations.find(c => c.id === id);
      // Always notify the server we opened this conversation. The hub will
      // no-op if there are zero unread messages, but this guards against
      // stale local unreadCount (e.g. after re-login) and ensures the sender
      // gets ✓✓ blue / viewer fan-out without requiring a page reload.
      signalRService.markConversationAsRead(id);

      if (conv && conv.unreadCount > 0) {
        setConversations(prev =>
          prev.map(c => c.id === id ? { ...c, unreadCount: 0 } : c)
        );

        setMessages(prev =>
          prev.map(msg =>
            msg.senderId !== user?.id && msg.status !== 'read'
              ? { ...msg, status: 'read' as const }
              : msg
          )
        );
      }
    } else {
      setMessages([]);
    }
  };

  const sendMessage = async (conversationId: string, content: string, replyToMessageId?: string, mentions: string[] = []) => {
    const tempId = `temp_${Date.now()}_${Math.random().toString(36).substr(2, 9)}`;
    
    const optimisticMessage: Message = {
      id: tempId,
      tempId: tempId,
      conversationId,
      senderId: user?.id || '',
      content,
      mentions,
      type: 'text',
      status: navigator.onLine ? 'sending' : 'pending',
      createdAt: new Date().toISOString(),
      reactions: [],
      isEdited: false,
      isForwarded: false,
      isDeletedForEveryone: false,
      replyToMessageId,
      replyToMessage: replyingTo || undefined,
    };
    
    setMessages((prev) => [...prev, optimisticMessage]);
    setReplyingTo(null);
    
    setConversations((prev) => {
      const updated = prev.map(conv => {
        if (conv.id === conversationId) {
          return { ...conv, lastMessage: optimisticMessage };
        }
        return conv;
      });
      
      return updated.sort((a, b) => {
        const aTime = a.lastMessage?.createdAt || a.createdAt;
        const bTime = b.lastMessage?.createdAt || b.createdAt;
        return new Date(bTime).getTime() - new Date(aTime).getTime();
      });
    });
    
    try {
      if (!navigator.onLine) {
        // Queue for offline
        await offlineQueueService.queueTextMessage(conversationId, content, replyToMessageId);
        console.log('📥 Message queued for offline sync');
        return;
      }

      await signalRService.sendMessage({
        conversationId,
        content,
        type: 'text',
        replyToMessageId,
        mentions,
        tempId,
      });
    } catch (error) {
      console.error('Failed to send message:', error);
      
      // Only queue if truly offline, not just SignalR connection issues
      if (!navigator.onLine) {
        await offlineQueueService.queueTextMessage(conversationId, content, replyToMessageId);
        console.log('📥 Message queued for retry after error');
        
        setMessages((prev) => 
          prev.map(m => m.tempId === tempId ? { ...m, status: 'pending' as const } : m)
        );
      } else {
        // SignalR connection issue - keep optimistic message, will auto-send when reconnected
        console.log('⏳ Message will auto-send when SignalR reconnects');
      }
    }
  };

  const sendMediaMessage = async (
    conversationId: string,
    type: string,
    mediaUrl: string,
    thumbnailUrl?: string,
    metadata?: MessageMetadata
  ) => {
    const tempId = `temp_${Date.now()}_${Math.random().toString(36).substr(2, 9)}`;
    
    const optimisticMessage: Message = {
      id: tempId,
      tempId: tempId,
      conversationId,
      senderId: user?.id || '',
      type: type as Message['type'],
      mediaUrl,
      thumbnailUrl,
      metadata,
      status: navigator.onLine ? 'sending' : 'pending',
      createdAt: new Date().toISOString(),
      reactions: [],
      isEdited: false,
      isForwarded: false,
      isDeletedForEveryone: false,
      replyToMessageId: replyingTo?.id,
      replyToMessage: replyingTo || undefined,
    };
    
    setMessages((prev) => [...prev, optimisticMessage]);
    setReplyingTo(null);
    
    try {
      if (!navigator.onLine) {
        // Queue for offline
        await offlineQueueService.queueMediaMessage(conversationId, type, mediaUrl, thumbnailUrl, metadata);
        console.log('📥 Media message queued for offline sync');
        return;
      }

      await signalRService.sendMediaMessage(
        conversationId,
        mediaUrl,
        type,
        thumbnailUrl,
        metadata,
        replyingTo?.id,
        tempId
      );
    } catch (error) {
      console.error('Failed to send media message:', error);
      
      // Only queue if truly offline, not just SignalR connection issues
      if (!navigator.onLine) {
        await offlineQueueService.queueMediaMessage(conversationId, type, mediaUrl, thumbnailUrl, metadata);
        console.log('📥 Media message queued for retry after error');
        
        setMessages((prev) => 
          prev.map(m => m.tempId === tempId ? { ...m, status: 'pending' as const } : m)
        );
      } else {
        // SignalR connection issue - keep optimistic message, will auto-send when reconnected
        console.log('⏳ Media message will auto-send when SignalR reconnects');
      }
    }
  };

  const sendImageFiles = async (conversationId: string, files: File[]) => {
    if (files.length === 0) return;
    const albumId = files.length > 1
      ? (typeof crypto !== 'undefined' && crypto.randomUUID
          ? crypto.randomUUID()
          : `album-${Date.now()}-${Math.random().toString(36).slice(2, 10)}`)
      : undefined;

    const replyId = replyingTo?.id;
    const replyMsg = replyingTo || undefined;
    setReplyingTo(null);

    // Build per-file optimistic placeholders with local blob URLs first.
    type Pending = { tempId: string; file: File; previewUrl: string; index: number };
    const pendings: Pending[] = files.map((file, idx) => ({
      tempId: `temp_${Date.now()}_${idx}_${Math.random().toString(36).slice(2, 9)}`,
      file,
      previewUrl: URL.createObjectURL(file),
      index: idx,
    }));

    const optimisticMessages: Message[] = pendings.map(p => ({
      id: p.tempId,
      tempId: p.tempId,
      conversationId,
      senderId: user?.id || '',
      type: 'image' as Message['type'],
      mediaUrl: p.previewUrl,
      thumbnailUrl: p.previewUrl,
      metadata: albumId ? { albumId, albumIndex: p.index, albumTotal: files.length } : undefined,
      status: 'sending' as const,
      createdAt: new Date(Date.now() + p.index).toISOString(),
      reactions: [],
      isEdited: false,
      isForwarded: false,
      isDeletedForEveryone: false,
      replyToMessageId: p.index === 0 ? replyId : undefined,
      replyToMessage: p.index === 0 ? replyMsg : undefined,
    }));

    setMessages(prev => [...prev, ...optimisticMessages]);

    // Upload + dispatch sequentially per file so order matches album indices.
    for (const p of pendings) {
      try {
        const result = await apiService.uploadImage(p.file);
        if (!result.success || !result.mediaUrl) {
          setMessages(prev => prev.map(m => m.tempId === p.tempId ? { ...m, status: 'pending' as const } : m));
          URL.revokeObjectURL(p.previewUrl);
          continue;
        }
        const realMediaUrl = result.mediaUrl;
        const realThumbUrl = result.thumbnailUrl;
        // Swap blob URL for the uploaded URL so the bubble stops relying on the local blob.
        setMessages(prev => prev.map(m => m.tempId === p.tempId ? {
          ...m,
          mediaUrl: realMediaUrl,
          thumbnailUrl: realThumbUrl,
        } : m));
        URL.revokeObjectURL(p.previewUrl);

        const metadata: MessageMetadata = {
          width: result.width,
          height: result.height,
          size: result.size,
          mimeType: result.mimeType,
          ...(albumId ? { albumId, albumIndex: p.index, albumTotal: files.length } : {}),
        };

        if (!navigator.onLine) {
          await offlineQueueService.queueMediaMessage(conversationId, 'image', realMediaUrl, realThumbUrl, metadata);
          setMessages(prev => prev.map(m => m.tempId === p.tempId ? { ...m, status: 'pending' as const } : m));
          continue;
        }

        await signalRService.sendMediaMessage(
          conversationId,
          realMediaUrl,
          'image',
          realThumbUrl,
          metadata,
          p.index === 0 ? replyId : undefined,
          p.tempId
        );
      } catch (err) {
        console.error('Optimistic image upload failed:', err);
        setMessages(prev => prev.map(m => m.tempId === p.tempId ? { ...m, status: 'pending' as const } : m));
        URL.revokeObjectURL(p.previewUrl);
      }
    }
  };

  const editMessage = async (messageId: string, newContent: string) => {
    try {
      await signalRService.editMessage(messageId, newContent);
    } catch (error) {
      console.error('Failed to edit message:', error);
      throw error;
    }
  };

  const deleteMessage = async (messageId: string, deleteForEveryone: boolean) => {
    try {
      await signalRService.deleteMessage(messageId, deleteForEveryone);
    } catch (error) {
      console.error('Failed to delete message:', error);
      throw error;
    }
  };

  const addReaction = async (messageId: string, emoji: string) => {
    try {
      await signalRService.addReaction(messageId, emoji);
    } catch (error) {
      console.error('Failed to add reaction:', error);
      throw error;
    }
  };

  const removeReaction = async (messageId: string, emoji: string) => {
    try {
      await signalRService.removeReaction(messageId, emoji);
    } catch (error) {
      console.error('Failed to remove reaction:', error);
      throw error;
    }
  };

  const sendTypingIndicator = (conversationId: string, isTyping: boolean) => {
    // Check privacy settings for typing indicators
    const privacySettings = localStorage.getItem('privacySettings');
    const settings = privacySettings ? JSON.parse(privacySettings) : { typingIndicators: true };
    
    if (settings.typingIndicators) {
      signalRService.sendTypingIndicator(conversationId, isTyping);
    }
  };

  const markAsRead = (messageId: string, conversationId: string) => {
    // Check privacy settings for read receipts
    const privacySettings = localStorage.getItem('privacySettings');
    const settings = privacySettings ? JSON.parse(privacySettings) : { readReceipts: true };
    
    if (settings.readReceipts) {
      signalRService.markMessageRead(messageId, conversationId);
    }
  };

  const createConversation = async (participantUserId: string): Promise<string> => {
    try {
      const conversation = await apiService.createConversation({ participantUserId });
      await loadConversations();
      return conversation.id;
    } catch (error) {
      console.error('Failed to create conversation:', error);
      throw error;
    }
  };

  const searchMessages = async (conversationId: string, query: string): Promise<Message[]> => {
    try {
      return await apiService.searchMessages(conversationId, query);
    } catch (error) {
      console.error('Failed to search messages:', error);
      return [];
    }
  };

  const replyToMessage = (message: Message) => {
    setReplyingTo(message);
  };

  const cancelReply = () => {
    setReplyingTo(null);
  };

  const forwardMessage = async (messageId: string, toConversationIds: string[], comment?: string) => {
    try {
      await signalRService.forwardMessages(messageId, toConversationIds, comment);
    } catch (error) {
      console.error('Failed to forward message:', error);
      throw error;
    }
  };

  // Bind realtime SignalR chat events (defined after the loaders it depends on).
  useSignalRChatEvents({
    isAuthenticated,
    currentConversationId,
    user,
    setMessages,
    setConversations,
    setCurrentConversationId,
    setPinnedChangeSignal,
    setTypingUsers,
    loadConversations,
    loadMessages,
  });

  return (
    <ChatContext.Provider
      value={{
        conversations,
        currentConversationId,
        messages,
        typingUsers,
        loadingConversations,
        loadingMessages,
        replyingTo,
        setCurrentConversation,
        loadConversations,
        loadMessages,
        loadMoreMessages,
        sendMessage,
        sendMediaMessage,
        sendImageFiles,
        editMessage,
        deleteMessage,
        addReaction,
        removeReaction,
        sendTypingIndicator,
        markAsRead,
        createConversation,
        searchMessages,
        replyToMessage,
        cancelReply,
        forwardMessage,
        pinnedChangeSignal,
      }}
    >
      {children}
    </ChatContext.Provider>
  );
};

export const useChat = () => {
  const context = useContext(ChatContext);
  if (!context) {
    throw new Error('useChat must be used within ChatProvider');
  }
  return context;
};
