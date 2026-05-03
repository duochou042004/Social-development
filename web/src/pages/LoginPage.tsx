import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { MessageSquare } from 'lucide-react';
import { useAuth } from '../contexts';
import { apiService } from '../services';

const LoginPage: React.FC = () => {
  const navigate = useNavigate();
  const { login } = useAuth();
  const [step, setStep] = useState<'phone' | 'otp'>('phone');
  const [phoneNumber, setPhoneNumber] = useState('');
  const [otp, setOtp] = useState('');
  const [generatedOtp, setGeneratedOtp] = useState('');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');

  const handleSendOtp = async (e: React.FormEvent) => {
    e.preventDefault();
    setError('');
    setLoading(true);

    try {
      const response = await apiService.sendOtp({ phoneNumber });
      setGeneratedOtp(response.otp); // In production, this would be sent via SMS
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
      await login({ phoneNumber, otp });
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
            {step === 'phone' ? 'Welcome back!' : 'Enter OTP'}
          </p>
        </div>

        {/* Card */}
        <div className="brutal-card">
          {step === 'phone' ? (
            <form onSubmit={handleSendOtp}>
              <div className="mb-6">
                <label className="block text-sm font-bold mb-2 text-gray-800">
                  Phone Number
                </label>
                <input
                  type="tel"
                  value={phoneNumber}
                  onChange={(e) => setPhoneNumber(e.target.value)}
                  placeholder="+84901234567"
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
                
                {/* Show OTP in dev mode */}
                {generatedOtp && (
                  <div className="mt-3 brutal-badge-success w-full text-center">
                    Dev Mode: OTP is {generatedOtp}
                  </div>
                )}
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
                    setStep('phone');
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
