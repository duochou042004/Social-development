import { useEffect, type Dispatch, type SetStateAction } from 'react';
import { offlineQueueService, signalRService } from '../services';
import { useUiStore } from '../stores/uiStore';
import { applyAck, isUnsent } from '../utils';
import type { ConversationListItem, Message } from '../types';

interface UseOfflineSyncParams {
  userId: string | undefined;
  setMessages: Dispatch<SetStateAction<Message[]>>;
  setConversations: Dispatch<SetStateAction<ConversationListItem[]>>;
}

// Runs the send queue for the signed-in user: sends when the hub is connected (not when the
// browser says it is online) and shows each message's state.
export function useOfflineSync({ userId, setMessages, setConversations }: UseOfflineSyncParams) {
  const setConnectionState = useUiStore((s) => s.setConnectionState);

  useEffect(() => {
    if (!userId) return;

    const unsubscribeQueue = offlineQueueService.subscribe(({ id, status, ack }) => {
      const update = (messages: Message[]): Message[] => {
        if (status === 'discarded') return messages.filter((m) => !(m.tempId === id && isUnsent(m)));
        if (status === 'sent') return ack ? applyAck(messages, ack) : messages;
        return messages.map((m) => (m.tempId === id && isUnsent(m) ? { ...m, status } : m));
      };
      setMessages(update);
      setConversations((prev) =>
        prev.map((conv) => {
          if (conv.lastMessage?.tempId !== id) return conv;
          const [lastMessage] = update([conv.lastMessage]);
          return lastMessage ? { ...conv, lastMessage } : conv;
        })
      );
    });

    const unsubscribeConnection = signalRService.onConnectionStateChange((state) => {
      setConnectionState(state);
      if (state === 'connected') void offlineQueueService.flush();
    });

    const handleOnline = () => void signalRService.reconnect();
    window.addEventListener('online', handleOnline);
    offlineQueueService.setUser(userId);

    return () => {
      unsubscribeQueue();
      unsubscribeConnection();
      window.removeEventListener('online', handleOnline);
      offlineQueueService.setUser(null);
    };
  }, [userId, setMessages, setConversations, setConnectionState]);
}
