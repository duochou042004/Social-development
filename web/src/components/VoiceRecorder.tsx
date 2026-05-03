import React, { useState, useRef, useEffect } from 'react';
import { X, Mic, Square, Loader2 } from 'lucide-react';
import { apiService } from '../services';
import type { MessageMetadata } from '../types';

interface VoiceRecorderProps {
  onRecordingComplete: (mediaUrl: string, metadata: MessageMetadata) => void;
  onCancel: () => void;
}

const MAX_RECORDING_SECONDS = 5 * 60;

export const VoiceRecorder: React.FC<VoiceRecorderProps> = ({ onRecordingComplete, onCancel }) => {
  const [isRecording, setIsRecording] = useState(false);
  const [duration, setDuration] = useState(0);
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [waveformData, setWaveformData] = useState<number[]>([]);

  const mediaRecorderRef = useRef<MediaRecorder | null>(null);
  const audioChunksRef = useRef<Blob[]>([]);
  const timerRef = useRef<number | null>(null);
  const durationRef = useRef(0);
  const isCancellingRef = useRef(false);
  const analyzerRef = useRef<AnalyserNode | null>(null);
  const animationRef = useRef<number | null>(null);

  useEffect(() => {
    return () => {
      if (timerRef.current) clearInterval(timerRef.current);
      if (animationRef.current) cancelAnimationFrame(animationRef.current);
      if (mediaRecorderRef.current && isRecording) {
        mediaRecorderRef.current.stop();
      }
    };
  }, [isRecording]);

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
        if (event.data.size > 0) {
          audioChunksRef.current.push(event.data);
        }
      };

      mediaRecorder.onstop = async () => {
        stream.getTracks().forEach(track => track.stop());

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

      // Start timer
      timerRef.current = window.setInterval(() => {
        setDuration((current) => {
          const next = current + 1;
          durationRef.current = next;
          if (next >= MAX_RECORDING_SECONDS) {
            stopRecording();
          }
          return next;
        });
      }, 1000);

      // Start waveform visualization
      updateWaveform();
    } catch {
      setError('Could not access microphone');
    }
  };

  const updateWaveform = () => {
    if (!analyzerRef.current) return;

    const dataArray = new Uint8Array(analyzerRef.current.frequencyBinCount);
    analyzerRef.current.getByteFrequencyData(dataArray);

    const bars = 20;
    const step = Math.floor(dataArray.length / bars);
    const newWaveform: number[] = [];
    
    for (let i = 0; i < bars; i++) {
      let sum = 0;
      for (let j = 0; j < step; j++) {
        sum += dataArray[i * step + j];
      }
      newWaveform.push(sum / step / 255);
    }

    setWaveformData(newWaveform);
    animationRef.current = requestAnimationFrame(updateWaveform);
  };

  const stopRecording = () => {
    if (timerRef.current) {
      clearInterval(timerRef.current);
      timerRef.current = null;
    }
    if (animationRef.current) {
      cancelAnimationFrame(animationRef.current);
      animationRef.current = null;
    }
    if (mediaRecorderRef.current && isRecording) {
      mediaRecorderRef.current.stop();
      setIsRecording(false);
    }
  };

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
          waveform: waveformData.map(v => Math.round(v * 100)),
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

  const formatDuration = (seconds: number) => {
    const mins = Math.floor(seconds / 60);
    const secs = seconds % 60;
    return `${mins}:${secs.toString().padStart(2, '0')}`;
  };

  const handleCancel = () => {
    if (timerRef.current) clearInterval(timerRef.current);
    if (animationRef.current) cancelAnimationFrame(animationRef.current);
    if (mediaRecorderRef.current && isRecording) {
      isCancellingRef.current = true;
      mediaRecorderRef.current.stream.getTracks().forEach(track => track.stop());
      mediaRecorderRef.current.stop();
    }
    onCancel();
  };

  return (
    <div className="flex items-center gap-3 p-3 bg-red-50 border-3 border-black rounded-xl">
      {/* Cancel button */}
      <button
        onClick={handleCancel}
        className="w-8 h-8 flex items-center justify-center rounded-full bg-white border-2 border-black hover:bg-gray-100 transition-colors"
      >
        <X size={18} strokeWidth={2.5} />
      </button>

      {/* Recording indicator or waveform */}
      <div className="flex-1 flex items-center gap-2">
        {isRecording ? (
          <>
            <div className="w-3 h-3 bg-red-500 rounded-full animate-pulse" />
            <div className="flex items-center gap-0.5 h-8">
              {waveformData.map((v, i) => (
                <div
                  key={i}
                  className="w-1 bg-red-500 rounded-full transition-all duration-75"
                  style={{ height: `${Math.max(4, v * 32)}px` }}
                />
              ))}
            </div>
          </>
        ) : uploading ? (
          <div className="flex items-center gap-2">
            <Loader2 size={20} className="animate-spin text-gray-600" />
            <span className="text-sm text-gray-600">Uploading...</span>
          </div>
        ) : (
          <span className="text-sm text-gray-600">Press and hold to record, max 5 minutes</span>
        )}
      </div>

      {/* Duration */}
      <span className="text-sm font-mono font-bold min-w-[50px] text-center">
        {formatDuration(duration)}
      </span>

      {/* Record/Stop button */}
      {!uploading && (
        <button
          onMouseDown={!isRecording ? startRecording : undefined}
          onMouseUp={isRecording ? stopRecording : undefined}
          onMouseLeave={isRecording ? stopRecording : undefined}
          onTouchStart={!isRecording ? startRecording : undefined}
          onTouchEnd={isRecording ? stopRecording : undefined}
          className={`w-12 h-12 flex items-center justify-center rounded-full border-3 border-black transition-all ${
            isRecording 
              ? 'bg-red-500 text-white scale-110' 
              : 'bg-white hover:bg-red-100'
          }`}
        >
          {isRecording ? <Square size={24} fill="currentColor" /> : <Mic size={24} />}
        </button>
      )}

      {error && (
        <p className="absolute bottom-full mb-1 left-0 text-xs text-red-500 bg-white px-2 py-1 rounded border border-red-300">
          {error}
        </p>
      )}
    </div>
  );
};

export default VoiceRecorder;
