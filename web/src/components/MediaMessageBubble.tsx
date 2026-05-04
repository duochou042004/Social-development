import React, { useState } from 'react';
import { FileText, FileSpreadsheet, FileArchive, File, Download } from 'lucide-react';
import type { Message } from '../types';
import { VoicePlayer } from './VoicePlayer';
import { VideoPlayer } from './VideoPlayer';

interface MediaMessageBubbleProps {
  message: Message;
  isOwn: boolean;
  onImageClick?: (message: Message) => void;
  albumImages?: Message[];
}

export const MediaMessageBubble: React.FC<MediaMessageBubbleProps> = ({ 
  message, 
  isOwn,
  onImageClick,
  albumImages,
}) => {
  const [imageError, setImageError] = useState(false);

  const handleDownload = async (url: string, fileName: string) => {
    console.log('Download clicked:', fileName, url);
    try {
      // Check if URL is accessible
      console.log('Fetching:', url);
      const response = await fetch(url);
      console.log('Response status:', response.status, response.statusText);
      
      if (!response.ok) {
        throw new Error(`HTTP error! status: ${response.status}`);
      }
      
      const blob = await response.blob();
      console.log('Blob created:', blob.type, blob.size);
      
      const blobUrl = window.URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = blobUrl;
      link.download = fileName;
      document.body.appendChild(link);
      console.log('Triggering download:', fileName);
      link.click();
      document.body.removeChild(link);
      window.URL.revokeObjectURL(blobUrl);
      console.log('Download triggered successfully');
    } catch (error) {
      console.error('Download failed:', error);
      alert('Download failed: ' + error);
    }
  };

  const renderImage = () => {
    if (imageError) {
      return (
        <div className="w-[260px] aspect-[4/3] bg-gray-200 rounded-xl flex items-center justify-center">
          <span className="text-gray-500">Failed to load image</span>
        </div>
      );
    }

    // Reserve space using known intrinsic dimensions so scrollHeight is correct
    // BEFORE the bitmap loads. Without this, async <img> decode causes a
    // layout shift that yanks the scroll position when the user is paging up
    // through history that contains photos.
    const w = message.metadata?.width;
    const h = message.metadata?.height;
    const ratio = w && h ? `${w} / ${h}` : '4 / 3';
    const containerStyle: React.CSSProperties = {
      aspectRatio: ratio,
      width: 'min(300px, 70vw)',
      maxHeight: '300px',
    };

    return (
      <div className="relative group cursor-pointer" onClick={(e) => {
        e.stopPropagation();
        onImageClick?.(message);
      }}>
        <div
          style={containerStyle}
          className="overflow-hidden rounded-xl border-2 border-black bg-gray-100"
        >
          <img
            src={message.thumbnailUrl || message.mediaUrl}
            alt="Image message"
            width={w || undefined}
            height={h || undefined}
            decoding="async"
            loading="lazy"
            className="block w-full h-full object-cover"
            onError={() => setImageError(true)}
          />
        </div>
        {message.thumbnailUrl && message.thumbnailUrl !== message.mediaUrl && (
          <div className="absolute inset-0 flex items-center justify-center opacity-0 group-hover:opacity-100 transition-opacity bg-black/30 rounded-xl">
            <span className="text-white text-sm">Click to view full size</span>
          </div>
        )}
      </div>
    );
  };

  const renderVideo = () => (
    <VideoPlayer
      videoUrl={message.mediaUrl!}
      thumbnailUrl={message.thumbnailUrl}
    />
  );

  const renderVoice = () => (
    <VoicePlayer
      audioUrl={message.mediaUrl!}
      duration={message.metadata?.duration}
      waveform={message.metadata?.waveform}
      isOwn={isOwn}
    />
  );

  const renderFile = () => {
    const fileName = message.metadata?.fileName || 'File';
    const fileSize = message.metadata?.size;
    
    const formatFileSize = (bytes?: number) => {
      if (!bytes) return '';
      if (bytes < 1024) return `${bytes} B`;
      if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
      return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
    };

    const getFileIcon = (mimeType?: string) => {
      if (!mimeType) return <File size={28} />;
      if (mimeType.includes('pdf')) return <FileText size={28} className="text-red-500" />;
      if (mimeType.includes('word') || mimeType.includes('document')) return <FileText size={28} className="text-blue-500" />;
      if (mimeType.includes('excel') || mimeType.includes('spreadsheet')) return <FileSpreadsheet size={28} className="text-green-500" />;
      if (mimeType.includes('zip') || mimeType.includes('rar') || mimeType.includes('archive')) return <FileArchive size={28} className="text-yellow-600" />;
      return <File size={28} />;
    };

    return (
      <div className="space-y-2">
        {message.metadata?.mimeType?.includes('pdf') && message.mediaUrl && (
          <div className="rounded-xl overflow-hidden border-2 border-black bg-white" onClick={(e) => e.stopPropagation()}>
            <iframe
              src={`${message.mediaUrl}#toolbar=0&navpanes=0&view=FitH`}
              title={fileName}
              className="w-full h-64 sm:h-80"
              loading="lazy"
            />
          </div>
        )}
        <div className={`flex items-center gap-3 p-3 rounded-xl border-2 border-black ${
          isOwn ? 'bg-black/10' : 'bg-white/50'
        }`}>
          <span className="flex-shrink-0">{getFileIcon(message.metadata?.mimeType)}</span>
          <div className="flex-1 min-w-0">
            <p className={`text-sm font-medium truncate ${isOwn ? 'text-white' : 'text-gray-900'}`}>
              {fileName}
            </p>
            <p className={`text-xs ${isOwn ? 'text-white/70' : 'text-gray-500'}`}>
              {formatFileSize(fileSize)}
            </p>
          </div>
          <div className="flex items-center gap-2">
            <a
              href={message.mediaUrl}
              target="_blank"
              rel="noopener noreferrer"
              onClick={(e) => e.stopPropagation()}
              className={`p-2 rounded-lg transition-colors ${
                isOwn ? 'hover:bg-black/20' : 'hover:bg-white/70'
              }`}
              title="Preview"
            >
              <FileText size={18} className={isOwn ? 'text-white' : 'text-gray-600'} />
            </a>
            <button
              onClick={(e) => {
                e.stopPropagation();
                handleDownload(message.mediaUrl!, fileName);
              }}
              className={`p-2 rounded-lg transition-colors ${
                isOwn ? 'hover:bg-black/20' : 'hover:bg-white/70'
              }`}
              title="Download"
            >
              <Download size={18} className={isOwn ? 'text-white' : 'text-gray-600'} />
            </button>
          </div>
        </div>
      </div>
    );
  };

  const renderSticker = () => (
    <img
      src={message.mediaUrl}
      alt="Sticker"
      className="w-[120px] h-[120px] object-contain"
    />
  );

  const renderGif = () => {
    const w = message.metadata?.width;
    const h = message.metadata?.height;
    const ratio = w && h ? `${w} / ${h}` : '1 / 1';
    return (
      <div
        style={{ aspectRatio: ratio, width: 'min(250px, 60vw)', maxHeight: '250px' }}
        className="overflow-hidden rounded-xl border-2 border-black bg-gray-100"
      >
        <img
          src={message.mediaUrl}
          alt="GIF"
          width={w || undefined}
          height={h || undefined}
          decoding="async"
          loading="lazy"
          className="block w-full h-full object-cover"
        />
      </div>
    );
  };

  const renderAlbum = (items: Message[]) => {
    const visible = items.slice(0, 4);
    const remaining = items.length - visible.length;
    const cols = items.length === 1 ? 'grid-cols-1' : 'grid-cols-2';
    return (
      <div className={`grid ${cols} gap-1 max-w-[320px]`}>
        {visible.map((m, idx) => {
          const isLast = idx === visible.length - 1 && remaining > 0;
          return (
            <button
              key={m.id || m.tempId || idx}
              type="button"
              onClick={(e) => { e.stopPropagation(); onImageClick?.(m); }}
              className="relative aspect-square overflow-hidden rounded-md border-2 border-black bg-gray-100"
            >
              <img
                src={m.thumbnailUrl || m.mediaUrl}
                alt={`Album item ${idx + 1}`}
                className="w-full h-full object-cover"
                loading="lazy"
              />
              {isLast && (
                <div className="absolute inset-0 bg-black/55 flex items-center justify-center text-white text-xl font-black">
                  +{remaining}
                </div>
              )}
            </button>
          );
        })}
      </div>
    );
  };

  // Render based on message type
  switch (message.type) {
    case 'image':
      if (albumImages && albumImages.length > 1) return renderAlbum(albumImages);
      return renderImage();
    case 'video':
      return renderVideo();
    case 'voice':
      return renderVoice();
    case 'file':
      return renderFile();
    case 'sticker':
      return renderSticker();
    case 'gif':
      return renderGif();
    default:
      return null;
  }
};

export default MediaMessageBubble;
