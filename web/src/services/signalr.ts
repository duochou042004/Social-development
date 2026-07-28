import * as signalR from '@microsoft/signalr';
import type { Message, SendMessageRequest, TypingIndicator, MessageMetadata, MessageReaction } from '../types';
import { HUB_URL } from '../config';
import { authTokenStore } from './authToken';

class SignalRService {
  private connection: signalR.HubConnection | null = null;
  private reconnectAttempts = 0;
  private maxReconnectAttempts = 5;
  private isIntentionalDisconnect = false;

  async connect(accessToken?: string): Promise<void> {
    if (accessToken) {
      authTokenStore.set(accessToken);
    }

    if (!authTokenStore.get()) {
      throw new Error('Cannot connect SignalR without an access token');
    }

    if (this.connection) {
      console.log('Disconnecting existing SignalR connection before reconnecting...');
      await this.disconnect();
    }

    this.isIntentionalDisconnect = false;

    this.connection = new signalR.HubConnectionBuilder()
      .withUrl(HUB_URL, {
        // Read at connection/reconnect time so an HTTP refresh is immediately
        // visible to SignalR instead of reusing the token captured at login.
        accessTokenFactory: () => authTokenStore.get() ?? '',
      })
      .configureLogging(signalR.LogLevel.Information)
      .build();

    this.connection.onreconnecting((error) => {
      console.log('SignalR reconnecting...', error);
      this.reconnectAttempts++;
    });

    this.connection.onreconnected((connectionId) => {
      console.log('SignalR reconnected:', connectionId);
      this.reconnectAttempts = 0;
    });

    this.connection.onclose((error) => {
      console.log('SignalR connection closed:', error);
      
      if (!this.isIntentionalDisconnect && this.reconnectAttempts < this.maxReconnectAttempts) {
        console.log('🔄 Attempting to reconnect...');
        setTimeout(() => this.connect(), 5000);
      } else if (this.isIntentionalDisconnect) {
        console.log('🚫 Skipping reconnect - this was an intentional disconnect (logout)');
      }
    });

    try {
      await this.connection.start();
      console.log('SignalR Connected');
    } catch (error) {
      console.error('SignalR Connection Error:', error);
      throw error;
    }
  }

  async disconnect(): Promise<void> {
    if (this.connection) {
      try {
        this.isIntentionalDisconnect = true;
        
        if (this.connection.state === signalR.HubConnectionState.Connected) {
          try {
            await this.connection.invoke('NotifyLogout');
            console.log('✅ Notified backend of logout successfully');
            await new Promise(resolve => setTimeout(resolve, 100));
          } catch (invokeError) {
            console.warn('⚠️ Failed to notify backend of logout:', invokeError);
          }
        }
        
        // Remove all event handlers
        this.connection.off('ReceiveMessage');
        this.connection.off('MessageSent');
        this.connection.off('UserTyping');
        this.connection.off('MessageStatusUpdated');
        this.connection.off('ConversationMarkedAsRead');
        this.connection.off('MessageError');
        this.connection.off('MessageEdited');
        this.connection.off('MessageDeleted');
        this.connection.off('ReactionUpdated');
        this.connection.off('ConversationAdded');
        this.connection.off('GroupUpdated');
        this.connection.off('GroupDeleted');
        this.connection.off('GroupRemoved');
        this.connection.off('MemberAdded');
        this.connection.off('MemberRemoved');
        this.connection.off('MessagePinned');
        this.connection.off('MessageUnpinned');
        this.connection.off('ChannelUpdated');
        this.connection.off('ChannelPostPublished');
        this.connection.off('PostViewed');
        this.connection.off('MessageViewersUpdated');
        this.connection.off('MentionReceived');
        this.connection.off('GroupNotification');
        
        await this.connection.stop();
        console.log('SignalR Disconnected');
      } catch (error) {
        console.error('Error disconnecting SignalR:', error);
      } finally {
        this.connection = null;
        this.reconnectAttempts = 0;
      }
    }
  }

  // Send message
  async sendMessage(request: SendMessageRequest): Promise<void> {
    if (!this.connection || this.connection.state !== signalR.HubConnectionState.Connected) {
      throw new Error('SignalR not connected');
    }
    await this.connection.invoke('SendMessage', request);
  }

  // Send media message (Phase 2)
  async sendMediaMessage(
    conversationId: string,
    mediaUrl: string,
    type: string,
    thumbnailUrl?: string,
    metadata?: MessageMetadata,
    replyToMessageId?: string,
    tempId?: string
  ): Promise<void> {
    if (!this.connection || this.connection.state !== signalR.HubConnectionState.Connected) {
      throw new Error('SignalR not connected');
    }
    await this.connection.invoke('SendMediaMessage', conversationId, mediaUrl, type, thumbnailUrl, metadata, replyToMessageId, tempId);
  }

  // Edit message (Phase 2)
  async editMessage(messageId: string, newContent: string): Promise<void> {
    if (!this.connection || this.connection.state !== signalR.HubConnectionState.Connected) {
      throw new Error('SignalR not connected');
    }
    await this.connection.invoke('EditMessage', messageId, newContent);
  }

  // Delete message (Phase 2)
  async deleteMessage(messageId: string, deleteForEveryone: boolean): Promise<void> {
    if (!this.connection || this.connection.state !== signalR.HubConnectionState.Connected) {
      throw new Error('SignalR not connected');
    }
    await this.connection.invoke('DeleteMessage', messageId, deleteForEveryone);
  }

  // Add reaction (Phase 2)
  async addReaction(messageId: string, emoji: string): Promise<void> {
    if (!this.connection || this.connection.state !== signalR.HubConnectionState.Connected) {
      throw new Error('SignalR not connected');
    }
    await this.connection.invoke('AddReaction', messageId, emoji);
  }

  // Remove reaction (Phase 2)
  async removeReaction(messageId: string, emoji: string): Promise<void> {
    if (!this.connection || this.connection.state !== signalR.HubConnectionState.Connected) {
      throw new Error('SignalR not connected');
    }
    await this.connection.invoke('RemoveReaction', messageId, emoji);
  }

  // Forward message (Phase 2)
  async forwardMessage(messageId: string, toConversationId: string): Promise<void> {
    if (!this.connection || this.connection.state !== signalR.HubConnectionState.Connected) {
      throw new Error('SignalR not connected');
    }
    await this.connection.invoke('ForwardMessage', messageId, toConversationId);
  }

  async forwardMessages(messageId: string, toConversationIds: string[], comment?: string): Promise<void> {
    if (!this.connection || this.connection.state !== signalR.HubConnectionState.Connected) {
      throw new Error('SignalR not connected');
    }
    await this.connection.invoke('ForwardMessages', messageId, toConversationIds, comment || null);
  }

  // Send typing indicator
  async sendTypingIndicator(conversationId: string, isTyping: boolean): Promise<void> {
    if (!this.connection || this.connection.state !== signalR.HubConnectionState.Connected) {
      return;
    }
    await this.connection.invoke('TypingIndicator', conversationId, isTyping);
  }

  // Mark message as read
  async markMessageRead(messageId: string, conversationId: string): Promise<void> {
    if (!this.connection || this.connection.state !== signalR.HubConnectionState.Connected) {
      return;
    }
    await this.connection.invoke('MessageRead', messageId, conversationId);
  }

  // Mark entire conversation as read
  async markConversationAsRead(conversationId: string): Promise<void> {
    if (!this.connection || this.connection.state !== signalR.HubConnectionState.Connected) {
      return;
    }
    await this.connection.invoke('MarkConversationAsRead', conversationId);
  }

  async joinGroup(groupId: string): Promise<void> {
    if (!this.connection || this.connection.state !== signalR.HubConnectionState.Connected) return;
    await this.connection.invoke('JoinGroup', groupId);
  }

  async leaveGroup(groupId: string): Promise<void> {
    if (!this.connection || this.connection.state !== signalR.HubConnectionState.Connected) return;
    await this.connection.invoke('LeaveGroup', groupId);
  }

  // Event handlers
  onReceiveMessage(callback: (message: Message) => void): void {
    this.connection?.on('ReceiveMessage', callback);
  }

  onMessageSent(callback: (message: Message) => void): void {
    this.connection?.on('MessageSent', callback);
  }

  onUserTyping(callback: (data: TypingIndicator) => void): void {
    this.connection?.on('UserTyping', callback);
  }

  onMessageStatusUpdated(callback: (data: { messageId: string; status: string; readAt?: string }) => void): void {
    this.connection?.on('MessageStatusUpdated', callback);
  }

  onConversationMarkedAsRead(callback: (data: { conversationId: string; messageIds: string[]; status: string; readAt: string }) => void): void {
    this.connection?.on('ConversationMarkedAsRead', callback);
  }

  onMessageError(callback: (error: string) => void): void {
    this.connection?.on('MessageError', callback);
  }

  // Phase 2 event handlers
  onMessageEdited(callback: (message: Message) => void): void {
    this.connection?.on('MessageEdited', callback);
  }

  onMessageDeleted(callback: (data: { messageId: string; conversationId: string; deletedForEveryone: boolean }) => void): void {
    this.connection?.on('MessageDeleted', callback);
  }

  onReactionUpdated(callback: (data: { messageId: string; conversationId: string; reactions: MessageReaction[] }) => void): void {
    this.connection?.on('ReactionUpdated', callback);
  }

  onConversationAdded(callback: (payload: unknown) => void): void {
    this.connection?.on('ConversationAdded', callback);
  }

  onGroupUpdated(callback: (payload: unknown) => void): void {
    this.connection?.on('GroupUpdated', callback);
    this.connection?.on('GroupSettingsUpdated', callback);
    this.connection?.on('ChannelUpdated', callback);
  }

  onGroupDeleted(callback: (payload: unknown) => void): void {
    this.connection?.on('GroupDeleted', callback);
    this.connection?.on('GroupRemoved', callback);
  }

  onMemberChanged(callback: (payload: unknown) => void): void {
    this.connection?.on('MemberAdded', callback);
    this.connection?.on('MemberRemoved', callback);
  }

  onPinnedMessageChanged(callback: (payload: unknown) => void): void {
    this.connection?.on('MessagePinned', callback);
    this.connection?.on('MessageUnpinned', callback);
  }

  onGroupMessageSent(callback: (conversationId: string, message: Message) => void): void {
    this.connection?.on('GroupMessageSent', callback);
  }

  onChannelPostPublished(callback: (conversationId: string, message: Message) => void): void {
    this.connection?.on('ChannelPostPublished', callback);
  }

  onPostViewed(callback: (payload: { postId: string; userId: string }) => void): void {
    this.connection?.on('PostViewed', callback);
  }

  onMessageViewersUpdated(callback: (payload: { conversationId: string; viewerId: string; viewerDisplayName: string; viewedAt: string; messageIds: string[] }) => void): void {
    this.connection?.on('MessageViewersUpdated', callback);
  }

  offMessageViewersUpdated(): void {
    this.connection?.off('MessageViewersUpdated');
  }

  onMentionReceived(callback: (payload: { messageId: string; conversationId: string; conversationType: string; fromUserId: string; fromDisplayName: string; preview: string; sentAt: string }) => void): void {
    this.connection?.on('MentionReceived', callback);
  }

  offMentionReceived(): void {
    this.connection?.off('MentionReceived');
  }

  onGroupNotification(callback: (payload: unknown) => void): void {
    this.connection?.on('GroupNotification', callback);
  }

  // Remove event handlers
  offReceiveMessage(): void {
    this.connection?.off('ReceiveMessage');
  }

  offMessageSent(): void {
    this.connection?.off('MessageSent');
  }

  offUserTyping(): void {
    this.connection?.off('UserTyping');
  }

  offMessageStatusUpdated(): void {
    this.connection?.off('MessageStatusUpdated');
  }

  offConversationMarkedAsRead(): void {
    this.connection?.off('ConversationMarkedAsRead');
  }

  offMessageError(): void {
    this.connection?.off('MessageError');
  }

  offMessageEdited(): void {
    this.connection?.off('MessageEdited');
  }

  offMessageDeleted(): void {
    this.connection?.off('MessageDeleted');
  }

  offReactionUpdated(): void {
    this.connection?.off('ReactionUpdated');
  }

  offPhase3Events(): void {
    this.connection?.off('ConversationAdded');
    this.connection?.off('GroupUpdated');
    this.connection?.off('GroupSettingsUpdated');
    this.connection?.off('GroupDeleted');
    this.connection?.off('GroupRemoved');
    this.connection?.off('MemberAdded');
    this.connection?.off('MemberRemoved');
    this.connection?.off('MessagePinned');
    this.connection?.off('MessageUnpinned');
    this.connection?.off('ChannelUpdated');
    this.connection?.off('GroupMessageSent');
    this.connection?.off('ChannelPostPublished');
    this.connection?.off('PostViewed');
    this.connection?.off('GroupNotification');
  }

  getConnectionState(): signalR.HubConnectionState | null {
    return this.connection?.state ?? null;
  }
}

export const signalRService = new SignalRService();
