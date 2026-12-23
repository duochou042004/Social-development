import axios, { type AxiosInstance, type AxiosError } from 'axios';
import { API_BASE_URL } from '../config';
import { authTokenStore, tokenUserId } from './authToken';
import type {
  AuthResponse,
  LoginRequest,
  RegisterRequest,
  SendOtpRequest,
  User,
  CurrentUser,
  UpdateProfileRequest,
  Conversation,
  ConversationListItem,
  CreateConversationRequest,
  Message,
  MediaUploadResult,
  Sticker,
  StickerPack,
  Group,
  GroupMember,
  GroupSettings,
  GroupInviteLink,
  PinnedMessage,
  CreateGroupRequest,
  Channel,
  CreateChannelRequest,
} from '../types';

interface GiphyGif {
  id: string;
  title: string;
  images: {
    fixed_height: {
      url: string;
      width: string;
      height: string;
    };
    downsized: {
      url: string;
      width: string;
      height: string;
    };
  };
}

interface GiphyResponse {
  data: GiphyGif[];
}

interface ApiMessageResponse {
  message: string;
}

export interface InvitePreview {
  groupId: string;
  name: string;
  description?: string;
  avatarUrl?: string;
  type: string;
  memberCount: number;
  canJoin: boolean;
  error?: string;
}

export interface WebPushConfiguration {
  isConfigured: boolean;
  publicKey: string | null;
}

export interface WebPushSubscriptionInput {
  endpoint: string;
  p256dh: string;
  auth: string;
  deviceName?: string;
}

// True for the authentication endpoints (login/register/refresh-token/logout/
// send-otp). A 401 from these is a definitive auth failure rather than an expired
// access token, so it must not trigger the silent refresh flow — and excluding
// /auth/refresh-token stops the interceptor from recursing into itself.
function isAuthEndpoint(url?: string): boolean {
  return !!url && url.startsWith('/auth/');
}

// The other tabs wait for the session lock, so a request that holds it must end.
const SESSION_TIMEOUT_MS = 30_000;

class ApiService {
  private api: AxiosInstance;
  private refreshPromise: Promise<AuthResponse> | null = null;
  // Never reset: the page is being left for the sign-in page.
  private sessionEnded = false;

  constructor() {
    this.api = axios.create({
      baseURL: API_BASE_URL,
      // Send the HttpOnly refresh-token cookie with auth requests.
      withCredentials: true,
      headers: {
        'Content-Type': 'application/json',
      },
    });

    // Add request interceptor to include auth token
    this.api.interceptors.request.use(
      (config) => {
        const token = authTokenStore.get();
        if (token) {
          config.headers.Authorization = `Bearer ${token}`;
        }
        return config;
      },
      (error) => Promise.reject(error)
    );

    // Add response interceptor for error handling
    this.api.interceptors.response.use(
      (response) => response,
      async (error: AxiosError) => {
        const original = error.config as (typeof error.config & { _retry?: boolean }) | undefined;
        // Attempt a single silent refresh on 401. The refresh token lives in an
        // HttpOnly cookie sent automatically, so nothing is read from JS storage.
        //
        // Auth endpoints are excluded: a 401 from /auth/login or /auth/register is
        // a rejected credential, not an expired session, so it must surface to the
        // caller (e.g. the login form) instead of triggering a refresh. Crucially,
        // excluding /auth/refresh-token prevents the interceptor from recursing
        // into itself when the refresh call itself returns 401.
        if (
          error.response?.status === 401 &&
          original &&
          !original._retry &&
          !isAuthEndpoint(original.url)
        ) {
          original._retry = true;
          try {
            // Coalesce simultaneous 401s into one refresh-token rotation. Without
            // this, parallel requests can race and invalidate each other's cookie.
            const response = await this.refreshSession();
            authTokenStore.set(response.accessToken);
            original.headers.Authorization = `Bearer ${response.accessToken}`;
            return this.api.request(original);
          } catch {
            // Refresh failed, log the user out.
            this.endSession();
          }
        }
        return Promise.reject(error);
      }
    );
  }

  // Auth endpoints
  async sendOtp(data: SendOtpRequest): Promise<{ message: string }> {
    const response = await this.api.post('/auth/send-otp', data);
    return response.data;
  }

  async register(data: RegisterRequest): Promise<AuthResponse> {
    return this.withSessionLock(async () => (await this.api.post('/auth/register', data, { timeout: SESSION_TIMEOUT_MS })).data);
  }

  async login(data: LoginRequest): Promise<AuthResponse> {
    return this.withSessionLock(async () => (await this.api.post('/auth/login', data, { timeout: SESSION_TIMEOUT_MS })).data);
  }

  async refreshToken(): Promise<AuthResponse> {
    // Refresh token is sent as an HttpOnly cookie; no body needed.
    const response = await this.api.post<AuthResponse>('/auth/refresh-token', undefined, { timeout: SESSION_TIMEOUT_MS });
    // Tabs share the cookie: another tab can have signed in somebody else, and this page must not
    // go on as that user. Leave here, because the hub refreshes without the interceptor above.
    const userId = tokenUserId(authTokenStore.get() ?? '');
    if (userId && userId !== response.data.user.id) {
      this.endSession();
      throw new Error('The session belongs to another user');
    }
    return response.data;
  }

  private endSession(): void {
    this.sessionEnded = true;
    authTokenStore.clear();
    window.location.href = '/login';
  }

  // Tabs share the cookie, so the requests that replace it run one after another. Without Web Locks
  // (plain HTTP on another host than localhost) the server refuses the second of two simultaneous refreshes.
  private async withSessionLock(request: () => Promise<AuthResponse>): Promise<AuthResponse> {
    return navigator.locks ? await navigator.locks.request('refresh-session', request) : await request();
  }

  async refreshSession(): Promise<AuthResponse> {
    // The cookie can belong to another user by now: do not rotate it or go on with it.
    if (this.sessionEnded) throw new Error('The session has ended');

    if (!this.refreshPromise) {
      this.refreshPromise = this.withSessionLock(() => this.refreshToken()).finally(() => {
        this.refreshPromise = null;
      });
    }

    return this.refreshPromise;
  }

  setAccessToken(token: string): void {
    authTokenStore.set(token);
  }

  clearAccessToken(): void {
    authTokenStore.clear();
  }

  async logout(): Promise<void> {
    await this.api.post('/auth/logout');
  }

  // User endpoints
  async getCurrentUser(): Promise<CurrentUser> {
    const response = await this.api.get('/users/me');
    return response.data;
  }

  async updateProfile(data: UpdateProfileRequest): Promise<CurrentUser> {
    const response = await this.api.put('/users/me', data);
    return response.data;
  }

  async updatePrivacy(data: { showReadReceipts?: boolean; showLastSeen?: boolean }): Promise<CurrentUser> {
    const response = await this.api.put('/users/me/privacy', data);
    return response.data;
  }

  async setGroupNotificationLevel(groupId: string, level: 'All' | 'MentionOnly' | 'None'): Promise<void> {
    await this.api.put(`/groups/${groupId}/notification-level`, { level });
  }

  async getWebPushConfiguration(): Promise<WebPushConfiguration> {
    const response = await this.api.get('/notifications/web-push/configuration');
    return response.data;
  }

  async registerWebPushSubscription(
    subscription: WebPushSubscriptionInput,
  ): Promise<void> {
    await this.api.post('/notifications/web-push/subscriptions', subscription);
  }

  async unregisterWebPushSubscription(endpoint: string): Promise<void> {
    await this.api.delete('/notifications/web-push/subscriptions', {
      data: { endpoint },
    });
  }

  async searchUsers(query: string): Promise<User[]> {
    const response = await this.api.get(`/users/search?q=${encodeURIComponent(query)}`);
    return response.data;
  }

  async getUserById(id: string): Promise<User> {
    const response = await this.api.get(`/users/${id}`);
    return response.data;
  }

  async uploadAvatar(file: File): Promise<{ avatarUrl: string }> {
    const formData = new FormData();
    formData.append('file', file);
    const response = await this.api.post('/users/avatar', formData, {
      headers: {
        'Content-Type': 'multipart/form-data',
      },
    });
    return response.data;
  }

  // Conversation endpoints
  async getConversations(): Promise<ConversationListItem[]> {
    const response = await this.api.get('/conversations');
    return response.data;
  }

  async getConversation(id: string): Promise<Conversation> {
    const response = await this.api.get(`/conversations/${id}`);
    return response.data;
  }

  async createConversation(data: CreateConversationRequest): Promise<Conversation> {
    const response = await this.api.post('/conversations', data);
    return response.data;
  }

  async archiveConversation(id: string): Promise<void> {
    await this.api.delete(`/conversations/${id}`);
  }

  // Group endpoints
  async createGroup(data: CreateGroupRequest): Promise<Group> {
    const response = await this.api.post('/groups', data);
    return response.data;
  }

  async getGroup(id: string): Promise<Group> {
    const response = await this.api.get(`/groups/${id}`);
    return response.data;
  }

  async updateGroup(id: string, data: { name?: string; description?: string; avatarUrl?: string }): Promise<Group> {
    const response = await this.api.put(`/groups/${id}`, data);
    return response.data;
  }

  async deleteGroup(id: string): Promise<void> {
    await this.api.delete(`/groups/${id}`);
  }

  async getGroupMembers(id: string, skip = 0, limit = 50): Promise<GroupMember[]> {
    const response = await this.api.get(`/groups/${id}/members?skip=${skip}&limit=${limit}`);
    return response.data;
  }

  async addGroupMembers(id: string, userIds: string[]): Promise<ApiMessageResponse> {
    const response = await this.api.post(`/groups/${id}/members`, { userIds });
    return response.data;
  }

  async updateGroupMemberRole(id: string, userId: string, role: 'Admin' | 'Member'): Promise<ApiMessageResponse> {
    const response = await this.api.put(`/groups/${id}/members/${userId}/role`, { role });
    return response.data;
  }

  async removeGroupMember(id: string, userId: string): Promise<void> {
    await this.api.delete(`/groups/${id}/members/${userId}`);
  }

  async updateGroupSettings(id: string, settings: GroupSettings): Promise<GroupSettings> {
    const response = await this.api.put(`/groups/${id}/settings`, settings);
    return response.data;
  }

  async muteGroupMember(id: string, userId: string, mutedUntil?: string): Promise<ApiMessageResponse> {
    const response = await this.api.post(`/groups/${id}/members/${userId}/mute`, { mutedUntil });
    return response.data;
  }

  async banGroupMember(id: string, userId: string): Promise<ApiMessageResponse> {
    const response = await this.api.post(`/groups/${id}/members/${userId}/ban`, {});
    return response.data;
  }

  async unbanGroupMember(id: string, userId: string): Promise<ApiMessageResponse> {
    const response = await this.api.post(`/groups/${id}/members/${userId}/unban`, {});
    return response.data;
  }

  async getBannedGroupMembers(id: string): Promise<GroupMember[]> {
    const response = await this.api.get(`/groups/${id}/banned-members`);
    return response.data;
  }

  async getPendingGroupMembers(id: string): Promise<GroupMember[]> {
    const response = await this.api.get(`/groups/${id}/pending-members`);
    return response.data;
  }

  async approvePendingGroupMember(groupId: string, userId: string): Promise<void> {
    await this.api.post(`/groups/${groupId}/pending-members/${userId}/approve`);
  }

  async rejectPendingGroupMember(groupId: string, userId: string): Promise<void> {
    await this.api.post(`/groups/${groupId}/pending-members/${userId}/reject`);
  }

  async createInviteLink(id: string, expiresAt?: string, maxUses?: number): Promise<GroupInviteLink> {
    const response = await this.api.post(`/groups/${id}/invite-links`, { expiresAt, maxUses });
    return response.data;
  }

  async revokeInviteLink(groupId: string, linkId: string): Promise<void> {
    await this.api.delete(`/groups/${groupId}/invite-links/${linkId}`);
  }

  async getInvitePreview(token: string): Promise<InvitePreview> {
    const response = await this.api.get(`/invite/${token}`);
    return response.data;
  }

  async joinInvite(token: string): Promise<Group> {
    const response = await this.api.post(`/invite/${token}/join`, {});
    return response.data;
  }

  async getPinnedMessages(groupId: string): Promise<PinnedMessage[]> {
    const response = await this.api.get(`/groups/${groupId}/pins`);
    return response.data;
  }

  async pinMessage(groupId: string, messageId: string): Promise<void> {
    await this.api.post(`/groups/${groupId}/pins`, { messageId });
  }

  async unpinMessage(groupId: string, messageId: string): Promise<void> {
    await this.api.delete(`/groups/${groupId}/pins/${messageId}`);
  }

  // Channel endpoints
  async createChannel(data: CreateChannelRequest): Promise<Channel> {
    const response = await this.api.post('/channels', data);
    return response.data;
  }

  async exploreChannels(query?: string): Promise<Channel[]> {
    const qs = query ? `?q=${encodeURIComponent(query)}` : '';
    const response = await this.api.get(`/channels/explore${qs}`);
    return response.data;
  }

  async subscribeChannel(id: string): Promise<ApiMessageResponse> {
    const response = await this.api.post(`/channels/${id}/subscribe`);
    return response.data;
  }

  async unsubscribeChannel(id: string): Promise<void> {
    await this.api.delete(`/channels/${id}/subscribe`);
  }

  async createChannelPost(id: string, data: { content?: string; type?: string; mediaUrl?: string; thumbnailUrl?: string }): Promise<Message> {
    const response = await this.api.post(`/channels/${id}/posts`, data);
    return response.data;
  }

  async trackChannelPostView(channelId: string, postId: string): Promise<void> {
    await this.api.post(`/channels/${channelId}/posts/${postId}/view`);
  }

  // Message endpoints
  async getMessages(conversationId: string, skip = 0, limit = 50): Promise<Message[]> {
    const response = await this.api.get(`/messages/${conversationId}?skip=${skip}&limit=${limit}`);
    return response.data;
  }

  async searchMessages(conversationId: string, query: string, limit = 50, senderId?: string, type?: string): Promise<Message[]> {
    const params = new URLSearchParams({ limit: String(limit) });
    if (query.trim()) params.set('q', query.trim());
    if (senderId) params.set('senderId', senderId);
    if (type) params.set('type', type);
    const response = await this.api.get(`/messages/${conversationId}/search?${params.toString()}`);
    return response.data;
  }

  async editMessage(messageId: string, content: string): Promise<Message> {
    const response = await this.api.put(`/messages/${messageId}`, { content });
    return response.data;
  }

  async deleteMessage(messageId: string, deleteForEveryone = false): Promise<void> {
    await this.api.delete(`/messages/${messageId}?deleteForEveryone=${deleteForEveryone}`);
  }

  async addReaction(messageId: string, emoji: string): Promise<Message> {
    const response = await this.api.post(`/messages/${messageId}/react`, { emoji });
    return response.data;
  }

  async removeReaction(messageId: string, emoji: string): Promise<Message> {
    const response = await this.api.delete(`/messages/${messageId}/react?emoji=${encodeURIComponent(emoji)}`);
    return response.data;
  }

  async forwardMessage(messageId: string, conversationIds: string[], comment?: string): Promise<Message[]> {
    const response = await this.api.post(`/messages/${messageId}/forward`, { conversationIds, comment });
    return response.data;
  }

  // Media endpoints
  async uploadImage(file: File): Promise<MediaUploadResult> {
    const formData = new FormData();
    formData.append('file', file);
    const response = await this.api.post('/media/upload-image', formData, {
      headers: { 'Content-Type': 'multipart/form-data' },
    });
    return response.data;
  }

  async uploadImages(files: File[]): Promise<MediaUploadResult[]> {
    const formData = new FormData();
    files.forEach(file => formData.append('files', file));
    const response = await this.api.post('/media/upload-images', formData, {
      headers: { 'Content-Type': 'multipart/form-data' },
    });
    return response.data;
  }

  async uploadVideo(file: File): Promise<MediaUploadResult> {
    const formData = new FormData();
    formData.append('file', file);
    const response = await this.api.post('/media/upload-video', formData, {
      headers: { 'Content-Type': 'multipart/form-data' },
    });
    return response.data;
  }

  async uploadAudio(file: File): Promise<MediaUploadResult> {
    const formData = new FormData();
    formData.append('file', file);
    const response = await this.api.post('/media/upload-audio', formData, {
      headers: { 'Content-Type': 'multipart/form-data' },
    });
    return response.data;
  }

  async uploadFile(file: File): Promise<MediaUploadResult> {
    const formData = new FormData();
    formData.append('file', file);
    const response = await this.api.post('/media/upload-file', formData, {
      headers: { 'Content-Type': 'multipart/form-data' },
    });
    return response.data;
  }

  // GIF endpoints
  async searchGifs(query: string, limit = 20, offset = 0): Promise<GiphyResponse> {
    const response = await this.api.get(`/gifs/search?q=${encodeURIComponent(query)}&limit=${limit}&offset=${offset}`);
    return response.data;
  }

  async getTrendingGifs(limit = 20, offset = 0): Promise<GiphyResponse> {
    const response = await this.api.get(`/gifs/trending?limit=${limit}&offset=${offset}`);
    return response.data;
  }

  // Sticker endpoints
  async getAllStickerPacks(): Promise<StickerPack[]> {
    const response = await this.api.get('/stickers/packs');
    return response.data;
  }

  async getStickerPackById(id: string): Promise<StickerPack> {
    const response = await this.api.get(`/stickers/packs/${id}`);
    return response.data;
  }

  async getStickersByPackId(packId: string): Promise<Sticker[]> {
    const response = await this.api.get(`/stickers/packs/${packId}/stickers`);
    return response.data;
  }

  async getMyPacks(): Promise<StickerPack[]> {
    const response = await this.api.get('/stickers/my-packs');
    return response.data;
  }

  async addStickerPack(stickerPackId: string): Promise<ApiMessageResponse> {
    const response = await this.api.post('/stickers/my-packs/add', { stickerPackId });
    return response.data;
  }

  async removeStickerPack(packId: string): Promise<ApiMessageResponse> {
    const response = await this.api.delete(`/stickers/my-packs/${packId}`);
    return response.data;
  }

  async reorderStickerPacks(orderedPackIds: string[]): Promise<ApiMessageResponse> {
    const response = await this.api.put('/stickers/my-packs/reorder', { orderedPackIds });
    return response.data;
  }
}

export const apiService = new ApiService();
