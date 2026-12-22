import React, { useEffect, useState, useRef, useCallback } from 'react';
import { useAuth, useChat } from '../contexts';
import { useLocation, useNavigate } from 'react-router-dom';
import { Menu, Search as SearchIcon } from 'lucide-react';
import { apiService } from '../services';
import {
  Avatar,
  MessageContextMenu,
  ImageViewer,
  ErrorToast,
  MessageSearch,
  GifPicker,
  StickerPicker,
  ScrollToBottomButton,
  NoConversationSelected,
  PinnedMessagesBanner,
  ForwardMessageModal,
  CreateChannelModal,
  ExploreChannelsModal,
  ConnectionBanner,
  CreateGroupModal,
  Toast,
  ReadReceiptsModal,
  GroupManagementModal,
  ConversationSidebar,
  MessageComposer,
  MessageList
} from '../components';
import { useUiStore } from '../stores/uiStore';
import type { User, Message, MessageMetadata, Channel, Group, GroupMember, GroupSettings, PinnedMessage } from '../types';

const ChatPage: React.FC = () => {
  const navigate = useNavigate();
  const location = useLocation();
  const { user, logout } = useAuth();
  const {
    conversations,
    currentConversationId,
    messages,
    typingUsers,
    loadingConversations,
    loadingMessages,
    loadConversations,
    loadMessages,
    replyingTo,
    setCurrentConversation,
    sendMessage,
    sendMediaMessage,
    sendImageFiles,
    sendTypingIndicator,
    createConversation,
    archiveConversation,
    loadMoreMessages,
    editMessage,
    deleteMessage,
    retryMessage,
    addReaction,
    removeReaction,
    replyToMessage,
    cancelReply,
    forwardMessage,
    pinnedChangeSignal,
  } = useChat();
  const { error, clearError } = useUiStore();

  const [messageInput, setMessageInput] = useState('');
  const [searchQuery, setSearchQuery] = useState('');
  const [searchResults, setSearchResults] = useState<User[]>([]);
  const [showSearch, setShowSearch] = useState(false);
  const messagesEndRef = useRef<HTMLDivElement>(null);
  const messagesContainerRef = useRef<HTMLDivElement>(null);
  const typingTimeoutRef = useRef<number | undefined>(undefined);
  const lastTypingSentRef = useRef<number>(0);
  const [loadingMoreMessages, setLoadingMoreMessages] = useState(false);
  const [hasMoreMessages, setHasMoreMessages] = useState(true);
  const [isMobileSidebarOpen, setIsMobileSidebarOpen] = useState(false);
  const [isSidebarCollapsed, setIsSidebarCollapsed] = useState(true);
  const [showMoreOptions, setShowMoreOptions] = useState(false);
  const [isAtBottom, setIsAtBottom] = useState(true);
  const [pendingNewCount, setPendingNewCount] = useState(0);
  const lastSeenMessageIdRef = useRef<string | null>(null);
  // Tracks the id of the message at index 0 (oldest in current page) and the
  // id at the bottom from the previous render so the auto-scroll effect can
  // distinguish a true append (new message at the bottom) from a prepend
  // (history page loaded at the top). Without this distinction every history
  // load yanks the user back to the bottom whenever their own message happens
  // to be the newest one.
  const prevLastMessageIdRef = useRef<string | null>(null);
  const prevFirstMessageIdRef = useRef<string | null>(null);
  const prevMessagesLengthRef = useRef<number>(0);
  const initialScrollDoneRef = useRef<string | null>(null);

  // Initialize sidebar state based on screen size
  useEffect(() => {
    const handleResize = () => {
      if (window.innerWidth >= 640) {
        // Desktop - sidebar can be toggled, starts collapsed
        // Keep current isSidebarCollapsed state
      } else {
        // Mobile - always use overlay (isMobileSidebarOpen)
        // Ensure desktop collapse state is false on mobile
        setIsSidebarCollapsed(false);
      }
    };
    
    handleResize();
    window.addEventListener('resize', handleResize);
    return () => window.removeEventListener('resize', handleResize);
  }, []);
  
  // Phase 2 states
  const [contextMenu, setContextMenu] = useState<{ x: number; y: number; message: Message } | null>(null);
  const [showMediaPicker, setShowMediaPicker] = useState(false);
  const [showVoiceRecorder, setShowVoiceRecorder] = useState(false);
  const [showGifPicker, setShowGifPicker] = useState(false);
  const [showStickerPicker, setShowStickerPicker] = useState(false);
  const [viewingImage, setViewingImage] = useState<Message | null>(null);
  const [editingMessage, setEditingMessage] = useState<Message | null>(null);
  const [forwardingMessage, setForwardingMessage] = useState<Message | null>(null);
  const [toastMessage, setToastMessage] = useState<string | null>(null);
  const [showMessageSearch, setShowMessageSearch] = useState(false);
  const [searchHighlightedMessages, setSearchHighlightedMessages] = useState<Set<string>>(new Set());
  const [currentSearchQuery, setCurrentSearchQuery] = useState('');
  const [lastTap, setLastTap] = useState<{ messageId: string; time: number } | null>(null);
  const [forwardTargets, setForwardTargets] = useState<Set<string>>(new Set());
  const [forwardComment, setForwardComment] = useState('');
  const [showCreateGroup, setShowCreateGroup] = useState(false);
  const [showCreateChannel, setShowCreateChannel] = useState(false);
  const [showExploreChannels, setShowExploreChannels] = useState(false);
  const [groupName, setGroupName] = useState('');
  const [groupDescription, setGroupDescription] = useState('');
  const [selectedGroupMembers, setSelectedGroupMembers] = useState<User[]>([]);
  const [memberSearchQuery, setMemberSearchQuery] = useState('');
  const [memberSearchResults, setMemberSearchResults] = useState<User[]>([]);
  const [channelName, setChannelName] = useState('');
  const [channelDescription, setChannelDescription] = useState('');
  const [channelCategory, setChannelCategory] = useState('');
  const [channelIsPublic, setChannelIsPublic] = useState(true);
  const [channels, setChannels] = useState<Channel[]>([]);
  const [channelExploreQuery, setChannelExploreQuery] = useState('');
  const [showGroupInfo, setShowGroupInfo] = useState(false);
  const [activeGroup, setActiveGroup] = useState<Group | null>(null);
  const [groupMembers, setGroupMembers] = useState<GroupMember[]>([]);
  const [hasMoreGroupMembers, setHasMoreGroupMembers] = useState(false);
  const [loadingMoreMembers, setLoadingMoreMembers] = useState(false);
  const MEMBER_PAGE_SIZE = 50;
  const [bannedMembers, setBannedMembers] = useState<GroupMember[]>([]);
  const [pendingMembers, setPendingMembers] = useState<GroupMember[]>([]);
  const [pinnedMessages, setPinnedMessages] = useState<PinnedMessage[]>([]);
  const [generatedInvite, setGeneratedInvite] = useState('');
  const [editingGroupName, setEditingGroupName] = useState('');
  const [editingGroupDescription, setEditingGroupDescription] = useState('');
  const [groupSettings, setGroupSettings] = useState<GroupSettings | null>(null);
  const [showMentionSuggestions, setShowMentionSuggestions] = useState(false);
  const [mentionSuggestions, setMentionSuggestions] = useState<GroupMember[]>([]);
  const [readReceiptMessage, setReadReceiptMessage] = useState<Message | null>(null);
  const [trackedViewIds, setTrackedViewIds] = useState<Set<string>>(new Set());

  const currentConversation = conversations.find((c) => c.id === currentConversationId);
  const canSendInCurrentConversation = currentConversation?.type !== 'Channel' || currentConversation.currentUserRole === 'Owner' || currentConversation.currentUserRole === 'Admin';
  const typingUsersInCurrentConv = currentConversationId
    ? typingUsers.get(currentConversationId) || []
    : [];

  useEffect(() => {
    const state = location.state as { conversationId?: string } | null;
    const queryConversationId = new URLSearchParams(location.search)
      .get('conversationId');
    const conversationId = state?.conversationId ?? queryConversationId;
    if (conversationId) {
      setCurrentConversation(conversationId);
      navigate('/chat', { replace: true });
    }
  }, [
    location.search,
    location.state,
    navigate,
    setCurrentConversation,
  ]);

  // Keep pinned-banner data in sync with the current group/channel.
  // Refetch when the user switches conversation, when pinnedChangeSignal
  // bumps from a SignalR MessagePinned/Unpinned broadcast, and clear it
  // for non-group conversations.
  useEffect(() => {
    const groupId = currentConversation?.groupId;
    const isGroupOrChannel =
      currentConversation?.type === 'Group' || currentConversation?.type === 'Channel';
    if (!groupId || !isGroupOrChannel) {
      setPinnedMessages([]);
      return;
    }
    let cancelled = false;
    apiService
      .getPinnedMessages(groupId)
      .then((pins) => {
        if (!cancelled) setPinnedMessages(pins);
      })
      .catch(() => {
        if (!cancelled) setPinnedMessages([]);
      });
    return () => {
      cancelled = true;
    };
  }, [currentConversation?.groupId, currentConversation?.type, pinnedChangeSignal]);

  // Auto-scroll only on a true APPEND (new message at the bottom) when the
  // user is near the bottom or just sent the message themselves. A PREPEND
  // (older history page loaded) must NEVER scroll — handleScroll already
  // compensates scrollTop for the new content height.
  useEffect(() => {
    const last = messages[messages.length - 1];
    const first = messages[0];
    const prevLastId = prevLastMessageIdRef.current;
    const prevFirstId = prevFirstMessageIdRef.current;
    const prevLen = prevMessagesLengthRef.current;

    // Update refs for next render BEFORE early returns so we always track state
    prevLastMessageIdRef.current = last?.id ?? null;
    prevFirstMessageIdRef.current = first?.id ?? null;
    prevMessagesLengthRef.current = messages.length;

    if (!last) return;

    // First render of this conversation: jump to the bottom instantly without
    // animation, mark as initialised so subsequent renders take the diff path.
    if (currentConversationId && initialScrollDoneRef.current !== currentConversationId) {
      initialScrollDoneRef.current = currentConversationId;
      messagesEndRef.current?.scrollIntoView({ behavior: 'auto' });
      lastSeenMessageIdRef.current = last.id;
      setPendingNewCount(0);
      return;
    }

    const isAppend = prevLastId !== null && prevLastId !== last.id;
    const isPrepend =
      prevLen > 0 && messages.length > prevLen && prevFirstId !== null && first?.id !== prevFirstId;

    if (isPrepend) {
      // Pure history load — scroll position is preserved by handleScroll.
      return;
    }

    if (!isAppend) {
      // No structural change at the bottom (edit/reaction/etc.) — do nothing.
      return;
    }

    if (isAtBottom || last.senderId === user?.id) {
      messagesEndRef.current?.scrollIntoView({ behavior: 'smooth' });
      lastSeenMessageIdRef.current = last.id;
      setPendingNewCount(0);
      return;
    }

    // New message arrived but user is reading history — surface "N new" pill.
    const lastSeenIdx = lastSeenMessageIdRef.current
      ? messages.findIndex(m => m.id === lastSeenMessageIdRef.current)
      : -1;
    const newCount = lastSeenIdx >= 0 ? messages.length - 1 - lastSeenIdx : messages.length;
    if (newCount > 0) setPendingNewCount(newCount);
  }, [messages, isAtBottom, user?.id, currentConversationId]);

  // Reset bottom tracking when switching conversations
  useEffect(() => {
    setIsAtBottom(true);
    setPendingNewCount(0);
    lastSeenMessageIdRef.current = null;
    prevLastMessageIdRef.current = null;
    prevFirstMessageIdRef.current = null;
    prevMessagesLengthRef.current = 0;
  }, [currentConversationId]);

  const scrollToBottom = useCallback(() => {
    messagesEndRef.current?.scrollIntoView({ behavior: 'smooth' });
    setPendingNewCount(0);
    if (messages.length > 0) {
      lastSeenMessageIdRef.current = messages[messages.length - 1].id;
    }
  }, [messages]);

  // Reset hasMoreMessages when conversation changes
  useEffect(() => {
    setHasMoreMessages(true);
  }, [currentConversationId]);

  // Track channel post views only when the message bubble is actually visible
  useEffect(() => {
    if (currentConversation?.type !== 'Channel' || !currentConversation.groupId) return;
    const container = messagesContainerRef.current;
    if (!container) return;

    const groupId = currentConversation.groupId;
    const candidates = messages.filter(
      m => m.id && !m.id.startsWith('temp_') && m.senderId !== user?.id && !trackedViewIds.has(m.id)
    );
    if (candidates.length === 0) return;

    const observer = new IntersectionObserver((entries) => {
      const newlySeen: string[] = [];
      entries.forEach(entry => {
        if (entry.isIntersecting && entry.intersectionRatio >= 0.5) {
          const elId = entry.target.id; // format: message-<id>
          const id = elId.startsWith('message-') ? elId.slice('message-'.length) : null;
          if (id && !trackedViewIds.has(id)) {
            apiService.trackChannelPostView(groupId, id).catch(() => undefined);
            newlySeen.push(id);
          }
        }
      });
      if (newlySeen.length > 0) {
        setTrackedViewIds(prev => {
          const next = new Set(prev);
          newlySeen.forEach(id => next.add(id));
          return next;
        });
      }
    }, { root: container, threshold: 0.5 });

    candidates.forEach(m => {
      const el = document.getElementById(`message-${m.id}`);
      if (el) observer.observe(el);
    });

    return () => observer.disconnect();
  }, [currentConversation?.type, currentConversation?.groupId, messages, trackedViewIds, user?.id]);

  // Infinite scroll handler + bottom tracker
  const handleScroll = useCallback(async () => {
    const container = messagesContainerRef.current;
    if (!container) return;

    const distanceFromBottom = container.scrollHeight - container.scrollTop - container.clientHeight;
    const nearBottom = distanceFromBottom < 80;
    setIsAtBottom(nearBottom);
    if (nearBottom) {
      setPendingNewCount(0);
      if (messages.length > 0) {
        lastSeenMessageIdRef.current = messages[messages.length - 1].id;
      }
    }

    if (!currentConversationId || loadingMoreMessages || !hasMoreMessages) return;

    if (container.scrollTop < 50) {
      setLoadingMoreMessages(true);
      const previousScrollHeight = container.scrollHeight;
      const previousScrollTop = container.scrollTop;

      const hasMore = await loadMoreMessages(currentConversationId);
      setHasMoreMessages(hasMore);

      // Defensive double anchor: compensate immediately after DOM commits, then
      // again after a short delay so any image with a known aspect-ratio that
      // still shifts (e.g. metadata missing → fell back to 4/3 placeholder)
      // doesn't yank the user back down.
      const compensate = () => {
        if (!container) return;
        const newScrollHeight = container.scrollHeight;
        container.scrollTop = previousScrollTop + (newScrollHeight - previousScrollHeight);
      };
      requestAnimationFrame(() => {
        compensate();
        setTimeout(() => {
          compensate();
          setLoadingMoreMessages(false);
        }, 200);
      });
    }
  }, [currentConversationId, loadingMoreMessages, hasMoreMessages, loadMoreMessages, messages]);

  const handleSearch = async (query: string) => {
    setSearchQuery(query);
    if (query.length >= 2) {
      try {
        const results = await apiService.searchUsers(query);
        setSearchResults(results);
      } catch (error) {
        console.error('Search failed:', error);
      }
    } else {
      setSearchResults([]);
    }
  };

  const handleStartConversation = async (otherUser: User) => {
    try {
      // Use the createConversation from context which handles real-time updates
      const conversationId = await createConversation(otherUser.id);
      setCurrentConversation(conversationId);
      setShowSearch(false);
      setSearchQuery('');
      setSearchResults([]);
    } catch (error) {
      console.error('Failed to create conversation:', error);
    }
  };

  const conversationUser = (conv: typeof conversations[number] | undefined): User | null => {
    if (!conv) return null;
    if (conv.type === 'Group' || conv.type === 'Channel') {
      return {
        id: conv.groupId || conv.id,
        phoneNumber: conv.type === 'Channel' ? `${conv.memberCount || 0} subscribers` : `${conv.memberCount || 0} members`,
        displayName: conv.groupName || (conv.type === 'Channel' ? 'Channel' : 'Group'),
        avatarUrl: conv.groupAvatarUrl,
        createdAt: conv.createdAt
      };
    }

    return conv.otherUser || null;
  };

  const getMessageSender = (message: Message): User | undefined => {
    if (!message.senderDisplayName && !message.senderAvatarUrl) return undefined;
    return {
      id: message.senderId,
      phoneNumber: '',
      displayName: message.senderDisplayName || 'Member',
      avatarUrl: message.senderAvatarUrl,
      createdAt: message.createdAt
    };
  };

  const handleMemberSearch = async (query: string) => {
    setMemberSearchQuery(query);
    if (query.length < 2) {
      setMemberSearchResults([]);
      return;
    }

    const results = await apiService.searchUsers(query);
    setMemberSearchResults(results.filter(result => result.id !== user?.id && !selectedGroupMembers.some(member => member.id === result.id)));
  };

  const handleCreateGroup = async () => {
    if (!groupName.trim()) return;
    const group = await apiService.createGroup({
      name: groupName.trim(),
      description: groupDescription.trim() || undefined,
      memberIds: selectedGroupMembers.map(member => member.id)
    });
    await loadConversations();
    await setCurrentConversation(group.conversationId);
    setShowCreateGroup(false);
    setGroupName('');
    setGroupDescription('');
    setSelectedGroupMembers([]);
    setMemberSearchQuery('');
    setMemberSearchResults([]);
  };

  const handleCreateChannel = async () => {
    if (!channelName.trim()) return;
    const channel = await apiService.createChannel({
      name: channelName.trim(),
      description: channelDescription.trim() || undefined,
      category: channelCategory.trim() || undefined,
      isPublic: channelIsPublic
    });
    await loadConversations();
    await setCurrentConversation(channel.conversationId);
    setShowCreateChannel(false);
    setChannelName('');
    setChannelDescription('');
    setChannelCategory('');
    setChannelIsPublic(true);
  };

  const handleExploreChannels = async () => {
    const result = await apiService.exploreChannels(channelExploreQuery.trim() || undefined);
    setChannels(result);
    setShowExploreChannels(true);
  };

  const handleSubscribeChannel = async (channel: Channel) => {
    await apiService.subscribeChannel(channel.id);
    await loadConversations();
    setChannels(prev => prev.map(item => item.id === channel.id ? { ...item, isSubscribed: true, subscriberCount: item.subscriberCount + 1 } : item));
  };

  const openGroupInfo = async () => {
    if (!currentConversation?.groupId || currentConversation.type === 'OneToOne') return;

    const group = await apiService.getGroup(currentConversation.groupId);
    const [members, pins] = await Promise.all([
      apiService.getGroupMembers(group.id, 0, MEMBER_PAGE_SIZE),
      apiService.getPinnedMessages(group.id).catch(() => [] as PinnedMessage[])
    ]);
    setActiveGroup(group);
    setGroupMembers(members);
    setHasMoreGroupMembers(members.length === MEMBER_PAGE_SIZE);
    setPinnedMessages(pins);
    setEditingGroupName(group.name);
    setEditingGroupDescription(group.description || '');
    setGroupSettings(group.settings || {
      whoCanSendMessage: 'AllMembers',
      whoCanAddMember: 'OnlyAdmins',
      whoCanEditInfo: 'OnlyAdmins',
      requireApprovalToJoin: false
    });
    if (group.currentUserRole === 'Owner' || group.currentUserRole === 'Admin') {
      const [banned, pending] = await Promise.all([
        apiService.getBannedGroupMembers(group.id).catch(() => [] as GroupMember[]),
        apiService.getPendingGroupMembers(group.id).catch(() => [] as GroupMember[])
      ]);
      setBannedMembers(banned);
      setPendingMembers(pending);
    } else {
      setBannedMembers([]);
      setPendingMembers([]);
    }
    setShowGroupInfo(true);
  };

  const loadMoreGroupMembers = async () => {
    if (!activeGroup || loadingMoreMembers) return;
    setLoadingMoreMembers(true);
    try {
      const more = await apiService.getGroupMembers(activeGroup.id, groupMembers.length, MEMBER_PAGE_SIZE);
      setGroupMembers(prev => {
        const seen = new Set(prev.map(m => m.userId));
        return [...prev, ...more.filter(m => !seen.has(m.userId))];
      });
      setHasMoreGroupMembers(more.length === MEMBER_PAGE_SIZE);
    } finally {
      setLoadingMoreMembers(false);
    }
  };

  const refreshActiveGroup = async () => {
    if (!activeGroup) return;
    const [group, members, pins] = await Promise.all([
      apiService.getGroup(activeGroup.id),
      apiService.getGroupMembers(activeGroup.id, 0, MEMBER_PAGE_SIZE),
      apiService.getPinnedMessages(activeGroup.id).catch(() => [] as PinnedMessage[])
    ]);
    setActiveGroup(group);
    setGroupMembers(members);
    setHasMoreGroupMembers(members.length === MEMBER_PAGE_SIZE);
    setPinnedMessages(pins);
    if (group.currentUserRole === 'Owner' || group.currentUserRole === 'Admin') {
      const [banned, pending] = await Promise.all([
        apiService.getBannedGroupMembers(group.id).catch(() => [] as GroupMember[]),
        apiService.getPendingGroupMembers(group.id).catch(() => [] as GroupMember[])
      ]);
      setBannedMembers(banned);
      setPendingMembers(pending);
    }
    await loadConversations();
    if (currentConversationId) await loadMessages(currentConversationId);
  };

  const canManageActiveGroup = activeGroup?.currentUserRole === 'Owner' || activeGroup?.currentUserRole === 'Admin';

  const saveGroupInfo = async () => {
    if (!activeGroup) return;
    const updated = await apiService.updateGroup(activeGroup.id, {
      name: editingGroupName.trim(),
      description: editingGroupDescription.trim()
    });
    setActiveGroup(updated);
    await loadConversations();
    setToastMessage('Group information updated');
    setTimeout(() => setToastMessage(null), 2500);
  };

  const saveGroupSettings = async () => {
    if (!activeGroup || !groupSettings) return;
    await apiService.updateGroupSettings(activeGroup.id, groupSettings);
    await refreshActiveGroup();
    setToastMessage('Group settings updated');
    setTimeout(() => setToastMessage(null), 2500);
  };

  const createGroupInvite = async () => {
    if (!activeGroup) return;
    const expiresAt = new Date(Date.now() + 7 * 24 * 60 * 60 * 1000).toISOString();
    const invite = await apiService.createInviteLink(activeGroup.id, expiresAt, 100);
    setGeneratedInvite(`${window.location.origin}/join/${invite.token}`);
  };

  const addSelectedMembersToActiveGroup = async () => {
    if (!activeGroup || selectedGroupMembers.length === 0) return;
    await apiService.addGroupMembers(activeGroup.id, selectedGroupMembers.map(member => member.id));
    setSelectedGroupMembers([]);
    setMemberSearchQuery('');
    setMemberSearchResults([]);
    await refreshActiveGroup();
  };

  const updateMemberRole = async (member: GroupMember, role: 'Admin' | 'Member') => {
    if (!activeGroup) return;
    await apiService.updateGroupMemberRole(activeGroup.id, member.userId, role);
    await refreshActiveGroup();
  };

  const muteMember = async (member: GroupMember, hours: number) => {
    if (!activeGroup) return;
    const mutedUntil = hours === 0 ? undefined : new Date(Date.now() + hours * 60 * 60 * 1000).toISOString();
    await apiService.muteGroupMember(activeGroup.id, member.userId, mutedUntil);
    await refreshActiveGroup();
  };

  const removeMember = async (member: GroupMember) => {
    if (!activeGroup) return;
    await apiService.removeGroupMember(activeGroup.id, member.userId);
    await refreshActiveGroup();
  };

  const banMember = async (member: GroupMember) => {
    if (!activeGroup) return;
    await apiService.banGroupMember(activeGroup.id, member.userId);
    await refreshActiveGroup();
  };

  const leaveCurrentGroup = async () => {
    if (!activeGroup || !user) return;
    await apiService.removeGroupMember(activeGroup.id, user.id);
    setShowGroupInfo(false);
    setCurrentConversation(null);
    await loadConversations();
  };

  const deleteActiveGroup = async () => {
    if (!activeGroup || !window.confirm('Dissolve this group permanently?')) return;
    await apiService.deleteGroup(activeGroup.id);
    setShowGroupInfo(false);
    setCurrentConversation(null);
    await loadConversations();
  };

  const pinMessage = async (message: Message) => {
    if (!currentConversation?.groupId) return;
    await apiService.pinMessage(currentConversation.groupId, message.id);
    setToastMessage('Message pinned');
    setTimeout(() => setToastMessage(null), 2000);
    try {
      const pins = await apiService.getPinnedMessages(currentConversation.groupId);
      setPinnedMessages(pins);
    } catch {
      // SignalR broadcast will recover state
    }
  };

  const handleInputChange = async (value: string) => {
    setMessageInput(value);
    handleTyping();

    if (!currentConversation?.groupId || !value.includes('@')) {
      setShowMentionSuggestions(false);
      return;
    }

    const lastAt = value.lastIndexOf('@');
    const term = value.slice(lastAt + 1).toLowerCase();
    if (term.includes(' ')) {
      setShowMentionSuggestions(false);
      return;
    }

    const members = groupMembers.length > 0 ? groupMembers : await apiService.getGroupMembers(currentConversation.groupId, 0, 100);
    setGroupMembers(members);
    setMentionSuggestions(members.filter(member => member.userId !== user?.id && member.displayName.toLowerCase().includes(term)).slice(0, 6));
    setShowMentionSuggestions(true);
  };

  const insertMention = (member: GroupMember | 'all') => {
    const lastAt = messageInput.lastIndexOf('@');
    const mentionText = member === 'all' ? '@all' : `@${member.displayName}`;
    setMessageInput(`${messageInput.slice(0, lastAt)}${mentionText} `);
    setShowMentionSuggestions(false);
  };

  const openReadReceipts = async (message: Message) => {
    if (currentConversation?.groupId && groupMembers.length === 0) {
      setGroupMembers(await apiService.getGroupMembers(currentConversation.groupId, 0, 100));
    }
    setReadReceiptMessage(message);
  };

  const handleSendMessage = async (e?: React.FormEvent) => {
    e?.preventDefault();
    if (!messageInput.trim() || !currentConversationId) return;

    try {
      if (editingMessage) {
        await editMessage(editingMessage.id, messageInput);
        setEditingMessage(null);
      } else {
        const mentions = await buildMentions(messageInput);
        await sendMessage(currentConversationId, messageInput, replyingTo?.id, mentions);
      }
      setMessageInput('');
    } catch (error) {
      console.error('Failed to send message:', error);
    }
  };

  const buildMentions = async (content: string): Promise<string[]> => {
    if (!currentConversation?.groupId || !/@/i.test(content)) return [];

    const members = await apiService.getGroupMembers(currentConversation.groupId, 0, 100);
    if (content.toLowerCase().includes('@all')) {
      return members.map(member => member.userId).filter(id => id !== user?.id);
    }

    const lowerContent = content.toLowerCase();
    return members
      .filter(member => lowerContent.includes(`@${member.displayName.toLowerCase()}`))
      .map(member => member.userId);
  };

  const handleKeyDown = (e: React.KeyboardEvent<HTMLTextAreaElement>) => {
    if (e.key === 'Enter' && !e.shiftKey) {
      e.preventDefault();
      handleSendMessage();
    }
  };

  const handleTyping = () => {
    if (!currentConversationId) return;

    // Throttle: only send "typing=true" once every 2 seconds, regardless of keystrokes
    const now = Date.now();
    if (now - lastTypingSentRef.current > 2000) {
      lastTypingSentRef.current = now;
      sendTypingIndicator(currentConversationId, true);
    }

    if (typingTimeoutRef.current) {
      clearTimeout(typingTimeoutRef.current);
    }

    typingTimeoutRef.current = setTimeout(() => {
      lastTypingSentRef.current = 0;
      sendTypingIndicator(currentConversationId, false);
    }, 3000);
  };

  const handleLogout = async () => {
    await logout();
    navigate('/login');
  };

  // Phase 2 handlers
  const handleContextMenu = (e: React.MouseEvent, message: Message) => {
    e.preventDefault();
    setContextMenu({ x: e.clientX, y: e.clientY, message });
  };

  const handleCloseContextMenu = () => {
    setContextMenu(null);
  };

  const handleReply = (message: Message) => {
    replyToMessage(message);
    handleCloseContextMenu();
  };

  const handleEdit = (message: Message) => {
    setEditingMessage(message);
    setMessageInput(message.content || '');
    handleCloseContextMenu();
  };

  const handleCancelEdit = () => {
    setEditingMessage(null);
    setMessageInput('');
  };

  const handleForward = (message: Message) => {
    setForwardingMessage(message);
    setForwardTargets(new Set());
    setForwardComment('');
    handleCloseContextMenu();
  };

  const toggleForwardTarget = (conversationId: string) => {
    setForwardTargets((prev) => {
      const next = new Set(prev);
      if (next.has(conversationId)) {
        next.delete(conversationId);
      } else {
        next.add(conversationId);
      }
      return next;
    });
  };

  const handleSubmitForward = async () => {
    if (!forwardingMessage || forwardTargets.size === 0) return;

    try {
      await forwardMessage(forwardingMessage.id, Array.from(forwardTargets), forwardComment.trim() || undefined);
      setToastMessage(`Message forwarded to ${forwardTargets.size} conversation${forwardTargets.size > 1 ? 's' : ''}`);
      setForwardingMessage(null);
      setForwardTargets(new Set());
      setForwardComment('');
      setTimeout(() => setToastMessage(null), 3000);
    } catch {
      setToastMessage('Failed to forward message');
      setTimeout(() => setToastMessage(null), 3000);
    }
  };

  const handleMessageSearchResults = useCallback((results: Message[], query: string) => {
    setSearchHighlightedMessages(new Set(results.map(m => m.id)));
    setCurrentSearchQuery(query);
  }, []);

  const searchSenderOptions = useCallback(() => {
    if (!currentConversation) return [];

    if (currentConversation.type === 'OneToOne') {
      return [
        ...(user ? [{ id: user.id, displayName: 'You' }] : []),
        ...(currentConversation.otherUser ? [{ id: currentConversation.otherUser.id, displayName: currentConversation.otherUser.displayName }] : [])
      ];
    }

    return groupMembers.map(member => ({ id: member.userId, displayName: member.displayName }));
  }, [currentConversation, groupMembers, user]);

  const escapeRegExp = (value: string) => {
    return value.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  };

  const handleJumpToMessage = (messageId: string) => {
    const messageElement = document.getElementById(`message-${messageId}`);
    if (messageElement) {
      messageElement.scrollIntoView({ behavior: 'smooth', block: 'center' });
      // Flash highlight
      messageElement.classList.add('flash-highlight');
      setTimeout(() => messageElement.classList.remove('flash-highlight'), 2000);
    }
  };

  const highlightText = (text: string, query: string): React.ReactNode => {
    if (!query) return text;
    const parts = text.split(new RegExp(`(${escapeRegExp(query)})`, 'gi'));
    return parts.map((part, index) => 
      part.toLowerCase() === query.toLowerCase() 
        ? <mark key={index} className="bg-yellow-300 font-bold">{part}</mark>
        : <React.Fragment key={index}>{part}</React.Fragment>
    );
  };

  const renderMessageText = (message: Message): React.ReactNode => {
    const content = message.content || '';
    if (searchHighlightedMessages.has(message.id) && currentSearchQuery) {
      return highlightText(content, currentSearchQuery);
    }

    if (content.includes('@')) {
      const parts = content.split(/(@all|@[^\s]+)/gi);
      return parts.map((part, index) => part.startsWith('@')
        ? <mark key={index} className="bg-blue-200 text-blue-900 font-black rounded px-1">{part}</mark>
        : <React.Fragment key={index}>{part}</React.Fragment>
      );
    }

    return content;
  };

  const handleReaction = async (messageId: string, emoji: string) => {
    // Check if user already reacted with this emoji
    const message = messages.find(m => m.id === messageId);
    const existingReaction = message?.reactions?.find(r => r.userId === user?.id && r.emoji === emoji);
    
    if (existingReaction) {
      await removeReaction(messageId, emoji);
    } else {
      await addReaction(messageId, emoji);
    }
  };

  const handleDoubleTap = (messageId: string) => {
    const now = Date.now();
    
    if (lastTap && lastTap.messageId === messageId && now - lastTap.time < 300) {
      // Double tap detected - quick react with ❤️
      handleReaction(messageId, '❤️');
      setLastTap(null);
      
      // Show visual feedback
      setToastMessage('Quick reacted with ❤️');
      setTimeout(() => setToastMessage(null), 1500);
    } else {
      setLastTap({ messageId, time: now });
    }
  };

  const handleMediaSelected = async (type: string, mediaUrl: string, thumbnailUrl?: string, metadata?: MessageMetadata) => {
    if (!currentConversationId) return;
    await sendMediaMessage(currentConversationId, type, mediaUrl, thumbnailUrl, metadata);
    setShowMediaPicker(false);
  };

  const handleVoiceRecorded = async (mediaUrl: string, metadata: MessageMetadata) => {
    if (!currentConversationId) return;
    await sendMediaMessage(currentConversationId, 'voice', mediaUrl, undefined, metadata);
    setShowVoiceRecorder(false);
  };

  const handleGifSelected = async (gifUrl: string) => {
    if (!currentConversationId) return;
    await sendMediaMessage(currentConversationId, 'gif', gifUrl);
    setShowGifPicker(false);
  };

  const handleStickerSelected = async (stickerUrl: string) => {
    if (!currentConversationId) return;
    await sendMediaMessage(currentConversationId, 'sticker', stickerUrl);
    setShowStickerPicker(false);
  };

  return (
    <div className="min-h-screen flex relative">
      {/* Mobile Overlay */}
      {isMobileSidebarOpen && (
        <div 
          className="fixed inset-0 bg-black bg-opacity-50 z-40"
          onClick={() => setIsMobileSidebarOpen(false)}
        />
      )}

      {/* Sidebar - Conversations List */}
      <ConversationSidebar
        user={user}
        conversations={conversations}
        currentConversationId={currentConversationId}
        searchQuery={searchQuery}
        searchResults={searchResults}
        showSearch={showSearch}
        loadingConversations={loadingConversations}
        isSidebarCollapsed={isSidebarCollapsed}
        isMobileSidebarOpen={isMobileSidebarOpen}
        setIsMobileSidebarOpen={setIsMobileSidebarOpen}
        setIsSidebarCollapsed={setIsSidebarCollapsed}
        setShowSearch={setShowSearch}
        setShowCreateGroup={setShowCreateGroup}
        setShowCreateChannel={setShowCreateChannel}
        handleLogout={handleLogout}
        handleExploreChannels={handleExploreChannels}
        handleSearch={handleSearch}
        handleStartConversation={handleStartConversation}
        archiveConversation={archiveConversation}
        setCurrentConversation={setCurrentConversation}
        conversationUser={conversationUser}
      />

      {/* Main Chat Area */}
      <div className="flex-1 flex flex-col w-full h-screen relative">
        {currentConversationId && currentConversation ? (
          <>
            <ConnectionBanner />

            {/* Chat Header - Sticky at top */}
            <div className="border-b-4 border-black bg-[#FDE68A] p-3 sm:p-4 flex-shrink-0">
              <div className="flex items-center gap-2 sm:gap-3">
                {/* Menu button - Always visible for both mobile and desktop */}
                <button
                  onClick={() => {
                    if (window.innerWidth >= 640) {
                      // Desktop: toggle sidebar
                      setIsSidebarCollapsed(!isSidebarCollapsed);
                    } else {
                      // Mobile: open overlay
                      setIsMobileSidebarOpen(true);
                    }
                  }}
                  className="brutal-btn-white px-2.5 py-2"
                  title="Menu"
                >
                  <Menu size={20} strokeWidth={2.5} />
                </button>
                <div 
                  onClick={() => {
                    if (currentConversation.type === 'Group' || currentConversation.type === 'Channel') {
                      openGroupInfo();
                    } else if (currentConversation.otherUser) {
                      navigate(`/profile/${currentConversation.otherUser.id}`);
                    }
                  }}
                  className="flex items-center gap-2 sm:gap-3 cursor-pointer hover:bg-[#FCD34D] transition-colors rounded-lg p-1.5 sm:p-2 -m-1.5 sm:-m-2 flex-1 min-w-0"
                >
                  <Avatar user={conversationUser(currentConversation)} size="md" fallbackColor={currentConversation.type === 'Channel' ? '#BFDBFE' : currentConversation.type === 'Group' ? '#BBF7D0' : '#FCA5A5'} />
                  <div className="flex-1 min-w-0">
                    <h2 className="font-bold text-base sm:text-xl truncate">
                      {conversationUser(currentConversation)?.displayName}
                    </h2>
                    <p className="text-xs sm:text-sm font-medium text-gray-600 truncate">
                      {currentConversation.type === 'Group' || currentConversation.type === 'Channel'
                        ? `${currentConversation.memberCount || 0} ${currentConversation.type === 'Channel' ? 'subscribers' : 'members'} · ${currentConversation.currentUserRole || 'Member'}`
                        : currentConversation.otherUser?.phoneNumber}
                    </p>
                  </div>
                </div>
                <button
                  onClick={() => setShowMessageSearch(!showMessageSearch)}
                  className="brutal-btn-white px-2.5 py-2 sm:px-3 sm:py-2 flex-shrink-0"
                  title="Search Messages"
                >
                  <SearchIcon size={18} strokeWidth={2.5} className="sm:w-5 sm:h-5" />
                </button>
              </div>
            </div>

            {/* Message Search Bar */}
            {showMessageSearch && (
              <MessageSearch
                conversationId={currentConversationId}
                messages={messages}
                groupId={currentConversation.groupId}
                senderOptions={searchSenderOptions()}
                onSearchResults={handleMessageSearchResults}
                onJumpToMessage={handleJumpToMessage}
                onClose={() => {
                  setShowMessageSearch(false);
                  setSearchHighlightedMessages(new Set());
                  setCurrentSearchQuery('');
                }}
              />
            )}

            {/* Pinned messages banner (groups/channels) */}
            <PinnedMessagesBanner
              conversationType={currentConversation.type}
              pinnedMessages={pinnedMessages}
              messages={messages}
              onJumpToMessage={handleJumpToMessage}
            />

            {/* Messages - Scrollable area */}
            <MessageList
              messages={messages}
              user={user}
              currentConversation={currentConversation}
              getMessageSender={getMessageSender}
              openReadReceipts={openReadReceipts}
              loadingMessages={loadingMessages}
              replyToMessage={replyToMessage}
              deleteMessage={deleteMessage}
              retryMessage={retryMessage}
              groupMembers={groupMembers}
              typingUsersInCurrentConv={typingUsersInCurrentConv}
              searchHighlightedMessages={searchHighlightedMessages}
              loadingMoreMessages={loadingMoreMessages}
              messagesContainerRef={messagesContainerRef}
              messagesEndRef={messagesEndRef}
              setToastMessage={setToastMessage}
              setViewingImage={setViewingImage}
              handleScroll={handleScroll}
              handleReaction={handleReaction}
              handleJumpToMessage={handleJumpToMessage}
              handleDoubleTap={handleDoubleTap}
              handleContextMenu={handleContextMenu}
              renderMessageText={renderMessageText}
            />

            {/* Scroll-to-bottom pill */}
            <ScrollToBottomButton
              visible={!isAtBottom || pendingNewCount > 0}
              pendingNewCount={pendingNewCount}
              onClick={scrollToBottom}
            />

            {/* Message Input - Sticky at bottom */}
            <MessageComposer
              canSendInCurrentConversation={canSendInCurrentConversation}
              replyingTo={replyingTo}
              editingMessage={editingMessage}
              messageInput={messageInput}
              showVoiceRecorder={showVoiceRecorder}
              showMediaPicker={showMediaPicker}
              showMoreOptions={showMoreOptions}
              currentConversationId={currentConversationId}
              showMentionSuggestions={showMentionSuggestions}
              mentionSuggestions={mentionSuggestions}
              setShowVoiceRecorder={setShowVoiceRecorder}
              setShowMediaPicker={setShowMediaPicker}
              setShowMoreOptions={setShowMoreOptions}
              setShowGifPicker={setShowGifPicker}
              setShowStickerPicker={setShowStickerPicker}
              cancelReply={cancelReply}
              handleCancelEdit={handleCancelEdit}
              handleVoiceRecorded={handleVoiceRecorded}
              handleMediaSelected={handleMediaSelected}
              handleSendMessage={handleSendMessage}
              handleInputChange={handleInputChange}
              handleKeyDown={handleKeyDown}
              insertMention={insertMention}
              sendImageFiles={sendImageFiles}
            />
          </>
        ) : (
          <NoConversationSelected
            onOpenSidebar={() => {
              if (window.innerWidth >= 640) {
                setIsSidebarCollapsed(false);
              } else {
                setIsMobileSidebarOpen(true);
              }
            }}
          />
        )}
      </div>

      {/* Context Menu */}
      {contextMenu && (
        <MessageContextMenu
          position={{ x: contextMenu.x, y: contextMenu.y }}
          message={contextMenu.message}
          isOwnMessage={contextMenu.message.senderId === user?.id}
          onClose={handleCloseContextMenu}
          onReply={() => handleReply(contextMenu.message)}
          onEdit={() => handleEdit(contextMenu.message)}
          onDelete={(deleteForEveryone) => {
            deleteMessage(contextMenu.message.id, deleteForEveryone);
            handleCloseContextMenu();
          }}
          onForward={() => handleForward(contextMenu.message)}
          onReact={(emoji) => {
            handleReaction(contextMenu.message.id, emoji);
            handleCloseContextMenu();
          }}
          onCopy={() => {
            if (contextMenu.message.content) {
              navigator.clipboard.writeText(contextMenu.message.content);
            }
          }}
          canPin={Boolean(currentConversation?.groupId && (currentConversation.currentUserRole === 'Owner' || currentConversation.currentUserRole === 'Admin'))}
          onPin={() => pinMessage(contextMenu.message)}
        />
      )}

      {/* Image Viewer */}
      {viewingImage && (() => {
        const imageMessages = messages.filter(m => m.type === 'image' && m.mediaUrl && !m.isDeletedForEveryone && !m.deletedForUsers?.includes(user?.id || ''));
        const galleryImages = imageMessages.map(m => ({
          url: m.mediaUrl!,
          fileName: m.metadata?.fileName || 'image',
          alt: m.content || 'image',
        }));
        const initialIndex = imageMessages.findIndex(m => m.id === viewingImage.id);
        return (
          <ImageViewer
            imageUrl={viewingImage.mediaUrl!}
            fileName={viewingImage.metadata?.fileName || 'image'}
            images={galleryImages}
            initialIndex={initialIndex >= 0 ? initialIndex : 0}
            onClose={() => setViewingImage(null)}
          />
        );
      })()}

      {/* GIF Picker Modal */}
      {showGifPicker && (
        <GifPicker
          onSelect={handleGifSelected}
          onClose={() => setShowGifPicker(false)}
        />
      )}

      {/* Sticker Picker Modal */}
      {showStickerPicker && (
        <StickerPicker
          onSelect={handleStickerSelected}
          onClose={() => setShowStickerPicker(false)}
        />
      )}

      {/* Error Toast */}
      {error && (
        <ErrorToast
          message={error}
          onClose={clearError}
          onRetry={loadingConversations ? undefined : () => {
            clearError();
            if (!currentConversationId) {
              window.location.reload();
            }
          }}
          autoClose={true}
          duration={5000}
        />
      )}

      {/* Toast Notification */}
      <Toast message={toastMessage} />

      {/* Forward Message Modal */}
      <ForwardMessageModal
        open={!!forwardingMessage}
        conversations={conversations}
        currentConversationId={currentConversationId}
        comment={forwardComment}
        onCommentChange={setForwardComment}
        selectedTargets={forwardTargets}
        onToggleTarget={toggleForwardTarget}
        onClose={() => {
          setForwardingMessage(null);
          setForwardTargets(new Set());
          setForwardComment('');
        }}
        onSubmit={handleSubmitForward}
      />

      {/* Create Group Modal */}
      <CreateGroupModal
        open={showCreateGroup}
        name={groupName}
        onNameChange={setGroupName}
        description={groupDescription}
        onDescriptionChange={setGroupDescription}
        memberSearchQuery={memberSearchQuery}
        onMemberSearchChange={handleMemberSearch}
        selectedMembers={selectedGroupMembers}
        onRemoveMember={(id) => setSelectedGroupMembers(prev => prev.filter(item => item.id !== id))}
        searchResults={memberSearchResults}
        onAddMember={(user) => {
          setSelectedGroupMembers(prev => [...prev, user]);
          setMemberSearchResults(prev => prev.filter(item => item.id !== user.id));
        }}
        onClose={() => setShowCreateGroup(false)}
        onSubmit={handleCreateGroup}
      />

      {/* Create Channel Modal */}
      <CreateChannelModal
        open={showCreateChannel}
        name={channelName}
        onNameChange={setChannelName}
        description={channelDescription}
        onDescriptionChange={setChannelDescription}
        category={channelCategory}
        onCategoryChange={setChannelCategory}
        isPublic={channelIsPublic}
        onIsPublicChange={setChannelIsPublic}
        onClose={() => setShowCreateChannel(false)}
        onSubmit={handleCreateChannel}
      />

      {/* Explore Channels Modal */}
      <ExploreChannelsModal
        open={showExploreChannels}
        query={channelExploreQuery}
        onQueryChange={setChannelExploreQuery}
        channels={channels}
        onSearch={handleExploreChannels}
        onSubscribe={handleSubscribeChannel}
        onClose={() => setShowExploreChannels(false)}
      />

      {/* Group / Channel Management Modal */}
      <GroupManagementModal
        open={showGroupInfo}
        activeGroup={activeGroup}
        groupSettings={groupSettings}
        groupMembers={groupMembers}
        editingGroupName={editingGroupName}
        editingGroupDescription={editingGroupDescription}
        canManageActiveGroup={canManageActiveGroup}
        memberSearchQuery={memberSearchQuery}
        selectedGroupMembers={selectedGroupMembers}
        memberSearchResults={memberSearchResults}
        generatedInvite={generatedInvite}
        hasMoreGroupMembers={hasMoreGroupMembers}
        loadingMoreMembers={loadingMoreMembers}
        pendingMembers={pendingMembers}
        bannedMembers={bannedMembers}
        pinnedMessages={pinnedMessages}
        user={user}
        setShowGroupInfo={setShowGroupInfo}
        setEditingGroupName={setEditingGroupName}
        setEditingGroupDescription={setEditingGroupDescription}
        setActiveGroup={setActiveGroup}
        setGroupSettings={setGroupSettings}
        setSelectedGroupMembers={setSelectedGroupMembers}
        saveGroupInfo={saveGroupInfo}
        saveGroupSettings={saveGroupSettings}
        updateMemberRole={updateMemberRole}
        muteMember={muteMember}
        removeMember={removeMember}
        banMember={banMember}
        addSelectedMembersToActiveGroup={addSelectedMembersToActiveGroup}
        createGroupInvite={createGroupInvite}
        handleMemberSearch={handleMemberSearch}
        loadMoreGroupMembers={loadMoreGroupMembers}
        leaveCurrentGroup={leaveCurrentGroup}
        deleteActiveGroup={deleteActiveGroup}
        handleJumpToMessage={handleJumpToMessage}
        refreshActiveGroup={refreshActiveGroup}
        loadConversations={loadConversations}
      />

      {/* Read Receipts Modal */}
      <ReadReceiptsModal
        message={readReceiptMessage}
        groupMembers={groupMembers}
        onClose={() => setReadReceiptMessage(null)}
      />
    </div>
  );
};

export default ChatPage;
