import React, { createContext, useContext, useState, useEffect, type ReactNode } from 'react';
import type { ConversationListItem, Message, MessageMetadata } from '../types';
import { apiService, signalRService, offlineQueueService, browserNotifications } from '../services';
import { queueStatusOf } from '../services/sendQueue';
import { applyAck, carriedOver, isUnsent, toLocalMessage, withUnsent } from '../utils';
import { useAuth } from './AuthContext';
import { useOfflineSync } from '../hooks/useOfflineSync';
import { useSignalRChatEvents } from '../hooks/useSignalRChatEvents';
import { useChatActions } from '../hooks/useChatActions';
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
  editMessage: (messageId: string, newContent: string) => Promise<boolean>;
  deleteMessage: (messageId: string, deleteForEveryone: boolean) => Promise<void>;
  retryMessage: (messageId: string) => Promise<void>;
  addReaction: (messageId: string, emoji: string) => Promise<boolean>;
  removeReaction: (messageId: string, emoji: string) => Promise<boolean>;
  sendTypingIndicator: (conversationId: string, isTyping: boolean) => void;
  markAsRead: (messageId: string, conversationId: string) => void;
  createConversation: (participantUserId: string) => Promise<string>;
  archiveConversation: (conversationId: string) => Promise<void>;
  searchMessages: (conversationId: string, query: string) => Promise<Message[]>;
  replyToMessage: (message: Message) => void;
  cancelReply: () => void;
  forwardMessage: (messageId: string, toConversationIds: string[], comment?: string) => Promise<string[]>;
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
      loadConversations();
      // Reassociate an already-approved browser subscription without prompting.
      // Permission requests happen only from the explicit Settings action.
      browserNotifications.syncExistingSubscription().catch(() => undefined);
    } else {
      console.log('User logged out - clearing chat state');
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

  // Send queued messages and track the realtime connection
  useOfflineSync({ userId: user?.id, setMessages, setConversations });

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
      // Read the queue on both sides of the request: a message can leave or enter it meanwhile.
      const queuedBefore = skip === 0 ? await offlineQueueService.pending(conversationId) : [];
      const data = await apiService.getMessages(conversationId, skip, 50);
      if (skip === 0) {
        const ackOf = (id: string) => offlineQueueService.ackOf(id);
        // One that left the queue without an acknowledgement was discarded.
        const queued = new Map(
          [...queuedBefore.filter(item => ackOf(item.id)), ...(await offlineQueueService.pending(conversationId))]
            .map(item => [item.id, item])
        );
        const local = [...queued.values()].map(item => toLocalMessage(item, queueStatusOf(item)));
        setMessages(prev => [...queued.keys()].reduce((merged, id) => {
          const ack = ackOf(id);
          return ack ? applyAck(merged, ack) : merged;
        }, withUnsent(withUnsent(data, carriedOver(prev, data, conversationId, ackOf)), local)));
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
      const currentCount = messages.filter(m => !isUnsent(m)).length;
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

  const archiveConversation = async (conversationId: string) => {
    setError(null);
    try {
      await apiService.archiveConversation(conversationId);
      setConversations(prev =>
        prev.filter(conversation => conversation.id !== conversationId)
      );

      if (currentConversationId === conversationId) {
        setCurrentConversationId(null);
        setMessages([]);
        setReplyingTo(null);
      }

      // Reconcile a message that may have arrived after the archive request.
      // The backend restores archived conversations on new activity.
      await loadConversations();
    } catch (error) {
      console.error('Failed to archive conversation:', error);
      setError('Failed to hide conversation. Please try again.');
    }
  };

  const actions = useChatActions({
    replyingTo,
    user,
    setMessages,
    setConversations,
    setReplyingTo,
    loadConversations,
  });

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
        archiveConversation,
        ...actions,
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
