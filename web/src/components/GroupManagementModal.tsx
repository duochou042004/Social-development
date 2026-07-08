import React, { type Dispatch, type SetStateAction } from 'react';
import { Radio, Users, X, Pencil, Settings, UserPlus, Link, Shield, UserMinus, Ban, Pin, LogOut, Trash2 } from 'lucide-react';
import Avatar from './Avatar';
import { apiService } from '../services';
import type { Group, GroupMember, GroupSettings, PinnedMessage, User } from '../types';

interface GroupManagementModalProps {
  open: boolean;
  activeGroup: Group | null;
  groupSettings: GroupSettings | null;
  groupMembers: GroupMember[];
  editingGroupName: string;
  editingGroupDescription: string;
  canManageActiveGroup: boolean;
  memberSearchQuery: string;
  selectedGroupMembers: User[];
  memberSearchResults: User[];
  generatedInvite: string;
  hasMoreGroupMembers: boolean;
  loadingMoreMembers: boolean;
  pendingMembers: GroupMember[];
  bannedMembers: GroupMember[];
  pinnedMessages: PinnedMessage[];
  user: User | null;
  setShowGroupInfo: Dispatch<SetStateAction<boolean>>;
  setEditingGroupName: Dispatch<SetStateAction<string>>;
  setEditingGroupDescription: Dispatch<SetStateAction<string>>;
  setActiveGroup: Dispatch<SetStateAction<Group | null>>;
  setGroupSettings: Dispatch<SetStateAction<GroupSettings | null>>;
  setSelectedGroupMembers: Dispatch<SetStateAction<User[]>>;
  saveGroupInfo: () => void;
  saveGroupSettings: () => void;
  updateMemberRole: (member: GroupMember, role: 'Admin' | 'Member') => void;
  muteMember: (member: GroupMember, hours: number) => void;
  removeMember: (member: GroupMember) => void;
  banMember: (member: GroupMember) => void;
  addSelectedMembersToActiveGroup: () => void;
  createGroupInvite: () => void;
  handleMemberSearch: (query: string) => void;
  loadMoreGroupMembers: () => void;
  leaveCurrentGroup: () => void;
  deleteActiveGroup: () => void;
  handleJumpToMessage: (messageId: string) => void;
  refreshActiveGroup: () => Promise<void>;
  loadConversations: () => Promise<void>;
}

// Group/channel settings & management modal, extracted verbatim from ChatPage.
// All state stays owned by the parent and is passed in; renders null when closed.
export const GroupManagementModal: React.FC<GroupManagementModalProps> = ({
  open,
  activeGroup,
  groupSettings,
  groupMembers,
  editingGroupName,
  editingGroupDescription,
  canManageActiveGroup,
  memberSearchQuery,
  selectedGroupMembers,
  memberSearchResults,
  generatedInvite,
  hasMoreGroupMembers,
  loadingMoreMembers,
  pendingMembers,
  bannedMembers,
  pinnedMessages,
  user,
  setShowGroupInfo,
  setEditingGroupName,
  setEditingGroupDescription,
  setActiveGroup,
  setGroupSettings,
  setSelectedGroupMembers,
  saveGroupInfo,
  saveGroupSettings,
  updateMemberRole,
  muteMember,
  removeMember,
  banMember,
  addSelectedMembersToActiveGroup,
  createGroupInvite,
  handleMemberSearch,
  loadMoreGroupMembers,
  leaveCurrentGroup,
  deleteActiveGroup,
  handleJumpToMessage,
  refreshActiveGroup,
  loadConversations,
}) => {
  if (!open || !activeGroup) return null;

  return (
        <div className="fixed inset-0 z-50 bg-black/50 flex items-center justify-center p-4">
          <div className="brutal-card bg-white w-full max-w-4xl max-h-[92vh] overflow-y-auto">
            <div className="flex items-center justify-between gap-3 mb-4 border-b-4 border-black pb-3">
              <div className="min-w-0">
                <h3 className="font-black text-2xl flex items-center gap-2">
                  {activeGroup.type === 'Channel' ? <Radio size={24} /> : <Users size={24} />}
                  {activeGroup.type === 'Channel' ? 'Channel settings' : 'Group settings'}
                </h3>
                <p className="text-sm font-bold text-gray-600">{activeGroup.memberCount} {activeGroup.type === 'Channel' ? 'subscribers' : 'members'} · {activeGroup.currentUserRole}</p>
              </div>
              <button onClick={() => setShowGroupInfo(false)} className="brutal-btn-white p-2"><X size={24} /></button>
            </div>

            <div className="grid grid-cols-1 lg:grid-cols-2 gap-4">
              <section className="brutal-card-secondary p-4 space-y-3">
                <h4 className="font-black flex items-center gap-2"><Pencil size={18} /> Information</h4>
                <input value={editingGroupName} onChange={(event) => setEditingGroupName(event.target.value)} disabled={!canManageActiveGroup} className="brutal-input w-full" />
                <textarea value={editingGroupDescription} onChange={(event) => setEditingGroupDescription(event.target.value)} disabled={!canManageActiveGroup} className="brutal-input w-full resize-none" rows={3} placeholder="Description" />
                {canManageActiveGroup && <button onClick={saveGroupInfo} className="brutal-btn-primary w-full">Save information</button>}
              </section>

              <section className="brutal-card-secondary p-4 space-y-3">
                <h4 className="font-black flex items-center gap-2"><Settings size={18} /> Notifications for this {activeGroup.type === 'Channel' ? 'channel' : 'group'}</h4>
                <select
                  value={activeGroup.notificationLevel || 'All'}
                  onChange={async (event) => {
                    const level = event.target.value as 'All' | 'MentionOnly' | 'None';
                    try {
                      await apiService.setGroupNotificationLevel(activeGroup.id, level);
                      setActiveGroup({ ...activeGroup, notificationLevel: level });
                    } catch (e) {
                      console.error('Failed to update notification level:', e);
                    }
                  }}
                  className="brutal-input w-full bg-white"
                >
                  <option value="All">All messages</option>
                  <option value="MentionOnly">Only when mentioned</option>
                  <option value="None">Muted</option>
                </select>
                <p className="text-xs text-gray-600">Controls push notifications you receive from this {activeGroup.type === 'Channel' ? 'channel' : 'group'}.</p>
              </section>

              <section className="brutal-card-secondary p-4 space-y-3">
                <h4 className="font-black flex items-center gap-2"><Settings size={18} /> Advanced settings</h4>
                {groupSettings && (
                  <>
                    <label className="block font-bold text-sm">Who can send messages</label>
                    <select value={groupSettings.whoCanSendMessage} onChange={(event) => setGroupSettings({ ...groupSettings, whoCanSendMessage: event.target.value as GroupSettings['whoCanSendMessage'] })} disabled={activeGroup.currentUserRole !== 'Owner'} className="brutal-input w-full bg-white">
                      <option value="AllMembers">All members</option>
                      <option value="OnlyAdmins">Only admins</option>
                    </select>
                    <label className="block font-bold text-sm">Who can add members</label>
                    <select value={groupSettings.whoCanAddMember} onChange={(event) => setGroupSettings({ ...groupSettings, whoCanAddMember: event.target.value as GroupSettings['whoCanAddMember'] })} disabled={activeGroup.currentUserRole !== 'Owner'} className="brutal-input w-full bg-white">
                      <option value="AllMembers">All members</option>
                      <option value="OnlyAdmins">Only admins</option>
                    </select>
                    <label className="block font-bold text-sm">Who can edit info</label>
                    <select value={groupSettings.whoCanEditInfo} onChange={(event) => setGroupSettings({ ...groupSettings, whoCanEditInfo: event.target.value as GroupSettings['whoCanEditInfo'] })} disabled={activeGroup.currentUserRole !== 'Owner'} className="brutal-input w-full bg-white">
                      <option value="AllMembers">All members</option>
                      <option value="OnlyAdmins">Only admins</option>
                    </select>
                    <label className="flex items-center gap-2 font-bold">
                      <input type="checkbox" checked={groupSettings.requireApprovalToJoin} onChange={(event) => setGroupSettings({ ...groupSettings, requireApprovalToJoin: event.target.checked })} disabled={activeGroup.currentUserRole !== 'Owner'} />
                      Require approval to join by invite link
                    </label>
                    {activeGroup.currentUserRole === 'Owner' && <button onClick={saveGroupSettings} className="brutal-btn-primary w-full">Save settings</button>}
                  </>
                )}
              </section>

              {canManageActiveGroup && activeGroup.type === 'Group' && (
                <section className="brutal-card-secondary p-4 space-y-3">
                  <h4 className="font-black flex items-center gap-2"><UserPlus size={18} /> Add members</h4>
                  <input value={memberSearchQuery} onChange={(event) => handleMemberSearch(event.target.value)} placeholder="Search users..." className="brutal-input w-full" />
                  <div className="flex flex-wrap gap-2">
                    {selectedGroupMembers.map(member => <button key={member.id} onClick={() => setSelectedGroupMembers(prev => prev.filter(item => item.id !== member.id))} className="brutal-badge-warning">{member.displayName} ×</button>)}
                  </div>
                  <div className="max-h-36 overflow-y-auto space-y-1">
                    {memberSearchResults.map(result => (
                      <button key={result.id} onClick={() => setSelectedGroupMembers(prev => [...prev, result])} className="w-full conversation-item text-left">
                        <div className="flex items-center gap-2"><Avatar user={result} size="sm" /><span className="font-bold">{result.displayName}</span></div>
                      </button>
                    ))}
                  </div>
                  <button onClick={addSelectedMembersToActiveGroup} disabled={selectedGroupMembers.length === 0} className="brutal-btn-primary w-full disabled:opacity-50">Add selected members</button>
                </section>
              )}

              {canManageActiveGroup && activeGroup.type === 'Group' && (
                <section className="brutal-card-secondary p-4 space-y-3">
                  <h4 className="font-black flex items-center gap-2"><Link size={18} /> Invite link</h4>
                  <button onClick={createGroupInvite} className="brutal-btn-primary w-full">Create 7-day invite link</button>
                  {generatedInvite && (
                    <div className="border-2 border-black rounded-lg p-2 bg-white">
                      <p className="text-xs font-bold text-gray-500">Share link</p>
                      <button onClick={() => navigator.clipboard.writeText(generatedInvite)} className="break-all text-left text-sm font-bold text-blue-700">{generatedInvite}</button>
                    </div>
                  )}
                </section>
              )}

              <section className="brutal-card-secondary p-4 space-y-3 lg:col-span-2">
                <h4 className="font-black flex items-center gap-2"><Users size={18} /> Members</h4>
                <div className="grid grid-cols-1 md:grid-cols-2 gap-2 max-h-80 overflow-y-auto">
                  {groupMembers.map(member => (
                    <div key={member.userId} data-testid="group-member-card" className="border-2 border-black rounded-xl p-3 bg-white">
                      <div className="flex items-center gap-2 mb-2">
                        <Avatar user={{ id: member.userId, displayName: member.displayName, avatarUrl: member.avatarUrl, phoneNumber: '', createdAt: member.joinedAt }} size="sm" />
                        <div className="min-w-0 flex-1">
                          <p className="font-black truncate">{member.displayName}</p>
                          <p className="text-xs font-bold text-gray-600">{member.role}{member.mutedUntil ? ' · muted' : ''}</p>
                        </div>
                      </div>
                      {canManageActiveGroup && member.role !== 'Owner' && member.userId !== user?.id && (
                        <div className="flex flex-wrap gap-1">
                          {activeGroup.currentUserRole === 'Owner' && <button onClick={() => updateMemberRole(member, member.role === 'Admin' ? 'Member' : 'Admin')} className="brutal-btn-white text-xs px-2 py-1"><Shield size={12} /> {member.role === 'Admin' ? 'Demote' : 'Admin'}</button>}
                          <button onClick={() => muteMember(member, 24)} className="brutal-btn-white text-xs px-2 py-1">Mute 24h</button>
                          <button onClick={() => removeMember(member)} className="brutal-btn-white text-xs px-2 py-1"><UserMinus size={12} /> Remove</button>
                          <button onClick={() => banMember(member)} className="brutal-btn-danger text-xs px-2 py-1"><Ban size={12} /> Ban</button>
                        </div>
                      )}
                    </div>
                  ))}
                </div>
                {hasMoreGroupMembers && (
                  <button
                    type="button"
                    onClick={loadMoreGroupMembers}
                    disabled={loadingMoreMembers}
                    className="brutal-btn-white w-full disabled:opacity-50"
                  >
                    {loadingMoreMembers ? 'Loading...' : `Load more members (${activeGroup.memberCount - groupMembers.length} remaining)`}
                  </button>
                )}
              </section>

              {canManageActiveGroup && pendingMembers.length > 0 && (
                <section className="brutal-card-secondary p-4 space-y-3 lg:col-span-2">
                  <h4 className="font-black flex items-center gap-2"><Users size={18} /> Pending join requests ({pendingMembers.length})</h4>
                  <div className="space-y-2">
                    {pendingMembers.map(member => (
                      <div key={member.userId} className="flex items-center justify-between gap-2 brutal-card p-2">
                        <div className="flex items-center gap-2 min-w-0">
                          {member.avatarUrl ? <img src={member.avatarUrl} alt="" className="w-8 h-8 rounded-full border-2 border-black" /> : <div className="w-8 h-8 rounded-full border-2 border-black bg-yellow-300 flex items-center justify-center font-black">{member.displayName.charAt(0).toUpperCase()}</div>}
                          <span className="font-bold truncate">{member.displayName}</span>
                        </div>
                        <div className="flex gap-2 shrink-0">
                          <button onClick={async () => { await apiService.approvePendingGroupMember(activeGroup.id, member.userId); await refreshActiveGroup(); }} className="brutal-btn-primary text-sm">Approve</button>
                          <button onClick={async () => { await apiService.rejectPendingGroupMember(activeGroup.id, member.userId); await refreshActiveGroup(); }} className="brutal-btn-white text-sm">Reject</button>
                        </div>
                      </div>
                    ))}
                  </div>
                </section>
              )}

              {canManageActiveGroup && bannedMembers.length > 0 && (
                <section className="brutal-card-secondary p-4 space-y-3 lg:col-span-2">
                  <h4 className="font-black flex items-center gap-2"><Ban size={18} /> Banned members</h4>
                  <div className="flex flex-wrap gap-2">
                    {bannedMembers.map(member => <button key={member.userId} onClick={async () => { await apiService.unbanGroupMember(activeGroup.id, member.userId); await refreshActiveGroup(); }} className="brutal-badge-warning">Unban {member.displayName}</button>)}
                  </div>
                </section>
              )}

              <section className="brutal-card-secondary p-4 space-y-3 lg:col-span-2">
                <h4 className="font-black flex items-center gap-2"><Pin size={18} /> Pinned messages</h4>
                {pinnedMessages.length === 0 ? <p className="font-bold text-gray-500">No pinned messages yet</p> : (
                  <div className="flex flex-wrap gap-2">
                    {pinnedMessages.map(pin => <button key={pin.id} onClick={() => { setShowGroupInfo(false); handleJumpToMessage(pin.messageId); }} className="brutal-badge-warning">Pinned {new Date(pin.pinnedAt).toLocaleDateString()}</button>)}
                  </div>
                )}
              </section>
            </div>

            <div className="mt-4 flex flex-wrap gap-2 border-t-4 border-black pt-4">
              {activeGroup.type === 'Channel' && activeGroup.ownerId !== user?.id && <button onClick={async () => { await apiService.unsubscribeChannel(activeGroup.id); setShowGroupInfo(false); await loadConversations(); }} className="brutal-btn-white flex items-center gap-2"><LogOut size={16} /> Unsubscribe</button>}
              {activeGroup.type === 'Group' && activeGroup.ownerId !== user?.id && <button onClick={leaveCurrentGroup} className="brutal-btn-white flex items-center gap-2"><LogOut size={16} /> Leave group</button>}
              {activeGroup.ownerId === user?.id && <button onClick={deleteActiveGroup} className="brutal-btn-danger flex items-center gap-2"><Trash2 size={16} /> Dissolve group</button>}
            </div>
          </div>
        </div>
  );
};
