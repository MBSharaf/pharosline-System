import { useState, type ReactNode } from 'react';
import { Bell, ChevronDown, Inbox } from 'lucide-react';
import { FoldPanel } from '../../components/ui/FoldPanel';
import { cn } from '../../components/ui/GlassPrimitives';
import type { ExecutiveOverview, FollowUpItem } from '../../lib/api';
import { getWorkspaceTheme } from '../../lib/workspaceTheme';
import type { WsTab } from '../workspaces/WorkspaceDetailPage';

const DAY_MS = 86_400_000;
const ROWS_SHOWN = 4;

const STAGES: Record<string, string> = {
  New: 'جديدة',
  Qualified: 'مؤهلة',
  Contacted: 'تم التواصل',
  Replied: 'العميل رد',
  Negotiation: 'تفاوض',
};

function dueLabel(item: FollowUpItem) {
  const days = Math.floor(Math.abs(new Date(item.nextActionAt).getTime() - Date.now()) / DAY_MS);
  if (item.isOverdue) return days === 0 ? 'متأخرة النهارده' : `متأخرة ${days} يوم`;
  return days === 0 ? 'خلال 24 ساعة' : `باقي ${days} يوم`;
}

interface FollowUpListProps {
  overview: ExecutiveOverview;
  onOpenPending: () => void;
  onOpenInbox: () => void;
  onOpenPipeline: () => void;
  onSelectWorkspace: (slug: string, tab: WsTab) => void;
}

/** What needs the owner now: decisions, unread replies, then deals by their next step. */
export function FollowUpList({ overview, onOpenPending, onOpenInbox, onOpenPipeline, onSelectWorkspace }: FollowUpListProps) {
  const { followUps, followUpsTotal } = overview.pulse;
  const [openId, setOpenId] = useState<string | null>(followUps[0]?.dealId ?? null);
  const notices = [
    {
      key: 'pending',
      count: overview.pendingOwnerDecisionsCount,
      title: 'عملاء مستنيين قرارك',
      icon: <Bell className="h-4.5 w-4.5" />,
      open: onOpenPending,
    },
    {
      key: 'inbox',
      count: overview.unreadInboxCount,
      title: 'رسائل لسه ماقريتهاش',
      icon: <Inbox className="h-4.5 w-4.5" />,
      open: onOpenInbox,
    },
  ].filter((notice) => notice.count > 0);
  const isEmpty = notices.length === 0 && followUps.length === 0;

  return (
    <section aria-label="محتاج متابعة منك" className="rise-in lg:px-2">
      <div className="flex items-baseline justify-between gap-3 pb-2">
        <h2 className="text-xl md:text-2xl">محتاج متابعة منك</h2>
        {followUpsTotal > 0 && <span className="text-xs text-[var(--text-secondary)]">{followUpsTotal} صفقة مفتوحة</span>}
      </div>

      <div className="divide-y divide-[var(--glass-border)]">
        {notices.map((notice) => (
          <Row key={notice.key} mark={notice.icon} title={notice.title} onClick={notice.open}>
            <span className="ltr-value text-2xl">{notice.count}</span>
          </Row>
        ))}

        {followUps.slice(0, ROWS_SHOWN).map((item) => {
          const open = openId === item.dealId;
          const theme = getWorkspaceTheme(item.workspaceSlug);
          const panelId = `follow-up-${item.dealId}`;
          return (
            <div key={item.dealId} className="py-3">
              <button
                type="button"
                onClick={() => setOpenId(open ? null : item.dealId)}
                aria-expanded={open}
                aria-controls={panelId}
                className="flex w-full items-center gap-3 text-start"
              >
                <span
                  className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl text-sm font-bold"
                  style={{ backgroundColor: theme.accent, color: theme.accentText }}
                >
                  {item.businessName.slice(0, 1)}
                </span>
                <span className="min-w-0 flex-1">
                  <span className="flex flex-wrap items-center gap-x-2 gap-y-1">
                    <span className="truncate text-sm font-bold">{item.businessName}</span>
                    <span
                      className={cn(
                        'rounded-full px-2.5 py-0.5 text-[10px]',
                        item.isOverdue ? 'bg-[var(--pharos-amber)] text-[#11100E]' : 'bg-[var(--glass-surface-subtle)]',
                      )}
                    >
                      {dueLabel(item)}
                    </span>
                  </span>
                  <span className="mt-0.5 block truncate text-xs text-[var(--text-secondary)]">
                    <span className="ltr-value">
                      {item.value.toLocaleString()} {item.currencyCode}
                    </span>{' '}
                    · {item.title}
                  </span>
                </span>
                <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-[var(--glass-surface-subtle)]">
                  <ChevronDown className={cn('h-4 w-4 transition-transform duration-300', open && 'rotate-180')} />
                </span>
              </button>
              <FoldPanel id={panelId} open={open}>
                <div className="flex flex-wrap items-center gap-2 pt-3 text-xs">
                  <span className="rounded-full bg-[var(--glass-surface-subtle)] px-3 py-1.5">{STAGES[item.stage] ?? item.stage}</span>
                  {item.nextAction && <span className="min-w-0 flex-1 text-[var(--text-secondary)]">الخطوة الجاية: {item.nextAction}</span>}
                  <button
                    type="button"
                    onClick={() => onSelectWorkspace(item.workspaceSlug, 'deals')}
                    className="ms-auto min-h-10 rounded-full bg-[var(--solid)] px-5 font-bold text-[var(--on-solid)] transition hover:opacity-90"
                  >
                    افتح الصفقات
                  </button>
                </div>
              </FoldPanel>
            </div>
          );
        })}
      </div>

      {isEmpty && (
        <div className="rounded-[1.75rem] border border-dashed border-[var(--glass-border-strong)] p-8 text-center">
          <p className="text-sm font-bold">مفيش حاجة مستنياك دلوقتي</p>
          <p className="mt-1 text-xs text-[var(--text-secondary)] max-md:hidden">
            أول ما يبقى فيه قرار أو رد أو صفقة ليها ميعاد، هتلاقيها هنا.
          </p>
          <button
            type="button"
            onClick={onOpenPipeline}
            className="mt-4 min-h-10 rounded-full bg-[var(--solid)] px-5 text-xs font-bold text-[var(--on-solid)] transition hover:opacity-90"
          >
            شغّل الوكلاء يجيبوا عملاء
          </button>
        </div>
      )}
    </section>
  );
}

function Row({ mark, title, onClick, children }: { mark: ReactNode; title: string; onClick: () => void; children: ReactNode }) {
  return (
    <button type="button" onClick={onClick} className="flex w-full items-center gap-3 py-3 text-start">
      <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-[var(--solid)] text-[var(--on-solid)]">
        {mark}
      </span>
      <span className="min-w-0 flex-1 text-sm font-bold">{title}</span>
      {children}
    </button>
  );
}
