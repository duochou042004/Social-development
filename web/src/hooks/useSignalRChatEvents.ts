import { useEffect, type Dispatch, type SetStateAction } from 'react';
import { signalRService, browserNotifications } from '../services';
import type { ConversationListItem, Message, TypingIndicator, User } from '../types';
import { confirmMessage } from '../utils';

interface UseSignalRChatEventsParams {
  isAuthenticated: boolean;
  currentConversationId: string | null;
  user: User | null;
  setMessages: Dispatch<SetStateAction<Message[]>>;
  setConversations: Dispatch<SetStateAction<ConversationListItem[]>>;
  setCurrentConversationId: Dispatch<SetStateAction<string | null>>;
  setPinnedChangeSignal: Dispatch<SetStateAction<number>>;
  setTypingUsers: Dispatch<SetStateAction<Map<string, string[]>>>;
  loadConversations: () => Promise<void>;
  loadMessages: (conversationId: string, skip?: number) => Promise<void>;
}

// Binds all realtime SignalR chat event handlers. Extracted verbatim from
// ChatContext; behavior and dependency keys are unchanged.
export function useSignalRChatEvents({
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
}: UseSignalRChatEventsParams) {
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
        
        // Always report the read: the server clears the unread count and applies the
        // user's read receipt setting before it tells anyone else.
        if (message.senderId !== user?.id) {
          signalRService.markMessageRead(message.id, message.conversationId);
          console.log('🔖 Marking message as read:', message.id);
        } else {
          console.log('📤 Not marking own message as read');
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
        'failed': 0,
        'pending': 0,
        'retrying': 0,
        'sending': 1,
        'sent': 2,
        'delivered': 3,
        'read': 4
      };
      
      if (currentConversationId === message.conversationId) {
        setMessages((current) => {
          // A group broadcast can arrive before this event, next to the local copy
          const prev = confirmMessage(current, message).messages;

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
          
          // Fallback for messages without a client ID: Use heuristic matching
          if (optimisticIndex === -1 && !message.tempId) {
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
        'failed': 0,
        'pending': 0,
        'retrying': 0,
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

      // Someone else read these messages, so this user's own unread count stays.
      setConversations((prev) =>
        prev.map(conv =>
          conv.id === data.conversationId && conv.lastMessage && data.messageIds.includes(conv.lastMessage.id)
            ? { ...conv, lastMessage: { ...conv.lastMessage, status: 'read' as const, readAt: data.readAt } }
            : conv
        )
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
        setMessages(prev => {
          const confirmed = confirmMessage(prev, message);
          return confirmed.found ? confirmed.messages : [...confirmed.messages, message];
        });
        if (message.senderId !== user?.id) {
          signalRService.markMessageRead(message.id, conversationId);
        }
      }
      setConversations(prev => prev.map(conv => conv.id === conversationId
        ? { ...conv, lastMessage: message, unreadCount: currentConversationId === conversationId ? 0 : (conv.unreadCount || 0) + (message.senderId === user?.id ? 0 : 1) }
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
    // Handlers intentionally re-bind only on these keys; loaders are stable here.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [isAuthenticated, currentConversationId, user?.id]);
}
