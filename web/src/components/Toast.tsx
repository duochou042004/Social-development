import React from 'react';

interface ToastProps {
  message: string | null;
}

// Transient success toast, extracted from ChatPage. Renders null when empty.
export const Toast: React.FC<ToastProps> = ({ message }) => {
  if (!message) return null;

  return (
    <div className="fixed top-20 left-1/2 transform -translate-x-1/2 z-[60] animate-fade-in">
      <div className="brutal-card bg-green-500 text-white px-6 py-3 shadow-brutal">
        <p className="font-bold">{message}</p>
      </div>
    </div>
  );
};
