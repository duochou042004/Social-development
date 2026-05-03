import React, { useState, useRef, useEffect } from 'react';
import { Search, X, ArrowDown } from 'lucide-react';
import type { Message } from '../types';
import { apiService } from '../services';

interface MessageSearchProps {
  conversationId: string;
  messages: Message[];
  onSearchResults: (results: Message[], query: string) => void;
  onJumpToMessage: (messageId: string) => void;
  onClose: () => void;
}

export const MessageSearch: React.FC<MessageSearchProps> = ({
  conversationId,
  messages,
  onSearchResults,
  onJumpToMessage,
  onClose,
}) => {
  const [query, setQuery] = useState('');
  const [results, setResults] = useState<Message[]>([]);
  const [currentIndex, setCurrentIndex] = useState(0);
  const [loading, setLoading] = useState(false);
  const inputRef = useRef<HTMLInputElement>(null);

  useEffect(() => {
    inputRef.current?.focus();
  }, []);

  useEffect(() => {
    let isCancelled = false;

    if (query.length >= 2) {
      const search = async () => {
        setLoading(true);
        try {
          const serverResults = await apiService.searchMessages(conversationId, query, 100);
          if (isCancelled) return;

          const serverIds = new Set(serverResults.map((message) => message.id));
          const localMatches = messages.filter((message) =>
            message.content?.toLowerCase().includes(query.toLowerCase()) && !serverIds.has(message.id)
          );
          const combined = [...serverResults, ...localMatches].sort(
            (a, b) => new Date(a.createdAt).getTime() - new Date(b.createdAt).getTime()
          );

          setResults(combined);
          setCurrentIndex(0);
          onSearchResults(combined, query);
        } catch (error) {
          console.error('Failed to search messages:', error);
          if (isCancelled) return;

          const filtered = messages.filter(msg =>
            msg.content?.toLowerCase().includes(query.toLowerCase())
          );
          setResults(filtered);
          setCurrentIndex(0);
          onSearchResults(filtered, query);
        } finally {
          if (!isCancelled) {
            setLoading(false);
          }
        }
      };

      const timeoutId = window.setTimeout(search, 250);

      return () => {
        isCancelled = true;
        clearTimeout(timeoutId);
      };
    } else {
      setResults([]);
      setCurrentIndex(0);
      onSearchResults([], '');
      setLoading(false);
    }
  }, [query, conversationId, messages, onSearchResults]);

  const handleNext = () => {
    if (results.length > 0) {
      const nextIndex = (currentIndex + 1) % results.length;
      setCurrentIndex(nextIndex);
      onJumpToMessage(results[nextIndex].id);
    }
  };

  const handlePrevious = () => {
    if (results.length > 0) {
      const prevIndex = currentIndex === 0 ? results.length - 1 : currentIndex - 1;
      setCurrentIndex(prevIndex);
      onJumpToMessage(results[prevIndex].id);
    }
  };

  const handleKeyDown = (e: React.KeyboardEvent) => {
    if (e.key === 'Enter') {
      if (e.shiftKey) {
        handlePrevious();
      } else {
        handleNext();
      }
    } else if (e.key === 'Escape') {
      onClose();
    }
  };

  return (
    <div className="border-b-4 border-black bg-[#A7F3D0] p-3">
      <div className="flex items-center gap-2">
        <Search size={20} strokeWidth={2.5} className="text-gray-600" />
        <input
          ref={inputRef}
          type="text"
          value={query}
          onChange={(e) => setQuery(e.target.value)}
          onKeyDown={handleKeyDown}
          placeholder="Search in conversation..."
          className="flex-1 px-3 py-2 border-2 border-black rounded-lg font-bold focus:outline-none focus:ring-2 focus:ring-green-500"
        />
        {results.length > 0 && (
          <div className="flex items-center gap-2">
            <span className="font-bold text-sm whitespace-nowrap">
              {currentIndex + 1} / {results.length}
            </span>
            <button
              onClick={handlePrevious}
              className="brutal-btn-white px-2 py-2"
              title="Previous (Shift+Enter)"
            >
              <ArrowDown size={16} strokeWidth={2.5} className="rotate-180" />
            </button>
            <button
              onClick={handleNext}
              className="brutal-btn-white px-2 py-2"
              title="Next (Enter)"
            >
              <ArrowDown size={16} strokeWidth={2.5} />
            </button>
          </div>
        )}
        {loading && <span className="text-sm font-bold text-gray-600">Searching...</span>}
        <button
          onClick={onClose}
          className="brutal-btn-white px-2 py-2"
          title="Close (Esc)"
        >
          <X size={20} strokeWidth={2.5} />
        </button>
      </div>
      {query.length >= 2 && results.length === 0 && (
        <p className="text-sm font-bold text-gray-600 mt-2">No messages found</p>
      )}
    </div>
  );
};

export default MessageSearch;
