import React, { useState, useEffect } from 'react';
import { X, Package, Plus, Loader } from 'lucide-react';
import { useQuery } from '@tanstack/react-query';
import { apiService } from '../services';
import { useStickerUiStore } from '../stores/stickerUiStore';
import type { Sticker } from '../types';

interface StickerPickerProps {
  onSelect: (stickerUrl: string) => void;
  onClose: () => void;
}

const StickerPicker: React.FC<StickerPickerProps> = ({ onSelect, onClose }) => {
  // Server data via TanStack Query (cached), UI selection via local + Zustand state.
  const { data: packs = [], isLoading: loading } = useQuery({
    queryKey: ['stickerPacks'],
    queryFn: () => apiService.getMyPacks(),
  });

  const { lastPackId, setLastPackId } = useStickerUiStore();
  const [selectedPackId, setSelectedPackId] = useState<string | null>(null);

  // Default to the last-viewed pack (persisted) or the first available pack.
  useEffect(() => {
    if (selectedPackId || packs.length === 0) return;
    const preferred = packs.find((p) => p.id === lastPackId) ?? packs[0];
    setSelectedPackId(preferred.id);
  }, [packs, lastPackId, selectedPackId]);

  const selectedPack = packs.find((p) => p.id === selectedPackId) ?? null;

  const { data: stickers = [], isLoading: loadingStickers } = useQuery({
    queryKey: ['stickers', selectedPackId],
    queryFn: () => apiService.getStickersByPackId(selectedPackId!),
    enabled: !!selectedPackId,
  });

  const selectPack = (packId: string) => {
    setSelectedPackId(packId);
    setLastPackId(packId);
  };

  const handleStickerClick = (sticker: Sticker) => {
    onSelect(sticker.imageUrl);
    onClose();
  };

  return (
    <div className="fixed inset-0 z-50 flex items-end md:items-center justify-center bg-black bg-opacity-50" onClick={onClose}>
      <div 
        className="bg-white w-full md:w-[700px] h-[70vh] md:h-[600px] md:rounded-t-2xl md:rounded-b-2xl rounded-t-2xl flex"
        onClick={(e) => e.stopPropagation()}
      >
        {/* Sidebar - Sticker Packs */}
        <div className="w-20 md:w-24 border-r-4 border-black flex flex-col bg-gray-50">
          <div className="p-3 border-b-4 border-black bg-white">
            <Package className="w-6 h-6 mx-auto" />
          </div>
          <div className="flex-1 overflow-y-auto">
            {packs.map((pack) => (
              <button
                key={pack.id}
                onClick={() => selectPack(pack.id)}
                className={`w-full p-3 border-b-2 border-gray-200 hover:bg-white transition-colors ${
                  selectedPack?.id === pack.id ? 'bg-white border-l-4 border-l-blue-500' : ''
                }`}
                title={pack.name}
              >
                <img
                  src={pack.iconUrl}
                  alt={pack.name}
                  className="w-12 h-12 object-cover rounded-lg mx-auto"
                />
              </button>
            ))}
          </div>
          <div className="p-3 border-t-4 border-black bg-white">
            <button
              onClick={() => {/* TODO: Open sticker pack store */}}
              className="w-full p-2 hover:bg-gray-100 border-2 border-black rounded-lg"
              title="Add more packs"
            >
              <Plus className="w-5 h-5 mx-auto" />
            </button>
          </div>
        </div>

        {/* Main Content - Stickers */}
        <div className="flex-1 flex flex-col">
          {/* Header */}
          <div className="flex items-center justify-between p-4 border-b-4 border-black">
            <div>
              <h3 className="text-xl font-black">{selectedPack?.name || 'Stickers'}</h3>
              {selectedPack?.description && (
                <p className="text-sm text-gray-600">{selectedPack.description}</p>
              )}
            </div>
            <button
              onClick={onClose}
              className="p-2 hover:bg-gray-100 border-2 border-black rounded-lg transition-colors"
            >
              <X className="w-5 h-5" />
            </button>
          </div>

          {/* Stickers Grid */}
          <div className="flex-1 overflow-y-auto p-4">
            {loading ? (
              <div className="flex items-center justify-center h-full">
                <Loader className="w-8 h-8 animate-spin" />
              </div>
            ) : loadingStickers ? (
              <div className="flex items-center justify-center h-full">
                <Loader className="w-8 h-8 animate-spin" />
              </div>
            ) : stickers.length > 0 ? (
              <div className="grid grid-cols-4 md:grid-cols-5 gap-3">
                {stickers.map((sticker) => (
                  <button
                    key={sticker.id}
                    onClick={() => handleStickerClick(sticker)}
                    className="aspect-square hover:scale-110 transition-transform duration-200 rounded-xl overflow-hidden bg-gray-50 hover:bg-gray-100 p-2"
                    title={sticker.name}
                  >
                    <img
                      src={sticker.imageUrl}
                      alt={sticker.name || 'Sticker'}
                      className="w-full h-full object-contain"
                    />
                  </button>
                ))}
              </div>
            ) : (
              <div className="flex flex-col items-center justify-center h-full text-gray-400">
                <Package className="w-16 h-16 mb-4" />
                <p className="text-lg font-bold">No stickers yet</p>
                <p className="text-sm">Add some sticker packs to get started</p>
              </div>
            )}
          </div>
        </div>
      </div>
    </div>
  );
};

export default StickerPicker;
