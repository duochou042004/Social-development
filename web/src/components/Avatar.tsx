import React from 'react';
import type { User } from '../types';

interface AvatarProps {
  user?: User | null;
  size?: 'sm' | 'md' | 'lg' | 'xl';
  fallbackColor?: string;
  className?: string;
}

const Avatar: React.FC<AvatarProps> = ({ 
  user,
  size = 'md',
  fallbackColor = '#FCA5A5',
  className = ''
}) => {
  const sizeClasses = {
    sm: 'w-8 h-8 text-lg',
    md: 'w-12 h-12 text-2xl',
    lg: 'w-16 h-16 text-3xl',
    xl: 'w-24 h-24 text-4xl'
  };

  const baseUrl = 'http://localhost:5071';

  const getImageUrl = () => {
    if (!user?.avatarUrl) return null;
    return user.avatarUrl.startsWith('http') ? user.avatarUrl : `${baseUrl}${user.avatarUrl}`;
  };

  const imageUrl = getImageUrl();
  const displayName = user?.displayName || user?.phoneNumber || 'User';
  const initials = displayName.substring(0, 2).toUpperCase();

  return (
    <div 
      className={`${sizeClasses[size]} rounded-full border-2 border-black flex items-center justify-center overflow-hidden ${className}`}
      style={{ backgroundColor: fallbackColor }}
      title={displayName}
    >
      {imageUrl ? (
        <img
          src={imageUrl}
          alt={displayName}
          className="w-full h-full object-cover"
          onError={(e) => {
            (e.target as HTMLImageElement).style.display = 'none';
          }}
        />
      ) : (
        <span className="font-bold">{initials}</span>
      )}
    </div>
  );
};

export default Avatar;
