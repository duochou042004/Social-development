import type { Dispatch, SetStateAction } from 'react';
import { signalRService, apiService, offlineQueueService } from '../services';
import type { ConversationListItem, Message, MessageMetadata, User } from '../types';

interface UseChatActionsParams {
  replyingTo: Message | null;
  user: User | null;
  setMessages: Dispatch<SetStateAction<Message[]>>;
  setConversations: Dispatch<SetStateAction<ConversationListItem[]>>;
  setReplyingTo: Dispatch<SetStateAction<Message | null>>;
  loadConversations: () => Promise<void>;
}

// Message mutation/actions (send/edit/delete/react/forward/typing/read/etc.),
// extracted verbatim from ChatContext. Behavior unchanged; the provider passes in
// the state values, setters, and loader these closures use.
export function useChatActions({
  replyingTo,
  user,
  setMessages,
  setConversations,
  setReplyingTo,
  loadConversations,
}: UseChatActionsParams) {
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

  return {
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
  };
}
