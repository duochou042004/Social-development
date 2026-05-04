import React, { useState, useRef, useEffect, useCallback } from 'react';
import { X, Mic, Square, Loader2, Lock, Send, ArrowUp, ArrowLeft } from 'lucide-react';
import { apiService } from '../services';
import type { MessageMetadata } from '../types';

interface VoiceRecorderProps {
  onRecordingComplete: (mediaUrl: string, metadata: MessageMetadata) => void;
  onCancel: () => void;
}

const MAX_RECORDING_SECONDS = 5 * 60;
const SWIPE_LOCK_THRESHOLD = 60;
const SWIPE_CANCEL_THRESHOLD = 80;

export const VoiceRecorder: React.FC<VoiceRecorderProps> = ({ onRecordingComplete, onCancel }) => {
  const [isRecording, setIsRecording] = useState(false);
  const [isLocked, setIsLocked] = useState(false);
  const [duration, setDuration] = useState(0);
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [waveformData, setWaveformData] = useState<number[]>([]);
  const [swipeOffset, setSwipeOffset] = useState({ x: 0, y: 0 });

  const mediaRecorderRef = useRef<MediaRecorder | null>(null);
  const audioChunksRef = useRef<Blob[]>([]);
  const timerRef = useRef<number | null>(null);
  const durationRef = useRef(0);
  const isCancellingRef = useRef(false);
  const analyzerRef = useRef<AnalyserNode | null>(null);
  const animationRef = useRef<number | null>(null);
  const pointerStartRef = useRef<{ x: number; y: number } | null>(null);
  const isLockedRef = useRef(false);

  const updateWaveform = useCallback(() => {
    if (!analyzerRef.current) return;
    const dataArray = new Uint8Array(analyzerRef.current.frequencyBinCount);
    analyzerRef.current.getByteFrequencyData(dataArray);
    const bars = 20;
    const step = Math.floor(dataArray.length / bars);
    const newWaveform: number[] = [];
    for (let i = 0; i < bars; i++) {
      let sum = 0;
      for (let j = 0; j < step; j++) sum += dataArray[i * step + j];
      newWaveform.push(sum / step / 255);
    }
    setWaveformData(newWaveform);
    animationRef.current = requestAnimationFrame(updateWaveform);
  }, []);

  const stopRecording = useCallback(() => {
    if (timerRef.current) { clearInterval(timerRef.current); timerRef.current = null; }
    if (animationRef.current) { cancelAnimationFrame(animationRef.current); animationRef.current = null; }
    if (mediaRecorderRef.current && mediaRecorderRef.current.state !== 'inactive') {
      mediaRecorderRef.current.stop();
    }
    setIsRecording(false);
  }, []);

  useEffect(() => {
    return () => {
      if (timerRef.current) clearInterval(timerRef.current);
      if (animationRef.current) cancelAnimationFrame(animationRef.current);
      if (mediaRecorderRef.current && mediaRecorderRef.current.state !== 'inactive') {
        mediaRecorderRef.current.stop();
      }
    };
  }, []);

  const uploadAudio = async (blob: Blob) => {
    setUploading(true);
    setError(null);
    try {
      const file = new File([blob], 'voice-message.webm', { type: 'audio/webm' });
      const result = await apiService.uploadAudio(file);
      if (result.success && result.mediaUrl) {
        onRecordingComplete(result.mediaUrl, {
          duration: durationRef.current,
          size: result.size,
          mimeType: result.mimeType,
          waveform: waveformData.map((v) => Math.round(v * 100)),
        });
      } else {
        setError(result.error || 'Failed to upload audio');
      }
    } catch {
      setError('Failed to upload audio');
    } finally {
      setUploading(false);
    }
  };

  const startRecording = async () => {
    try {
      const stream = await navigator.mediaDevices.getUserMedia({ audio: true });
      const audioContext = new AudioContext();
      const source = audioContext.createMediaStreamSource(stream);
      const analyzer = audioContext.createAnalyser();
      analyzer.fftSize = 256;
      source.connect(analyzer);
      analyzerRef.current = analyzer;

      const mediaRecorder = new MediaRecorder(stream);
      mediaRecorderRef.current = mediaRecorder;
      audioChunksRef.current = [];

      mediaRecorder.ondataavailable = (event) => {
        if (event.data.size > 0) audioChunksRef.current.push(event.data);
      };

      mediaRecorder.onstop = async () => {
        stream.getTracks().forEach((t) => t.stop());
        if (isCancellingRef.current) {
          isCancellingRef.current = false;
          audioChunksRef.current = [];
          return;
        }
        const audioBlob = new Blob(audioChunksRef.current, { type: 'audio/webm' });
        await uploadAudio(audioBlob);
      };

      mediaRecorder.start(100);
      setIsRecording(true);
      setDuration(0);
      durationRef.current = 0;
      isCancellingRef.current = false;

      timerRef.current = window.setInterval(() => {
        setDuration((current) => {
          const next = current + 1;
          durationRef.current = next;
          if (next >= MAX_RECORDING_SECONDS) stopRecording();
          return next;
        });
      }, 1000);

      updateWaveform();
    } catch {
      setError('Could not access microphone');
    }
  };

  const handleCancel = () => {
    if (timerRef.current) clearInterval(timerRef.current);
    if (animationRef.current) cancelAnimationFrame(animationRef.current);
    if (mediaRecorderRef.current && mediaRecorderRef.current.state !== 'inactive') {
      isCancellingRef.current = true;
      mediaRecorderRef.current.stream.getTracks().forEach((t) => t.stop());
      mediaRecorderRef.current.stop();
    }
    setIsRecording(false);
    setIsLocked(false);
    isLockedRef.current = false;
    onCancel();
  };

  const handlePointerDown = async (e: React.PointerEvent) => {
    if (isRecording || uploading || isLocked) return;
    e.preventDefault();
    pointerStartRef.current = { x: e.clientX, y: e.clientY };
    setSwipeOffset({ x: 0, y: 0 });
    await startRecording();
  };

  const handlePointerMove = (e: React.PointerEvent) => {
    if (!isRecording || isLockedRef.current || !pointerStartRef.current) return;
    const dx = e.clientX - pointerStartRef.current.x;
    const dy = e.clientY - pointerStartRef.current.y;
    setSwipeOffset({ x: dx, y: dy });

    if (dy < -SWIPE_LOCK_THRESHOLD) {
      isLockedRef.current = true;
      setIsLocked(true);
      setSwipeOffset({ x: 0, y: 0 });
      pointerStartRef.current = null;
    } else if (dx < -SWIPE_CANCEL_THRESHOLD) {
      handleCancel();
    }
  };

  const handlePointerUp = () => {
    if (!isRecording) return;
    if (isLockedRef.current) return;
    pointerStartRef.current = null;
    setSwipeOffset({ x: 0, y: 0 });
    stopRecording();
  };

  const handleSendLocked = () => {
    isLockedRef.current = false;
    setIsLocked(false);
    stopRecording();
  };

  const formatDuration = (seconds: number) => {
    const mins = Math.floor(seconds / 60);
    const secs = seconds % 60;
    return `${mins}:${secs.toString().padStart(2, '0')}`;
  };

  const showSwipeHint = isRecording && !isLocked;

  return (
    <div className="relative">
      {showSwipeHint && (
        <>
          <div className="absolute -top-12 right-2 flex flex-col items-center text-xs font-bold text-gray-600 animate-bounce">
            <ArrowUp size={16} />
            <span>Lock</span>
          </div>
          <div className="absolute top-1/2 -translate-y-1/2 left-2 flex items-center gap-1 text-xs font-bold text-red-600">
            <ArrowLeft size={14} />
            <span>Slide to cancel</span>
          </div>
        </>
      )}

      <div className="flex items-center gap-3 p-3 bg-red-50 border-3 border-black rounded-xl">
        <button
          onClick={handleCancel}
          className="w-8 h-8 flex items-center justify-center rounded-full bg-white border-2 border-black hover:bg-gray-100 transition-colors"
          title="Cancel"
        >
          <X size={18} strokeWidth={2.5} />
        </button>

        <div className="flex-1 flex items-center gap-2 min-w-0">
          {isRecording ? (
            <>
              <div className="w-3 h-3 bg-red-500 rounded-full animate-pulse flex-shrink-0" />
              <div className="flex items-center gap-0.5 h-8 flex-1 overflow-hidden">
                {waveformData.map((v, i) => (
                  <div
                    key={i}
                    className="w-1 bg-red-500 rounded-full transition-all duration-75"
                    style={{ height: `${Math.max(4, v * 32)}px` }}
                  />
                ))}
              </div>
              {isLocked && (
                <span className="text-xs font-black text-red-700 flex items-center gap-1 flex-shrink-0">
                  <Lock size={12} /> Locked
                </span>
              )}
            </>
          ) : uploading ? (
            <div className="flex items-center gap-2">
              <Loader2 size={20} className="animate-spin text-gray-600" />
              <span className="text-sm text-gray-600">Uploading...</span>
            </div>
          ) : (
            <span className="text-sm text-gray-600">Hold mic. Slide up to lock, left to cancel.</span>
          )}
        </div>

        <span className="text-sm font-mono font-bold min-w-[50px] text-center">
          {formatDuration(duration)}
        </span>

        {!uploading && (
          isLocked ? (
            <button
              onClick={handleSendLocked}
              className="w-12 h-12 flex items-center justify-center rounded-full border-3 border-black bg-green-500 text-white hover:bg-green-600 transition-colors"
              title="Send"
            >
              <Send size={22} />
            </button>
          ) : (
            <button
              onPointerDown={handlePointerDown}
              onPointerMove={handlePointerMove}
              onPointerUp={handlePointerUp}
              onPointerCancel={handlePointerUp}
              onPointerLeave={handlePointerUp}
              className={`w-12 h-12 flex items-center justify-center rounded-full border-3 border-black transition-all touch-none select-none ${
                isRecording ? 'bg-red-500 text-white scale-110' : 'bg-white hover:bg-red-100'
              }`}
              style={{
                transform: isRecording
                  ? `translate(${Math.min(0, swipeOffset.x)}px, ${Math.min(0, swipeOffset.y)}px) scale(1.1)`
                  : undefined,
              }}
              title="Hold to record"
            >
              {isRecording ? <Square size={24} fill="currentColor" /> : <Mic size={24} />}
            </button>
          )
        )}

        {error && (
          <p className="absolute bottom-full mb-1 left-0 text-xs text-red-500 bg-white px-2 py-1 rounded border border-red-300">
            {error}
          </p>
        )}
      </div>
    </div>
  );
};

export default VoiceRecorder;
