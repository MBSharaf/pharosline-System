import { useEffect, useId, useRef, useState, type ReactNode } from 'react';
import { cn } from './GlassPrimitives';

interface PopoverProps {
  label: string;
  /** The button's content; it receives the open state, for example to turn an arrow. */
  trigger: (open: boolean) => ReactNode;
  triggerClassName: string;
  panelClassName?: string;
  children: (close: () => void) => ReactNode;
}

/** A button with a panel under it. Closes on Escape, on a press outside, and when an item calls close(). */
export function Popover({ label, trigger, triggerClassName, panelClassName, children }: PopoverProps) {
  const [open, setOpen] = useState(false);
  const rootRef = useRef<HTMLDivElement>(null);
  const buttonRef = useRef<HTMLButtonElement>(null);
  const panelId = useId();

  useEffect(() => {
    if (!open) return;
    const onPointerDown = (event: PointerEvent) => {
      if (!rootRef.current?.contains(event.target as Node)) setOpen(false);
    };
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key !== 'Escape') return;
      setOpen(false);
      buttonRef.current?.focus();
    };
    document.addEventListener('pointerdown', onPointerDown);
    document.addEventListener('keydown', onKeyDown);
    return () => {
      document.removeEventListener('pointerdown', onPointerDown);
      document.removeEventListener('keydown', onKeyDown);
    };
  }, [open]);

  return (
    <div ref={rootRef} className="relative">
      <button
        ref={buttonRef}
        type="button"
        onClick={() => setOpen((value) => !value)}
        aria-label={label}
        title={label}
        aria-expanded={open}
        aria-controls={panelId}
        className={triggerClassName}
      >
        {trigger(open)}
      </button>
      {open && (
        <div id={panelId} className={cn('popover rise-in absolute top-full end-0 z-50 mt-2 w-72 rounded-3xl p-2', panelClassName)}>
          {children(() => setOpen(false))}
        </div>
      )}
    </div>
  );
}
