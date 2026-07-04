import React from 'react';
import { Eye, X } from 'lucide-react';
import type { GroupMember, Message } from '../types';

interface ReadReceiptsModalProps {
  message: Message | null;
  groupMembers: GroupMember[];
  onClose: () => void;
}

// "Read receipts" modal (seen by / not seen yet), extracted from ChatPage.
// Presentational; renders null when no message is selected.
export const ReadReceiptsModal: React.FC<ReadReceiptsModalProps> = ({ message, groupMembers, onClose }) => {
  if (!message) return null;

  const viewedBy = message.viewedBy || [];

  return (
    <div className="fixed inset-0 z-50 bg-black/50 flex items-center justify-center p-4">
      <div className="brutal-card bg-white w-full max-w-md max-h-[80vh] overflow-y-auto">
        <div className="flex items-center justify-between mb-4 border-b-4 border-black pb-3">
          <h3 className="font-black flex items-center gap-2"><Eye size={20} /> Read receipts</h3>
          <button onClick={onClose}><X size={24} /></button>
        </div>
        <div className="space-y-3">
          <div>
            <p className="font-black mb-2">Seen by</p>
            {viewedBy.length === 0 ? <p className="font-bold text-gray-500">No viewers yet</p> : viewedBy.map((viewerId) => {
              const member = groupMembers.find((item) => item.userId === viewerId);
              return <p key={viewerId} className="font-bold border-2 border-black rounded-lg p-2 mb-1">{member?.displayName || viewerId}</p>;
            })}
          </div>
          {groupMembers.length > 0 && (
            <div>
              <p className="font-black mb-2">Not seen yet</p>
              {groupMembers.filter((member) => member.userId !== message.senderId && !viewedBy.includes(member.userId)).map((member) => (
                <p key={member.userId} className="font-bold text-gray-600 border-2 border-gray-300 rounded-lg p-2 mb-1">{member.displayName}</p>
              ))}
            </div>
          )}
        </div>
      </div>
    </div>
  );
};
