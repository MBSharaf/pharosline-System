import { useRef, useState, type ReactNode } from 'react';
import { createPortal } from 'react-dom';
import { cn } from '../ui/GlassPrimitives';
import { useSlideAway, type SlideTo } from './useSlideAway';

interface SheetProps {
  /** Read out by screen readers when it opens. */
  label: string;
  onClose: () => void;
  /** On a computer it slides in from the side instead of opening in the middle. */
  side?: boolean;
  /** Only its own buttons may close it, for example while it shows something that will not be shown again. */
  locked?: boolean;
  className?: string;
  children: (close: () => void) => ReactNode;
}

/**
 * On a phone it comes up from the bottom and is pulled down to close; on a computer it is a dialog or a side panel.
 * Once something has been typed, a stray swipe or press outside no longer closes it.
 */
export function Sheet({ label, onClose, side = false, locked = false, className, children }: SheetProps) {
  const [to] = useState<SlideTo>(() => {
    if (window.matchMedia('(width < 64rem)').matches) return 'down';
    if (!side) return 'center';
    return document.documentElement.dir === 'rtl' ? 'left' : 'right';
  });
  const typed = useRef(false);
  const { panelRef, backdropRef, close, dismiss, dragProps } = useSlideAway(to, onClose, () => !locked && !typed.current);

  return createPortal(
    <div className={cn('fixed inset-0 z-50 flex items-end justify-center', side ? 'lg:items-stretch lg:justify-end' : 'lg:items-center lg:p-6')}>
      <div ref={backdropRef} className="absolute inset-0 touch-none bg-black/60" onClick={dismiss} />
      <section
        ref={panelRef}
        tabIndex={-1}
        role="dialog"
        aria-modal="true"
        aria-label={label}
        onInput={() => {
          typed.current = true;
        }}
        className={cn(
          'sheet glass-panel-strong relative flex max-h-[calc(100dvh-var(--safe-top)-1.5rem)] w-full max-w-lg flex-col overflow-hidden rounded-t-[2rem] outline-none',
          side ? 'lg:h-full lg:max-h-none lg:rounded-none' : 'lg:max-h-[90vh] lg:rounded-3xl',
          className,
        )}
      >
        <div {...dragProps} className="flex shrink-0 touch-none justify-center py-3 lg:hidden">
          <span aria-hidden="true" className="h-1 w-10 rounded-full bg-[var(--glass-border-strong)]" />
        </div>
        <div className="min-h-0 flex-1 overflow-y-auto overscroll-contain px-4 pb-[calc(1.5rem+var(--safe-bottom))] lg:p-6">{children(() => close())}</div>
      </section>
    </div>,
    document.body,
  );
}
