import React, { useEffect, useState, useRef, useCallback } from 'react';
import { useAuth, useChat } from '../contexts';
import { useLocation, useNavigate } from 'react-router-dom';
import { Menu, Settings, X, MessageSquare, Send, Loader, Image, Mic, Clock, Check, CheckCheck, Reply as ReplyIcon, Pencil, ImageIcon, Video, FileText, Music, Forward, Search as SearchIcon, Smile, Sticker as StickerIcon, Users, Radio, UserPlus, Link, Pin, Shield, Ban, Trash2, LogOut, Eye, UserMinus, ChevronDown } from 'lucide-react';
import { apiService } from '../services';
import { 
  Avatar, 
  DateSeparator, 
  MessageContextMenu, 
  ReactionsDisplay, 
  MediaPicker, 
  VoiceRecorder, 
  ImageViewer,
  MediaMessageBubble,
  ConversationListSkeleton,
  MessageListSkeleton,
  ErrorToast,
  MessageSearch,
  SwipeableMessage,
  SwipeableConversation,
  GifPicker,
  StickerPicker
} from '../components';
import { groupMessagesByDate, formatMessageTime } from '../utils';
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
    loadMoreMessages,
    editMessage,
    deleteMessage,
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
    if (state?.conversationId) {
      setCurrentConversation(state.conversationId);
      window.history.replaceState({}, document.title);
    }
  }, [location.state, setCurrentConversation]);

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
      <div className={`
        w-full border-r-4 border-black bg-white flex flex-col
        fixed inset-y-0 left-0 z-50
        transition-all duration-300 ease-in-out
        ${isMobileSidebarOpen ? 'translate-x-0' : '-translate-x-full'}
        ${isSidebarCollapsed 
          ? 'sm:-translate-x-full sm:w-0 sm:border-0 sm:opacity-0 sm:pointer-events-none' 
          : 'sm:translate-x-0 sm:w-80 lg:sm:w-96 sm:opacity-100 sm:relative sm:z-auto'}
      `}>
        <div className="p-3 sm:p-4 flex flex-col h-full">
          {/* Header */}
          <div className="mb-3 sm:mb-4">
            <div className="flex items-center justify-between mb-3 sm:mb-4">
              <h2 className="text-xl sm:text-2xl lg:text-3xl font-black flex items-center gap-2 sm:gap-3">
                <MessageSquare size={24} strokeWidth={3} className="sm:w-8 sm:h-8" />
                Chats
              </h2>
              <div className="flex gap-1.5 sm:gap-2">
                <button
                  onClick={() => navigate('/settings')}
                  className="brutal-btn-white p-1.5 sm:p-2"
                  title="Settings"
                >
                  <Settings size={18} strokeWidth={2.5} className="sm:w-5 sm:h-5" />
                </button>
                <button
                  onClick={handleLogout}
                  className="brutal-btn-danger text-xs sm:text-sm px-2 sm:px-3 py-1.5 sm:py-2"
                >
                  Logout
                </button>
                {/* Close sidebar button - Works for both mobile overlay and desktop sidebar */}
                <button
                  onClick={() => {
                    setIsMobileSidebarOpen(false);
                    setIsSidebarCollapsed(true);
                  }}
                  className="brutal-btn-white p-1.5 sm:p-2"
                  title="Close"
                >
                  <X size={18} strokeWidth={2.5} />
                </button>
              </div>
            </div>

          {/* User Info */}
          <div 
            onClick={() => navigate('/profile')}
            className="brutal-card-secondary p-2.5 sm:p-3 mb-3 sm:mb-4 cursor-pointer hover:shadow-brutal-hover transition-all"
            title="View Profile"
          >
            <div className="flex items-center gap-2 sm:gap-3">
              <Avatar user={user} size="md" />
              <div className="flex-1 min-w-0">
                <p className="font-bold text-base sm:text-lg truncate">{user?.displayName}</p>
                <p className="text-sm text-gray-600 font-medium">{user?.phoneNumber}</p>
              </div>
            </div>
          </div>

          {/* Search Button */}
          <button
            onClick={() => setShowSearch(!showSearch)}
            className="brutal-btn-primary w-full mb-3 sm:mb-4 text-sm sm:text-base py-2.5 sm:py-3"
          >
            {showSearch ? '← Back to Chats' : '+ New Chat'}
          </button>
          {!showSearch && (
            <div className="grid grid-cols-2 gap-2 mb-3 sm:mb-4">
              <button onClick={() => setShowCreateGroup(true)} className="brutal-btn-white text-xs sm:text-sm py-2 flex items-center justify-center gap-2">
                <Users size={16} /> Group
              </button>
              <button onClick={() => setShowCreateChannel(true)} className="brutal-btn-white text-xs sm:text-sm py-2 flex items-center justify-center gap-2">
                <Radio size={16} /> Channel
              </button>
              <button onClick={handleExploreChannels} className="brutal-btn-white col-span-2 text-xs sm:text-sm py-2">
                Explore channels
              </button>
            </div>
          )}

          {/* Search */}
          {showSearch && (
            <div className="mb-3 sm:mb-4">
              <input
                type="text"
                value={searchQuery}
                onChange={(e) => handleSearch(e.target.value)}
                placeholder="Search users..."
                className="brutal-input w-full text-sm sm:text-base"
              />
            </div>
          )}
          </div>

        {/* Conversations or Search Results */}
        <div className="flex-1 overflow-y-auto">
          {showSearch ? (
            <div>
              {searchResults.length > 0 ? (
                searchResults.map((result) => (
                  <div
                    key={result.id}
                    onClick={() => handleStartConversation(result)}
                    className="conversation-item"
                  >
                    <div className="flex items-center gap-2.5 sm:gap-3">
                      <Avatar user={result} size="md" />
                      <div className="flex-1 min-w-0">
                        <p className="font-bold text-base sm:text-lg truncate">{result.displayName}</p>
                        <p className="text-xs sm:text-sm text-gray-600 font-medium truncate">{result.phoneNumber}</p>
                      </div>
                    </div>
                  </div>
                ))
              ) : searchQuery.length >= 2 ? (
                <p className="text-center text-gray-500 font-bold">No users found</p>
              ) : (
                <p className="text-center text-gray-500 font-bold">Type to search...</p>
              )}
            </div>
          ) : loadingConversations ? (
            <ConversationListSkeleton />
          ) : conversations.length > 0 ? (
            conversations.map((conv) => (
              <SwipeableConversation
                key={conv.id}
                conversationId={conv.id}
                onSwipeLeft={() => {
                  if (window.confirm(`Delete conversation with ${conversationUser(conv)?.displayName}?`)) {
                    // TODO: Implement delete conversation API
                    console.log('Delete conversation:', conv.id);
                  }
                }}
              >
                <div
                  onClick={() => {
                    setCurrentConversation(conv.id);
                    setIsMobileSidebarOpen(false);
                  }}
                  className={`conversation-item ${conv.id === currentConversationId ? 'active' : ''}`}
                >
                  <div className="flex items-center gap-2.5 sm:gap-3">
                    <Avatar user={conversationUser(conv)} size="md" fallbackColor={conv.type === 'Channel' ? '#BFDBFE' : conv.type === 'Group' ? '#BBF7D0' : '#FCA5A5'} />
                  <div className="flex-1 min-w-0">
                    <div className="flex items-center justify-between mb-0.5 sm:mb-1">
                      <p className="font-bold text-base sm:text-lg truncate">{conversationUser(conv)?.displayName}</p>
                      {conv.unreadCount > 0 && (
                        <span className="brutal-badge-danger text-xs px-1.5 sm:px-2">
                          {conv.unreadCount}
                        </span>
                      )}
                    </div>
                    {conv.lastMessage && (
                      <p className="text-xs sm:text-sm text-gray-600 font-medium truncate">
                        {conv.lastMessage.senderId === user?.id ? 'You: ' : ''}
                        {conv.lastMessage.isDeletedForEveryone
                          ? <span className="italic">Tin nhắn đã thu hồi</span>
                          : conv.lastMessage.content
                            ? conv.lastMessage.content
                            : conv.lastMessage.type === 'image' ? '[Hình ảnh]'
                            : conv.lastMessage.type === 'video' ? '[Video]'
                            : conv.lastMessage.type === 'voice' ? '[Tin nhắn thoại]'
                            : conv.lastMessage.type === 'sticker' ? '[Sticker]'
                            : conv.lastMessage.type === 'gif' ? '[GIF]'
                            : conv.lastMessage.type === 'file' ? `[Tệp] ${conv.lastMessage.metadata?.fileName || ''}`
                            : ''}
                      </p>
                    )}
                  </div>
                </div>
                </div>
              </SwipeableConversation>
            ))
          ) : (
            <div className="text-center py-8">
              <div className="flex justify-center mb-2">
                <MessageSquare size={48} strokeWidth={2.5} className="text-gray-400" />
              </div>
              <p className="font-bold text-gray-600">No conversations yet</p>
              <p className="text-sm text-gray-500 font-medium">Start a new chat!</p>
            </div>
          )}
        </div>
        </div>
      </div>

      {/* Main Chat Area */}
      <div className="flex-1 flex flex-col w-full h-screen relative">
        {currentConversationId && currentConversation ? (
          <>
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
                    <p className="font-bold text-base sm:text-xl truncate">{conversationUser(currentConversation)?.displayName}</p>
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
            {(currentConversation.type === 'Group' || currentConversation.type === 'Channel') && pinnedMessages.length > 0 && (
              <div className="border-b-2 border-black bg-yellow-50 px-3 sm:px-4 py-2 flex items-start gap-2 cursor-pointer hover:bg-yellow-100 transition-colors"
                onClick={() => {
                  const latest = pinnedMessages[0];
                  if (latest) handleJumpToMessage(latest.messageId);
                }}
                title="Click to jump to pinned message"
              >
                <Pin size={16} className="text-yellow-700 flex-shrink-0 mt-0.5" />
                <div className="flex-1 min-w-0">
                  <p className="text-xs font-black text-yellow-800">
                    {pinnedMessages.length === 1 ? 'Tin nhắn đã ghim' : `${pinnedMessages.length} tin nhắn đã ghim`}
                  </p>
                  {(() => {
                    const latest = pinnedMessages[0];
                    if (!latest) return null;
                    const pinned = messages.find(m => m.id === latest.messageId);
                    return (
                      <p className="text-xs font-medium text-gray-700 truncate">
                        {pinned?.content
                          || (pinned?.type === 'image' ? 'Photo'
                            : pinned?.type === 'video' ? 'Video'
                            : pinned?.type === 'voice' ? 'Voice message'
                            : pinned?.type === 'file' ? (pinned.metadata?.fileName || 'File')
                            : 'Pinned message')}
                      </p>
                    );
                  })()}
                </div>
              </div>
            )}

            {/* Messages - Scrollable area */}
            <div 
              ref={messagesContainerRef}
              onScroll={handleScroll}
              style={{ overflowAnchor: 'auto' }}
              className="flex-1 overflow-y-auto p-3 sm:p-6 space-y-4"
            >
              {loadingMoreMessages && (
                <div className="text-center">
                  <div className="brutal-badge-warning inline-block">Loading more...</div>
                </div>
              )}
              
              {loadingMessages ? (
                <MessageListSkeleton />
              ) : messages.length > 0 ? (
                <>
                  {groupMessagesByDate(messages).map((group, groupIndex) => (
                    <React.Fragment key={`group-${groupIndex}`}>
                      <DateSeparator date={group.date} />
                      {group.messages.map((message: Message, msgIndex: number) => {
                        const isOwn = message.senderId === user?.id;
                        const isDeletedForMe = message.deletedForUsers?.includes(user?.id || '');
                        const isDeletedForAll = message.isDeletedForEveryone;

                        // Album grouping: collapse consecutive same-album image messages
                        const albumId = message.metadata?.albumId;
                        let albumImages: Message[] | undefined;
                        if (albumId && message.type === 'image') {
                          const prev = group.messages[msgIndex - 1];
                          if (prev?.metadata?.albumId === albumId && prev.senderId === message.senderId) {
                            return null;
                          }
                          const collected: Message[] = [message];
                          for (let k = msgIndex + 1; k < group.messages.length; k++) {
                            const next = group.messages[k];
                            if (next.metadata?.albumId === albumId && next.senderId === message.senderId && next.type === 'image') {
                              collected.push(next);
                            } else {
                              break;
                            }
                          }
                          if (collected.length > 1) albumImages = collected;
                        }

                        if (isDeletedForMe || isDeletedForAll) {
                          return (
                            <div key={message.id} id={`message-${message.id}`} className={`flex ${isOwn ? 'justify-end' : 'justify-start'}`}>
                              <div className="message-bubble-deleted max-w-md italic text-gray-500 flex items-center gap-2 px-3 py-2 rounded-2xl border-2 border-dashed border-gray-300 bg-gray-50">
                                <Trash2 size={14} />
                                <span>{isDeletedForAll ? 'Tin nhắn đã bị thu hồi' : 'Bạn đã xóa tin nhắn này'}</span>
                              </div>
                            </div>
                          );
                        }

                        if (message.isSystemMessage) {
                          return (
                            <div key={message.id} id={`message-${message.id}`} className="flex justify-center my-3">
                              <div className="rounded-full border-2 border-black bg-gray-100 px-4 py-1 text-xs font-black text-gray-700 shadow-brutal-sm">
                                {message.content}
                              </div>
                            </div>
                          );
                        }

                        return (
                          <SwipeableMessage
                            key={message.id}
                            onSwipeRight={() => {
                              replyToMessage(message);
                              setToastMessage('Swipe to reply');
                              setTimeout(() => setToastMessage(null), 1500);
                            }}
                            onSwipeLeft={() => {
                              if (isOwn) {
                                if (window.confirm('Delete this message?')) {
                                  deleteMessage(message.id, false);
                                }
                              }
                            }}
                            enableRightSwipe={true}
                            enableLeftSwipe={isOwn}
                            isOwn={isOwn}
                          >
                          <div
                            id={`message-${message.id}`}
                            className={`flex ${isOwn ? 'justify-end' : 'justify-start'} group ${searchHighlightedMessages.has(message.id) ? 'search-highlight' : ''}`}
                            onContextMenu={(e) => handleContextMenu(e, message)}
                            onClick={() => handleDoubleTap(message.id)}
                          >
                            {!isOwn && (
                              <Avatar user={currentConversation.type === 'Group' || currentConversation.type === 'Channel' ? getMessageSender(message) : currentConversation.otherUser} size="sm" className="mr-2 mt-1" />
                            )}
                            <div className="relative">
                              <div
                                className={`${
                                  isOwn
                                    ? 'message-bubble-sent max-w-md'
                                    : 'message-bubble-received max-w-md'
                                } cursor-pointer select-none`}
                              >
                                {/* Forward indicator */}
                                {!isOwn && (currentConversation.type === 'Group' || currentConversation.type === 'Channel') && (
                                  <p className="text-xs font-black mb-1 text-blue-700">
                                    {getMessageSender(message)?.displayName || 'Member'}
                                  </p>
                                )}

                                {message.isForwarded && (
                                  <div className="flex items-center gap-1 mb-1 text-xs opacity-60 italic">
                                    <Forward size={12} />
                                    <span>Forwarded</span>
                                  </div>
                                )}
                                
                                {/* Reply indicator - inside bubble */}
                                {message.replyToMessageId && message.replyToMessage && (
                                  <button
                                    type="button"
                                    onClick={(e) => {
                                      e.stopPropagation();
                                      if (message.replyToMessageId) {
                                        handleJumpToMessage(message.replyToMessageId);
                                      }
                                    }}
                                    className={`block w-full text-left mb-2 pb-2 border-l-3 pl-2 hover:opacity-90 transition-opacity ${
                                    isOwn 
                                      ? 'border-white/40' 
                                      : 'border-gray-400'
                                  }`}>
                                    <div className="flex items-start gap-1.5 opacity-75">
                                      <ReplyIcon size={14} className="mt-0.5 flex-shrink-0" />
                                      <div className="flex-1 min-w-0">
                                        <p className="font-bold text-xs">
                                          {message.replyToMessage.senderId === user?.id
                                            ? 'You'
                                            : (currentConversation.type === 'Group' || currentConversation.type === 'Channel'
                                                ? (groupMembers.find(m => m.userId === message.replyToMessage?.senderId)?.displayName
                                                    || message.replyToMessage.senderDisplayName
                                                    || 'Member')
                                                : currentConversation.otherUser?.displayName)}
                                        </p>
                                        <div className="flex items-center gap-1 mt-0.5">
                                          {message.replyToMessage.type === 'image' && (
                                            <>
                                              <ImageIcon size={12} className="flex-shrink-0" />
                                              <p className="truncate text-xs opacity-90">Photo</p>
                                            </>
                                          )}
                                          {message.replyToMessage.type === 'video' && (
                                            <>
                                              <Video size={12} className="flex-shrink-0" />
                                              <p className="truncate text-xs opacity-90">Video</p>
                                            </>
                                          )}
                                          {message.replyToMessage.type === 'voice' && (
                                            <>
                                              <Music size={12} className="flex-shrink-0" />
                                              <p className="truncate text-xs opacity-90">Voice message</p>
                                            </>
                                          )}
                                          {message.replyToMessage.type === 'file' && (
                                            <>
                                              <FileText size={12} className="flex-shrink-0" />
                                              <p className="truncate text-xs opacity-90">
                                                {message.replyToMessage.metadata?.fileName || 'File'}
                                              </p>
                                            </>
                                          )}
                                          {message.replyToMessage.type === 'text' && (
                                            <p className="truncate text-xs opacity-90">
                                              {message.replyToMessage.content || 'Message'}
                                            </p>
                                          )}
                                        </div>
                                      </div>
                                    </div>
                                  </button>
                                )}
                                
                                {/* Media content */}
                                {message.type !== 'text' && message.mediaUrl && (
                                  <div className="mb-2">
                                    <MediaMessageBubble 
                                      message={message} 
                                      isOwn={isOwn}
                                      albumImages={albumImages}
                                      onImageClick={(msg) => setViewingImage(msg)}
                                    />
                                  </div>
                                )}
                                
                                {/* Text content */}
                                {message.content && !message.isSystemMessage && (
                                  <p className="break-words">
                                    {renderMessageText(message)}
                                  </p>
                                )}
                                
                                <div className="flex items-center justify-between gap-2 mt-1">
                                  <p className="text-xs opacity-70 font-bold">
                                    {formatMessageTime(message.createdAt)}
                                    {message.isEdited && <span className="ml-1">(edited)</span>}
                                  </p>
                                  {isOwn && currentConversation.type === 'OneToOne' && (
                                    <span className="text-xs font-bold flex items-center" title={
                                      message.status === 'pending' ? 'Pending' :
                                      message.status === 'sending' ? 'Đang gửi' :
                                      message.status === 'sent' ? 'Đã gửi' :
                                      message.status === 'delivered' ? 'Đã nhận' :
                                      message.status === 'read' ? 'Đã xem' : ''
                                    }>
                                      {message.status === 'pending' && <Clock size={12} className="text-orange-500" />}
                                      {message.status === 'sending' && <Clock size={12} className="text-gray-400" />}
                                      {message.status === 'sent' && <Check size={12} className="text-gray-400" />}
                                      {message.status === 'delivered' && <CheckCheck size={12} className="text-gray-600" />}
                                      {message.status === 'read' && <CheckCheck size={12} className="text-blue-500" />}
                                    </span>
                                  )}
                                  {isOwn && currentConversation.type === 'Channel' && typeof message.viewCount === 'number' && (
                                    <span className="text-xs font-bold text-gray-600">{message.viewCount} views</span>
                                  )}
                                  {(currentConversation.type === 'Group' || currentConversation.type === 'Channel') && (isOwn || currentConversation.currentUserRole === 'Owner' || currentConversation.currentUserRole === 'Admin') && (
                                    <button
                                      type="button"
                                      onClick={(event) => {
                                        event.stopPropagation();
                                        openReadReceipts(message);
                                      }}
                                      className="text-xs font-black text-gray-600 hover:text-black flex items-center gap-1"
                                    >
                                      <Eye size={12} /> {message.viewedBy?.length || 0}
                                    </button>
                                  )}
                                </div>
                              </div>
                              
                              {/* Reactions */}
                              {message.reactions && message.reactions.length > 0 && (
                                <ReactionsDisplay
                                  reactions={message.reactions}
                                  currentUserId={user?.id || ''}
                                  onReactionClick={(emoji) => handleReaction(message.id, emoji)}
                                  isOwn={isOwn}
                                />
                              )}
                            </div>
                          </div>
                          </SwipeableMessage>
                        );
                      })}
                    </React.Fragment>
                  ))}
                </>
              ) : (
                <div className="text-center py-12">
                  <div className="flex justify-center mb-2">
                    <MessageSquare size={64} strokeWidth={2.5} className="text-gray-400" />
                  </div>
                  <p className="font-bold text-xl text-gray-700">Start the conversation!</p>
                  <p className="text-sm text-gray-500 font-medium">Send your first message</p>
                </div>
              )}

              {/* Typing Indicator */}
              {typingUsersInCurrentConv.length > 0 && (
                <div className="flex justify-start">
                  <div className="brutal-badge-warning flex items-center gap-2">
                    <Loader size={16} strokeWidth={2.5} className="animate-spin" />
                    {(() => {
                      if (currentConversation?.type === 'OneToOne') return 'typing...';
                      const names = typingUsersInCurrentConv
                        .map(uid => groupMembers.find(m => m.userId === uid)?.displayName)
                        .filter((n): n is string => Boolean(n));
                      if (names.length === 0) return 'typing...';
                      if (names.length === 1) return `${names[0]} is typing...`;
                      if (names.length === 2) return `${names[0]} and ${names[1]} are typing...`;
                      return `${names[0]}, ${names[1]} and ${names.length - 2} more are typing...`;
                    })()}
                  </div>
                </div>
              )}

              <div ref={messagesEndRef} />
            </div>

            {/* Scroll-to-bottom pill */}
            {(!isAtBottom || pendingNewCount > 0) && (
              <button
                type="button"
                onClick={scrollToBottom}
                className="absolute bottom-28 right-6 z-20 flex items-center gap-2 bg-black text-white border-2 border-black rounded-full px-4 py-2 shadow-[4px_4px_0_0_#000] hover:translate-y-[1px] hover:shadow-[3px_3px_0_0_#000] font-bold"
                aria-label="Scroll to latest messages"
              >
                <ChevronDown size={18} strokeWidth={3} />
                {pendingNewCount > 0 && (
                  <span className="bg-yellow-300 text-black rounded-full px-2 py-0.5 text-xs font-black">
                    {pendingNewCount} new
                  </span>
                )}
              </button>
            )}

            {/* Message Input - Sticky at bottom */}
            <div className="border-t-4 border-black bg-white p-3 sm:p-4 flex-shrink-0">
              {/* Reply Preview */}
              {!canSendInCurrentConversation && (
                <div className="brutal-badge-warning w-full text-center mb-2">
                  Only channel admins can publish posts.
                </div>
              )}

              {replyingTo && (
                <div className="flex items-center gap-2 mb-2 p-2 bg-blue-50 border-l-4 border-blue-500 rounded-r-lg">
                  <span className="text-sm text-gray-600 flex-1 truncate flex items-center gap-1">
                    <ReplyIcon size={14} /> Replying to: {replyingTo.content || 'Media message'}
                  </span>
                  <button onClick={cancelReply} className="text-gray-400 hover:text-gray-600">
                    <X size={16} />
                  </button>
                </div>
              )}
              
              {/* Edit Mode Indicator */}
              {editingMessage && (
                <div className="flex items-center gap-2 mb-2 p-2 bg-yellow-50 border-l-4 border-yellow-500 rounded-r-lg">
                  <span className="text-sm text-gray-600 flex-1 flex items-center gap-1">
                    <Pencil size={14} /> Editing message
                  </span>
                  <button onClick={handleCancelEdit} className="text-gray-400 hover:text-gray-600">
                    <X size={16} />
                  </button>
                </div>
              )}
              
              {/* Voice Recorder */}
              {showVoiceRecorder ? (
                <VoiceRecorder
                  onRecordingComplete={handleVoiceRecorded}
                  onCancel={() => setShowVoiceRecorder(false)}
                />
              ) : (
                <form onSubmit={handleSendMessage} className="relative flex gap-2 items-end">
                  {/* Media Picker Button */}
                  <div className="relative">
                    <button
                      type="button"
                      onClick={() => setShowMediaPicker(!showMediaPicker)}
                      disabled={!canSendInCurrentConversation}
                      className="brutal-btn-white p-2 sm:p-3"
                      title="Attach media"
                    >
                      <Image size={18} strokeWidth={2.5} className="sm:w-5 sm:h-5" />
                    </button>
                    {showMediaPicker && (
                      <MediaPicker
                        onMediaSelected={handleMediaSelected}
                        onImageFilesSelected={(files) => {
                          if (currentConversationId) {
                            sendImageFiles(currentConversationId, files);
                          }
                          setShowMediaPicker(false);
                        }}
                        onClose={() => setShowMediaPicker(false)}
                      />
                    )}
                  </div>
                  
                  {/* More Options Dropdown - Mobile only */}
                  <div className="relative sm:hidden">
                    <button
                      type="button"
                      onClick={() => setShowMoreOptions(!showMoreOptions)}
                      disabled={!canSendInCurrentConversation}
                      className="brutal-btn-white p-2"
                      title="More options"
                    >
                      <div className="flex items-center gap-0.5">
                        <div className="w-1 h-1 rounded-full bg-black"></div>
                        <div className="w-1 h-1 rounded-full bg-black"></div>
                        <div className="w-1 h-1 rounded-full bg-black"></div>
                      </div>
                    </button>
                    {showMoreOptions && (
                      <>
                        <div 
                          className="fixed inset-0 z-40" 
                          onClick={() => setShowMoreOptions(false)}
                        />
                        <div className="absolute bottom-full left-0 mb-2 bg-white border-[3px] border-black rounded-xl shadow-lg z-50 min-w-[160px]">
                          <button
                            type="button"
                            onClick={() => {
                              setShowGifPicker(true);
                              setShowMoreOptions(false);
                            }}
                            className="w-full flex items-center gap-3 px-4 py-3 hover:bg-gray-100 transition-colors border-b-2 border-black"
                          >
                            <Smile size={20} strokeWidth={2.5} />
                            <span className="font-bold text-sm">Send GIF</span>
                          </button>
                          <button
                            type="button"
                            onClick={() => {
                              setShowStickerPicker(true);
                              setShowMoreOptions(false);
                            }}
                            className="w-full flex items-center gap-3 px-4 py-3 hover:bg-gray-100 transition-colors border-b-2 border-black"
                          >
                            <StickerIcon size={20} strokeWidth={2.5} />
                            <span className="font-bold text-sm">Sticker</span>
                          </button>
                          <button
                            type="button"
                            onClick={() => {
                              setShowVoiceRecorder(true);
                              setShowMoreOptions(false);
                            }}
                            className="w-full flex items-center gap-3 px-4 py-3 hover:bg-gray-100 transition-colors rounded-b-lg"
                          >
                            <Mic size={20} strokeWidth={2.5} />
                            <span className="font-bold text-sm">Voice</span>
                          </button>
                        </div>
                      </>
                    )}
                  </div>
                  
                  {/* Desktop buttons - Always visible on tablet and up */}
                  <button
                    type="button"
                    onClick={() => setShowGifPicker(true)}
                    disabled={!canSendInCurrentConversation}
                    className="brutal-btn-white p-3 hidden sm:flex"
                    title="Send GIF"
                  >
                    <Smile size={20} strokeWidth={2.5} />
                  </button>
                  
                  <button
                    type="button"
                    onClick={() => setShowStickerPicker(true)}
                    disabled={!canSendInCurrentConversation}
                    className="brutal-btn-white p-3 hidden sm:flex"
                    title="Send Sticker"
                  >
                    <StickerIcon size={20} strokeWidth={2.5} />
                  </button>
                  
                  <button
                    type="button"
                    onClick={() => setShowVoiceRecorder(true)}
                    disabled={!canSendInCurrentConversation}
                    className="brutal-btn-white p-3 hidden sm:flex"
                    title="Voice message"
                  >
                    <Mic size={20} strokeWidth={2.5} />
                  </button>
                  
                  <textarea
                    value={messageInput}
                    onChange={(e) => {
                      handleInputChange(e.target.value);
                    }}
                    onKeyDown={handleKeyDown}
                    disabled={!canSendInCurrentConversation}
                    placeholder={editingMessage ? "Edit..." : "Message..."}
                    className="brutal-input flex-1 resize-none min-h-[42px] max-h-[200px] py-2.5 sm:py-3 text-sm sm:text-base"
                    rows={1}
                    style={{
                      height: 'auto',
                      overflowY: messageInput.split('\n').length > 3 ? 'auto' : 'hidden'
                    }}
                    onInput={(e) => {
                      const target = e.target as HTMLTextAreaElement;
                      target.style.height = 'auto';
                      target.style.height = Math.min(target.scrollHeight, 200) + 'px';
                    }}
                  />
                  {showMentionSuggestions && (
                    <div className="absolute bottom-20 left-4 right-4 sm:left-72 sm:right-24 z-50 brutal-card bg-white max-h-60 overflow-y-auto">
                      <button type="button" onClick={() => insertMention('all')} className="w-full text-left p-2 font-black hover:bg-blue-50 border-b-2 border-black">
                        @all · mention everyone
                      </button>
                      {mentionSuggestions.map(member => (
                        <button key={member.userId} type="button" onClick={() => insertMention(member)} className="w-full text-left p-2 hover:bg-yellow-50 flex items-center gap-2">
                          <Avatar user={{ id: member.userId, displayName: member.displayName, avatarUrl: member.avatarUrl, phoneNumber: '', createdAt: member.joinedAt }} size="sm" />
                          <span className="font-bold">{member.displayName}</span>
                          <span className="text-xs font-bold text-gray-500">{member.role}</span>
                        </button>
                      ))}
                    </div>
                  )}
                  <button
                    type="submit"
                    disabled={!messageInput.trim() || !canSendInCurrentConversation}
                    className="brutal-btn-primary px-4 sm:px-8 flex items-center gap-1.5 sm:gap-2 h-[42px] sm:h-[48px] text-sm sm:text-base flex-shrink-0"
                  >
                    <span className="hidden sm:inline">{editingMessage ? 'Save' : 'Send'}</span>
                    <Send size={16} strokeWidth={2.5} className="sm:w-[18px] sm:h-[18px]" />
                  </button>
                </form>
              )}
            </div>
          </>
        ) : (
          <div className="flex-1 flex flex-col items-center justify-center p-4">
            {/* Menu button when no conversation selected - helps users find sidebar */}
            <button
              onClick={() => {
                if (window.innerWidth >= 640) {
                  // Desktop: open sidebar
                  setIsSidebarCollapsed(false);
                } else {
                  // Mobile: open overlay
                  setIsMobileSidebarOpen(true);
                }
              }}
              className="brutal-btn-primary px-6 py-3 mb-8 flex items-center gap-3"
              title="Open sidebar to view chats"
            >
              <Menu size={24} strokeWidth={2.5} />
              <span>Open Chats</span>
            </button>
            <div className="text-center">
              <div className="flex justify-center mb-4">
                <MessageSquare size={80} strokeWidth={2.5} className="text-gray-400" />
              </div>
              <h2 className="text-2xl sm:text-3xl font-black mb-2">Select a chat</h2>
              <p className="text-base sm:text-lg font-bold text-gray-600">Choose a conversation to start messaging</p>
            </div>
          </div>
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
      {toastMessage && (
        <div className="fixed top-20 left-1/2 transform -translate-x-1/2 z-[60] animate-fade-in">
          <div className="brutal-card bg-green-500 text-white px-6 py-3 shadow-brutal">
            <p className="font-bold">{toastMessage}</p>
          </div>
        </div>
      )}

      {/* Forward Message Modal */}
      {forwardingMessage && (
        <div className="fixed inset-0 z-50 bg-black/50 flex items-center justify-center p-4">
          <div className="brutal-card bg-white w-full max-w-md max-h-[80vh] overflow-hidden flex flex-col">
            <div className="p-4 border-b-4 border-black flex items-center justify-between">
              <h3 className="font-bold text-lg">Forward message</h3>
              <button
                onClick={() => {
                  setForwardingMessage(null);
                  setForwardTargets(new Set());
                  setForwardComment('');
                }}
                className="text-gray-500 hover:text-black"
              >
                <X size={24} />
              </button>
            </div>
            <div className="p-4 border-b-4 border-black space-y-3">
              <textarea
                value={forwardComment}
                onChange={(e) => setForwardComment(e.target.value)}
                placeholder="Add a comment (optional)..."
                className="brutal-input w-full resize-none min-h-[76px] text-sm"
                maxLength={1000}
              />
              <p className="text-xs font-bold text-gray-500">Select one or more conversations</p>
            </div>
            <div className="flex-1 overflow-y-auto p-4 space-y-2">
              {conversations.filter(c => c.id !== currentConversationId).map(conv => (
                <button
                  key={conv.id}
                  onClick={() => toggleForwardTarget(conv.id)}
                  className={`w-full flex items-center gap-3 p-3 rounded-xl border-2 border-black transition-colors ${
                    forwardTargets.has(conv.id) ? 'bg-yellow-200' : 'hover:bg-yellow-100'
                  }`}
                >
                  <span className={`w-5 h-5 border-2 border-black rounded flex items-center justify-center ${
                    forwardTargets.has(conv.id) ? 'bg-green-400' : 'bg-white'
                  }`}>
                    {forwardTargets.has(conv.id) ? '✓' : ''}
                  </span>
                  <Avatar user={conv.otherUser} size="md" />
                  <span className="font-bold">{conv.otherUser?.displayName}</span>
                </button>
              ))}
            </div>
            <div className="p-4 border-t-4 border-black flex items-center justify-between gap-3">
              <span className="text-sm font-bold text-gray-600">
                {forwardTargets.size} selected
              </span>
              <button
                onClick={handleSubmitForward}
                disabled={forwardTargets.size === 0}
                className="brutal-btn-primary px-5 py-2 disabled:opacity-50"
              >
                Forward
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Create Group Modal */}
      {showCreateGroup && (
        <div className="fixed inset-0 z-50 bg-black/50 flex items-center justify-center p-4">
          <div className="brutal-card bg-white w-full max-w-lg max-h-[90vh] overflow-y-auto">
            <div className="flex items-center justify-between mb-4">
              <h3 className="font-black text-xl flex items-center gap-2"><Users size={22} /> Create group</h3>
              <button onClick={() => setShowCreateGroup(false)}><X size={24} /></button>
            </div>
            <div className="space-y-3">
              <input value={groupName} onChange={(e) => setGroupName(e.target.value)} placeholder="Group name" className="brutal-input w-full" maxLength={120} />
              <textarea value={groupDescription} onChange={(e) => setGroupDescription(e.target.value)} placeholder="Description (optional)" className="brutal-input w-full resize-none" rows={3} maxLength={1000} />
              <div>
                <p className="font-bold mb-2">Initial members</p>
                <input value={memberSearchQuery} onChange={(e) => handleMemberSearch(e.target.value)} placeholder="Search users to add..." className="brutal-input w-full" />
                <div className="mt-2 flex flex-wrap gap-2">
                  {selectedGroupMembers.map(member => (
                    <button key={member.id} onClick={() => setSelectedGroupMembers(prev => prev.filter(item => item.id !== member.id))} className="brutal-badge-warning">
                      {member.displayName} ×
                    </button>
                  ))}
                </div>
                <div className="mt-2 space-y-2 max-h-48 overflow-y-auto">
                  {memberSearchResults.map(result => (
                    <button
                      key={result.id}
                      onClick={() => {
                        setSelectedGroupMembers(prev => [...prev, result]);
                        setMemberSearchResults(prev => prev.filter(item => item.id !== result.id));
                      }}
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
              <button onClick={handleCreateGroup} disabled={!groupName.trim()} className="brutal-btn-primary w-full disabled:opacity-50">
                Create group
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Create Channel Modal */}
      {showCreateChannel && (
        <div className="fixed inset-0 z-50 bg-black/50 flex items-center justify-center p-4">
          <div className="brutal-card bg-white w-full max-w-lg">
            <div className="flex items-center justify-between mb-4">
              <h3 className="font-black text-xl flex items-center gap-2"><Radio size={22} /> Create channel</h3>
              <button onClick={() => setShowCreateChannel(false)}><X size={24} /></button>
            </div>
            <div className="space-y-3">
              <input value={channelName} onChange={(e) => setChannelName(e.target.value)} placeholder="Channel name" className="brutal-input w-full" maxLength={120} />
              <textarea value={channelDescription} onChange={(e) => setChannelDescription(e.target.value)} placeholder="Description (optional)" className="brutal-input w-full resize-none" rows={3} maxLength={1000} />
              <input value={channelCategory} onChange={(e) => setChannelCategory(e.target.value)} placeholder="Category (optional)" className="brutal-input w-full" maxLength={80} />
              <label className="flex items-center gap-2 font-bold">
                <input type="checkbox" checked={channelIsPublic} onChange={(e) => setChannelIsPublic(e.target.checked)} />
                Public discoverable channel
              </label>
              <button onClick={handleCreateChannel} disabled={!channelName.trim()} className="brutal-btn-primary w-full disabled:opacity-50">
                Create channel
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Explore Channels Modal */}
      {showExploreChannels && (
        <div className="fixed inset-0 z-50 bg-black/50 flex items-center justify-center p-4">
          <div className="brutal-card bg-white w-full max-w-lg max-h-[90vh] overflow-hidden flex flex-col">
            <div className="flex items-center justify-between mb-4">
              <h3 className="font-black text-xl flex items-center gap-2"><Radio size={22} /> Explore channels</h3>
              <button onClick={() => setShowExploreChannels(false)}><X size={24} /></button>
            </div>
            <div className="flex gap-2 mb-3">
              <input value={channelExploreQuery} onChange={(event) => setChannelExploreQuery(event.target.value)} placeholder="Search public channels..." className="brutal-input flex-1" />
              <button onClick={handleExploreChannels} className="brutal-btn-primary px-4">Search</button>
            </div>
            <div className="space-y-2 overflow-y-auto">
              {channels.length === 0 ? (
                <p className="font-bold text-gray-500 text-center py-8">No public channels found</p>
              ) : channels.map(channel => (
                <div key={channel.id} className="border-2 border-black rounded-xl p-3 flex items-center justify-between gap-3">
                  <div className="min-w-0">
                    <p className="font-black truncate">{channel.name}</p>
                    <p className="text-xs font-bold text-gray-600 truncate">{channel.subscriberCount} subscribers · {channel.category || 'General'}</p>
                    {channel.description && <p className="text-xs text-gray-500 truncate">{channel.description}</p>}
                  </div>
                  <button
                    onClick={() => handleSubscribeChannel(channel)}
                    disabled={channel.isSubscribed}
                    className="brutal-btn-primary text-xs px-3 py-2 disabled:opacity-50"
                  >
                    {channel.isSubscribed ? 'Subscribed' : 'Subscribe'}
                  </button>
                </div>
              ))}
            </div>
          </div>
        </div>
      )}

      {/* Group / Channel Management Modal */}
      {showGroupInfo && activeGroup && (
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
                    <div key={member.userId} className="border-2 border-black rounded-xl p-3 bg-white">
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
      )}

      {/* Read Receipts Modal */}
      {readReceiptMessage && (
        <div className="fixed inset-0 z-50 bg-black/50 flex items-center justify-center p-4">
          <div className="brutal-card bg-white w-full max-w-md max-h-[80vh] overflow-y-auto">
            <div className="flex items-center justify-between mb-4 border-b-4 border-black pb-3">
              <h3 className="font-black flex items-center gap-2"><Eye size={20} /> Read receipts</h3>
              <button onClick={() => setReadReceiptMessage(null)}><X size={24} /></button>
            </div>
            <div className="space-y-3">
              <div>
                <p className="font-black mb-2">Seen by</p>
                {(readReceiptMessage.viewedBy || []).length === 0 ? <p className="font-bold text-gray-500">No viewers yet</p> : (readReceiptMessage.viewedBy || []).map(viewerId => {
                  const member = groupMembers.find(item => item.userId === viewerId);
                  return <p key={viewerId} className="font-bold border-2 border-black rounded-lg p-2 mb-1">{member?.displayName || viewerId}</p>;
                })}
              </div>
              {groupMembers.length > 0 && (
                <div>
                  <p className="font-black mb-2">Not seen yet</p>
                  {groupMembers.filter(member => member.userId !== readReceiptMessage.senderId && !(readReceiptMessage.viewedBy || []).includes(member.userId)).map(member => (
                    <p key={member.userId} className="font-bold text-gray-600 border-2 border-gray-300 rounded-lg p-2 mb-1">{member.displayName}</p>
                  ))}
                </div>
              )}
            </div>
          </div>
        </div>
      )}
    </div>
  );
};

export default ChatPage;
