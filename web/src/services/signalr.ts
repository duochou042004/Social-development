import * as signalR from '@microsoft/signalr';
import type { Message, SendAck, SendMessageRequest, TypingIndicator, MessageMetadata, MessageReaction } from '../types';
import { HUB_URL } from '../config';
import { apiService } from './api';
import { authTokenStore, isTokenExpiring } from './authToken';
import { backoffDelay } from './sendQueue';

// idle: signed out. disconnected: automatic attempts are used up; reconnect() starts again.
export type ConnectionState = 'idle' | 'connecting' | 'connected' | 'reconnecting' | 'disconnected';

// Two to four minutes of waiting with the delays of backoffDelay.
const MAX_RECONNECT_ATTEMPTS = 12;

const reconnectDelay = (attempt: number): number | null =>
  attempt < MAX_RECONNECT_ATTEMPTS ? backoffDelay(attempt) : null;

// Read at connection/reconnect time so an HTTP refresh is immediately visible to SignalR. A long
// outage can outlive the token, so refresh it here instead of failing every attempt.
async function currentAccessToken(): Promise<string> {
  const token = authTokenStore.get() ?? '';
  if (!token || !isTokenExpiring(token)) return token;
  const { accessToken } = await apiService.refreshSession();
  authTokenStore.set(accessToken);
  return accessToken;
}

class SignalRService {
  private connection: signalR.HubConnection | null = null;
  private state: ConnectionState = 'idle';
  private readonly stateListeners = new Set<(state: ConnectionState) => void>();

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

    const connection = new signalR.HubConnectionBuilder()
      .withUrl(HUB_URL, {
        accessTokenFactory: currentAccessToken,
      })
      .withAutomaticReconnect({
        nextRetryDelayInMilliseconds: ({ previousRetryCount }) => reconnectDelay(previousRetryCount),
      })
      .configureLogging(signalR.LogLevel.Information)
      .build();
    this.connection = connection;

    connection.onreconnecting(() => this.setState(connection, 'reconnecting'));
    connection.onreconnected(() => this.setState(connection, 'connected'));
    // Automatic attempts are used up, or the server refused a reconnect. disconnect() has already
    // cleared this.connection, so a logout is ignored here.
    connection.onclose(() => this.setState(connection, 'disconnected'));

    await this.start(connection);
  }

  // The first connection is not covered by withAutomaticReconnect, so it gets the same bounded retry.
  // The connection object and its event handlers stay the same.
  private async start(connection: signalR.HubConnection): Promise<void> {
    this.setState(connection, 'connecting');
    for (let attempt = 0; ; attempt++) {
      try {
        await connection.start();
        this.setState(connection, 'connected');
        return;
      } catch (error) {
        if (this.connection !== connection) return;
        const delay = reconnectDelay(attempt);
        if (delay === null) {
          this.setState(connection, 'disconnected');
          throw error;
        }
        this.setState(connection, 'reconnecting');
        await new Promise((resolve) => setTimeout(resolve, delay));
        if (this.connection !== connection) return;
      }
    }
  }

  // Starts again after the automatic attempts are used up. Does nothing in any other state.
  async reconnect(): Promise<void> {
    if (!this.connection || this.state !== 'disconnected') return;
    await this.start(this.connection).catch((error) => console.error('SignalR reconnect failed:', error));
  }

  isConnected(): boolean {
    return this.connection?.state === signalR.HubConnectionState.Connected;
  }

  // Calls the listener with the current state and on every change.
  onConnectionStateChange(listener: (state: ConnectionState) => void): () => void {
    this.stateListeners.add(listener);
    listener(this.state);
    return () => this.stateListeners.delete(listener);
  }

  private setState(connection: signalR.HubConnection | null, state: ConnectionState): void {
    if (this.connection !== connection) return;
    this.state = state;
    this.stateListeners.forEach((listener) => listener(state));
  }

  async disconnect(): Promise<void> {
    const connection = this.connection;
    if (connection) {
      // First, so that the close below is not taken for a lost connection.
      this.setState(connection, 'idle');
      this.connection = null;
      try {
        if (connection.state === signalR.HubConnectionState.Connected) {
          try {
            await connection.invoke('NotifyLogout');
            console.log('✅ Notified backend of logout successfully');
            await new Promise(resolve => setTimeout(resolve, 100));
          } catch (invokeError) {
            console.warn('⚠️ Failed to notify backend of logout:', invokeError);
          }
        }
        
        // Remove all event handlers
        connection.off('ReceiveMessage');
        connection.off('MessageSent');
        connection.off('UserTyping');
        connection.off('MessageStatusUpdated');
        connection.off('ConversationMarkedAsRead');
        connection.off('MessageError');
        connection.off('MessageEdited');
        connection.off('MessageDeleted');
        connection.off('ReactionUpdated');
        connection.off('ConversationAdded');
        connection.off('GroupUpdated');
        connection.off('GroupDeleted');
        connection.off('GroupRemoved');
        connection.off('MemberAdded');
        connection.off('MemberRemoved');
        connection.off('MessagePinned');
        connection.off('MessageUnpinned');
        connection.off('ChannelUpdated');
        connection.off('ChannelPostPublished');
        connection.off('PostViewed');
        connection.off('MessageViewersUpdated');
        connection.off('MentionReceived');
        connection.off('GroupNotification');
        
        await connection.stop();
        console.log('SignalR Disconnected');
      } catch (error) {
        console.error('Error disconnecting SignalR:', error);
      }
    }
  }

  // Send message
  async sendMessage(request: SendMessageRequest): Promise<SendAck> {
    if (!this.connection || this.connection.state !== signalR.HubConnectionState.Connected) {
      throw new Error('SignalR not connected');
    }
    return this.connection.invoke<SendAck>('SendMessage', request);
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
  ): Promise<SendAck> {
    if (!this.connection || this.connection.state !== signalR.HubConnectionState.Connected) {
      throw new Error('SignalR not connected');
    }
    return this.connection.invoke<SendAck>('SendMediaMessage', conversationId, mediaUrl, type, thumbnailUrl, metadata, replyToMessageId, tempId);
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
