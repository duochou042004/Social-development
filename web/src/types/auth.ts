export interface User {
  id: string;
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
  phoneNumber: string;
  otp: string;
}

export interface RegisterRequest {
  phoneNumber: string;
  otp: string;
  displayName: string;
}

export interface SendOtpRequest {
  phoneNumber: string;
}

export interface UpdateProfileRequest {
  displayName: string;
}
