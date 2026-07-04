import React from 'react';
import { Loader } from 'lucide-react';
import type { GroupMember } from '../types';

interface TypingIndicatorProps {
  typingUserIds: string[];
  conversationType?: string;
  groupMembers: GroupMember[];
}

// Presentational typing indicator, extracted from ChatPage. Renders nothing when
// nobody is typing.
export const TypingIndicator: React.FC<TypingIndicatorProps> = ({
  typingUserIds,
  conversationType,
  groupMembers,
}) => {
  if (typingUserIds.length === 0) return null;

  const label = (() => {
    if (conversationType === 'OneToOne') return 'typing...';
    const names = typingUserIds
      .map((uid) => groupMembers.find((m) => m.userId === uid)?.displayName)
      .filter((n): n is string => Boolean(n));
    if (names.length === 0) return 'typing...';
    if (names.length === 1) return `${names[0]} is typing...`;
    if (names.length === 2) return `${names[0]} and ${names[1]} are typing...`;
    return `${names[0]}, ${names[1]} and ${names.length - 2} more are typing...`;
  })();

  return (
    <div className="flex justify-start">
      <div className="brutal-badge-warning flex items-center gap-2">
        <Loader size={16} strokeWidth={2.5} className="animate-spin" />
        {label}
      </div>
    </div>
  );
};
