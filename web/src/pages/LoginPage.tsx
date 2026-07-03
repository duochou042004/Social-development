import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { MessageSquare } from 'lucide-react';
import { useAuth } from '../contexts';
import { apiService } from '../services';

const LoginPage: React.FC = () => {
  const navigate = useNavigate();
  const { login } = useAuth();
  const [step, setStep] = useState<'email' | 'otp'>('email');
  const [email, setEmail] = useState('');
  const [otp, setOtp] = useState('');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');

  const handleSendOtp = async (e: React.FormEvent) => {
    e.preventDefault();
    setError('');
    setLoading(true);

    try {
      await apiService.sendOtp({ email });
      setStep('otp');
    } catch {
      setError('Failed to send OTP. Please try again.');
    } finally {
      setLoading(false);
    }
  };

  const handleLogin = async (e: React.FormEvent) => {
    e.preventDefault();
    setError('');
    setLoading(true);

    try {
      await login({ email, otp });
      navigate('/chat');
    } catch {
      setError('Invalid OTP or user not found.');
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="min-h-screen flex items-center justify-center p-4">
      <div className="w-full max-w-md">
        {/* Header */}
        <div className="text-center mb-8">
          <h1 className="text-4xl sm:text-5xl font-black mb-3 flex items-center justify-center gap-3" style={{ fontFamily: 'Inter, sans-serif' }}>
            <MessageSquare size={48} strokeWidth={3} />
            ChatApp
          </h1>
          <p className="text-lg sm:text-xl font-bold text-gray-700">
            {step === 'email' ? 'Welcome back!' : 'Enter OTP'}
          </p>
        </div>

        {/* Card */}
        <div className="brutal-card">
          {step === 'email' ? (
            <form onSubmit={handleSendOtp}>
              <div className="mb-6">
                <label className="block text-sm font-bold mb-2 text-gray-800">
                  Email Address
                </label>
                <input
                  type="email"
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  placeholder="you@example.com"
                  className="brutal-input w-full"
                  required
                />
              </div>

              {error && (
                <div className="brutal-badge-danger mb-4 w-full text-center">
                  {error}
                </div>
              )}

              <button
                type="submit"
                disabled={loading}
                className="brutal-btn-primary w-full"
              >
                {loading ? 'Sending...' : 'Send OTP'}
              </button>

              <div className="mt-4 text-center">
                <button
                  type="button"
                  onClick={() => navigate('/register')}
                  className="font-bold text-black underline hover:text-gray-700"
                >
                  Don't have an account? Register
                </button>
              </div>
            </form>
          ) : (
            <form onSubmit={handleLogin}>
              <div className="mb-6">
                <label className="block text-sm font-bold mb-2 text-gray-800">
                  Enter OTP Code
                </label>
                <input
                  type="text"
                  value={otp}
                  onChange={(e) => setOtp(e.target.value)}
                  placeholder="123456"
                  className="brutal-input w-full text-center text-2xl tracking-widest"
                  maxLength={6}
                  required
                />
                <p className="mt-2 text-xs font-bold text-gray-500">
                  We emailed a 6-digit code to {email}
                </p>
              </div>

              {error && (
                <div className="brutal-badge-danger mb-4 w-full text-center">
                  {error}
                </div>
              )}

              <div className="flex gap-3">
                <button
                  type="button"
                  onClick={() => {
                    setStep('email');
                    setOtp('');
                    setError('');
                  }}
                  className="brutal-btn-white flex-1"
                >
                  Back
                </button>
                <button
                  type="submit"
                  disabled={loading}
                  className="brutal-btn-primary flex-1"
                >
                  {loading ? 'Verifying...' : 'Login'}
                </button>
              </div>
            </form>
          )}
        </div>

        {/* Footer */}
        <div className="mt-6 text-center">
          <p className="text-sm font-bold text-gray-600">
            Phase 1 MVP • Real-time Chat
          </p>
        </div>
      </div>
    </div>
  );
};

export default LoginPage;
