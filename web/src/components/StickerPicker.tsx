import React, { useState, useEffect } from 'react';
import { ArrowLeft, Check, X, Package, Plus, Loader, Trash2 } from 'lucide-react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { apiService } from '../services';
import { useStickerUiStore } from '../stores/stickerUiStore';
import type { Sticker, StickerPack } from '../types';

interface StickerPickerProps {
  onSelect: (stickerUrl: string) => void;
  onClose: () => void;
}

const StickerPicker: React.FC<StickerPickerProps> = ({ onSelect, onClose }) => {
  const queryClient = useQueryClient();
  // Server data via TanStack Query (cached), UI selection via local + Zustand state.
  const { data: packs = [], isLoading: loading } = useQuery({
    queryKey: ['stickerPacks', 'mine'],
    queryFn: () => apiService.getMyPacks(),
  });

  const { lastPackId, setLastPackId } = useStickerUiStore();
  const [selectedPackId, setSelectedPackId] = useState<string | null>(null);
  const [showCatalog, setShowCatalog] = useState(false);

  // Default to the last-viewed pack (persisted) or the first available pack.
  useEffect(() => {
    if (packs.length === 0) {
      setSelectedPackId(null);
      return;
    }
    if (selectedPackId && packs.some((pack) => pack.id === selectedPackId)) {
      return;
    }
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

  const {
    data: catalogPacks = [],
    isLoading: loadingCatalog,
    isError: catalogFailed,
    refetch: refetchCatalog,
  } = useQuery({
    queryKey: ['stickerPacks', 'catalog'],
    queryFn: () => apiService.getAllStickerPacks(),
    enabled: showCatalog,
  });

  const addPack = useMutation({
    mutationFn: (packId: string) => apiService.addStickerPack(packId),
    onSuccess: async (_, packId) => {
      await queryClient.invalidateQueries({
        queryKey: ['stickerPacks', 'mine'],
      });
      setSelectedPackId(packId);
      setLastPackId(packId);
      setShowCatalog(false);
    },
  });

  const removePack = useMutation({
    mutationFn: (packId: string) => apiService.removeStickerPack(packId),
    onSuccess: async (_, packId) => {
      if (selectedPackId === packId) {
        setSelectedPackId(null);
        setLastPackId(null);
      }
      await queryClient.invalidateQueries({
        queryKey: ['stickerPacks', 'mine'],
      });
    },
  });

  const installedPackIds = new Set(packs.map((pack) => pack.id));
  const mutationFailed = addPack.isError || removePack.isError;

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
              onClick={() => {
                addPack.reset();
                removePack.reset();
                setShowCatalog(true);
              }}
              className="w-full p-2 hover:bg-gray-100 border-2 border-black rounded-lg"
              title="Manage sticker packs"
              aria-label="Manage sticker packs"
            >
              <Plus className="w-5 h-5 mx-auto" />
            </button>
          </div>
        </div>

        {/* Main Content - Stickers */}
        <div className="flex-1 flex flex-col">
          {/* Header */}
          <div className="flex items-center justify-between p-4 border-b-4 border-black">
            <div className="flex items-center gap-3 min-w-0">
              {showCatalog && (
                <button
                  type="button"
                  onClick={() => setShowCatalog(false)}
                  className="p-2 hover:bg-gray-100 border-2 border-black rounded-lg"
                  aria-label="Back to stickers"
                  title="Back to stickers"
                >
                  <ArrowLeft className="w-5 h-5" />
                </button>
              )}
              <div className="min-w-0">
                <h3 className="text-xl font-black truncate">
                  {showCatalog ? 'Sticker packs' : selectedPack?.name || 'Stickers'}
                </h3>
                {!showCatalog && selectedPack?.description && (
                  <p className="text-sm text-gray-600 truncate">{selectedPack.description}</p>
                )}
                {showCatalog && (
                  <p className="text-sm text-gray-600">Add or remove optional packs</p>
                )}
              </div>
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
            {showCatalog ? (
              <StickerPackCatalog
                packs={catalogPacks}
                installedPackIds={installedPackIds}
                loading={loadingCatalog}
                failed={catalogFailed}
                mutationFailed={mutationFailed}
                pendingPackId={addPack.variables || removePack.variables}
                mutationPending={addPack.isPending || removePack.isPending}
                onRetry={() => void refetchCatalog()}
                onAdd={(packId) => addPack.mutate(packId)}
                onRemove={(packId) => removePack.mutate(packId)}
              />
            ) : loading ? (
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
                <p className="text-sm">This pack does not contain any stickers yet.</p>
              </div>
            )}
          </div>
        </div>
      </div>
    </div>
  );
};

interface StickerPackCatalogProps {
  packs: StickerPack[];
  installedPackIds: Set<string>;
  loading: boolean;
  failed: boolean;
  mutationFailed: boolean;
  pendingPackId?: string;
  mutationPending: boolean;
  onRetry: () => void;
  onAdd: (packId: string) => void;
  onRemove: (packId: string) => void;
}

const StickerPackCatalog: React.FC<StickerPackCatalogProps> = ({
  packs,
  installedPackIds,
  loading,
  failed,
  mutationFailed,
  pendingPackId,
  mutationPending,
  onRetry,
  onAdd,
  onRemove,
}) => {
  if (loading) {
    return (
      <div className="flex items-center justify-center h-full">
        <Loader className="w-8 h-8 animate-spin" />
      </div>
    );
  }

  if (failed) {
    return (
      <div className="flex flex-col items-center justify-center h-full gap-3 text-center">
        <p className="font-bold text-red-700">Could not load sticker packs.</p>
        <button type="button" onClick={onRetry} className="brutal-btn-white">
          Try again
        </button>
      </div>
    );
  }

  return (
    <div className="space-y-3">
      {mutationFailed && (
        <div className="brutal-badge-danger w-full text-center">
          Could not update your sticker packs. Please try again.
        </div>
      )}
      {packs.length === 0 ? (
        <div className="flex flex-col items-center justify-center h-full text-gray-500 py-12">
          <Package className="w-16 h-16 mb-4" />
          <p className="font-bold">No sticker packs are available.</p>
        </div>
      ) : packs.map((pack) => {
        const installed = installedPackIds.has(pack.id);
        const pending = mutationPending && pendingPackId === pack.id;
        return (
          <article
            key={pack.id}
            className="border-[3px] border-black p-3 flex items-center gap-3 bg-white"
          >
            <img
              src={pack.iconUrl}
              alt=""
              className="w-14 h-14 object-contain rounded-lg bg-gray-50"
            />
            <div className="flex-1 min-w-0">
              <h4 className="font-black truncate">{pack.name}</h4>
              <p className="text-sm text-gray-600">
                {pack.stickerCount} stickers
                {pack.isDefault ? ' · Included for everyone' : ''}
              </p>
            </div>
            {pack.isDefault ? (
              <span className="brutal-badge flex items-center gap-1">
                <Check size={14} /> Included
              </span>
            ) : installed ? (
              <button
                type="button"
                onClick={() => onRemove(pack.id)}
                disabled={mutationPending}
                className="brutal-btn-white px-3 py-2 flex items-center gap-1"
                aria-label={`Remove ${pack.name}`}
              >
                {pending
                  ? <Loader size={16} className="animate-spin" />
                  : <Trash2 size={16} />}
                Remove
              </button>
            ) : (
              <button
                type="button"
                onClick={() => onAdd(pack.id)}
                disabled={mutationPending}
                className="brutal-btn-primary px-3 py-2 flex items-center gap-1"
                aria-label={`Add ${pack.name}`}
              >
                {pending
                  ? <Loader size={16} className="animate-spin" />
                  : <Plus size={16} />}
                Add
              </button>
            )}
          </article>
        );
      })}
    </div>
  );
};

export default StickerPicker;
