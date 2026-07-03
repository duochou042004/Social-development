import React, { useState, useRef } from 'react';
import { apiService } from '../services';
import { useAuth } from '../contexts';
import { SERVER_URL } from '../config';

const AvatarUpload: React.FC = () => {
  const { user, refreshUser } = useAuth();
  const [previewUrl, setPreviewUrl] = useState<string | null>(user?.avatarUrl || null);
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState('');
  const fileInputRef = useRef<HTMLInputElement>(null);

  const handleFileSelect = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;

    // Validate file type
    const allowedTypes = ['image/jpeg', 'image/jpg', 'image/png', 'image/gif'];
    if (!allowedTypes.includes(file.type)) {
      setError('Invalid file type. Only JPG, PNG, and GIF are allowed.');
      return;
    }

    // Validate file size (5MB)
    if (file.size > 5 * 1024 * 1024) {
      setError('File size must be less than 5MB');
      return;
    }

    setError('');

    // Show preview
    const reader = new FileReader();
    reader.onloadend = () => {
      setPreviewUrl(reader.result as string);
    };
    reader.readAsDataURL(file);

    // Upload
    setUploading(true);
    try {
      await apiService.uploadAvatar(file);
      // Refresh user data to get new avatar URL
      if (refreshUser) {
        await refreshUser();
      }
    } catch (err) {
      setError('Failed to upload avatar');
      console.error('Upload error:', err);
    } finally {
      setUploading(false);
    }
  };

  const handleClick = () => {
    fileInputRef.current?.click();
  };

  const getAvatarDisplay = () => {
    const avatarUrl = previewUrl || user?.avatarUrl;
    if (avatarUrl) {
      return (
        <img
          src={avatarUrl.startsWith('http') ? avatarUrl : `${SERVER_URL}${avatarUrl}`}
          alt="Avatar"
          className="w-full h-full object-cover"
        />
      );
    }
    const displayName = user?.displayName || user?.phoneNumber || 'U';
    const initials = displayName.substring(0, 2).toUpperCase();
    return <span className="text-2xl font-bold">{initials}</span>;
  };

  return (
    <div className="flex flex-col items-center gap-2">
      <div
        onClick={handleClick}
        className="relative w-16 h-16 rounded-full bg-[#FCA5A5] border-2 border-black cursor-pointer hover:shadow-brutal-hover transition-all flex items-center justify-center overflow-hidden"
      >
        {getAvatarDisplay()}
        {uploading && (
          <div className="absolute inset-0 bg-black bg-opacity-50 flex items-center justify-center">
            <div className="animate-spin rounded-full h-8 w-8 border-4 border-white border-t-transparent"></div>
          </div>
        )}
      </div>

      <input
        ref={fileInputRef}
        type="file"
        accept="image/*"
        onChange={handleFileSelect}
        className="hidden"
      />

      {error && (
        <div className="brutal-badge-danger text-xs px-2 py-1">
          {error}
        </div>
      )}
    </div>
  );
};

export default AvatarUpload;
