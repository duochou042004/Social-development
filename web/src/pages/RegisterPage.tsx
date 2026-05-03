import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { Rocket } from 'lucide-react';
import { useAuth } from '../contexts';
import { apiService } from '../services';

const RegisterPage: React.FC = () => {
  const navigate = useNavigate();
  const { register } = useAuth();
  const [step, setStep] = useState<'phone' | 'otp' | 'profile'>('phone');
  const [phoneNumber, setPhoneNumber] = useState('');
  const [otp, setOtp] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [generatedOtp, setGeneratedOtp] = useState('');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');

  const handleSendOtp = async (e: React.FormEvent) => {
    e.preventDefault();
    setError('');
    setLoading(true);

    try {
      const response = await apiService.sendOtp({ phoneNumber });
      setGeneratedOtp(response.otp);
      setStep('otp');
    } catch {
      setError('Failed to send OTP. Please try again.');
    } finally {
      setLoading(false);
    }
  };

  const handleVerifyOtp = async (e: React.FormEvent) => {
    e.preventDefault();
    setError('');
    
    // Simple validation
    if (otp.length !== 6) {
      setError('OTP must be 6 digits');
      return;
    }
    
    setStep('profile');
  };

  const handleRegister = async (e: React.FormEvent) => {
    e.preventDefault();
    setError('');
    setLoading(true);

    try {
      await register({ phoneNumber, otp, displayName });
      navigate('/chat');
    } catch {
      setError('Registration failed. Please try again.');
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
            <Rocket size={48} strokeWidth={3} />
            Sign Up
          </h1>
          <p className="text-lg sm:text-xl font-bold text-gray-700">
            {step === 'phone' && 'Create your account'}
            {step === 'otp' && 'Verify your phone'}
            {step === 'profile' && 'Tell us about you'}
          </p>
        </div>

        {/* Progress Indicator */}
        <div className="flex gap-2 mb-6">
          <div className={`h-2 flex-1 rounded-full border-2 border-black ${
            step === 'phone' ? 'bg-[#A78BFA]' : step === 'otp' || step === 'profile' ? 'bg-[#86EFAC]' : 'bg-white'
          }`} />
          <div className={`h-2 flex-1 rounded-full border-2 border-black ${
            step === 'otp' ? 'bg-[#A78BFA]' : step === 'profile' ? 'bg-[#86EFAC]' : 'bg-white'
          }`} />
          <div className={`h-2 flex-1 rounded-full border-2 border-black ${
            step === 'profile' ? 'bg-[#A78BFA]' : 'bg-white'
          }`} />
        </div>

        {/* Card */}
        <div className="brutal-card">
          {step === 'phone' && (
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
                <p className="mt-2 text-xs font-bold text-gray-500">
                  We'll send you a verification code
                </p>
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
                {loading ? 'Sending...' : 'Continue'}
              </button>

              <div className="mt-4 text-center">
                <button
                  type="button"
                  onClick={() => navigate('/login')}
                  className="font-bold text-black underline hover:text-gray-700"
                >
                  Already have an account? Login
                </button>
              </div>
            </form>
          )}

          {step === 'otp' && (
            <form onSubmit={handleVerifyOtp}>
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
                  className="brutal-btn-primary flex-1"
                >
                  Verify
                </button>
              </div>
            </form>
          )}

          {step === 'profile' && (
            <form onSubmit={handleRegister}>
              <div className="mb-6">
                <label className="block text-sm font-bold mb-2 text-gray-800">
                  Display Name
                </label>
                <input
                  type="text"
                  value={displayName}
                  onChange={(e) => setDisplayName(e.target.value)}
                  placeholder="Your Name"
                  className="brutal-input w-full"
                  required
                  minLength={2}
                  maxLength={100}
                />
                <p className="mt-2 text-xs font-bold text-gray-500">
                  This is how others will see you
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
                    setStep('otp');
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
                  {loading ? 'Creating...' : 'Create Account'}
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

export default RegisterPage;
