import React from 'react';
import { Users, X } from 'lucide-react';
import Avatar from './Avatar';
import type { User } from '../types';

interface CreateGroupModalProps {
  open: boolean;
  name: string;
  onNameChange: (value: string) => void;
  description: string;
  onDescriptionChange: (value: string) => void;
  memberSearchQuery: string;
  onMemberSearchChange: (value: string) => void;
  selectedMembers: User[];
  onRemoveMember: (id: string) => void;
  searchResults: User[];
  onAddMember: (user: User) => void;
  onClose: () => void;
  onSubmit: () => void;
}

// "Create group" modal, extracted from ChatPage. Presentational; all state is
// owned by the parent. Renders null when closed.
export const CreateGroupModal: React.FC<CreateGroupModalProps> = ({
  open,
  name,
  onNameChange,
  description,
  onDescriptionChange,
  memberSearchQuery,
  onMemberSearchChange,
  selectedMembers,
  onRemoveMember,
  searchResults,
  onAddMember,
  onClose,
  onSubmit,
}) => {
  if (!open) return null;

  return (
    <div className="fixed inset-0 z-50 bg-black/50 flex items-center justify-center p-4">
      <div className="brutal-card bg-white w-full max-w-lg max-h-[90vh] overflow-y-auto">
        <div className="flex items-center justify-between mb-4">
          <h3 className="font-black text-xl flex items-center gap-2"><Users size={22} /> Create group</h3>
          <button onClick={onClose}><X size={24} /></button>
        </div>
        <div className="space-y-3">
          <input value={name} onChange={(e) => onNameChange(e.target.value)} placeholder="Group name" className="brutal-input w-full" maxLength={120} />
          <textarea value={description} onChange={(e) => onDescriptionChange(e.target.value)} placeholder="Description (optional)" className="brutal-input w-full resize-none" rows={3} maxLength={1000} />
          <div>
            <p className="font-bold mb-2">Initial members</p>
            <input value={memberSearchQuery} onChange={(e) => onMemberSearchChange(e.target.value)} placeholder="Search users to add..." className="brutal-input w-full" />
            <div className="mt-2 flex flex-wrap gap-2">
              {selectedMembers.map((member) => (
                <button key={member.id} onClick={() => onRemoveMember(member.id)} className="brutal-badge-warning">
                  {member.displayName} ×
                </button>
              ))}
            </div>
            <div className="mt-2 space-y-2 max-h-48 overflow-y-auto">
              {searchResults.map((result) => (
                <button
                  key={result.id}
                  onClick={() => onAddMember(result)}
                  className="w-full conversation-item text-left"
                >
                  <div className="flex items-center gap-3">
                    <Avatar user={result} size="sm" />
                    <span className="font-bold">{result.displayName}</span>
                  </div>
                </button>
              ))}
            </div>
          </div>
          <button onClick={onSubmit} disabled={!name.trim()} className="brutal-btn-primary w-full disabled:opacity-50">
            Create group
          </button>
        </div>
      </div>
    </div>
  );
};
