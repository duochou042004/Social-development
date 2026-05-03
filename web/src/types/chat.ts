export interface MessageMetadata {
  duration?: number;
  size?: number;
  width?: number;
  height?: number;
  waveform?: number[];
  fileName?: string;
  mimeType?: string;
}

export interface MessageReaction {
  userId: string;
  emoji: string;
  createdAt: string;
}

export interface Message {
  id: string;
  conversationId: string;
  senderId: string;
  content?: string;
  type: 'text' | 'image' | 'video' | 'voice' | 'sticker' | 'gif' | 'file';
  mediaUrl?: string;
  thumbnailUrl?: string;
  metadata?: MessageMetadata;
  replyToMessageId?: string;
  replyToMessage?: Message;
  reactions: MessageReaction[];
  status: 'sending' | 'sent' | 'delivered' | 'read' | 'pending';
  isEdited: boolean;
  editedAt?: string;
  isForwarded: boolean;
  isDeletedForEveryone: boolean;
  deletedForUsers?: string[];
  createdAt: string;
  readAt?: string;
  // For optimistic updates - temporary ID before server confirms
  tempId?: string;
}

export interface SendMessageRequest {
  conversationId: string;
  content?: string;
  type?: string;
  mediaUrl?: string;
  thumbnailUrl?: string;
  metadata?: MessageMetadata;
  replyToMessageId?: string;
  isForwarded?: boolean;
  tempId?: string;
}

export interface Conversation {
  id: string;
  type: string;
  createdAt: string;
  participants: import('./auth').User[];
  lastMessage?: Message;
  unreadCount: number;
}

export interface ConversationListItem {
  id: string;
  type: string;
  otherUser?: import('./auth').User;
  lastMessage?: Message;
  unreadCount: number;
  createdAt: string;
}

export interface CreateConversationRequest {
  participantUserId: string;
}

export interface TypingIndicator {
  conversationId: string;
  userId: string;
  isTyping: boolean;
}

export interface MediaUploadResult {
  success: boolean;
  mediaUrl?: string;
  thumbnailUrl?: string;
  fileName?: string;
  size?: number;
  width?: number;
  height?: number;
  duration?: number;
  mimeType?: string;
  error?: string;
}
