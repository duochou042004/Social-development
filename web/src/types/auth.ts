export interface User {
  id: string;
  email?: string;
  phoneNumber: string;
  displayName: string;
  avatarUrl?: string;
  createdAt: string;
  lastSeenAt?: string;
  showReadReceipts?: boolean;
  showLastSeen?: boolean;
}

export interface AuthResponse {
  accessToken: string;
  refreshToken: string;
  expiresAt: string;
  user: User;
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
