import type { ReactNode } from 'react';
import { motion } from 'motion/react';
import { clsx } from 'clsx';
import { twMerge } from 'tailwind-merge';

export function cn(...inputs: Array<string | undefined | null | false>) {
  return twMerge(clsx(inputs));
}

interface GlassCardProps {
  children: ReactNode;
  className?: string;
  accentColor?: string;
  strong?: boolean;
  onClick?: () => void;
}

/**
 * Inspired by Ref-1 (Neo-Tactile), Ref-2 (Frosted Cards), and Ref-4 (Side Accent Strip)
 * strictly bound to PHAROSLINE Design Tokens.
 */
export function GlassCard({ children, className, accentColor, strong, onClick }: GlassCardProps) {
  return (
    <motion.div
      initial={{ opacity: 0, y: 10 }}
      animate={{ opacity: 1, y: 0 }}
      transition={{ duration: 0.28, ease: [0.22, 1, 0.36, 1] }}
      onClick={onClick}
      className={cn(
        'relative overflow-hidden rounded-3xl p-5 transition-all duration-200',
        strong ? 'glass-panel-strong' : 'glass-panel',
        onClick && 'cursor-pointer hover:-translate-y-0.5 hover:border-[var(--pharos-amber)]/40',
        className
      )}
    >
      {accentColor && (
        <span
          aria-hidden="true"
          className="pointer-events-none absolute top-5 bottom-5 start-0 w-1 rounded-e-full"
          style={{ backgroundColor: accentColor, boxShadow: `0 0 14px ${accentColor}66` }}
        />
      )}
      {children}
    </motion.div>
  );
}

interface StatusBadgeProps {
  status: string;
  label?: string;
}

export function StatusBadge({ status, label }: StatusBadgeProps) {
  const normalized = status.toLowerCase();
  const styles =
    normalized === 'connected' || normalized === 'ready' || normalized === 'healthy'
      ? 'bg-emerald-500/15 text-emerald-400 border-emerald-500/30'
      : normalized === 'expired' || normalized === 'warning' || normalized === 'reconnecting'
        ? 'bg-amber-500/15 text-amber-400 border-amber-500/30'
        : normalized === 'error' || normalized === 'critical' || normalized === 'paused'
          ? 'bg-red-500/15 text-red-400 border-red-500/30'
          : 'bg-[var(--glass-surface-subtle)] text-[var(--text-secondary)] border-[var(--glass-border)]';

  const dot =
    normalized === 'connected' || normalized === 'ready' || normalized === 'healthy'
      ? 'bg-emerald-400'
      : normalized === 'expired' || normalized === 'warning'
        ? 'bg-amber-400'
        : normalized === 'error' || normalized === 'critical' || normalized === 'paused'
          ? 'bg-red-400'
          : 'bg-[var(--text-muted)]';

  return (
    <span className={cn('inline-flex items-center gap-1.5 rounded-full border px-2.5 py-1 text-xs font-semibold', styles)}>
      <span className={cn('h-1.5 w-1.5 rounded-full', dot)} />
      {label ?? status}
    </span>
  );
}

interface MetricRingProps {
  value: number;
  max?: number;
  label: string;
  color?: string;
}

/** Circular progress ring inspired by Ref-4 Light Depth */
export function MetricRing({ value, max = 100, label, color = 'var(--pharos-amber)' }: MetricRingProps) {
  const pct = Math.min(100, Math.max(0, Math.round((value / max) * 100)));
  const r = 20;
  const c = 2 * Math.PI * r;
  const offset = c - (pct / 100) * c;

  return (
    <div className="flex flex-col items-center gap-1.5">
      <div className="relative h-14 w-14">
        <svg className="h-14 w-14 -rotate-90" viewBox="0 0 48 48">
          <circle cx="24" cy="24" r={r} fill="none" stroke="var(--glass-border)" strokeWidth="4" />
          <circle
            cx="24"
            cy="24"
            r={r}
            fill="none"
            stroke={color}
            strokeWidth="4"
            strokeLinecap="round"
            strokeDasharray={c}
            strokeDashoffset={offset}
          />
        </svg>
        <span className="ltr-value absolute inset-0 flex items-center justify-center text-xs font-bold">
          {pct}%
        </span>
      </div>
      <span className="text-center text-[11px] font-medium text-[var(--text-secondary)]">{label}</span>
    </div>
  );
}
