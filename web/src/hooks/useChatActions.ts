import { useRef, type Dispatch, type SetStateAction } from 'react';
import { signalRService, apiService, offlineQueueService } from '../services';
import type { ConversationListItem, Message, MessageMetadata, User } from '../types';
import { isUnsent, newClientMessageId } from '../utils';
import { useUiStore } from '../stores/uiStore';
import { HubCommandError } from '../services/signalr';

interface UseChatActionsParams {
  replyingTo: Message | null;
  user: User | null;
  setMessages: Dispatch<SetStateAction<Message[]>>;
  setConversations: Dispatch<SetStateAction<ConversationListItem[]>>;
  setReplyingTo: Dispatch<SetStateAction<Message | null>>;
  loadConversations: () => Promise<void>;
}

// Shows why a hub command did nothing. True when it was accepted.
async function runCommand(what: string, command: () => Promise<void>): Promise<boolean> {
  try {
    await command();
    return true;
  } catch (error) {
    console.error(`Failed to ${what}:`, error);
    useUiStore.getState().setError(error instanceof HubCommandError ? error.message : `Failed to ${what}. Please try again.`);
    return false;
  }
}

// Message mutation/actions (send/edit/delete/react/forward/typing/read/etc.),
// extracted from ChatContext; the provider passes in the state values, setters, and
// loader these closures use. Sends go through the send queue (F-07).
export function useChatActions({
  replyingTo,
  user,
  setMessages,
  setConversations,
  setReplyingTo,
  loadConversations,
}: UseChatActionsParams) {
  // Images whose upload failed, by client message ID; the file itself exists only in this page.
  const failedUploads = useRef(new Map<string, () => Promise<void>>());

  const sendMessage = async (conversationId: string, content: string, replyToMessageId?: string, mentions: string[] = []) => {
    const tempId = newClientMessageId();
    
    const optimisticMessage: Message = {
      id: tempId,
      tempId: tempId,
      conversationId,
      senderId: user?.id || '',
      content,
      mentions,
      type: 'text',
      status: signalRService.isConnected() ? 'sending' : 'pending',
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
    
    await offlineQueueService.enqueue({
      id: tempId,
      conversationId,
      type: 'text',
      content,
      replyToMessageId,
      mentions,
    });
  };

  const sendMediaMessage = async (
    conversationId: string,
    type: string,
    mediaUrl: string,
    thumbnailUrl?: string,
    metadata?: MessageMetadata
  ) => {
    const tempId = newClientMessageId();
    
    const optimisticMessage: Message = {
      id: tempId,
      tempId: tempId,
      conversationId,
      senderId: user?.id || '',
      type: type as Message['type'],
      mediaUrl,
      thumbnailUrl,
      metadata,
      status: signalRService.isConnected() ? 'sending' : 'pending',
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
    
    await offlineQueueService.enqueue({
      id: tempId,
      conversationId,
      type: 'media',
      mediaType: type,
      mediaUrl,
      thumbnailUrl,
      metadata,
      replyToMessageId: replyingTo?.id,
    });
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
      tempId: newClientMessageId(),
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

    const uploadAndQueue = async (p: Pending) => {
      const setStatus = (status: Message['status']) =>
        setMessages(prev => prev.map(m => m.tempId === p.tempId ? { ...m, status } : m));

      setStatus('sending');
      let result;
      try {
        result = await apiService.uploadImage(p.file);
      } catch (err) {
        console.error('Image upload failed:', err);
      }
      if (!result?.success || !result.mediaUrl) {
        failedUploads.current.set(p.tempId, () => uploadAndQueue(p));
        setStatus('failed');
        return;
      }

      const { mediaUrl, thumbnailUrl } = result;
      const metadata: MessageMetadata = {
        width: result.width,
        height: result.height,
        size: result.size,
        mimeType: result.mimeType,
        ...(albumId ? { albumId, albumIndex: p.index, albumTotal: files.length } : {}),
      };
      // Swap blob URL for the uploaded URL so the bubble stops relying on the local blob.
      setMessages(prev => prev.map(m => m.tempId === p.tempId ? { ...m, mediaUrl, thumbnailUrl } : m));
      URL.revokeObjectURL(p.previewUrl);

      await offlineQueueService.enqueue({
        id: p.tempId,
        conversationId,
        type: 'media',
        mediaType: 'image',
        mediaUrl,
        thumbnailUrl,
        metadata,
        replyToMessageId: p.index === 0 ? replyId : undefined,
      });
    };

    // Upload + queue sequentially per file so order matches album indices.
    for (const p of pendings) {
      await uploadAndQueue(p);
    }
  };

  // Sends a failed message again, with the same client ID.
  const retryMessage = async (messageId: string) => {
    const upload = failedUploads.current.get(messageId);
    if (upload) {
      failedUploads.current.delete(messageId);
      await upload();
      return;
    }
    await offlineQueueService.retry(messageId);
  };

  const editMessage = (messageId: string, newContent: string) =>
    runCommand('edit message', () => signalRService.editMessage(messageId, newContent));

  const deleteMessage = async (messageId: string, deleteForEveryone: boolean) => {
    // A message the server does not have yet is only removed from this device.
    if (failedUploads.current.delete(messageId)) {
      setMessages(prev => prev.filter(m => m.id !== messageId));
      return;
    }
    if (await offlineQueueService.discard(messageId)) {
      await loadConversations();
      return;
    }

    await runCommand('delete message', () => signalRService.deleteMessage(messageId, deleteForEveryone));
  };

  const addReaction = (messageId: string, emoji: string) =>
    runCommand('add reaction', () => signalRService.addReaction(messageId, emoji));

  const removeReaction = (messageId: string, emoji: string) =>
    runCommand('remove reaction', () => signalRService.removeReaction(messageId, emoji));

  const sendTypingIndicator = (conversationId: string, isTyping: boolean) => {
    // Check privacy settings for typing indicators
    const privacySettings = localStorage.getItem('privacySettings');
    const settings = privacySettings ? JSON.parse(privacySettings) : { typingIndicators: true };
    
    if (settings.typingIndicators) {
      signalRService.sendTypingIndicator(conversationId, isTyping);
    }
  };

  const markAsRead = (messageId: string, conversationId: string) => {
    // The server applies the user's read receipt setting.
    signalRService.markMessageRead(messageId, conversationId);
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
    // Only a stored message has an ID the server can refer to.
    if (isUnsent(message)) return;
    setReplyingTo(message);
  };

  const cancelReply = () => {
    setReplyingTo(null);
  };

  // Returns the conversations that did not get the message.
  const forwardMessage = async (messageId: string, toConversationIds: string[], comment?: string): Promise<string[]> => {
    let refused = toConversationIds;
    await runCommand('forward message', async () => {
      const result = await signalRService.forwardMessages(messageId, toConversationIds, comment);
      refused = result.refused;
      if (result.error) throw new HubCommandError(result.error);
    });
    return refused;
  };

  return {
    sendMessage,
    sendMediaMessage,
    sendImageFiles,
    editMessage,
    deleteMessage,
    retryMessage,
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
