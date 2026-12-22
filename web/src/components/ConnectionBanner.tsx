import React from 'react';
import { signalRService } from '../services';
import { useUiStore } from '../stores/uiStore';

// Shown while the realtime connection is down. Messages written meanwhile wait in the send queue.
export const ConnectionBanner: React.FC = () => {
  const state = useUiStore((s) => s.connectionState);
  if (state !== 'reconnecting' && state !== 'disconnected') return null;

  return (
    <div role="status" className="border-b-4 border-black bg-orange-200 px-4 py-2 text-sm font-bold flex items-center justify-center gap-3">
      {state === 'reconnecting' ? (
        <span>Connection lost. Reconnecting...</span>
      ) : (
        <>
          <span>Disconnected. New messages are sent after you reconnect.</span>
          <button type="button" className="underline" onClick={() => void signalRService.reconnect()}>
            Reconnect
          </button>
        </>
      )}
    </div>
  );
};

export default ConnectionBanner;
