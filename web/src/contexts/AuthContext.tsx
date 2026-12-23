import React, { createContext, useContext, useState, useEffect, type ReactNode } from 'react';
import type { CurrentUser, AuthResponse, LoginRequest, RegisterRequest } from '../types';
import { apiService, browserNotifications, signalRService } from '../services';

interface AuthContextType {
  user: CurrentUser | null;
  loading: boolean;
  login: (data: LoginRequest) => Promise<void>;
  register: (data: RegisterRequest) => Promise<void>;
  logout: () => Promise<void>;
  refreshUser: () => Promise<void>;
  isAuthenticated: boolean;
}

const AuthContext = createContext<AuthContextType | undefined>(undefined);

export const AuthProvider: React.FC<{ children: ReactNode }> = ({ children }) => {
  const [user, setUser] = useState<CurrentUser | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    // Restore the session through the HttpOnly refresh cookie. The access token
    // itself is memory-only and intentionally does not survive a page reload.
    const initAuth = async () => {
      try {
        const response = await apiService.refreshSession();
        apiService.setAccessToken(response.accessToken);
        setUser(response.user);
        signalRService.connect(response.accessToken).catch((err) => {
          console.error('SignalR connection failed:', err);
        });
      } catch {
        // No valid refresh cookie means an anonymous session, which is expected
        // on first visit and after logout.
        apiService.clearAccessToken();
      } finally {
        setLoading(false);
      }
    };

    initAuth();
  }, []);

  const handleAuthResponse = async (response: AuthResponse) => {
    // The short-lived access token stays in memory; the refresh token is an
    // HttpOnly cookie set by the server and never touched by JavaScript.
    apiService.setAccessToken(response.accessToken);
    setUser(response.user);
    // Connect to SignalR (non-blocking)
    signalRService.connect(response.accessToken).catch((err) => {
      console.error('SignalR connection failed:', err);
    });
  };

  const login = async (data: LoginRequest) => {
    try {
      const response = await apiService.login(data);
      await handleAuthResponse(response);
    } catch (error) {
      console.error('Login failed:', error);
      throw error;
    }
  };

  const register = async (data: RegisterRequest) => {
    try {
      const response = await apiService.register(data);
      await handleAuthResponse(response);
    } catch (error) {
      console.error('Registration failed:', error);
      throw error;
    }
  };

  const logout = async () => {
    try {
      // Detach this browser from the account while authorization is still
      // available. Push-service unsubscription still happens if the API call
      // fails, so a logged-out browser cannot keep receiving messages.
      await browserNotifications.disable().catch(() => undefined);

      // Disconnect SignalR FIRST (while token is still valid)
      await signalRService.disconnect();
      
      // Then logout from API (revokes the refresh token and clears its cookie)
      await apiService.logout();

      apiService.clearAccessToken();
      setUser(null);
    } catch (error) {
      console.error('Logout failed:', error);
      // Still clear local state
      apiService.clearAccessToken();
      setUser(null);
    }
  };

  const refreshUser = async () => {
    try {
      const currentUser = await apiService.getCurrentUser();
      setUser(currentUser);
    } catch (error) {
      console.error('Failed to refresh user:', error);
    }
  };

  return (
    <AuthContext.Provider
      value={{
        user,
        loading,
        login,
        register,
        logout,
        refreshUser,
        isAuthenticated: !!user,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
};

export const useAuth = () => {
  const context = useContext(AuthContext);
  if (!context) {
    throw new Error('useAuth must be used within AuthProvider');
  }
  return context;
};
