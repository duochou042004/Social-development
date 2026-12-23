// What the API returns about any user; only the own account has an email and phone (CurrentUser).
export interface User {
  id: string;
  displayName: string;
  avatarUrl?: string;
  createdAt: string;
  lastSeenAt?: string;
  showReadReceipts?: boolean;
  showLastSeen?: boolean;
}

export interface CurrentUser extends User {
  email?: string;
  phoneNumber: string;
}

export interface AuthResponse {
  accessToken: string;
  expiresAt: string;
  user: CurrentUser;
}

export interface LoginRequest {
  email: string;
  otp: string;
}

export interface RegisterRequest {
  email: string;
  otp: string;
  displayName: string;
}

export interface SendOtpRequest {
  email: string;
}

export interface UpdateProfileRequest {
  displayName: string;
}
