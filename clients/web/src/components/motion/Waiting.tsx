import type { CSSProperties } from 'react';
import { cn } from '../ui/GlassPrimitives';

export function Waiting({ label = 'جاري التحميل...', className }: { label?: string; className?: string }) {
  return (
    <div role="status" className={cn('flex flex-col items-center justify-center gap-4 py-16 text-sm text-[var(--text-secondary)]', className)}>
      <span aria-hidden="true" className="flex gap-2">
        {[0, 1, 2].map((i) => (
          <span key={i} className="wait-dot" style={{ '--i': i } as CSSProperties} />
        ))}
      </span>
      {label}
    </div>
  );
}
