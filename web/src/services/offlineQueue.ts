import { indexedDBService, type PendingMessage } from './indexedDB';
import type { MessageMetadata } from '../types';

const MAX_RETRY_COUNT = 5;
const BASE_RETRY_DELAY = 1000; // 1 second

class OfflineQueueService {
  private isSyncing = false;
  private syncCallbacks: Map<string, (success: boolean) => void> = new Map();

  async queueTextMessage(
    conversationId: string,
    content: string,
    replyToMessageId?: string
  ): Promise<string> {
    const id = `pending_${Date.now()}_${Math.random().toString(36).substr(2, 9)}`;
    const message: PendingMessage = {
      id,
      conversationId,
      type: 'text',
      content,
      replyToMessageId,
      timestamp: Date.now(),
      retryCount: 0,
    };

    await indexedDBService.addPendingMessage(message);
    return id;
  }

  async queueMediaMessage(
    conversationId: string,
    mediaType: string,
    mediaUrl: string,
    thumbnailUrl?: string,
    metadata?: MessageMetadata
  ): Promise<string> {
    const id = `pending_${Date.now()}_${Math.random().toString(36).substr(2, 9)}`;
    const message: PendingMessage = {
      id,
      conversationId,
      type: 'media',
      mediaType,
      mediaUrl,
      thumbnailUrl,
      metadata,
      timestamp: Date.now(),
      retryCount: 0,
    };

    await indexedDBService.addPendingMessage(message);
    return id;
  }

  async syncPendingMessages(
    sendTextFn: (conversationId: string, content: string, replyToMessageId?: string) => Promise<void>,
    sendMediaFn: (conversationId: string, type: string, mediaUrl: string, thumbnailUrl?: string, metadata?: MessageMetadata) => Promise<void>
  ): Promise<void> {
    if (this.isSyncing) {
      console.log('📤 Sync already in progress, skipping...');
      return;
    }

    this.isSyncing = true;
    console.log('📤 Starting offline queue sync...');

    try {
      const pendingMessages = await indexedDBService.getPendingMessages();
      
      if (pendingMessages.length === 0) {
        console.log('📤 No pending messages to sync');
        return;
      }

      console.log(`📤 Syncing ${pendingMessages.length} pending messages`);

      // Sort by timestamp (oldest first)
      const sortedMessages = pendingMessages.sort((a, b) => a.timestamp - b.timestamp);

      for (const message of sortedMessages) {
        try {
          // Check if retry is needed (exponential backoff)
          if (message.lastRetry) {
            const timeSinceLastRetry = Date.now() - message.lastRetry;
            const requiredDelay = this.calculateRetryDelay(message.retryCount);
            
            if (timeSinceLastRetry < requiredDelay) {
              console.log(`⏳ Skipping message ${message.id}, waiting for retry delay`);
              continue;
            }
          }

          // Check max retry count
          if (message.retryCount >= MAX_RETRY_COUNT) {
            console.error(`❌ Max retry count reached for message ${message.id}, removing from queue`);
            await indexedDBService.deletePendingMessage(message.id);
            this.notifyCallback(message.id, false);
            continue;
          }

          // Attempt to send
          if (message.type === 'text' && message.content) {
            await sendTextFn(message.conversationId, message.content, message.replyToMessageId);
          } else if (message.type === 'media' && message.mediaUrl) {
            const mediaType = message.mediaType || this.getMediaType(message.metadata);
            await sendMediaFn(message.conversationId, mediaType, message.mediaUrl, message.thumbnailUrl, message.metadata);
          }

          // Success - remove from queue
          console.log(`✅ Successfully sent pending message ${message.id}`);
          await indexedDBService.deletePendingMessage(message.id);
          this.notifyCallback(message.id, true);
        } catch (error) {
          console.error(`❌ Failed to send pending message ${message.id}:`, error);
          
          // Update retry count
          message.retryCount++;
          message.lastRetry = Date.now();
          await indexedDBService.updatePendingMessage(message);
          
          console.log(`🔄 Retry count for message ${message.id}: ${message.retryCount}/${MAX_RETRY_COUNT}`);
        }
      }
    } finally {
      this.isSyncing = false;
      console.log('📤 Offline queue sync completed');
    }
  }

  private calculateRetryDelay(retryCount: number): number {
    // Exponential backoff: 1s, 2s, 4s, 8s, 16s
    return BASE_RETRY_DELAY * Math.pow(2, retryCount);
  }

  private getMediaType(metadata?: MessageMetadata): string {
    if (!metadata?.mimeType) return 'file';
    
    if (metadata.mimeType.startsWith('image/')) return 'image';
    if (metadata.mimeType.startsWith('video/')) return 'video';
    if (metadata.mimeType.startsWith('audio/')) return 'voice';
    return 'file';
  }

  registerCallback(messageId: string, callback: (success: boolean) => void): void {
    this.syncCallbacks.set(messageId, callback);
  }

  private notifyCallback(messageId: string, success: boolean): void {
    const callback = this.syncCallbacks.get(messageId);
    if (callback) {
      callback(success);
      this.syncCallbacks.delete(messageId);
    }
  }

  async getPendingCount(conversationId?: string): Promise<number> {
    const messages = await indexedDBService.getPendingMessages(conversationId);
    return messages.length;
  }

  async clearQueue(): Promise<void> {
    await indexedDBService.clearAll();
  }
}

export const offlineQueueService = new OfflineQueueService();
