import type { ReactNode } from 'react';
import { RollingNumber } from '../motion/RollingNumber';

interface TactileMetricCardProps {
  title: string;
  value: string | number;
  subtitle: string;
  accentColor: string;
  icon: ReactNode;
}

/** One number with its name. The accent only tints the icon. */
export function TactileMetricCard({ title, value, subtitle, accentColor, icon }: TactileMetricCardProps) {
  return (
    <div className="rise-in glass-panel rounded-3xl p-4 md:p-4">
      <div className="flex items-start justify-between gap-2">
        <div className="text-xs text-[var(--text-secondary)]">{title}</div>
        <span
          className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl"
          style={{
            backgroundColor: `color-mix(in srgb, ${accentColor} 16%, transparent)`,
            color: `color-mix(in srgb, ${accentColor} 60%, var(--text-primary))`,
          }}
        >
          {icon}
        </span>
      </div>
      <div className="figure ltr-value mt-2 w-fit text-4xl tracking-tight"><RollingNumber value={value} /></div>
      <div className="mt-1 text-xs text-[var(--text-muted)]">{subtitle}</div>
    </div>
  );
}
