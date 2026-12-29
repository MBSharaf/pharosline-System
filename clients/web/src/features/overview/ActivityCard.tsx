import { useState, type CSSProperties } from 'react';
import { ChevronDown, Users, Wallet } from 'lucide-react';
import { RollingNumber } from '../../components/motion/RollingNumber';
import { cn } from '../../components/ui/GlassPrimitives';
import type { AgencyPulse, PulseDay } from '../../lib/api';

const DAYS_IN_WEEK = 7;
const DAY_LETTERS = ['س', 'ح', 'ن', 'ث', 'ر', 'خ', 'ج'];
const DAY_NAMES = ['السبت', 'الأحد', 'الاثنين', 'الثلاثاء', 'الأربعاء', 'الخميس', 'الجمعة'];
const MIN_STEM_PCT = 6;
const STEM_RANGE_PCT = 72;

const sumLeads = (days: PulseDay[]) => days.reduce((sum, day) => sum + day.newLeads, 0);

/** Leads per day as a lollipop chart. Days still ahead show their due follow-ups as hollow dots. */
export function ActivityCard({ pulse, openPipelineValueEgp }: { pulse: AgencyPulse; openPipelineValueEgp: number }) {
  const [week, setWeek] = useState<'this' | 'last'>('this');
  const [picked, setPicked] = useState<string | null>(null);

  const lastWeek = pulse.days.slice(0, DAYS_IN_WEEK);
  const thisWeek = pulse.days.slice(DAYS_IN_WEEK);
  const days = week === 'this' ? thisWeek : lastWeek;
  const isAhead = (day: PulseDay) => day.dateCairo > pulse.todayCairo;
  const valueOf = (day: PulseDay) => (isAhead(day) ? day.dueFollowUps : day.newLeads);
  const peak = Math.max(1, ...days.map(valueOf));
  const selected = picked ?? (week === 'this' ? pulse.todayCairo : days[days.length - 1].dateCairo);

  // This week so far against the same days of last week
  const elapsed = thisWeek.filter((day) => !isAhead(day)).length;
  const total = sumLeads(days);
  const before = sumLeads(lastWeek.slice(0, elapsed));
  const change = week === 'this' && before > 0 ? Math.round(((total - before) / before) * 100) : null;
  const headline = change === null ? String(total) : `${change > 0 ? '+' : ''}${change}%`;
  let explanation = `${total} عميل جديد الأسبوع اللي فات`;
  if (week === 'this') explanation = `${total} عميل جديد الأسبوع ده، و${before} في نفس الأيام من الأسبوع اللي فات`;

  return (
    <section aria-label="حركة العملاء" className="glass-panel rise-in flex flex-col rounded-[1.75rem] p-4 md:p-6">
      <div className="flex items-center justify-between gap-3">
        <h2 className="flex items-center gap-3 text-xl whitespace-nowrap">
          <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-[var(--glass-surface-subtle)]">
            <Users className="h-4 w-4" />
          </span>
          حركة العملاء
        </h2>
        <span className="relative">
          <select
            aria-label="الأسبوع المعروض"
            value={week}
            onChange={(event) => {
              setWeek(event.target.value === 'last' ? 'last' : 'this');
              setPicked(null);
            }}
            className="h-10 cursor-pointer rounded-full border border-[var(--glass-border-strong)] bg-[var(--panel)] ps-4 pe-9 text-xs appearance-none"
          >
            <option value="this">الأسبوع ده</option>
            <option value="last">الأسبوع اللي فات</option>
          </select>
          <ChevronDown aria-hidden="true" className="pointer-events-none absolute top-3 end-3 h-4 w-4" />
        </span>
      </div>

      <div className="mt-4 grid flex-1 gap-4 sm:grid-cols-[minmax(0,2fr)_minmax(0,3fr)]">
        <div className="flex flex-col justify-end">
          <p className="mb-auto text-xs leading-relaxed text-[var(--text-secondary)] max-md:hidden">
            العملاء الجداد كل يوم في كل المشاريع، والمتابعات المستنياك في الأيام الجاية.
          </p>
          <div className="figure ltr-value w-fit text-4xl tracking-tight"><RollingNumber value={headline} /></div>
          <p className="mt-2 text-xs leading-relaxed text-[var(--text-secondary)]">{explanation}</p>
          <span className="mt-3 inline-flex w-fit items-center gap-2 rounded-full bg-[var(--glass-surface-subtle)] px-3 py-1.5 text-xs">
            <Wallet className="h-3.5 w-3.5" />
            صفقات مفتوحة بقيمة <span className="ltr-value font-bold">{openPipelineValueEgp.toLocaleString('en-US')} EGP</span>
          </span>
        </div>

        <div>
          <div className="grid h-52 grid-cols-7 gap-1">
            {days.map((day, index) => {
              const value = valueOf(day);
              const ahead = isAhead(day);
              const active = day.dateCairo === selected;
              const unit = ahead ? 'متابعة' : 'عميل';
              return (
                <button
                  key={day.dateCairo}
                  type="button"
                  onClick={() => setPicked(day.dateCairo)}
                  aria-pressed={active}
                  aria-label={`${DAY_NAMES[index]}: ${value} ${unit}`}
                  className={cn(
                    'flex min-w-0 flex-col items-center rounded-full transition-colors',
                    active && 'bg-linear-to-b from-transparent to-[var(--glass-surface-subtle)]',
                  )}
                >
                  <span className="relative w-full flex-1">
                    <span
                      className="absolute inset-x-0 bottom-1.5 flex flex-col items-center"
                      style={{ height: `${MIN_STEM_PCT + (value / peak) * STEM_RANGE_PCT}%` }}
                    >
                      {active && (
                        <span className="absolute bottom-full mb-2 rounded-full bg-[var(--solid)] px-2.5 py-1 text-xs whitespace-nowrap text-[var(--on-solid)]">
                          {value} {unit}
                        </span>
                      )}
                      <span
                        className={cn(
                          'h-2.5 w-2.5 shrink-0 rounded-full border-2',
                          ahead ? 'border-[var(--pharos-amber)]' : 'border-[var(--pharos-amber)] bg-[var(--pharos-amber)]',
                          active && !ahead && 'border-[var(--solid)] bg-[var(--solid)]',
                        )}
                      />
                      <span
                        className={cn('stem w-px flex-1', active ? 'bg-[var(--solid)]' : 'bg-[var(--glass-border-strong)]')}
                        style={{ '--i': index } as CSSProperties}
                      />
                    </span>
                  </span>
                  <span
                    className={cn(
                      'flex aspect-square w-full max-w-10 items-center justify-center rounded-full text-xs',
                      active
                        ? 'bg-[var(--solid)] font-bold text-[var(--on-solid)]'
                        : 'bg-[var(--glass-surface-subtle)] text-[var(--text-secondary)]',
                    )}
                  >
                    {DAY_LETTERS[index]}
                  </span>
                </button>
              );
            })}
          </div>
          <div className="mt-3 flex justify-end gap-4 text-xs text-[var(--text-muted)]">
            <span className="flex items-center gap-2">
              <span className="h-2 w-2 rounded-full bg-[var(--pharos-amber)]" /> عملاء جداد
            </span>
            {week === 'this' && (
              <span className="flex items-center gap-2">
                <span className="h-2 w-2 rounded-full border-2 border-[var(--pharos-amber)]" /> متابعات جاية
              </span>
            )}
          </div>
        </div>
      </div>
    </section>
  );
}
