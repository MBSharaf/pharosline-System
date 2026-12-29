import type { CSSProperties } from 'react';
import { ArrowUpLeft } from 'lucide-react';
import { RollingNumber } from '../../components/motion/RollingNumber';
import type { ExecutiveOverview } from '../../lib/api';
import type { WsTab } from '../workspaces/WorkspaceDetailPage';

const EVENING_HOUR = 17;
const NIGHT_HOUR = 20;
const MORNING_HOUR = 5;
const NOON_HOUR = 12;

function partOfDay() {
  const hour = Number(new Date().toLocaleString('en-GB', { timeZone: 'Africa/Cairo', hour: '2-digit' }));
  if (hour >= NIGHT_HOUR || hour < MORNING_HOUR) return 'night';
  if (hour >= EVENING_HOUR) return 'evening';
  return hour < NOON_HOUR ? 'morning' : 'day';
}

interface HomeHeroProps {
  overview: ExecutiveOverview;
  onOpenPending: () => void;
  onOpenInbox: () => void;
  onOpenPipeline: () => void;
  onSelectWorkspace: (slug: string, tab?: WsTab) => void;
}

/** The first thing on the screen is one number: how many things wait for the owner. Behind it, the lighthouse the company is named after. */
export function HomeHero({ overview, onOpenPending, onOpenInbox, onOpenPipeline, onSelectWorkspace }: HomeHeroProps) {
  const time = partOfDay();
  const { unreadInboxCount: unread, pendingOwnerDecisionsCount: pending, overdueFollowUpsCount: overdue, pulse } = overview;
  const waiting = unread + pending + overdue;
  const greeting = time === 'morning' ? 'صباح الخير يا ريس' : 'مساء الخير يا ريس';

  // A customer who answered comes before a decision, and a decision before a late follow-up
  let next = { label: 'شغّل الوكلاء', open: onOpenPipeline };
  if (unread > 0) next = { label: 'افتح الرسائل', open: onOpenInbox };
  else if (pending > 0) next = { label: 'خد القرارات', open: onOpenPending };
  else if (overdue > 0) next = { label: 'افتح المتابعات', open: () => onSelectWorkspace(pulse.followUps[0]?.workspaceSlug ?? 'pharosline', 'deals') };

  const facts = [
    { label: 'رسائل جديدة', value: unread },
    { label: 'قرارات', value: pending },
    { label: 'متابعات متأخرة', value: overdue },
  ];

  return (
    <section
      aria-label="محتاج منك إيه دلوقتي"
      data-time={time}
      className="pharos-scene -mx-(--gutter) -mt-[calc(4.25rem+var(--safe-top))] px-(--gutter) pt-[calc(5.25rem+var(--safe-top))] pb-6 lg:mx-0 lg:mt-0 lg:rounded-[2rem] lg:p-8"
    >
      <Lighthouse />
      <p className="text-sm text-[var(--text-secondary)]">{greeting}</p>
      <h1 className="mt-2">
        {waiting > 0 ? (
          <>
            <span className="figure ltr-value block w-fit text-7xl leading-none tracking-tight lg:text-8xl">
              <RollingNumber value={waiting} />
            </span>
            <Words text="حاجة مستنياك دلوقتي" className="mt-2 block text-xl" />
          </>
        ) : (
          <>
            <Words text="كله تمام" className="block text-4xl leading-tight" />
            <Words text="مفيش حاجة مستنياك دلوقتي" className="mt-2 block text-sm text-[var(--text-secondary)]" />
          </>
        )}
      </h1>
      <div className="mt-6 flex flex-col gap-4 lg:mt-8 lg:flex-row lg:items-center">
        <button
          type="button"
          onClick={next.open}
          className="flex min-h-12 w-fit items-center gap-2 rounded-full bg-[var(--pharos-amber)] px-6 text-sm font-bold text-[#11100E]"
        >
          {next.label} <ArrowUpLeft className="h-4 w-4 ltr:rotate-90" />
        </button>
        <dl className="glass-layer grid grid-cols-3 rounded-3xl py-4 lg:w-96">
          {facts.map((fact) => (
            <div key={fact.label} className="flex flex-col-reverse border-s border-[var(--glass-border-strong)] px-4 first:border-s-0">
              <dt className="text-xs text-[var(--text-secondary)]">{fact.label}</dt>
              <dd className="figure ltr-value w-fit text-xl">
                <RollingNumber value={fact.value} />
              </dd>
            </div>
          ))}
        </dl>
      </div>
    </section>
  );
}

function Words({ text, className }: { text: string; className: string }) {
  return (
    <span className={className}>
      {text.split(' ').map((word, index) => (
        <span key={word}>
          <span className="word" style={{ '--i': index } as CSSProperties}>
            {word}
          </span>{' '}
        </span>
      ))}
    </span>
  );
}

/** Drawn, not a photo: it follows the theme and weighs nothing. */
function Lighthouse() {
  return (
    <div aria-hidden="true" className="absolute inset-0 -z-10 overflow-hidden">
      <svg viewBox="0 0 400 90" preserveAspectRatio="none" className="absolute inset-x-[-5%] bottom-0 h-24 w-[110%]">
        <path className="pharos-sea" fill="var(--sea-far)" d="M-40 34q35-10 70 0t70 0 70 0 70 0 70 0 70 0 70 0V90H-40Z" />
        <path className="pharos-sea pharos-sea-near" fill="var(--sea-near)" d="M-40 58q28-9 56 0t56 0 56 0 56 0 56 0 56 0 56 0 56 0 56 0V90H-40Z" />
      </svg>
      <div className="absolute end-8 bottom-14 h-44 w-16 lg:end-24 lg:h-52 lg:w-20">
        <span className="pharos-beam top-[14%] left-1/2" />
        <svg viewBox="0 0 64 176" className="h-full w-full">
          <path fill="var(--stone)" d="M24 6h16l4 8H20Z" />
          <rect className="pharos-lamp" x="23" y="16" width="18" height="17" rx="2" fill="var(--pharos-amber-bright)" />
          <path fill="var(--stone)" d="M16 35h32v5H16ZM21 42h22l3 40H18ZM14 84h36v5H14ZM17 91h30l4 56H13ZM8 149h48v27H8Z" />
        </svg>
      </div>
    </div>
  );
}
