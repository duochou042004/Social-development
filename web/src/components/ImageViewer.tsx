import React, { useState, useEffect, useRef, useCallback } from 'react';
import { X, ZoomIn, ZoomOut, Download, RotateCcw, ChevronLeft, ChevronRight } from 'lucide-react';

interface GalleryImage {
  url: string;
  fileName?: string;
  alt?: string;
}

interface ImageViewerProps {
  imageUrl: string;
  fileName?: string;
  alt?: string;
  onClose: () => void;
  // Optional gallery navigation
  images?: GalleryImage[];
  initialIndex?: number;
}

export const ImageViewer: React.FC<ImageViewerProps> = ({ imageUrl, fileName, alt, onClose, images, initialIndex }) => {
  const gallery = images && images.length > 0 ? images : [{ url: imageUrl, fileName, alt }];
  const startIndex = initialIndex !== undefined && initialIndex >= 0 && initialIndex < gallery.length
    ? initialIndex
    : Math.max(0, gallery.findIndex(img => img.url === imageUrl));

  const [currentIndex, setCurrentIndex] = useState(startIndex >= 0 ? startIndex : 0);
  const [scale, setScale] = useState(1);
  const [position, setPosition] = useState({ x: 0, y: 0 });
  const [isDragging, setIsDragging] = useState(false);
  const [dragStart, setDragStart] = useState({ x: 0, y: 0 });
  const [imgLoaded, setImgLoaded] = useState(false);

  const containerRef = useRef<HTMLDivElement>(null);

  const current = gallery[currentIndex] || gallery[0];

  const resetZoom = useCallback(() => {
    setScale(1);
    setPosition({ x: 0, y: 0 });
  }, []);

  const goPrev = useCallback(() => {
    if (gallery.length <= 1) return;
    setCurrentIndex((i) => (i - 1 + gallery.length) % gallery.length);
    resetZoom();
    setImgLoaded(false);
  }, [gallery.length, resetZoom]);

  const goNext = useCallback(() => {
    if (gallery.length <= 1) return;
    setCurrentIndex((i) => (i + 1) % gallery.length);
    resetZoom();
    setImgLoaded(false);
  }, [gallery.length, resetZoom]);

  useEffect(() => {
    const zoomIn = () => setScale(s => Math.min(s + 0.5, 5));
    const zoomOut = () => setScale(s => Math.max(s - 0.5, 0.5));
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
      else if (e.key === '+' || e.key === '=') zoomIn();
      else if (e.key === '-') zoomOut();
      else if (e.key === '0') resetZoom();
      else if (e.key === 'ArrowLeft') goPrev();
      else if (e.key === 'ArrowRight') goNext();
    };

    document.addEventListener('keydown', handleKeyDown);
    document.body.style.overflow = 'hidden';

    return () => {
      document.removeEventListener('keydown', handleKeyDown);
      document.body.style.overflow = '';
    };
  }, [onClose, goPrev, goNext, resetZoom]);

  const zoomIn = () => setScale(s => Math.min(s + 0.5, 5));
  const zoomOut = () => setScale(s => Math.max(s - 0.5, 0.5));

  const handleWheel = (e: React.WheelEvent) => {
    e.preventDefault();
    const delta = e.deltaY > 0 ? -0.2 : 0.2;
    setScale(s => Math.max(0.5, Math.min(5, s + delta)));
  };

  const handleMouseDown = (e: React.MouseEvent) => {
    if (scale > 1) {
      setIsDragging(true);
      setDragStart({ x: e.clientX - position.x, y: e.clientY - position.y });
    }
  };

  const handleMouseMove = (e: React.MouseEvent) => {
    if (isDragging) {
      setPosition({ x: e.clientX - dragStart.x, y: e.clientY - dragStart.y });
    }
  };

  const handleMouseUp = () => setIsDragging(false);

  // Touch swipe nav (when not zoomed)
  const touchStartRef = useRef<{ x: number; y: number; t: number } | null>(null);

  const handleTouchStart = (e: React.TouchEvent) => {
    if (scale > 1 && e.touches.length === 1) {
      setIsDragging(true);
      setDragStart({
        x: e.touches[0].clientX - position.x,
        y: e.touches[0].clientY - position.y,
      });
    } else if (e.touches.length === 1) {
      touchStartRef.current = { x: e.touches[0].clientX, y: e.touches[0].clientY, t: Date.now() };
    }
  };

  const handleTouchMove = (e: React.TouchEvent) => {
    if (isDragging && e.touches.length === 1) {
      setPosition({
        x: e.touches[0].clientX - dragStart.x,
        y: e.touches[0].clientY - dragStart.y,
      });
    }
  };

  const handleTouchEnd = (e: React.TouchEvent) => {
    setIsDragging(false);
    if (scale === 1 && touchStartRef.current && e.changedTouches.length === 1) {
      const dx = e.changedTouches[0].clientX - touchStartRef.current.x;
      const dy = e.changedTouches[0].clientY - touchStartRef.current.y;
      if (Math.abs(dx) > 60 && Math.abs(dx) > Math.abs(dy)) {
        if (dx > 0) goPrev();
        else goNext();
      }
    }
    touchStartRef.current = null;
  };

  const handleDownload = async () => {
    try {
      const response = await fetch(current.url);
      const blob = await response.blob();
      const blobUrl = window.URL.createObjectURL(blob);
      const link = document.createElement('a');
      link.href = blobUrl;
      link.download = current.fileName || current.alt || 'image';
      document.body.appendChild(link);
      link.click();
      document.body.removeChild(link);
      window.URL.revokeObjectURL(blobUrl);
    } catch (error) {
      console.error('Download failed:', error);
      const link = document.createElement('a');
      link.href = current.url;
      link.download = current.fileName || current.alt || 'image';
      link.click();
    }
  };

  const hasMultiple = gallery.length > 1;

  return (
    <div
      className="fixed inset-0 z-50 bg-black/90 flex items-center justify-center"
      onClick={onClose}
    >
      {/* Top toolbar */}
      <div
        className="absolute top-4 left-0 right-0 flex justify-center gap-2 z-10"
        onClick={e => e.stopPropagation()}
      >
        <button onClick={zoomOut} className="w-10 h-10 flex items-center justify-center rounded-full bg-white/20 hover:bg-white/30 text-white transition-colors" title="Zoom out (-)">
          <ZoomOut size={20} />
        </button>
        <button onClick={resetZoom} className="px-3 h-10 flex items-center justify-center rounded-full bg-white/20 hover:bg-white/30 text-white transition-colors font-mono gap-1" title="Reset (0)">
          <RotateCcw size={14} />
          {Math.round(scale * 100)}%
        </button>
        <button onClick={zoomIn} className="w-10 h-10 flex items-center justify-center rounded-full bg-white/20 hover:bg-white/30 text-white transition-colors" title="Zoom in (+)">
          <ZoomIn size={20} />
        </button>
        <button onClick={handleDownload} className="w-10 h-10 flex items-center justify-center rounded-full bg-white/20 hover:bg-white/30 text-white transition-colors" title="Download">
          <Download size={20} />
        </button>
      </div>

      {/* Counter */}
      {hasMultiple && (
        <div className="absolute top-4 left-4 px-3 h-10 flex items-center text-white/80 text-sm font-mono bg-white/10 rounded-full z-10" onClick={e => e.stopPropagation()}>
          {currentIndex + 1} / {gallery.length}
        </div>
      )}

      {/* Close button */}
      <button onClick={onClose} className="absolute top-4 right-4 w-10 h-10 flex items-center justify-center rounded-full bg-white/20 hover:bg-white/30 text-white transition-colors z-10" title="Close (Esc)">
        <X size={20} />
      </button>

      {/* Prev / Next */}
      {hasMultiple && (
        <>
          <button
            onClick={(e) => { e.stopPropagation(); goPrev(); }}
            className="absolute left-4 top-1/2 -translate-y-1/2 w-12 h-12 flex items-center justify-center rounded-full bg-white/20 hover:bg-white/30 text-white transition-colors z-10"
            title="Previous (Left arrow)"
          >
            <ChevronLeft size={24} />
          </button>
          <button
            onClick={(e) => { e.stopPropagation(); goNext(); }}
            className="absolute right-4 top-1/2 -translate-y-1/2 w-12 h-12 flex items-center justify-center rounded-full bg-white/20 hover:bg-white/30 text-white transition-colors z-10"
            title="Next (Right arrow)"
          >
            <ChevronRight size={24} />
          </button>
        </>
      )}

      {/* Image container */}
      <div
        ref={containerRef}
        className="w-full h-full flex items-center justify-center overflow-hidden"
        onWheel={handleWheel}
        onMouseDown={handleMouseDown}
        onMouseMove={handleMouseMove}
        onMouseUp={handleMouseUp}
        onMouseLeave={handleMouseUp}
        onTouchStart={handleTouchStart}
        onTouchMove={handleTouchMove}
        onTouchEnd={handleTouchEnd}
        onClick={e => e.stopPropagation()}
        style={{ cursor: scale > 1 ? (isDragging ? 'grabbing' : 'grab') : 'default' }}
      >
        {!imgLoaded && (
          <div className="absolute inset-0 flex items-center justify-center pointer-events-none">
            <div className="w-12 h-12 border-4 border-white/30 border-t-white rounded-full animate-spin" />
          </div>
        )}
        <img
          key={current.url}
          src={current.url}
          alt={current.alt || 'Full size image'}
          className="max-w-none select-none"
          style={{
            transform: `translate(${position.x}px, ${position.y}px) scale(${scale})`,
            transition: isDragging ? 'none' : 'transform 0.1s ease-out',
            opacity: imgLoaded ? 1 : 0,
          }}
          draggable={false}
          onLoad={() => setImgLoaded(true)}
        />
      </div>

      {/* Instructions */}
      <div className="absolute bottom-4 left-0 right-0 flex justify-center">
        <p className="text-white/50 text-xs">
          {hasMultiple ? 'Arrows / Swipe to navigate · ' : ''}Scroll to zoom · Drag to pan · Esc to close
        </p>
      </div>
    </div>
  );
};

export default ImageViewer;
