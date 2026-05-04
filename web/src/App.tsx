import React, { Suspense, lazy } from 'react';
import { BrowserRouter, Routes, Route, Navigate } from 'react-router-dom';
import { AuthProvider, ChatProvider, useAuth } from './contexts';

const LoginPage = lazy(() => import('./pages/LoginPage'));
const RegisterPage = lazy(() => import('./pages/RegisterPage'));
const ChatPage = lazy(() => import('./pages/ChatPage'));
const ProfilePage = lazy(() => import('./pages/ProfilePage'));
const SettingsPage = lazy(() => import('./pages/SettingsPage'));
const InviteJoinPage = lazy(() => import('./pages/InviteJoinPage'));

const RouteFallback: React.FC = () => (
  <div className="min-h-screen flex items-center justify-center">
    <div className="brutal-card p-8">
      <p className="text-2xl font-black">Loading...</p>
    </div>
  </div>
);

// Protected Route wrapper
const ProtectedRoute: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const { isAuthenticated, loading } = useAuth();

  if (loading) {
    return (
      <div className="min-h-screen flex items-center justify-center">
        <div className="brutal-card p-8">
          <p className="text-2xl font-black">Loading...</p>
        </div>
      </div>
    );
  }

  return isAuthenticated ? <>{children}</> : <Navigate to="/login" replace />;
};

// Public Route wrapper (redirect to chat if already logged in)
const PublicRoute: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const { isAuthenticated, loading } = useAuth();

  if (loading) {
    return (
      <div className="min-h-screen flex items-center justify-center">
        <div className="brutal-card p-8">
          <p className="text-2xl font-black">Loading...</p>
        </div>
      </div>
    );
  }

  return !isAuthenticated ? <>{children}</> : <Navigate to="/chat" replace />;
};

// Wrapper to inject user for ChatProvider key
const ChatProviderWrapper: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const { user, isAuthenticated } = useAuth();
  // Force remount ChatProvider when user changes (logout/login)
  // This clears all chat state completely
  const key = isAuthenticated && user ? user.id : 'logged-out';
  return <ChatProvider key={key}>{children}</ChatProvider>;
};

function App() {
  return (
    <BrowserRouter>
      <AuthProvider>
        <ChatProviderWrapper>
          <Suspense fallback={<RouteFallback />}>
            <Routes>
            <Route
              path="/"
              element={<Navigate to="/chat" replace />}
            />
            <Route
              path="/login"
              element={
                <PublicRoute>
                  <LoginPage />
                </PublicRoute>
              }
            />
            <Route
              path="/register"
              element={
                <PublicRoute>
                  <RegisterPage />
                </PublicRoute>
              }
            />
            <Route
              path="/chat"
              element={
                <ProtectedRoute>
                  <ChatPage />
                </ProtectedRoute>
              }
            />
            <Route
              path="/profile"
              element={
                <ProtectedRoute>
                  <ProfilePage />
                </ProtectedRoute>
              }
            />
            <Route
              path="/profile/:userId"
              element={
                <ProtectedRoute>
                  <ProfilePage />
                </ProtectedRoute>
              }
            />
            <Route
              path="/settings"
              element={
                <ProtectedRoute>
                  <SettingsPage />
                </ProtectedRoute>
              }
            />
            <Route
              path="/join/:token"
              element={
                <ProtectedRoute>
                  <InviteJoinPage />
                </ProtectedRoute>
              }
            />
          </Routes>
          </Suspense>
        </ChatProviderWrapper>
      </AuthProvider>
    </BrowserRouter>
  );
}

export default App;
