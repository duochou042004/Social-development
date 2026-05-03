import React, { useState, type ReactNode } from 'react';
import { useSwipeable } from 'react-swipeable';
import { Trash2 } from 'lucide-react';

interface SwipeableConversationProps {
  children: ReactNode;
  onSwipeLeft?: () => void;
  conversationId: string;
}

export const SwipeableConversation: React.FC<SwipeableConversationProps> = ({
  children,
  onSwipeLeft,
}) => {
  const [swipeOffset, setSwipeOffset] = useState(0);
  const [deleteVisible, setDeleteVisible] = useState(false);

  const handlers = useSwipeable({
    onSwiping: (eventData) => {
      const delta = eventData.deltaX;
      
      // Left swipe only
      if (delta < 0 && delta >= -150) {
        setSwipeOffset(delta);
        if (delta < -60) {
          setDeleteVisible(true);
        } else {
          setDeleteVisible(false);
        }
      }
    },
    onSwiped: (eventData) => {
      const delta = eventData.deltaX;
      
      // Trigger delete on left swipe past threshold
      if (delta < -60) {
        onSwipeLeft?.();
      }
      
      // Reset
      setSwipeOffset(0);
      setDeleteVisible(false);
    },
    trackMouse: false,
    trackTouch: true,
  });

  return (
    <div className="relative overflow-hidden">
      {/* Right action buttons (revealed on left swipe) */}
      <div className="absolute right-0 top-0 bottom-0 flex items-center gap-2 pr-4">
        {deleteVisible && (
          <div className="brutal-badge bg-red-500 text-white p-3 animate-pulse">
            <Trash2 size={20} strokeWidth={2.5} />
          </div>
        )}
      </div>
      
      {/* Swipeable content */}
      <div
        {...handlers}
        style={{
          transform: `translateX(${swipeOffset}px)`,
          transition: swipeOffset === 0 ? 'transform 0.2s ease-out' : 'none',
        }}
        className="relative z-10"
      >
        {children}
      </div>
    </div>
  );
};

export default SwipeableConversation;
