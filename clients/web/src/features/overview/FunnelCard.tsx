import type { MonthFunnel } from '../../lib/api';
import { RollingNumber } from '../../components/motion/RollingNumber';
import { cn } from '../../components/ui/GlassPrimitives';

const TICKS = 18;

/** This month from sent pitch to won deal. Each gauge is measured against the largest of the three. */
export function FunnelCard({ month }: { month: MonthFunnel }) {
  const steps = [
    { label: 'عروض اتبعتت', value: month.pitchesSent, color: 'var(--text-muted)' },
    { label: 'عملاء ردوا', value: month.conversationsWithReply, color: 'var(--pharos-amber)' },
    { label: 'صفقات كسبناها', value: month.dealsWon, color: 'var(--solid)' },
  ];
  const peak = Math.max(1, ...steps.map((step) => step.value));
  const closed = month.dealsWon + month.dealsLost;
  const monthName = new Date(`${month.monthCairo}-01T00:00:00`).toLocaleDateString('ar-EG-u-nu-latn', { month: 'long', year: 'numeric' });

  return (
    <section aria-label="خط العروض" className="glass-panel rise-in rounded-[1.75rem] max-xl:self-start p-4 md:p-6">
      <div className="flex items-center justify-between gap-3">
        <h2 className="text-xl">خط العروض</h2>
        <span className="text-xs text-[var(--text-secondary)]">{monthName}</span>
      </div>
      <div className="mt-4 grid grid-cols-3 gap-2">
        {steps.map((step) => {
          const filled = Math.ceil((step.value / peak) * TICKS);
          return (
            <div key={step.label} className="border-s ps-3" style={{ borderColor: step.color }}>
              <div className="text-xs text-[var(--text-secondary)] md:text-xs">{step.label}</div>
              <div className="figure ltr-value w-fit text-4xl"><RollingNumber value={step.value} /></div>
              <div aria-hidden="true" className="mt-4 flex h-10 justify-between pe-2">
                {Array.from({ length: TICKS }, (_, tick) => (
                  <span
                    key={tick}
                    className={cn('w-px', tick % 2 === 1 && 'max-sm:hidden')}
                    style={{ backgroundColor: tick < filled ? step.color : 'var(--glass-border)' }}
                  />
                ))}
              </div>
            </div>
          );
        })}
      </div>
      <p className="mt-4 text-xs text-[var(--text-muted)]">
        {closed > 0
          ? `نسبة الفوز ${Math.round((month.dealsWon / closed) * 100)}% من ${closed} صفقة اتقفلت الشهر ده`
          : 'لسه مفيش صفقات اتقفلت الشهر ده'}
      </p>
    </section>
  );
}
