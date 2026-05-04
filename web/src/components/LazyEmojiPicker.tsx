import React, { Suspense, lazy, type ComponentProps } from 'react';

// Defer the 270KB emoji-picker-react bundle until the user actually opens
// a picker. Keeps initial Chat hydration fast on slow networks.
const EmojiPickerInner = lazy(() => import('emoji-picker-react'));

type LazyEmojiPickerProps = ComponentProps<typeof EmojiPickerInner>;

const Skeleton: React.FC<{ width?: number | string; height?: number | string }> = ({ width = 320, height = 360 }) => (
  <div
    style={{ width, height }}
    className="flex items-center justify-center bg-gray-50 rounded-lg border border-gray-200"
  >
    <div className="flex flex-col items-center gap-2 text-gray-400 text-sm">
      <div className="w-6 h-6 border-2 border-gray-300 border-t-gray-500 rounded-full animate-spin" />
      <span>Loading emoji picker...</span>
    </div>
  </div>
);

export const LazyEmojiPicker: React.FC<LazyEmojiPickerProps> = (props) => {
  return (
    <Suspense fallback={<Skeleton width={props.width} height={props.height} />}>
      <EmojiPickerInner {...props} />
    </Suspense>
  );
};

export default LazyEmojiPicker;

