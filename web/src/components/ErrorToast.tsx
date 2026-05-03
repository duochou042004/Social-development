import React, { useEffect } from 'react';
import { AlertCircle, X, RefreshCw } from 'lucide-react';

interface ErrorToastProps {
  message: string;
  onClose: () => void;
  onRetry?: () => void;
  autoClose?: boolean;
  duration?: number;
}

export const ErrorToast: React.FC<ErrorToastProps> = ({
  message,
  onClose,
  onRetry,
  autoClose = false,
  duration = 5000,
}) => {
  useEffect(() => {
    if (autoClose) {
      const timer = setTimeout(onClose, duration);
      return () => clearTimeout(timer);
    }
  }, [autoClose, duration, onClose]);

  return (
    <div className="fixed top-20 left-1/2 transform -translate-x-1/2 z-[60] animate-fade-in">
      <div className="brutal-card bg-red-500 text-white px-6 py-4 shadow-brutal max-w-md">
        <div className="flex items-start gap-3">
          <AlertCircle size={24} className="flex-shrink-0 mt-0.5" strokeWidth={2.5} />
          <div className="flex-1">
            <p className="font-bold text-sm">{message}</p>
            {onRetry && (
              <button
                onClick={onRetry}
                className="mt-2 flex items-center gap-2 text-xs font-bold hover:underline"
              >
                <RefreshCw size={14} strokeWidth={2.5} />
                Retry
              </button>
            )}
          </div>
          <button
            onClick={onClose}
            className="flex-shrink-0 hover:bg-white/20 rounded p-1 transition-colors"
          >
            <X size={20} strokeWidth={2.5} />
          </button>
        </div>
      </div>
    </div>
  );
};

export default ErrorToast;
