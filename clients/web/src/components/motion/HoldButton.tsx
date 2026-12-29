import { useRef, useState, type ReactNode } from 'react';
import { haptic } from '../../lib/haptics';
import { cn } from '../ui/GlassPrimitives';

const HOLD_MS = 900;

/** For actions that must not happen by a stray tap: keep the finger down until the button fills. A keyboard press confirms at once. */
export function HoldButton({ onConfirm, hint, className, children }: { onConfirm: () => void; hint: string; className?: string; children: ReactNode }) {
  const timer = useRef<number | undefined>(undefined);
  const [holding, setHolding] = useState(false);

  const release = () => {
    window.clearTimeout(timer.current);
    setHolding(false);
  };
  const press = () => {
    setHolding(true);
    timer.current = window.setTimeout(() => {
      setHolding(false);
      haptic('hold');
      onConfirm();
    }, HOLD_MS);
  };

  return (
    <button
      type="button"
      title={hint}
      data-holding={holding ? '' : undefined}
      onPointerDown={(event) => event.button === 0 && press()}
      onPointerUp={release}
      onPointerLeave={release}
      onPointerCancel={release}
      onContextMenu={(event) => event.preventDefault()}
      // Keyboards and screen readers send a click that no pointer made
      onClick={(event) => event.detail === 0 && onConfirm()}
      className={cn('relative isolate overflow-hidden', className)}
    >
      <span aria-hidden="true" className="hold-fill -z-10" />
      {children}
    </button>
  );
}
