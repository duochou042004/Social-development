import React, { useEffect, useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import { Users, AlertCircle } from 'lucide-react';
import { apiService, type InvitePreview } from '../services/api';
import { Avatar } from '../components';

export const InviteJoinPage: React.FC = () => {
  const { token } = useParams<{ token: string }>();
  const navigate = useNavigate();
  const [preview, setPreview] = useState<InvitePreview | null>(null);
  const [loading, setLoading] = useState(true);
  const [joining, setJoining] = useState(false);
  const [error, setError] = useState('');
  const [requested, setRequested] = useState(false);

  useEffect(() => {
    if (!token) return;

    apiService.getInvitePreview(token)
      .then(setPreview)
      .catch(() => setError('Invite link is invalid or no longer available.'))
      .finally(() => setLoading(false));
  }, [token]);

  const handleJoin = async () => {
    if (!token) return;

    setJoining(true);
    setError('');
    try {
      const group = await apiService.joinInvite(token);
      if (group.isPendingApproval) {
        setRequested(true);
        return;
      }
      navigate('/chat', { replace: true, state: { conversationId: group.conversationId } });
    } catch {
      setError('Could not join this group. The link may be expired, revoked, or you may be banned.');
    } finally {
      setJoining(false);
    }
  };

  if (loading) {
    return (
      <div className="min-h-screen flex items-center justify-center p-4">
        <div className="brutal-card bg-white p-8 font-black">Loading invite...</div>
      </div>
    );
  }

  return (
    <div className="min-h-screen flex items-center justify-center p-4 bg-[#FDE68A]">
      <div className="brutal-card bg-white w-full max-w-md p-6 space-y-4">
        {preview ? (
          <>
            <div className="text-center space-y-3">
              <div className="flex justify-center">
                <Avatar user={{ id: preview.groupId, displayName: preview.name, avatarUrl: preview.avatarUrl, phoneNumber: '', createdAt: new Date().toISOString() }} size="lg" fallbackColor="#BBF7D0" />
              </div>
              <h1 className="text-2xl font-black">Join {preview.name}</h1>
              {preview.description && <p className="font-bold text-gray-600">{preview.description}</p>}
              <p className="font-black flex items-center justify-center gap-2"><Users size={18} /> {preview.memberCount} members</p>
            </div>

            {!preview.canJoin && (
              <div className="brutal-card bg-red-50 text-red-700 flex items-center gap-2">
                <AlertCircle size={18} />
                <span className="font-bold">{preview.error || 'You cannot join this group.'}</span>
              </div>
            )}

            {error && <p className="font-bold text-red-600">{error}</p>}
            {requested && <p role="status" className="font-bold text-green-700">Request sent. You can open the group once an administrator approves it.</p>}

            <div className="flex gap-2">
              <button onClick={() => navigate('/chat')} className="brutal-btn-white flex-1">Back to chat</button>
              <button onClick={handleJoin} disabled={!preview.canJoin || joining || requested} className="brutal-btn-primary flex-1 disabled:opacity-50">
                {joining ? 'Joining...' : 'Join group'}
              </button>
            </div>
          </>
        ) : (
          <>
            <h1 className="text-xl font-black">Invite unavailable</h1>
            <p className="font-bold text-gray-600">{error}</p>
            <button onClick={() => navigate('/chat')} className="brutal-btn-primary w-full">Back to chat</button>
          </>
        )}
      </div>
    </div>
  );
};

export default InviteJoinPage;
