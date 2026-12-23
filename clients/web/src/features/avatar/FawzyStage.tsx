import { useEffect, useRef, useState } from 'react';
import { motion } from 'motion/react';
import { FileText, MessageSquare, Mic, Square, X } from 'lucide-react';
import { FawzyCharacterRig, type FawzyMood } from './FawzyCharacterRig';

interface FawzyStageProps {
  mood: FawzyMood;
  listening: boolean;
  speaking: boolean;
  caption: string;
  error: string | null;
  pendingCount: number;
  onMic: () => void;
  onBrief: () => void;
  onChat: () => void;
  onClose: () => void;
}

/** Fawzy on a phone: he takes the whole screen, with one large button to talk to him. */
export function FawzyStage({ mood, listening, speaking, caption, error, pendingCount, onMic, onBrief, onChat, onClose }: FawzyStageProps) {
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

  const micLabel = speaking ? 'وقّف كلام فيروز' : listening ? 'اقفل المايك' : 'اتكلم مع فيروز';
  const MicIcon = speaking ? Square : Mic;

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
        <span className="text-base font-extrabold">فيروز</span>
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
          onClick={onMic}
          aria-label={micLabel}
          className={`flex h-19 w-19 items-center justify-center rounded-full shadow-xl transition active:scale-95 ${
            listening && !speaking ? 'bg-[var(--ai-cyan)] text-[#0B0A09]' : 'bg-[var(--pharos-amber)] text-[#11100E]'
          }`}
        >
          <MicIcon className="h-8 w-8" />
        </button>
        <button onClick={onChat} aria-label="المحادثة" className="glass-pill relative flex h-13 w-13 items-center justify-center rounded-full">
          <MessageSquare className="h-5 w-5" />
          {pendingCount > 0 && <span className="absolute end-1 top-1 h-2.5 w-2.5 rounded-full bg-[var(--pharos-amber)]" />}
        </button>
      </div>
    </motion.div>
  );
}
