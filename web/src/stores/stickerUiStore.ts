import { create } from 'zustand';
import { persist } from 'zustand/middleware';

// Client-side UI state (Zustand). Remembers the last sticker pack the user
// viewed so the picker reopens where they left off. Persisted to localStorage.
interface StickerUiState {
  lastPackId: string | null;
  setLastPackId: (id: string | null) => void;
}

export const useStickerUiStore = create<StickerUiState>()(
  persist(
    (set) => ({
      lastPackId: null,
      setLastPackId: (id) => set({ lastPackId: id }),
    }),
    { name: 'sticker-ui' }
  )
);
