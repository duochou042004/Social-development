import React, { useState, useEffect } from 'react';
import { useAuth } from '../contexts';
import { useNavigate, useParams } from 'react-router-dom';
import { User as UserIcon, Edit2, CheckCircle, XCircle, LogOut } from 'lucide-react';
import { Avatar, AvatarUpload } from '../components';
import { apiService } from '../services';
import type { User } from '../types';

const ProfilePage: React.FC = () => {
  const navigate = useNavigate();
  const { userId } = useParams<{ userId?: string }>();
  const { user: currentUser, refreshUser, logout } = useAuth();
  const [profileUser, setProfileUser] = useState<User | null>(null);
  const [isEditing, setIsEditing] = useState(false);
  const [displayName, setDisplayName] = useState('');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');
  const [success, setSuccess] = useState('');

  const isOwnProfile = !userId || userId === currentUser?.id;
  const user = isOwnProfile ? currentUser : profileUser;

  // Load profile data
  useEffect(() => {
    const loadProfile = async () => {
      if (!isOwnProfile && userId) {
        setLoading(true);
        try {
          const userData = await apiService.getUserById(userId);
          setProfileUser(userData);
          setDisplayName(userData.displayName);
        } catch {
          setError('Failed to load user profile');
        } finally {
          setLoading(false);
        }
      } else if (currentUser) {
        setDisplayName(currentUser.displayName);
      }
    };
    loadProfile();
  }, [userId, isOwnProfile, currentUser]);

  const handleUpdateProfile = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!displayName.trim()) {
      setError('Display name cannot be empty');
      return;
    }

    setLoading(true);
    setError('');
    setSuccess('');

    try {
      await apiService.updateProfile({ displayName: displayName.trim() });
      await refreshUser();
      setSuccess('Profile updated successfully!');
      setIsEditing(false);
      setTimeout(() => setSuccess(''), 3000);
    } catch (err: unknown) {
      const responseMessage = (err as { response?: { data?: { message?: string } } }).response?.data?.message;
      setError(responseMessage || 'Failed to update profile');
    } finally {
      setLoading(false);
    }
  };

  const handleCancel = () => {
    setDisplayName(user?.displayName || '');
    setIsEditing(false);
    setError('');
  };

  const handleLogout = async () => {
    await logout();
    navigate('/login');
  };

  if (!user) return null;

  if (loading && !user) {
    return (
      <div className="min-h-screen bg-[#FDE68A] flex items-center justify-center">
        <div className="brutal-card p-8">
          <p className="text-2xl font-black">Loading profile...</p>
        </div>
      </div>
    );
  }

  if (!user) return null;

  return (
    <div className="min-h-screen bg-[#FDE68A] flex items-center justify-center p-4">
      <div className="w-full max-w-2xl">
        {/* Header */}
        <div className="flex flex-col sm:flex-row items-center justify-between mb-6 gap-4">
          <button
            onClick={() => navigate('/chat')}
            className="brutal-btn-white px-4 sm:px-6 py-2 sm:py-3 w-full sm:w-auto"
          >
            ← Back to Chat
          </button>
          <h1 className="text-3xl sm:text-4xl font-black flex items-center gap-3">
            <UserIcon size={36} strokeWidth={3} />
            {isOwnProfile ? 'My Profile' : 'User Profile'}
          </h1>
        </div>

        {/* Main Card */}
        <div className="brutal-card-primary p-4 sm:p-8">
          {/* Avatar Section */}
          <div className="flex flex-col items-center mb-8 pb-8 border-b-4 border-black">
            <div className="mb-4">
              {isOwnProfile ? (
                <AvatarUpload />
              ) : (
                <Avatar user={user} size="xl" />
              )}
            </div>
            {isOwnProfile && (
              <p className="text-sm text-gray-600 font-medium text-center">
                Click avatar to change
              </p>
            )}
          </div>

          {/* Profile Information */}
          <div className="space-y-6">
            {/* Display Name */}
            <div>
              <label className="block font-bold text-lg mb-2">Display Name</label>
              {isOwnProfile && isEditing ? (
                <form onSubmit={handleUpdateProfile} className="space-y-4">
                  <input
                    type="text"
                    value={displayName}
                    onChange={(e) => setDisplayName(e.target.value)}
                    className="brutal-input w-full"
                    placeholder="Enter your display name"
                    maxLength={50}
                    autoFocus
                  />
                  <div className="flex gap-3">
                    <button
                      type="submit"
                      disabled={loading}
                      className="brutal-btn-primary flex-1"
                    >
                      {loading ? 'Saving...' : 'Save Changes'}
                    </button>
                    <button
                      type="button"
                      onClick={handleCancel}
                      disabled={loading}
                      className="brutal-btn-white flex-1"
                    >
                      Cancel
                    </button>
                  </div>
                </form>
              ) : (
                <div className="flex items-center justify-between brutal-card-secondary p-4">
                  <span className="font-bold text-xl">{user.displayName}</span>
                  {isOwnProfile && (
                    <button
                      onClick={() => setIsEditing(true)}
                      className="brutal-btn-white px-4 py-2 text-sm flex items-center gap-2"
                    >
                      <Edit2 size={16} strokeWidth={2.5} />
                      Edit
                    </button>
                  )}
                </div>
              )}
            </div>

            {/* Email (Read-only, own profile only) */}
            {isOwnProfile && (
              <div>
                <label className="block font-bold text-lg mb-2">Email</label>
                <div className="brutal-card-secondary p-4">
                  <span className="font-bold text-xl">{currentUser?.email || currentUser?.phoneNumber || '-'}</span>
                  <p className="text-sm text-gray-600 font-medium mt-1">
                    Email cannot be changed
                  </p>
                </div>
              </div>
            )}

            {/* Account Info */}
            <div>
              <label className="block font-bold text-lg mb-2">Account Information</label>
              <div className="brutal-card-secondary p-4 space-y-2">
                <div className="flex justify-between">
                  <span className="font-medium text-gray-600">User ID:</span>
                  <span className="font-bold">{user.id}</span>
                </div>
                <div className="flex justify-between">
                  <span className="font-medium text-gray-600">Member Since:</span>
                  <span className="font-bold">
                    {new Date(user.createdAt).toLocaleDateString()}
                  </span>
                </div>
                {user.lastSeenAt && (
                  <div className="flex justify-between">
                    <span className="font-medium text-gray-600">Last Active:</span>
                    <span className="font-bold">
                      {new Date(user.lastSeenAt).toLocaleString()}
                    </span>
                  </div>
                )}
              </div>
            </div>

            {/* Messages */}
            {success && (
              <div className="brutal-badge-success p-4 text-center flex items-center justify-center gap-2">
                <CheckCircle size={20} strokeWidth={2.5} />
                {success}
              </div>
            )}
            {error && (
              <div className="brutal-badge-danger p-4 text-center flex items-center justify-center gap-2">
                <XCircle size={20} strokeWidth={2.5} />
                {error}
              </div>
            )}

            {/* Logout Button - Only for own profile */}
            {isOwnProfile && (
              <button
                onClick={handleLogout}
                className="brutal-btn-danger w-full py-4 text-lg flex items-center justify-center gap-3"
              >
                <LogOut size={24} strokeWidth={2.5} />
                Logout
              </button>
            )}
          </div>
        </div>

        {/* Footer */}
        <div className="text-center mt-6">
          <p className="text-sm font-bold text-gray-700">
            Need help? Contact support at support@chatapp.com
          </p>
        </div>
      </div>
    </div>
  );
};

export default ProfilePage;
