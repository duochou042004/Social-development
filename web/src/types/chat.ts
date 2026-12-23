export interface MessageMetadata {
  duration?: number;
  size?: number;
  width?: number;
  height?: number;
  waveform?: number[];
  fileName?: string;
  mimeType?: string;
  albumId?: string;
  albumIndex?: number;
  albumTotal?: number;
}

// Answer to a forward: refused holds the conversations that did not get the message.
export interface ForwardResult {
  error: string | null;
  refused: string[];
}

export interface MessageReaction {
  userId: string;
  userDisplayName?: string;
  userAvatarUrl?: string;
  emoji: string;
  createdAt: string;
}

export interface Message {
  id: string;
  conversationId: string;
  groupId?: string;
  senderId: string;
  senderDisplayName?: string;
  senderAvatarUrl?: string;
  content?: string;
  type: 'text' | 'image' | 'video' | 'voice' | 'sticker' | 'gif' | 'file' | 'system';
  mediaUrl?: string;
  thumbnailUrl?: string;
  metadata?: MessageMetadata;
  replyToMessageId?: string;
  replyToMessage?: Message;
  reactions: MessageReaction[];
  // pending, sending, retrying and failed exist only on this device, before the server has the message.
  status: 'pending' | 'sending' | 'retrying' | 'failed' | 'sent' | 'delivered' | 'read';
  isEdited: boolean;
  editedAt?: string;
  isForwarded: boolean;
  mentions?: string[];
  isPinned?: boolean;
  isSystemMessage?: boolean;
  systemMessageType?: string;
  viewCount?: number;
  viewedBy?: string[];
  isDeletedForEveryone: boolean;
  deletedForUsers?: string[];
  createdAt: string;
  readAt?: string;
  // For optimistic updates - temporary ID before server confirms
  tempId?: string;
}

export interface SendMessageRequest {
  conversationId: string;
  groupId?: string;
  content?: string;
  type?: string;
  mediaUrl?: string;
  thumbnailUrl?: string;
  metadata?: MessageMetadata;
  replyToMessageId?: string;
  isForwarded?: boolean;
  tempId?: string;
  mentions?: string[];
}

// Result of the hub send methods (ADR-0003). sent: stored; failed: not known to be stored.
export interface SendAck {
  clientMessageId: string | null;
  messageId: string | null;
  status: 'sent' | 'failed';
  createdAt: string | null;
  error: string | null;
}

export interface Conversation {
  id: string;
  type: string;
  createdAt: string;
  participants: import('./auth').User[];
  lastMessage?: Message;
  unreadCount: number;
  groupId?: string;
  groupName?: string;
  groupAvatarUrl?: string;
  memberCount?: number;
  currentUserRole?: 'Owner' | 'Admin' | 'Member';
}

export interface ConversationListItem {
  id: string;
  type: string;
  otherUser?: import('./auth').User;
  lastMessage?: Message;
  unreadCount: number;
  createdAt: string;
  groupId?: string;
  groupName?: string;
  groupAvatarUrl?: string;
  memberCount?: number;
  currentUserRole?: 'Owner' | 'Admin' | 'Member';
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
  retryable?: boolean;
}

export interface GroupMember {
  userId: string;
  displayName: string;
  avatarUrl?: string;
  role: 'Owner' | 'Admin' | 'Member';
  joinedAt: string;
  mutedUntil?: string;
  isBanned: boolean;
}

export interface GroupSettings {
  whoCanSendMessage: 'AllMembers' | 'OnlyAdmins';
  whoCanAddMember: 'AllMembers' | 'OnlyAdmins';
  whoCanEditInfo: 'AllMembers' | 'OnlyAdmins';
  requireApprovalToJoin: boolean;
}

export interface GroupInviteLink {
  id: string;
  groupId: string;
  token: string;
  expiresAt?: string;
  maxUses?: number;
  usedCount: number;
  isRevoked: boolean;
  createdAt: string;
}

export interface PinnedMessage {
  id: string;
  groupId: string;
  messageId: string;
  pinnedById: string;
  pinnedAt: string;
}

export interface Group {
  id: string;
  conversationId: string;
  name: string;
  description?: string;
  avatarUrl?: string;
  ownerId: string;
  type: 'Group' | 'Channel';
  isPublic: boolean;
  createdAt: string;
  memberCount: number;
  currentUserRole: 'Owner' | 'Admin' | 'Member';
  notificationLevel?: 'All' | 'MentionOnly' | 'None';
  settings?: GroupSettings;
  members: GroupMember[];
  pendingMemberCount?: number;
  isPendingApproval?: boolean;
}

export interface CreateGroupRequest {
  name: string;
  description?: string;
  avatarUrl?: string;
  memberIds: string[];
}

export interface Channel {
  id: string;
  conversationId: string;
  name: string;
  description?: string;
  avatarUrl?: string;
  ownerId: string;
  isPublic: boolean;
  category?: string;
  subscriberCount: number;
  postCount: number;
  createdAt: string;
  isSubscribed: boolean;
  currentUserRole?: 'Owner' | 'Admin' | 'Member';
}

export interface CreateChannelRequest {
  name: string;
  description?: string;
  avatarUrl?: string;
  isPublic: boolean;
  category?: string;
}
