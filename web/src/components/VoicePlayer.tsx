import React, { useRef, useState, useEffect } from 'react';
import { Play, Pause } from 'lucide-react';

interface VoicePlayerProps {
  audioUrl: string;
  duration?: number;
  waveform?: number[];
  isOwn?: boolean;
}

export const VoicePlayer: React.FC<VoicePlayerProps> = ({ 
  audioUrl, 
  duration = 0, 
  waveform = [], 
  isOwn = false 
}) => {
  const audioRef = useRef<HTMLAudioElement>(null);
  const [isPlaying, setIsPlaying] = useState(false);
  const [currentTime, setCurrentTime] = useState(0);
  const [audioDuration, setAudioDuration] = useState(duration);
  const [playbackRate, setPlaybackRate] = useState(1);

  useEffect(() => {
    const audio = audioRef.current;
    if (!audio) return;

    const handleTimeUpdate = () => setCurrentTime(audio.currentTime);
    const handleDurationChange = () => setAudioDuration(audio.duration || duration);
    const handleEnded = () => {
      setIsPlaying(false);
      setCurrentTime(0);
    };
    const handlePlay = () => setIsPlaying(true);
    const handlePause = () => setIsPlaying(false);

    audio.addEventListener('timeupdate', handleTimeUpdate);
    audio.addEventListener('durationchange', handleDurationChange);
    audio.addEventListener('ended', handleEnded);
    audio.addEventListener('play', handlePlay);
    audio.addEventListener('pause', handlePause);

    return () => {
      audio.removeEventListener('timeupdate', handleTimeUpdate);
      audio.removeEventListener('durationchange', handleDurationChange);
      audio.removeEventListener('ended', handleEnded);
      audio.removeEventListener('play', handlePlay);
      audio.removeEventListener('pause', handlePause);
    };
  }, [duration]);

  const togglePlay = () => {
    const audio = audioRef.current;
    if (!audio) return;

    if (isPlaying) {
      audio.pause();
    } else {
      audio.play();
    }
  };

  const togglePlaybackRate = () => {
    const rates = [1, 1.5, 2];
    const currentIndex = rates.indexOf(playbackRate);
    const nextRate = rates[(currentIndex + 1) % rates.length];
    setPlaybackRate(nextRate);
    if (audioRef.current) {
      audioRef.current.playbackRate = nextRate;
    }
  };

  const handleWaveformClick = (e: React.MouseEvent<HTMLDivElement>) => {
    const audio = audioRef.current;
    if (!audio || !audioDuration) return;

    const rect = e.currentTarget.getBoundingClientRect();
    const x = e.clientX - rect.left;
    const progress = x / rect.width;
    audio.currentTime = progress * audioDuration;
  };

  const formatTime = (seconds: number) => {
    const mins = Math.floor(seconds / 60);
    const secs = Math.floor(seconds % 60);
    return `${mins}:${secs.toString().padStart(2, '0')}`;
  };

  const progress = audioDuration > 0 ? (currentTime / audioDuration) * 100 : 0;

  // Generate default waveform if not provided
  const displayWaveform = waveform.length > 0 
    ? waveform 
    : Array.from({ length: 30 }, () => Math.random() * 80 + 20);

  return (
    <div className={`flex items-center gap-3 p-3 rounded-xl ${isOwn ? 'bg-black/10' : 'bg-white/50'}`}>
      <audio ref={audioRef} src={audioUrl} preload="metadata" />

      {/* Play/Pause button */}
      <button
        onClick={togglePlay}
        className={`w-10 h-10 flex items-center justify-center rounded-full border-2 border-black transition-all ${
          isOwn 
            ? 'bg-white hover:bg-gray-100' 
            : 'bg-yellow-200 hover:bg-yellow-300'
        }`}
      >
        {isPlaying ? <Pause size={18} fill="currentColor" /> : <Play size={18} fill="currentColor" className="ml-0.5" />}
      </button>

      {/* Waveform */}
      <div 
        className="flex-1 flex items-center gap-0.5 h-8 cursor-pointer"
        onClick={handleWaveformClick}
      >
        {displayWaveform.map((height, index) => {
          const barProgress = (index / displayWaveform.length) * 100;
          const isActive = barProgress <= progress;
          
          return (
            <div
              key={index}
              className={`w-1 rounded-full transition-colors ${
                isActive 
                  ? isOwn ? 'bg-white' : 'bg-yellow-500' 
                  : isOwn ? 'bg-white/40' : 'bg-gray-300'
              }`}
              style={{ height: `${Math.max(4, height / 100 * 32)}px` }}
            />
          );
        })}
      </div>

      {/* Duration */}
      <span className={`text-xs font-mono min-w-[40px] text-right ${isOwn ? 'text-white' : 'text-gray-600'}`}>
        {formatTime(isPlaying ? currentTime : audioDuration)}
      </span>

      <button
        onClick={togglePlaybackRate}
        className={`rounded-full border-2 border-black px-2 py-1 text-xs font-bold ${
          isOwn ? 'bg-white text-black hover:bg-gray-100' : 'bg-yellow-100 text-gray-800 hover:bg-yellow-200'
        }`}
        title="Playback speed"
      >
        {playbackRate}x
      </button>
    </div>
  );
};

export default VoicePlayer;
