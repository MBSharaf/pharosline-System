import { useEffect, useRef, useState } from 'react';
import { motion } from 'motion/react';
import { FileText, MessageSquare, Phone, PhoneOff, X } from 'lucide-react';
import { FawzyCharacterRig, type FawzyMood } from './FawzyCharacterRig';

interface FawzyStageProps {
  mood: FawzyMood;
  callStatus: 'idle' | 'connecting' | 'live' | 'reconnecting';
  caption: string;
  error: string | null;
  pendingCount: number;
  onCall: () => void;
  onBrief: () => void;
  onChat: () => void;
  onClose: () => void;
}

/** Fairouz on a phone: she takes the whole screen, with one large button to call her. */
export function FawzyStage({ mood, callStatus, caption, error, pendingCount, onCall, onBrief, onChat, onClose }: FawzyStageProps) {
  const floorRef = useRef<HTMLDivElement>(null);
  const [height, setHeight] = useState(0);

  // As tall as the free space allows; the layers have empty sides, so he may be wider than the screen's 459:560 box
  useEffect(() => {
    const floor = floorRef.current;
    if (!floor) return;
    const observer = new ResizeObserver(([entry]) => {
      const { width, height: free } = entry.contentRect;
      setHeight(Math.round(Math.min(free, width * 1.62)));
    });
    observer.observe(floor);
    return () => observer.disconnect();
  }, []);

  const inCall = callStatus !== 'idle';
  const status = { idle: '', connecting: 'بتتصل…', live: 'في مكالمة معاك', reconnecting: 'بترجع المكالمة…' }[callStatus];

  return (
    <motion.div
      role="dialog"
      aria-modal="true"
      aria-label="فيروز"
      initial={{ opacity: 0, scale: 0.94 }}
      animate={{ opacity: 1, scale: 1 }}
      exit={{ opacity: 0, scale: 0.94 }}
      transition={{ duration: 0.22, ease: [0.22, 1, 0.36, 1] }}
      className="fawzy-stage fixed inset-0 z-50 flex h-dvh flex-col overflow-hidden"
    >
      <div className="flex items-center justify-between px-4 pt-[calc(env(safe-area-inset-top)+12px)]">
        <button onClick={onClose} aria-label="اقفل" className="glass-pill flex h-11 w-11 items-center justify-center rounded-full">
          <X className="h-5 w-5" />
        </button>
        <span className="text-center">
          <span className="block text-base font-extrabold">فيروز</span>
          <span role="status" className="block min-h-4 text-[11px] text-[var(--text-secondary)]">{status}</span>
        </span>
        <span className="w-11" />
      </div>

      <p
        aria-live="polite"
        className={`mx-6 mt-2 line-clamp-3 min-h-[4.5rem] text-center text-sm font-bold leading-6 ${error ? 'text-[var(--amber-ink)]' : ''}`}
      >
        {error ?? caption}
      </p>

      <div ref={floorRef} dir="ltr" className="relative min-h-0 flex-1">
        {height > 0 && (
          <div className="absolute bottom-0 left-1/2 -translate-x-1/2">
            <FawzyCharacterRig mood={mood} facing="right" heightPx={height} />
          </div>
        )}
      </div>

      <div className="flex items-center justify-center gap-7 px-6 pb-[calc(env(safe-area-inset-bottom)+20px)] pt-4">
        <button onClick={onBrief} aria-label="تقرير اليوم" className="glass-pill flex h-13 w-13 items-center justify-center rounded-full">
          <FileText className="h-5 w-5" />
        </button>
        <button
          onClick={onCall}
          aria-label={inCall ? 'اقفل المكالمة' : 'اتصل بفيروز'}
          className={`flex h-19 w-19 items-center justify-center rounded-full shadow-xl transition active:scale-95 ${
            inCall ? 'bg-red-500 text-white' : 'bg-emerald-500 text-[#0B0A09]'
          }`}
        >
          {inCall ? <PhoneOff className="h-8 w-8" /> : <Phone className="h-8 w-8" />}
        </button>
        <button onClick={onChat} aria-label="المحادثة" className="glass-pill relative flex h-13 w-13 items-center justify-center rounded-full">
          <MessageSquare className="h-5 w-5" />
          {pendingCount > 0 && <span className="absolute end-1 top-1 h-2.5 w-2.5 rounded-full bg-[var(--pharos-amber)]" />}
        </button>
      </div>
    </motion.div>
  );
}
