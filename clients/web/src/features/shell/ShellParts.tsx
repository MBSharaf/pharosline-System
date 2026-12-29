import { Mic, MicOff, Moon, Sun } from 'lucide-react';
import { SlidingPill } from '../../components/motion/SlidingPill';
import { cn } from '../../components/ui/GlassPrimitives';
import type { ShellProps } from './navigation';

export function LiveDot({ connected }: { connected: boolean }) {
  return (
    <span
      role="img"
      aria-label={connected ? 'متصل لحظياً' : 'غير متصل'}
      title={connected ? 'متصل لحظياً' : 'غير متصل'}
      className={cn(
        'h-2 w-2 shrink-0 rounded-full',
        connected ? 'bg-[var(--ai-cyan)] shadow-[0_0_8px_var(--ai-cyan)]' : 'bg-[var(--text-muted)]',
      )}
    />
  );
}

export function MicButton({ listening, onToggleMic, className }: Pick<ShellProps, 'listening' | 'onToggleMic'> & { className: string }) {
  const label = listening ? 'اقفل المكالمة مع فيروز' : 'كلّم فيروز';
  return (
    <button
      type="button"
      onClick={onToggleMic}
      aria-label={label}
      title={label}
      aria-pressed={listening}
      className={cn(className, listening && 'ai-pulse-ring bg-[var(--ai-cyan)] text-[#0B0A09]')}
    >
      {listening ? <Mic className="h-4.5 w-4.5" /> : <MicOff className="h-4.5 w-4.5" />}
    </button>
  );
}

const segment = (active: boolean) =>
  cn(
    'flex flex-1 items-center justify-center gap-2 rounded-full py-2 text-xs font-bold transition',
    active ? 'text-[var(--on-solid)]' : 'text-[var(--text-secondary)]',
  );

type PreferenceProps = Pick<ShellProps, 'lang' | 'isDark' | 'onToggleTheme' | 'onToggleLang'>;

export function PreferenceSwitches({ lang, isDark, onToggleTheme, onToggleLang }: PreferenceProps) {
  const ar = lang === 'ar';
  return (
    <div className="space-y-2">
      <div role="group" aria-label={ar ? 'المظهر' : 'Appearance'} className="nav-pill-track relative isolate flex gap-1 rounded-full p-1">
        <SlidingPill />
        <button type="button" onClick={() => !isDark && onToggleTheme()} aria-pressed={isDark} className={segment(isDark)}>
          <Moon className="h-3.5 w-3.5" /> {ar ? 'داكن' : 'Dark'}
        </button>
        <button type="button" onClick={() => isDark && onToggleTheme()} aria-pressed={!isDark} className={segment(!isDark)}>
          <Sun className="h-3.5 w-3.5" /> {ar ? 'فاتح' : 'Light'}
        </button>
      </div>
      <div role="group" aria-label={ar ? 'اللغة' : 'Language'} className="nav-pill-track relative isolate flex gap-1 rounded-full p-1">
        <SlidingPill />
        <button type="button" onClick={() => !ar && onToggleLang()} aria-pressed={ar} className={segment(ar)}>
          عربي
        </button>
        <button type="button" onClick={() => ar && onToggleLang()} aria-pressed={!ar} className={segment(!ar)}>
          English
        </button>
      </div>
    </div>
  );
}
