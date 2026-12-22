import { create } from 'zustand';
import type { ConnectionState } from '../services/signalr';

// Global UI/client state (Zustand). Currently the app-level error/toast message,
// moved out of ChatContext so it is not coupled to chat data.
interface UiState {
  error: string | null;
  setError: (error: string | null) => void;
  clearError: () => void;
  connectionState: ConnectionState;
  setConnectionState: (state: ConnectionState) => void;
}

export const useUiStore = create<UiState>((set) => ({
  error: null,
  setError: (error) => set({ error }),
  clearError: () => set({ error: null }),
  connectionState: 'idle',
  setConnectionState: (connectionState) => set({ connectionState }),
}));
