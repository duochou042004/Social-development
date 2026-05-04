import React, { createContext, useContext, useState, useEffect, type ReactNode } from 'react';
import type { ConversationListItem, Message, TypingIndicator, MessageMetadata } from '../types';
import { apiService, signalRService, offlineQueueService, indexedDBService, browserNotifications } from '../services';
import { useAuth } from './AuthContext';

interface ChatContextType {
  conversations: ConversationListItem[];
  currentConversationId: string | null;
  messages: Message[];
  typingUsers: Map<string, string[]>; // conversationId -> userId[]
  loadingConversations: boolean;
  loadingMessages: boolean;
  replyingTo: Message | null;
  error: string | null;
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
  clearError: () => void;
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
  const [error, setError] = useState<string | null>(null);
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
    }
  }, [isAuthenticated]);

  // Monitor online/offline status and sync pending messages
  useEffect(() => {
    if (!isAuthenticated) return;

    const handleOnline = async () => {
      console.log('🌐 Connection restored, syncing pending messages...');
      await offlineQueueService.syncPendingMessages(
        async (convId, content, replyId) => {
          await signalRService.sendMessage({ conversationId: convId, content, type: 'text', replyToMessageId: replyId });
        },
        async (convId, type, mediaUrl, thumbnailUrl, metadata) => {
          await signalRService.sendMediaMessage(convId, mediaUrl, type, thumbnailUrl, metadata);
        }
      );
    };

    const handleOffline = () => {
      console.log('📵 Connection lost, messages will be queued');
    };

    window.addEventListener('online', handleOnline);
    window.addEventListener('offline', handleOffline);

    // Sync on mount if online
    if (navigator.onLine) {
      handleOnline();
    }

    // Periodic sync every 30 seconds
    const syncInterval = setInterval(() => {
      if (navigator.onLine && isAuthenticated) {
        offlineQueueService.syncPendingMessages(
          async (convId, content, replyId) => {
            await signalRService.sendMessage({ conversationId: convId, content, type: 'text', replyToMessageId: replyId });
          },
          async (convId, type, mediaUrl, thumbnailUrl, metadata) => {
            await signalRService.sendMediaMessage(convId, mediaUrl, type, thumbnailUrl, metadata);
          }
        );
      }
    }, 30000);

    return () => {
      window.removeEventListener('online', handleOnline);
      window.removeEventListener('offline', handleOffline);
      clearInterval(syncInterval);
    };
  }, [isAuthenticated]);

  // Setup SignalR event handlers
  useEffect(() => {
    if (!isAuthenticated) return;

    // Handle incoming messages
    signalRService.onReceiveMessage((message) => {
      console.log('📬 ReceiveMessage:', {
        messageId: message.id,
        conversationId: message.conversationId,
        status: message.status,
        isCurrentConv: currentConversationId === message.conversationId
      });
      
      if (currentConversationId === message.conversationId) {
        setMessages((prev) => {
          // Check if this message already exists by ID
          if (prev.some(m => m.id === message.id)) {
            return prev;
          }
          
          // Check if this is a confirmation of an optimistic message we sent
          const optimisticIndex = prev.findIndex(m => {
            // Only check messages from current user that are in sending/pending state
            if (m.senderId !== user?.id || (m.status !== 'sending' && m.status !== 'pending')) {
              return false;
            }
            
            // Match by type and content/media within recent timeframe (5 seconds)
            const timeDiff = Math.abs(
              new Date(message.createdAt).getTime() - new Date(m.createdAt).getTime()
            );
            
            if (timeDiff > 5000) return false;
            
            // For text messages, match by content
            if (message.type === 'text' && m.type === 'text' && m.content === message.content) {
              return true;
            }
            
            // For media messages, match by type and URL
            if (message.type !== 'text' && m.type === message.type && m.mediaUrl === message.mediaUrl) {
              return true;
            }
            
            return false;
          });
          
          // If we found an optimistic message, replace it with the real one
          if (optimisticIndex !== -1) {
            console.log('🔄 Replacing optimistic message with real message');
            const updated = [...prev];
            updated[optimisticIndex] = message;
            return updated;
          }
          
          // Check privacy settings for read receipts
          const privacySettings = localStorage.getItem('privacySettings');
          const settings = privacySettings ? JSON.parse(privacySettings) : { readReceipts: true };
          
          const messageToAdd = settings.readReceipts
            ? { ...message, status: 'read' as const, readAt: new Date().toISOString() }
            : message;
            
          return [...prev, messageToAdd];
        });
        
        // Only send read receipt if privacy settings allow
        const privacySettings = localStorage.getItem('privacySettings');
        const settings = privacySettings ? JSON.parse(privacySettings) : { readReceipts: true };
        
        if (settings.readReceipts && message.senderId !== user?.id) {
          signalRService.markMessageRead(message.id, message.conversationId);
          console.log('🔖 Marking message as read:', message.id);
        } else if (message.senderId === user?.id) {
          console.log('📤 Not marking own message as read');
        } else {
          console.log('🔒 Read receipts disabled, not marking as read');
        }
      }

      setConversations((prev) => {
        const existing = prev.find(c => c.id === message.conversationId);

        if (message.senderId !== user?.id) {
          const senderName = message.senderDisplayName || existing?.groupName || existing?.otherUser?.displayName || 'New message';
          const preview = message.type === 'text'
            ? (message.content || '')
            : `[${message.type}]`;
          browserNotifications.show(senderName, preview.slice(0, 140), {
            tag: message.conversationId,
            onClick: () => setCurrentConversationId(message.conversationId)
          });
        }

        if (existing) {
          const updated = prev.map(conv => {
            if (conv.id === message.conversationId) {
              return {
                ...conv,
                lastMessage: message,
                unreadCount: currentConversationId === message.conversationId 
                  ? 0 
                  : (conv.unreadCount || 0) + 1
              };
            }
            return conv;
          });
          
          return updated.sort((a, b) => {
            const aTime = a.lastMessage?.createdAt || a.createdAt;
            const bTime = b.lastMessage?.createdAt || b.createdAt;
            return new Date(bTime).getTime() - new Date(aTime).getTime();
          });
        } else {
          loadConversations();
          return prev;
        }
      });
    });

    // Handle message sent confirmation
    signalRService.onMessageSent((message) => {
      console.log('✉️ MessageSent received:', {
        messageId: message.id,
        status: message.status,
        conversationId: message.conversationId,
        replyToMessageId: message.replyToMessageId,
        hasReplyToMessage: !!message.replyToMessage
      });
      
      const statusPriority: Record<Message['status'], number> = {
        'pending': 0,
        'sending': 1,
        'sent': 2,
        'delivered': 3,
        'read': 4
      };
      
      if (currentConversationId === message.conversationId) {
        setMessages((prev) => {
          // First, check if we already have this exact message by ID
          const existingIndex = prev.findIndex(m => m.id === message.id);
          if (existingIndex !== -1) {
            const existingMsg = prev[existingIndex];
            const currentPriority = statusPriority[existingMsg.status];
            const newPriority = statusPriority[message.status];
            
            if (newPriority > currentPriority) {
              console.log('✅ Updating existing message from MessageSent');
              const updated = [...prev];
              updated[existingIndex] = message;
              return updated;
            } else {
              console.log('🚫 BLOCKING MessageSent - existing status is higher or equal');
              return prev;
            }
          }
          
          // Try to find the optimistic message to replace
          // First priority: Match by tempId if available
          let optimisticIndex = -1;
          if (message.tempId) {
            optimisticIndex = prev.findIndex(m => m.tempId === message.tempId);
            if (optimisticIndex !== -1) {
              console.log('✅ Found optimistic message by tempId:', message.tempId);
            }
          }
          
          // Fallback: Use heuristic matching
          if (optimisticIndex === -1) {
            optimisticIndex = prev.findIndex(m => {
              // Only check messages in sending/pending state
              if ((m.status !== 'sending' && m.status !== 'pending') || m.conversationId !== message.conversationId) {
                return false;
              }
              
              // Check if this is from the same user
              if (m.senderId !== message.senderId) {
                return false;
              }
              
              // Match within recent timeframe (10 seconds)
              const timeDiff = Math.abs(
                new Date(message.createdAt).getTime() - new Date(m.createdAt).getTime()
              );
              
              if (timeDiff > 10000) return false;
              
              // For text messages, match by content AND replyToMessageId
              if (message.type === 'text' && m.type === 'text') {
                return m.content === message.content && m.replyToMessageId === message.replyToMessageId;
              }
              
              // For media messages, match by type and URL
              if (message.type !== 'text' && m.type === message.type && m.mediaUrl === message.mediaUrl) {
                return true;
              }
              
              return false;
            });
          }
          
          console.log('🔍 Optimistic message search result:', {
            found: optimisticIndex !== -1,
            optimisticIndex,
            messageContent: message.content?.substring(0, 30),
            messageType: message.type,
            messageStatus: message.status,
            totalMessages: prev.length,
            sendingMessages: prev.filter(m => m.status === 'sending' || m.status === 'pending').length
          });
          
          if (optimisticIndex !== -1) {
            console.log('✅ Replacing optimistic message with MessageSent');
            const updated = [...prev];
            updated[optimisticIndex] = message;
            return updated;
          }
          
          // If no optimistic message found, this might be a message from another device
          console.log('➕ Adding new message from MessageSent (no optimistic match)');
          return [...prev, message];
        });
      }

      setConversations((prev) => {
        const updated = prev.map(conv => {
          if (conv.id === message.conversationId) {
            if (conv.lastMessage?.id === message.id) {
              const currentPriority = statusPriority[conv.lastMessage.status];
              const newPriority = statusPriority[message.status];
              
              if (newPriority >= currentPriority) {
                return { ...conv, lastMessage: message };
              } else {
                return conv;
              }
            }
            
            return { ...conv, lastMessage: message };
          }
          return conv;
        });
        
        return updated.sort((a, b) => {
          const aTime = a.lastMessage?.createdAt || a.createdAt;
          const bTime = b.lastMessage?.createdAt || b.createdAt;
          return new Date(bTime).getTime() - new Date(aTime).getTime();
        });
      });
    });

    // Handle typing indicator
    signalRService.onUserTyping((data: TypingIndicator) => {
      setTypingUsers((prev) => {
        const newMap = new Map(prev);
        const users = newMap.get(data.conversationId) || [];
        
        if (data.isTyping) {
          if (!users.includes(data.userId)) {
            newMap.set(data.conversationId, [...users, data.userId]);
          }
        } else {
          newMap.set(
            data.conversationId,
            users.filter((id) => id !== data.userId)
          );
        }
        
        return newMap;
      });
    });

    // Handle message status updates
    signalRService.onMessageStatusUpdated((data) => {
      console.log('📨 MessageStatusUpdated received:', data);
      
      const statusPriority: Record<Message['status'], number> = {
        'pending': 0,
        'sending': 1,
        'sent': 2,
        'delivered': 3,
        'read': 4
      };
      
      setMessages((prev) => {
        return prev.map((msg) => {
          if (msg.id === data.messageId) {
            const currentPriority = statusPriority[msg.status];
            const newPriority = statusPriority[data.status as Message['status']];
            
            if (newPriority > currentPriority) {
              return { ...msg, status: data.status as Message['status'], readAt: data.readAt };
            }
          }
          return msg;
        });
      });

      setConversations((prev) =>
        prev.map(conv => {
          if (conv.lastMessage?.id === data.messageId) {
            const currentPriority = statusPriority[conv.lastMessage.status];
            const newPriority = statusPriority[data.status as Message['status']];
            
            if (newPriority > currentPriority) {
              return {
                ...conv,
                lastMessage: { ...conv.lastMessage, status: data.status as Message['status'], readAt: data.readAt }
              };
            }
          }
          return conv;
        })
      );
    });

    // Handle batch conversation marked as read
    signalRService.onConversationMarkedAsRead((data) => {
      console.log('📖 ConversationMarkedAsRead received:', data);
      
      setMessages((prev) =>
        prev.map((msg) =>
          data.messageIds.includes(msg.id)
            ? { ...msg, status: 'read' as const, readAt: data.readAt }
            : msg
        )
      );

      setConversations((prev) =>
        prev.map(conv => {
          if (conv.id === data.conversationId) {
            if (conv.lastMessage && data.messageIds.includes(conv.lastMessage.id)) {
              return {
                ...conv,
                lastMessage: { ...conv.lastMessage, status: 'read' as const, readAt: data.readAt },
                unreadCount: 0
              };
            }
            return { ...conv, unreadCount: 0 };
          }
          return conv;
        })
      );
    });

    // Phase 2: Handle message edited
    signalRService.onMessageEdited((message) => {
      console.log('✏️ MessageEdited received:', message.id);
      
      setMessages((prev) =>
        prev.map((msg) =>
          msg.id === message.id ? message : msg
        )
      );

      setConversations((prev) =>
        prev.map(conv => {
          if (conv.lastMessage?.id === message.id) {
            return { ...conv, lastMessage: message };
          }
          return conv;
        })
      );
    });

    // Phase 2: Handle message deleted
    signalRService.onMessageDeleted((data) => {
      console.log('🗑️ MessageDeleted received:', data);
      
      if (data.deletedForEveryone) {
        setMessages((prev) =>
          prev.map((msg) =>
            msg.id === data.messageId
              ? { ...msg, content: 'This message was deleted', isDeletedForEveryone: true, mediaUrl: undefined }
              : msg
          )
        );

        setConversations((prev) =>
          prev.map(conv => {
            if (conv.lastMessage?.id === data.messageId) {
              return {
                ...conv,
                lastMessage: { ...conv.lastMessage, content: 'This message was deleted', isDeletedForEveryone: true }
              };
            }
            return conv;
          })
        );
      } else {
        // Just remove from local view
        setMessages((prev) => prev.filter(msg => msg.id !== data.messageId));
      }
    });

    // Phase 2: Handle reaction updated
    signalRService.onReactionUpdated((data) => {
      console.log('😊 ReactionUpdated received:', data);
      
      setMessages((prev) =>
        prev.map((msg) =>
          msg.id === data.messageId
            ? { ...msg, reactions: data.reactions }
            : msg
        )
      );
    });

    signalRService.onConversationAdded((payload) => {
      const maybeGroup = payload as { id?: string; conversationId?: string };
      if (maybeGroup.id) {
        signalRService.joinGroup(maybeGroup.id);
      }
      loadConversations();
    });

    signalRService.onGroupUpdated(() => {
      loadConversations();
      if (currentConversationId) {
        loadMessages(currentConversationId);
      }
    });

    signalRService.onMemberChanged(() => {
      loadConversations();
      if (currentConversationId) {
        loadMessages(currentConversationId);
      }
    });

    signalRService.onPinnedMessageChanged(() => {
      setPinnedChangeSignal((n) => n + 1);
      if (currentConversationId) {
        loadMessages(currentConversationId);
      }
    });

    signalRService.onGroupDeleted((payload) => {
      const groupId = String(payload);
      setConversations(prev => {
        const removedCurrentConversation = prev.some(conv => conv.id === currentConversationId && conv.groupId === groupId);
        if (removedCurrentConversation) {
          setCurrentConversationId(null);
          setMessages([]);
        }

        return prev.filter(conv => conv.groupId !== groupId);
      });
    });

    const handleRealtimeGroupMessage = (conversationId: string, message: Message) => {
      if (currentConversationId === conversationId) {
        setMessages(prev => prev.some(existing => existing.id === message.id) ? prev : [...prev, message]);
        if (message.senderId !== user?.id) {
          signalRService.markMessageRead(message.id, conversationId);
        }
      }
      setConversations(prev => prev.map(conv => conv.id === conversationId
        ? { ...conv, lastMessage: message, unreadCount: currentConversationId === conversationId ? 0 : (conv.unreadCount || 0) + 1 }
        : conv
      ));
    };

    signalRService.onGroupMessageSent(handleRealtimeGroupMessage);
    signalRService.onChannelPostPublished(handleRealtimeGroupMessage);

    signalRService.onPostViewed((payload) => {
      setMessages(prev => prev.map(message => message.id === payload.postId
        ? { ...message, viewCount: (message.viewCount || 0) + 1, viewedBy: [...new Set([...(message.viewedBy || []), payload.userId])] }
        : message
      ));
    });

    signalRService.onMessageViewersUpdated((payload) => {
      const idSet = new Set(payload.messageIds);
      setMessages(prev => prev.map(message => {
        if (!idSet.has(message.id)) return message;
        const viewedBy = message.viewedBy || [];
        if (viewedBy.includes(payload.viewerId)) return message;
        return {
          ...message,
          viewedBy: [...viewedBy, payload.viewerId],
          viewCount: (message.viewCount ?? viewedBy.length) + 1,
        };
      }));
    });

    signalRService.onMentionReceived((payload) => {
      // Notify even when conversation is not currently open so user can react quickly.
      const isCurrent = currentConversationId === payload.conversationId;
      browserNotifications.show(`@${payload.fromDisplayName}`, payload.preview, {
        tag: `mention:${payload.messageId}`,
        onClick: () => setCurrentConversationId(payload.conversationId),
      });
      if (!isCurrent) {
        // Bump unread for the conversation so badge shows even before user opens it.
        setConversations(prev => prev.map(conv => conv.id === payload.conversationId
          ? { ...conv, unreadCount: (conv.unreadCount || 0) + 1 }
          : conv
        ));
      }
    });

    signalRService.onGroupNotification(() => {
      loadConversations();
    });

    return () => {
      signalRService.offReceiveMessage();
      signalRService.offMessageSent();
      signalRService.offUserTyping();
      signalRService.offMessageStatusUpdated();
      signalRService.offConversationMarkedAsRead();
      signalRService.offMessageEdited();
      signalRService.offMessageDeleted();
      signalRService.offReactionUpdated();
      signalRService.offMessageViewersUpdated();
      signalRService.offMentionReceived();
      signalRService.offPhase3Events();
    };
  }, [isAuthenticated, currentConversationId, user?.id]);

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

  const clearError = () => setError(null);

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
        error,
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
        clearError,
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
