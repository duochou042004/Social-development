import React, { useState, useEffect } from 'react';
import { X, Search, Loader, TrendingUp } from 'lucide-react';
import { useQuery } from '@tanstack/react-query';
import { apiService } from '../services';

interface GiphyGif {
  id: string;
  title: string;
  images: {
    fixed_height: {
      url: string;
      width: string;
      height: string;
    };
    downsized: {
      url: string;
      width: string;
      height: string;
    };
  };
}

interface GifPickerProps {
  onSelect: (gifUrl: string) => void;
  onClose: () => void;
}

const GifPicker: React.FC<GifPickerProps> = ({ onSelect, onClose }) => {
  const [searchQuery, setSearchQuery] = useState('');
  const [debouncedQuery, setDebouncedQuery] = useState('');

  // Debounce the search box (500ms); an empty query falls back to trending.
  useEffect(() => {
    const trimmed = searchQuery.trim();
    const timeout = window.setTimeout(() => setDebouncedQuery(trimmed), trimmed ? 500 : 0);
    return () => clearTimeout(timeout);
  }, [searchQuery]);

  const showTrending = debouncedQuery === '';

  const { data: gifs = [], isFetching: loading } = useQuery({
    queryKey: ['gifs', debouncedQuery],
    queryFn: async () => {
      const response = showTrending
        ? await apiService.getTrendingGifs(30)
        : await apiService.searchGifs(debouncedQuery, 30);
      return response.data as GiphyGif[];
    },
  });

  const handleGifClick = (gif: GiphyGif) => {
    onSelect(gif.images.downsized.url);
    onClose();
  };

  return (
    <div className="fixed inset-0 z-50 flex items-end md:items-center justify-center bg-black bg-opacity-50" onClick={onClose}>
      <div 
        className="bg-white w-full md:w-[600px] h-[70vh] md:h-[600px] md:rounded-t-2xl md:rounded-b-2xl rounded-t-2xl flex flex-col"
        onClick={(e) => e.stopPropagation()}
      >
        {/* Header */}
        <div className="flex items-center justify-between p-4 border-b-4 border-black">
          <div className="flex items-center gap-2">
            <TrendingUp className="w-6 h-6" />
            <h3 className="text-xl font-black">
              {showTrending ? 'Trending GIFs' : 'Search GIFs'}
            </h3>
          </div>
          <button
            onClick={onClose}
            className="p-2 hover:bg-gray-100 border-2 border-black rounded-lg transition-colors"
          >
            <X className="w-5 h-5" />
          </button>
        </div>

        {/* Search Input */}
        <div className="p-4 border-b-4 border-black">
          <div className="relative">
            <Search className="absolute left-3 top-1/2 transform -translate-y-1/2 w-5 h-5 text-gray-400" />
            <input
              type="text"
              value={searchQuery}
              onChange={(e) => setSearchQuery(e.target.value)}
              placeholder="Search for GIFs..."
              className="w-full pl-10 pr-4 py-3 border-4 border-black rounded-xl font-bold focus:outline-none focus:ring-4 focus:ring-blue-300"
              autoFocus
            />
          </div>
        </div>

        {/* GIF Grid */}
        <div className="flex-1 overflow-y-auto p-4">
          {loading ? (
            <div className="flex items-center justify-center h-full">
              <Loader className="w-8 h-8 animate-spin" />
            </div>
          ) : gifs.length > 0 ? (
            <div className="grid grid-cols-2 gap-3">
              {gifs.map((gif) => (
                <button
                  key={gif.id}
                  onClick={() => handleGifClick(gif)}
                  className="relative overflow-hidden rounded-xl border-4 border-black hover:border-blue-500 hover:scale-105 transition-all duration-200 aspect-square bg-gray-100"
                >
                  <img
                    src={gif.images.fixed_height.url}
                    alt={gif.title}
                    className="w-full h-full object-cover"
                    loading="lazy"
                  />
                </button>
              ))}
            </div>
          ) : (
            <div className="flex flex-col items-center justify-center h-full text-gray-400">
              <Search className="w-16 h-16 mb-4" />
              <p className="text-lg font-bold">No GIFs found</p>
              <p className="text-sm">Try a different search term</p>
            </div>
          )}
        </div>

        {/* Footer - Powered by Giphy */}
        <div className="p-3 border-t-4 border-black bg-gray-50">
          <p className="text-center text-sm font-bold text-gray-500">
            Powered by <span className="text-black">GIPHY</span>
          </p>
        </div>
      </div>
    </div>
  );
};

export default GifPicker;
