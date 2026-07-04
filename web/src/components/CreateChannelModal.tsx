import React from 'react';
import { Radio, X } from 'lucide-react';

interface CreateChannelModalProps {
  open: boolean;
  name: string;
  onNameChange: (value: string) => void;
  description: string;
  onDescriptionChange: (value: string) => void;
  category: string;
  onCategoryChange: (value: string) => void;
  isPublic: boolean;
  onIsPublicChange: (value: boolean) => void;
  onClose: () => void;
  onSubmit: () => void;
}

// "Create channel" modal, extracted from ChatPage. Presentational; state owned by
// the parent. Renders null when closed.
export const CreateChannelModal: React.FC<CreateChannelModalProps> = ({
  open,
  name,
  onNameChange,
  description,
  onDescriptionChange,
  category,
  onCategoryChange,
  isPublic,
  onIsPublicChange,
  onClose,
  onSubmit,
}) => {
  if (!open) return null;

  return (
    <div className="fixed inset-0 z-50 bg-black/50 flex items-center justify-center p-4">
      <div className="brutal-card bg-white w-full max-w-lg">
        <div className="flex items-center justify-between mb-4">
          <h3 className="font-black text-xl flex items-center gap-2"><Radio size={22} /> Create channel</h3>
          <button onClick={onClose}><X size={24} /></button>
        </div>
        <div className="space-y-3">
          <input value={name} onChange={(e) => onNameChange(e.target.value)} placeholder="Channel name" className="brutal-input w-full" maxLength={120} />
          <textarea value={description} onChange={(e) => onDescriptionChange(e.target.value)} placeholder="Description (optional)" className="brutal-input w-full resize-none" rows={3} maxLength={1000} />
          <input value={category} onChange={(e) => onCategoryChange(e.target.value)} placeholder="Category (optional)" className="brutal-input w-full" maxLength={80} />
          <label className="flex items-center gap-2 font-bold">
            <input type="checkbox" checked={isPublic} onChange={(e) => onIsPublicChange(e.target.checked)} />
            Public discoverable channel
          </label>
          <button onClick={onSubmit} disabled={!name.trim()} className="brutal-btn-primary w-full disabled:opacity-50">
            Create channel
          </button>
        </div>
      </div>
    </div>
  );
};
