import React, { useState, type ReactNode } from 'react';
import { useSwipeable } from 'react-swipeable';
import { Reply, Trash2 } from 'lucide-react';

interface SwipeableMessageProps {
  children: ReactNode;
  onSwipeRight?: () => void;
  onSwipeLeft?: () => void;
  enableRightSwipe?: boolean;
  enableLeftSwipe?: boolean;
  isOwn?: boolean;
}

export const SwipeableMessage: React.FC<SwipeableMessageProps> = ({
  children,
  onSwipeRight,
  onSwipeLeft,
  enableRightSwipe = true,
  enableLeftSwipe = false,
  isOwn = false,
}) => {
  const [swipeOffset, setSwipeOffset] = useState(0);
  const [actionVisible, setActionVisible] = useState<'reply' | 'delete' | null>(null);

  const handlers = useSwipeable({
    onSwiping: (eventData) => {
      const delta = eventData.deltaX;
      
      // Right swipe (reply)
      if (enableRightSwipe && delta > 0 && delta <= 80) {
        setSwipeOffset(delta);
        if (delta > 40) {
          setActionVisible('reply');
        } else {
          setActionVisible(null);
        }
      }
      
      // Left swipe (delete) - only for own messages
      if (enableLeftSwipe && isOwn && delta < 0 && delta >= -80) {
        setSwipeOffset(delta);
        if (delta < -40) {
          setActionVisible('delete');
        } else {
          setActionVisible(null);
        }
      }
    },
    onSwiped: (eventData) => {
      const delta = eventData.deltaX;
      
      // Trigger reply on right swipe
      if (enableRightSwipe && delta > 40) {
        onSwipeRight?.();
      }
      
      // Trigger delete on left swipe
      if (enableLeftSwipe && isOwn && delta < -40) {
        onSwipeLeft?.();
      }
      
      // Reset
      setSwipeOffset(0);
      setActionVisible(null);
    },
    trackMouse: false,
    trackTouch: true,
  });

  return (
    <div className="relative overflow-hidden">
      {/* Left action indicator (reply) */}
      {actionVisible === 'reply' && (
        <div className="absolute left-4 top-1/2 -translate-y-1/2 z-0">
          <div className="brutal-badge bg-green-500 text-white p-2 animate-pulse">
            <Reply size={20} strokeWidth={2.5} />
          </div>
        </div>
      )}
      
      {/* Right action indicator (delete) */}
      {actionVisible === 'delete' && (
        <div className="absolute right-4 top-1/2 -translate-y-1/2 z-0">
          <div className="brutal-badge bg-red-500 text-white p-2 animate-pulse">
            <Trash2 size={20} strokeWidth={2.5} />
          </div>
        </div>
      )}
      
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

export default SwipeableMessage;
