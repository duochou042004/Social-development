import { useEffect } from 'react';
import { offlineQueueService, signalRService } from '../services';

// Flushes queued offline messages when connectivity returns, on mount (if online),
// and on a 30s interval. Extracted from ChatContext as a single responsibility.
export function useOfflineSync(isAuthenticated: boolean) {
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
}
