import { useState, type ReactNode } from 'react';
import { motion } from 'motion/react';
import { Activity, ArrowUpLeft, Sparkles } from 'lucide-react';
import { cn, StatusBadge } from './GlassPrimitives';
import { getWorkspaceTheme } from '../../lib/workspaceTheme';
import type { LiveOpsAlert, WorkspaceSummary } from '../../lib/api';

interface TactileMetricCardProps {
  title: string;
  value: string | number;
  subtitle: string;
  percent: number;
  accentColor: string;
  icon: ReactNode;
  badgeText?: string;
}

/** Directly inspired by Ref-4 Light Depth & Ref-1 Neo-Tactile KPI Cards */
export function TactileMetricCard({
  title,
  value,
  subtitle,
  percent,
  accentColor,
  icon,
  badgeText,
}: TactileMetricCardProps) {
  const pct = Math.min(100, Math.max(4, Math.round(percent)));
  const r = 19;
  const circ = 2 * Math.PI * r;
  const offset = circ - (pct / 100) * circ;

  return (
    <motion.div
      initial={{ opacity: 0, y: 12 }}
      animate={{ opacity: 1, y: 0 }}
      whileHover={{ y: -3 }}
      transition={{ duration: 0.25 }}
      className="glass-panel relative overflow-hidden rounded-[1.6rem] p-5 pe-6"
    >
      {/* Colored Vertical Side Accent Strip (Ref-4 Signature) */}
      <span
        aria-hidden="true"
        className="pointer-events-none absolute top-5 bottom-5 end-0 w-1.5 rounded-s-full"
        style={{ backgroundColor: accentColor, boxShadow: `0 0 18px ${accentColor}88` }}
      />

      <div className="flex items-start justify-between gap-3">
        <div
          className="flex h-10 w-10 items-center justify-center rounded-2xl border border-[var(--glass-border)]"
          style={{ backgroundColor: `${accentColor}1f`, color: accentColor }}
        >
          {icon}
        </div>

        {/* Circular Progress Ring (Ref-4 Signature) */}
        <div className="relative h-12 w-12 shrink-0">
          <svg className="h-12 w-12 -rotate-90" viewBox="0 0 46 46">
            <circle cx="23" cy="23" r={r} fill="none" stroke="var(--glass-border)" strokeWidth="3.5" />
            <motion.circle
              cx="23"
              cy="23"
              r={r}
              fill="none"
              stroke={accentColor}
              strokeWidth="3.5"
              strokeLinecap="round"
              strokeDasharray={circ}
              initial={{ strokeDashoffset: circ }}
              animate={{ strokeDashoffset: offset }}
              transition={{ duration: 0.7, ease: [0.22, 1, 0.36, 1] }}
            />
          </svg>
          <span className="ltr-value absolute inset-0 flex items-center justify-center text-[10px] font-extrabold">
            {badgeText ?? `${pct}%`}
          </span>
        </div>
      </div>

      <div className="mt-4">
        <div className="text-xs font-semibold text-[var(--text-secondary)]">{title}</div>
        <div className="ltr-value mt-1 text-2xl font-extrabold tracking-tight">{value}</div>
        <div className="mt-1 text-[11px] text-[var(--text-muted)]">{subtitle}</div>
      </div>
    </motion.div>
  );
}

interface BarDatum {
  label: string;
  value: number;
  sublabel?: string;
  color: string;
}

/** Animated Glass Bar Chart inspired by Ref-2, Ref-3, and Ref-4 */
export function VelocityBarChart({ title, subtitle, data }: { title: string; subtitle: string; data: BarDatum[] }) {
  const [hovered, setHovered] = useState<number | null>(null);
  const maxVal = Math.max(1, ...data.map((d) => d.value));

  return (
    <div className="glass-panel flex flex-col justify-between rounded-[1.8rem] p-5">
      <div className="flex items-start justify-between gap-3">
        <div>
          <h3 className="text-base font-extrabold">{title}</h3>
          <p className="mt-0.5 text-xs text-[var(--text-muted)]">{subtitle}</p>
        </div>
        <span className="glass-pill ltr-value rounded-full px-3 py-1 text-[11px] font-bold text-[var(--pharos-amber)]">
          Live Metrics
        </span>
      </div>

      <div className="mt-6 flex h-48 items-end justify-between gap-3 px-2 pt-8">
        {data.map((bar, idx) => {
          const heightPct = Math.max(14, Math.round((bar.value / maxVal) * 100));
          const isHot = hovered === idx;
          return (
            <div
              key={bar.label}
              onMouseEnter={() => setHovered(idx)}
              onMouseLeave={() => setHovered(null)}
              className="group relative flex h-full flex-1 flex-col items-center justify-end gap-2"
            >
              {/* Floating Glass Tooltip (Ref-3 & Ref-4) */}
              <div
                className={cn(
                  'glass-panel-strong pointer-events-none absolute -top-2 z-10 whitespace-nowrap rounded-xl px-2.5 py-1 text-[11px] font-bold transition-all duration-150',
                  isHot ? 'scale-100 opacity-100' : 'scale-95 opacity-0'
                )}
              >
                <span className="ltr-value">{bar.value}</span>
                {bar.sublabel ? <span className="ms-1 text-[var(--text-muted)]">{bar.sublabel}</span> : null}
              </div>

              <div className="flex h-full w-full items-end justify-center">
                <motion.div
                  initial={{ height: '10%' }}
                  animate={{ height: `${heightPct}%` }}
                  transition={{ duration: 0.6, delay: idx * 0.05, ease: [0.22, 1, 0.36, 1] }}
                  className="relative w-full max-w-[44px] overflow-hidden rounded-2xl border border-white/15 transition-transform duration-200 group-hover:scale-[1.04]"
                  style={{
                    background: `linear-gradient(180deg, ${bar.color} 0%, ${bar.color}44 100%)`,
                    boxShadow: isHot ? `0 12px 26px -6px ${bar.color}88` : `0 6px 16px -8px ${bar.color}55`,
                  }}
                >
                  <div className="absolute inset-x-0 top-0 h-1/3 bg-gradient-to-b from-white/30 to-transparent" />
                </motion.div>
              </div>
              <span className="truncate text-[11px] font-semibold text-[var(--text-secondary)]">{bar.label}</span>
            </div>
          );
        })}
      </div>
    </div>
  );
}

interface DonutSegment {
  label: string;
  value: number;
  color: string;
}

/** Workspace Distribution Ring Chart inspired by Ref-3 Expense Split */
export function SplitDonutChart({
  title,
  centerValue,
  centerLabel,
  segments,
}: {
  title: string;
  centerValue: string;
  centerLabel: string;
  segments: DonutSegment[];
}) {
  const total = segments.reduce((sum, s) => sum + s.value, 0);
  const safeTotal = total > 0 ? total : segments.length;
  const r = 46;
  const circ = 2 * Math.PI * r;
  let runningOffset = 0;

  return (
    <div className="glass-panel flex flex-col justify-between rounded-[1.8rem] p-5">
      <div className="flex items-center justify-between">
        <h3 className="text-base font-extrabold">{title}</h3>
        <span className="text-[11px] text-[var(--text-muted)]">3 Workspaces</span>
      </div>

      <div className="mt-4 flex flex-col items-center gap-5 sm:flex-row">
        <div className="relative h-36 w-36 shrink-0">
          <svg className="h-36 w-36 -rotate-90" viewBox="0 0 120 120">
            <circle cx="60" cy="60" r={r} fill="none" stroke="var(--glass-border)" strokeWidth="14" />
            {segments.map((seg) => {
              const weight = total > 0 ? seg.value : 1;
              const segLen = (weight / safeTotal) * circ;
              const dash = `${Math.max(4, segLen - 4)} ${circ}`;
              const offset = -runningOffset;
              runningOffset += segLen;
              return (
                <circle
                  key={seg.label}
                  cx="60"
                  cy="60"
                  r={r}
                  fill="none"
                  stroke={seg.color}
                  strokeWidth="14"
                  strokeLinecap="round"
                  strokeDasharray={dash}
                  strokeDashoffset={offset}
                />
              );
            })}
          </svg>
          <div className="absolute inset-0 flex flex-col items-center justify-center text-center">
            <span className="ltr-value text-xl font-extrabold">{centerValue}</span>
            <span className="text-[10px] font-semibold text-[var(--text-muted)]">{centerLabel}</span>
          </div>
        </div>

        <div className="w-full space-y-2.5">
          {segments.map((seg) => {
            const pct = total > 0 ? Math.round((seg.value / total) * 100) : 33;
            return (
              <div key={seg.label} className="flex items-center justify-between text-xs">
                <div className="flex items-center gap-2">
                  <span className="h-3 w-1.5 rounded-full" style={{ backgroundColor: seg.color }} />
                  <span className="font-semibold text-[var(--text-secondary)]">{seg.label}</span>
                </div>
                <div className="ltr-value font-extrabold">
                  {seg.value} <span className="text-[10px] font-medium text-[var(--text-muted)]">({pct}%)</span>
                </div>
              </div>
            );
          })}
        </div>
      </div>
    </div>
  );
}

/** Prismatic Luxury Workspace Card inspired by Ref-2 Company Cards & Ref-3 Stacked Wallet Cards */
export function PrismaticWorkspaceCard({
  ws,
  isDark,
  onOpenTab,
}: {
  ws: WorkspaceSummary;
  isDark: boolean;
  onOpenTab: (tab: 'leads' | 'deals' | 'connections') => void;
}) {
  const theme = getWorkspaceTheme(ws.slug);

  return (
    <motion.div
      initial={{ opacity: 0, y: 14 }}
      animate={{ opacity: 1, y: 0 }}
      whileHover={{ y: -4 }}
      transition={{ duration: 0.25 }}
      onClick={() => onOpenTab('leads')}
      className="relative cursor-pointer overflow-hidden rounded-[1.8rem] border p-5 transition-shadow duration-200"
      style={{
        background: isDark ? theme.cardGradientDark : theme.cardGradientLight,
        borderColor: theme.borderGlow,
        boxShadow: theme.shadowGlow,
      }}
    >
      {/* Diagonal Gloss Specular Reflection */}
      <div
        aria-hidden="true"
        className="pointer-events-none absolute -top-12 -start-12 h-36 w-56 rotate-[-18deg] rounded-full opacity-25 blur-2xl"
        style={{ backgroundColor: theme.accent }}
      />

      <div className="relative flex items-start justify-between gap-2">
        <div>
          <div className="flex items-center gap-2">
            <span
              className="ltr-value rounded-full px-2.5 py-0.5 text-[10px] font-extrabold tracking-wide"
              style={{ backgroundColor: theme.accent, color: theme.accentText }}
            >
              /{ws.slug}
            </span>
            <StatusBadge
              status={ws.sendingPaused ? 'Paused' : 'Ready'}
              label={ws.sendingPaused ? 'متوقف' : 'معزول ونشط'}
            />
          </div>
          <h4 className="mt-2.5 text-lg font-extrabold">{ws.nameAr}</h4>
          <p className="mt-1 line-clamp-2 text-xs leading-relaxed text-[var(--text-secondary)]">{ws.descriptionAr}</p>
        </div>
        <span className="glass-pill flex h-8 w-8 shrink-0 items-center justify-center rounded-xl">
          <ArrowUpLeft className="h-4 w-4" />
        </span>
      </div>

      <div className="relative mt-5 grid grid-cols-3 gap-2 rounded-2xl border border-[var(--glass-border)] bg-black/10 p-3 text-center backdrop-blur-md">
        <div>
          <div className="ltr-value text-base font-extrabold">{ws.leadsCount}</div>
          <div className="text-[10px] font-semibold text-[var(--text-secondary)]">Leads</div>
        </div>
        <div className="border-x border-[var(--glass-border)]">
          <div className="ltr-value text-base font-extrabold">{ws.openDealsCount}</div>
          <div className="text-[10px] font-semibold text-[var(--text-secondary)]">صفقات</div>
        </div>
        <div>
          <div className="ltr-value text-base font-extrabold">{ws.connectedAccountsCount}</div>
          <div className="text-[10px] font-semibold text-[var(--text-secondary)]">سوشيال</div>
        </div>
      </div>

      <div className="relative mt-3.5 flex gap-2" onClick={(e) => e.stopPropagation()}>
        <button
          onClick={() => onOpenTab('leads')}
          className="flex-1 rounded-xl py-2 text-[11px] font-extrabold shadow-sm transition hover:brightness-110"
          style={{ backgroundColor: theme.accent, color: theme.accentText }}
        >
          الـ Leads
        </button>
        <button
          onClick={() => onOpenTab('deals')}
          className="glass-pill flex-1 rounded-xl py-2 text-[11px] font-bold"
        >
          الصفقات
        </button>
        <button
          onClick={() => onOpenTab('connections')}
          className="glass-pill flex-1 rounded-xl py-2 text-[11px] font-bold"
        >
          السوشيال
        </button>
      </div>
    </motion.div>
  );
}

/** Floating 3D AI Avatar Executive Widget (Transparent Robot + Cyan AI Halo) */
export function FloatingAvatarWidget({
  totalLeads,
  openDeals,
  liveAlerts,
}: {
  totalLeads: number;
  openDeals: number;
  liveAlerts: LiveOpsAlert[];
}) {
  return (
    <div className="glass-panel-strong relative flex flex-col justify-between overflow-hidden rounded-[2rem] p-5">
      {/* Subtle AI Cyan Ambient Halo — Strictly for AI presence */}
      <div
        aria-hidden="true"
        className="pointer-events-none absolute -top-12 left-1/2 h-44 w-44 -translate-x-1/2 rounded-full opacity-30 blur-3xl"
        style={{ background: 'var(--ai-cyan)' }}
      />

      <div className="relative flex items-center justify-between">
        <div className="flex items-center gap-2">
          <span className="ai-pulse-ring flex h-8 w-8 items-center justify-center rounded-xl bg-[var(--ai-cyan)]/15 text-[var(--ai-cyan)]">
            <Sparkles className="h-4 w-4" />
          </span>
          <div>
            <h3 className="text-sm font-extrabold">مساعد PHAROSLINE الذكي</h3>
            <p className="text-[10px] text-[var(--text-muted)]">AI Avatar · التقرير التنفيذي الحي</p>
          </div>
        </div>
        <span className="ai-pulse-ring inline-flex items-center gap-1 rounded-full bg-[var(--ai-cyan)]/15 px-2.5 py-0.5 text-[10px] font-bold text-[var(--ai-cyan)]">
          <Activity className="h-3 w-3" />
          جاهز
        </span>
      </div>

      <div className="relative my-3 flex items-center justify-center">
        <motion.img
          src="/assets/pharos-avatar-clean.png"
          alt="PHAROSLINE AI Executive Avatar"
          animate={{ y: [0, -6, 0] }}
          transition={{ duration: 4.2, repeat: Infinity, ease: 'easeInOut' }}
          className="h-40 w-auto drop-shadow-[0_14px_24px_rgba(34,211,238,0.28)] select-none"
        />
      </div>

      <div className="relative space-y-2 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3.5 text-xs">
        <div className="font-bold">ملخص اليوم الفوري</div>
        <p className="leading-relaxed text-[var(--text-secondary)]">
          لديك الآن <span className="ltr-value font-extrabold text-[var(--pharos-amber)]">{totalLeads}</span> عميل محتمل و{' '}
          <span className="ltr-value font-extrabold text-emerald-400">{openDeals}</span> صفقة مفتوحة عبر المساحات الثلاث بتكلفة{' '}
          <span className="ltr-value font-extrabold text-emerald-400">$0</span>.
        </p>
        {liveAlerts[0] && (
          <div className="mt-1.5 rounded-xl border border-[var(--ai-cyan)]/25 bg-[var(--ai-cyan)]/10 px-2.5 py-1.5 text-[11px] text-[var(--ai-cyan)]">
            {liveAlerts[0].messageAr}
          </div>
        )}
      </div>
    </div>
  );
}
