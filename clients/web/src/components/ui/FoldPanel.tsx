import type { ReactNode } from 'react';
import { cn } from './GlassPrimitives';

interface FoldPanelProps {
  id: string;
  open: boolean;
  children: ReactNode;
  className?: string;
}

/** Opens in place with a smooth height change; its items then rise one after another (see .fold in index.css). */
export function FoldPanel({ id, open, children, className }: FoldPanelProps) {
  return (
    <div id={id} inert={!open} className={cn('fold', open && 'fold-open', className)}>
      <div className="fold-body">{children}</div>
    </div>
  );
}

interface FoldIconButtonProps {
  label: string;
  panelId: string;
  open: boolean;
  onToggle: () => void;
  /** Shows how many choices are active inside the closed panel. */
  activeCount?: number;
  children: ReactNode;
}

export function FoldIconButton({ label, panelId, open, onToggle, activeCount = 0, children }: FoldIconButtonProps) {
  return (
    <button
      type="button"
      onClick={onToggle}
      aria-label={label}
      aria-expanded={open}
      aria-controls={panelId}
      className={cn(
        'relative flex h-11 w-11 shrink-0 items-center justify-center rounded-2xl transition active:scale-95',
        open ? 'bg-[var(--pharos-amber-soft)] text-[var(--pharos-amber)]' : 'glass-pill'
      )}
    >
      {children}
      {activeCount > 0 && (
        <span className="ltr-value absolute -top-1 -end-1 flex h-4.5 min-w-4.5 items-center justify-center rounded-full bg-[var(--pharos-amber)] px-1 text-[10px] font-extrabold text-[#11100E]">
          {activeCount}
        </span>
      )}
    </button>
  );
}
