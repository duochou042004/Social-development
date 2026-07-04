import React from 'react';
import { ChevronDown } from 'lucide-react';

interface ScrollToBottomButtonProps {
  visible: boolean;
  pendingNewCount: number;
  onClick: () => void;
}

// Floating "scroll to latest" pill, extracted from ChatPage. Renders nothing
// when not visible.
export const ScrollToBottomButton: React.FC<ScrollToBottomButtonProps> = ({
  visible,
  pendingNewCount,
  onClick,
}) => {
  if (!visible) return null;

  return (
    <button
      type="button"
      onClick={onClick}
      className="absolute bottom-28 right-6 z-20 flex items-center gap-2 bg-black text-white border-2 border-black rounded-full px-4 py-2 shadow-[4px_4px_0_0_#000] hover:translate-y-[1px] hover:shadow-[3px_3px_0_0_#000] font-bold"
      aria-label="Scroll to latest messages"
    >
      <ChevronDown size={18} strokeWidth={3} />
      {pendingNewCount > 0 && (
        <span className="bg-yellow-300 text-black rounded-full px-2 py-0.5 text-xs font-black">
          {pendingNewCount} new
        </span>
      )}
    </button>
  );
};
