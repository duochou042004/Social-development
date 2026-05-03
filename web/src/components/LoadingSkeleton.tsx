import React from 'react';

interface SkeletonProps {
  className?: string;
}

const Skeleton: React.FC<SkeletonProps> = ({ className = '' }) => (
  <div className={`animate-pulse bg-gray-300 rounded ${className}`} />
);

export const ConversationSkeleton: React.FC = () => (
  <div className="conversation-item opacity-60">
    <div className="flex items-center gap-3">
      <Skeleton className="w-12 h-12 rounded-full" />
      <div className="flex-1">
        <Skeleton className="h-5 w-32 mb-2" />
        <Skeleton className="h-4 w-48" />
      </div>
      <Skeleton className="w-8 h-4" />
    </div>
  </div>
);

export const MessageSkeleton: React.FC<{ isOwn?: boolean }> = ({ isOwn = false }) => (
  <div className={`flex ${isOwn ? 'justify-end' : 'justify-start'} mb-4`}>
    {!isOwn && <Skeleton className="w-8 h-8 rounded-full mr-2 mt-1" />}
    <div className={`max-w-md ${isOwn ? 'items-end' : 'items-start'} flex flex-col`}>
      <Skeleton className={`h-16 ${isOwn ? 'w-48' : 'w-64'} rounded-2xl`} />
      <Skeleton className="h-3 w-12 mt-1" />
    </div>
  </div>
);

export const ConversationListSkeleton: React.FC = () => (
  <div className="space-y-2">
    {[1, 2, 3, 4, 5].map((i) => (
      <ConversationSkeleton key={i} />
    ))}
  </div>
);

export const MessageListSkeleton: React.FC = () => (
  <div className="p-6">
    {[1, 2, 3, 4].map((i) => (
      <MessageSkeleton key={i} isOwn={i % 2 === 0} />
    ))}
  </div>
);

export default Skeleton;
