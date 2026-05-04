import React, { useState, useRef } from 'react';
import { Image, Video, Paperclip, Loader2 } from 'lucide-react';
import type { MessageMetadata } from '../types';
import { apiService } from '../services';

interface MediaPickerProps {
  onMediaSelected: (type: string, mediaUrl: string, thumbnailUrl?: string, metadata?: MessageMetadata) => void;
  onImageFilesSelected?: (files: File[]) => void;
  onClose: () => void;
}

export const MediaPicker: React.FC<MediaPickerProps> = ({ onMediaSelected, onImageFilesSelected, onClose }) => {
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  
  const imageInputRef = useRef<HTMLInputElement>(null);
  const videoInputRef = useRef<HTMLInputElement>(null);
  const fileInputRef = useRef<HTMLInputElement>(null);

  const handleImageUpload = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const files = e.target.files;
    if (!files || files.length === 0) return;

    // Optimistic flow: hand File objects up to ChatContext so previews render immediately.
    if (onImageFilesSelected) {
      onImageFilesSelected(Array.from(files));
      onClose();
      return;
    }

    setUploading(true);
    setError(null);

    try {
      if (files.length === 1) {
        const result = await apiService.uploadImage(files[0]);
        if (result.success && result.mediaUrl) {
          onMediaSelected('image', result.mediaUrl, result.thumbnailUrl, {
            width: result.width,
            height: result.height,
            size: result.size,
            mimeType: result.mimeType,
          });
          onClose();
        } else {
          setError(result.error || 'Failed to upload image');
        }
      } else {
        // Multi-image upload: tag with shared albumId so client can render as gallery
        const albumId = (typeof crypto !== 'undefined' && crypto.randomUUID)
          ? crypto.randomUUID()
          : `album-${Date.now()}-${Math.random().toString(36).slice(2, 10)}`;
        const results = await apiService.uploadImages(Array.from(files));
        const successful = results.filter(r => r.success && r.mediaUrl);
        const total = successful.length;
        successful.forEach((result, idx) => {
          onMediaSelected('image', result.mediaUrl!, result.thumbnailUrl, {
            width: result.width,
            height: result.height,
            size: result.size,
            mimeType: result.mimeType,
            albumId,
            albumIndex: idx,
            albumTotal: total,
          });
        });
        onClose();
      }
    } catch {
      setError('Failed to upload image');
    } finally {
      setUploading(false);
    }
  };

  const handleVideoUpload = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;

    setUploading(true);
    setError(null);

    try {
      const result = await apiService.uploadVideo(file);
      if (result.success && result.mediaUrl) {
        onMediaSelected('video', result.mediaUrl, result.thumbnailUrl, {
          duration: result.duration,
          size: result.size,
          mimeType: result.mimeType,
        });
        onClose();
      } else {
        setError(result.error || 'Failed to upload video');
      }
    } catch {
      setError('Failed to upload video');
    } finally {
      setUploading(false);
    }
  };

  const handleFileUpload = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;

    setUploading(true);
    setError(null);

    try {
      const result = await apiService.uploadFile(file);
      if (result.success && result.mediaUrl) {
        onMediaSelected('file', result.mediaUrl, undefined, {
          fileName: result.fileName,
          size: result.size,
          mimeType: result.mimeType,
        });
        onClose();
      } else {
        setError(result.error || 'Failed to upload file');
      }
    } catch {
      setError('Failed to upload file');
    } finally {
      setUploading(false);
    }
  };

  return (
    <>
      <div className="fixed inset-0 z-40" onClick={onClose} />
      <div className="absolute bottom-full mb-2 left-0 z-50 bg-white border-3 border-black rounded-xl shadow-brutal-sm p-3 min-w-[200px]">
        {uploading ? (
          <div className="flex flex-col items-center gap-2 p-4">
            <Loader2 size={32} className="animate-spin text-gray-600" />
            <p className="text-sm text-gray-600">Uploading...</p>
          </div>
        ) : (
          <div className="space-y-2">
            <button
              onClick={() => imageInputRef.current?.click()}
              className="w-full flex items-center gap-3 px-3 py-2 rounded-lg hover:bg-yellow-100 transition-colors"
            >
              <Image size={20} className="text-yellow-600" />
              <span className="text-sm font-medium">Images</span>
            </button>

            <button
              onClick={() => videoInputRef.current?.click()}
              className="w-full flex items-center gap-3 px-3 py-2 rounded-lg hover:bg-blue-100 transition-colors"
            >
              <Video size={20} className="text-blue-600" />
              <span className="text-sm font-medium">Video</span>
            </button>

            <button
              onClick={() => fileInputRef.current?.click()}
              className="w-full flex items-center gap-3 px-3 py-2 rounded-lg hover:bg-green-100 transition-colors"
            >
              <Paperclip size={20} className="text-green-600" />
              <span className="text-sm font-medium">File</span>
            </button>

            {error && (
              <p className="text-xs text-red-500 text-center">{error}</p>
            )}
          </div>
        )}

        {/* Hidden file inputs */}
        <input
          ref={imageInputRef}
          type="file"
          accept="image/*"
          multiple
          className="hidden"
          onChange={handleImageUpload}
        />
        <input
          ref={videoInputRef}
          type="file"
          accept="video/*"
          className="hidden"
          onChange={handleVideoUpload}
        />
        <input
          ref={fileInputRef}
          type="file"
          className="hidden"
          onChange={handleFileUpload}
        />
      </div>
    </>
  );
};

export default MediaPicker;
