import { useCallback, useEffect, useState } from 'react';
import {
  ArrowUpLeft,
  ChevronLeft,
  Inbox,
  KeyRound,
  Mic,
  Play,
  RefreshCw,
  ShieldAlert,
  ShieldCheck,
  Sparkles,
  Users,
  Volume2,
} from 'lucide-react';
import { api, type DailyBriefItem, type ExecutiveOverview } from '../../lib/api';
import { firstBrief } from '../../lib/homePrefetch';
import { getWorkspaceTheme } from '../../lib/workspaceTheme';
import { HoldButton } from '../../components/motion/HoldButton';
import { RollingNumber } from '../../components/motion/RollingNumber';
import { cn } from '../../components/ui/GlassPrimitives';
import type { WsTab } from '../workspaces/WorkspaceDetailPage';
import { ActivityCard } from './ActivityCard';
import { FollowUpList } from './FollowUpList';
import { FunnelCard } from './FunnelCard';
import { HomeHero } from './HomeHero';

const AUDIT_ROWS = 5;

interface ExecutiveOverviewPageProps {
  overview: ExecutiveOverview;
  onSelectWorkspace: (slug: string, tab?: WsTab) => void;
  onOpenPipeline: () => void;
  onOpenInbox: () => void;
  onOpenPending: () => void;
  onOpenVault: () => void;
  onOpenFawzy: () => void;
  onSpeakMorningBrief: () => void;
  onToggleFawzyMic: () => void;
  fawzyListening: boolean;
  onToggleGlobalKillSwitch: () => void;
}

export function ExecutiveOverviewPage(props: ExecutiveOverviewPageProps) {
  const { overview, onSelectWorkspace } = props;
  return (
    <div className="cascade space-y-6">
      <HomeHero
        overview={overview}
        onOpenPending={props.onOpenPending}
        onOpenInbox={props.onOpenInbox}
        onOpenPipeline={props.onOpenPipeline}
        onSelectWorkspace={onSelectWorkspace}
      />
      <QuickActions {...props} />
      <div className="grid gap-6 lg:grid-cols-2">
        <ActivityCard pulse={overview.pulse} openPipelineValueEgp={overview.openPipelineValueEgp} />
        <FollowUpList
          overview={overview}
          onOpenPending={props.onOpenPending}
          onOpenInbox={props.onOpenInbox}
          onOpenPipeline={props.onOpenPipeline}
          onSelectWorkspace={onSelectWorkspace}
        />
      </div>
      <div className="grid gap-6 lg:grid-cols-2">
        <div className="grid gap-6 xl:grid-cols-2">
          <ProjectList overview={overview} onSelectWorkspace={onSelectWorkspace} />
          <FawzyCard {...props} />
        </div>
        <FunnelCard month={overview.pulse.month} />
      </div>
      <div className="grid gap-6 lg:grid-cols-3">
        <BriefCard onOpenInbox={props.onOpenInbox} />
        <SystemCard overview={overview} />
      </div>
    </div>
  );
}

/** Phones and tablets: the everyday buttons, without text. Desktop has them in the header and the cards. */
function QuickActions({
  overview,
  onSelectWorkspace,
  onOpenPipeline,
  onOpenVault,
  onOpenFawzy,
  onSpeakMorningBrief,
  onToggleFawzyMic,
  fawzyListening,
  onToggleGlobalKillSwitch,
}: ExecutiveOverviewPageProps) {
  const small = [
    { label: 'العملاء', icon: Users, onClick: () => onSelectWorkspace('pharosline', 'leads') },
    { label: 'تقرير اليوم', icon: Volume2, onClick: onSpeakMorningBrief },
    { label: 'لوحة فيروز', icon: Sparkles, onClick: onOpenFawzy },
    { label: 'الخزنة', icon: KeyRound, onClick: onOpenVault },
  ];
  return (
    <section aria-label="أوامر سريعة" className="space-y-2 lg:hidden">
      <div className="grid grid-cols-2 gap-2">
        <button
          type="button"
          onClick={onOpenPipeline}
          className="flex min-h-13 items-center justify-center gap-2 rounded-full bg-[var(--panel)] px-3 text-xs font-bold"
        >
          <Play className="h-4 w-4 fill-current" /> تشغيل الوكلاء
        </button>
        <button
          type="button"
          onClick={onToggleFawzyMic}
          aria-pressed={fawzyListening}
          className={cn(
            'flex min-h-13 items-center justify-center gap-2 rounded-full px-3 text-xs font-bold transition active:scale-[0.98]',
            fawzyListening ? 'ai-pulse-ring bg-[var(--ai-cyan)] text-[#0B0A09]' : 'bg-[var(--solid)] text-[var(--on-solid)]',
          )}
        >
          <Mic className="h-4 w-4" /> {fawzyListening ? 'فيروز سامعاك' : 'كلّم فيروز'}
        </button>
      </div>
      <div className="grid grid-cols-4 gap-2">
        {small.map(({ label, icon: Icon, onClick }) => (
          <button
            key={label}
            type="button"
            onClick={onClick}
            className="flex min-h-18 flex-col items-center justify-center gap-2 rounded-2xl bg-[var(--panel)] px-1 text-xs font-bold transition active:scale-95"
          >
            <Icon className="h-5 w-5 text-[var(--amber-ink)]" />
            {label}
          </button>
        ))}
      </div>
      <HoldButton
        onConfirm={onToggleGlobalKillSwitch}
        hint="اضغط مطوّل للتأكيد"
        className="flex min-h-11 w-full items-center justify-center gap-2 rounded-full bg-red-500/12 px-4 text-xs font-bold text-red-400 transition active:scale-[0.98]"
      >
        <ShieldAlert className="h-4 w-4" />
        {overview.globalSendingPaused ? 'اضغط مطوّل لاستئناف الإرسال' : 'اضغط مطوّل لوقف كل الإرسال'}
      </HoldButton>
    </section>
  );
}

function ProjectList({ overview, onSelectWorkspace }: Pick<ExecutiveOverviewPageProps, 'overview' | 'onSelectWorkspace'>) {
  return (
    <section aria-label="المشاريع" className="rise-in">
      <h2 className="pb-3 text-xl">المشاريع</h2>
      <div className="space-y-2">
        {overview.workspaces.map((ws) => {
          const theme = getWorkspaceTheme(ws.slug);
          return (
            <button
              key={ws.id}
              type="button"
              onClick={() => onSelectWorkspace(ws.slug, 'leads')}
              className="flex w-full items-center gap-3 rounded-full border border-[var(--glass-border-strong)] p-2 text-start transition hover:bg-[var(--panel)]"
            >
              <span
                className="font-en flex h-11 w-11 shrink-0 items-center justify-center rounded-full text-sm font-bold"
                style={{ backgroundColor: theme.accent, color: theme.accentText }}
              >
                {ws.nameEn.slice(0, 1)}
              </span>
              <span className="min-w-0 flex-1">
                <span className="block truncate text-sm font-bold">{ws.nameAr}</span>
                <span className="block truncate text-xs text-[var(--text-secondary)]">
                  {ws.sendingPaused ? 'الإرسال متوقف' : `${ws.leadsCount} عميل · ${ws.openDealsCount} صفقة`}
                </span>
              </span>
              <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-[var(--panel)]">
                <ArrowUpLeft className="h-4 w-4 ltr:rotate-90" />
              </span>
            </button>
          );
        })}
      </div>
    </section>
  );
}

function FawzyCard({ onSpeakMorningBrief, onOpenFawzy }: Pick<ExecutiveOverviewPageProps, 'onSpeakMorningBrief' | 'onOpenFawzy'>) {
  return (
    <section
      aria-label="فيروز"
      className="glass-hero-card rise-in flex flex-col justify-between gap-6 overflow-hidden rounded-[1.75rem] p-4 max-lg:hidden"
    >
      <div>
        <h2 className="text-xl">يومك في دقيقة</h2>
        <p className="mt-2 text-xs leading-relaxed text-[var(--text-secondary)]">
          فيروز تقرالك ملخص اليوم بصوتها: العملاء الجداد، الردود، والحاجات المستنية قرارك.
        </p>
      </div>
      <div className="space-y-2">
        <button
          type="button"
          onClick={onSpeakMorningBrief}
          className="flex min-h-11 w-full items-center gap-2 rounded-full bg-[var(--panel)] px-4 text-xs font-bold transition hover:opacity-85"
        >
          <Volume2 className="h-4 w-4 text-[var(--amber-ink)]" />
          <span className="flex-1 text-start">اسمع تقرير اليوم</span>
          <ChevronLeft className="h-4 w-4 ltr:rotate-180" />
        </button>
        <button
          type="button"
          onClick={onOpenFawzy}
          className="min-h-9 w-full text-xs text-[var(--text-secondary)] underline underline-offset-4"
        >
          افتح لوحة فيروز
        </button>
      </div>
    </section>
  );
}

function BriefCard({ onOpenInbox }: { onOpenInbox: () => void }) {
  const [brief, setBrief] = useState<DailyBriefItem | null>(null);
  const [refreshing, setRefreshing] = useState(false);

  const load = useCallback(async (force: boolean) => {
    setRefreshing(true);
    try {
      setBrief(force ? await api.refreshTodayMorningBrief() : await firstBrief());
    } catch {
      // The rest of the home screen works without the brief
    } finally {
      setRefreshing(false);
    }
  }, []);

  useEffect(() => {
    void load(false);
  }, [load]);

  const metrics = brief?.metrics;
  const stats = [
    { label: 'عملاء اليوم', value: metrics?.newLeadsTodayTotal },
    { label: 'إيميلات اليوم', value: metrics?.emailsSentTodayTotal },
    { label: 'تواصل مساعد', value: metrics?.assistedTouchesTodayTotal },
    { label: 'فرص ساخنة', value: metrics?.hotRepliesTotal },
    { label: 'بانتظار قرارك', value: metrics?.pendingOwnerDecisionsTotal },
    { label: 'مشاهدات العروض', value: metrics?.presentationViewsTodayTotal },
  ];

  return (
    <section aria-label="ملخص اليوم" className="glass-panel rise-in rounded-[1.75rem] p-4 md:p-6 lg:col-span-2">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h2 className="flex items-center gap-2 text-xl">
            ملخص اليوم
            {brief?.verifiedMatch && <ShieldCheck className="h-4.5 w-4.5 text-emerald-400" aria-label="الأرقام مطابقة لقاعدة البيانات" />}
          </h2>
          {brief && <p className="ltr-value mt-0.5 w-fit text-xs text-[var(--text-muted)]">{brief.dateCairo}</p>}
        </div>
        <div className="flex gap-2">
          <button
            type="button"
            onClick={onOpenInbox}
            className="glass-pill flex h-10 items-center gap-2 rounded-full px-4 text-xs font-bold"
          >
            <Inbox className="h-4 w-4" /> الرسائل
          </button>
          <button
            type="button"
            onClick={() => load(true)}
            disabled={refreshing}
            aria-label="تحديث الملخص"
            title="تحديث الملخص"
            className="glass-pill flex h-10 w-10 items-center justify-center rounded-full disabled:opacity-50"
          >
            <RefreshCw className={cn('h-4 w-4', refreshing && 'animate-spin')} />
          </button>
        </div>
      </div>
      <dl className="mt-4 grid grid-cols-3 gap-x-3 gap-y-4 xl:grid-cols-6">
        {stats.map((stat) => (
          <div key={stat.label} className="flex flex-col-reverse justify-end border-s border-[var(--glass-border-strong)] ps-3">
            <dd className="figure ltr-value w-fit text-4xl"><RollingNumber value={stat.value ?? '–'} /></dd>
            <dt className="text-xs text-[var(--text-secondary)]">{stat.label}</dt>
          </div>
        ))}
      </dl>
      {brief && (
        <p className="mt-4 text-xs leading-relaxed whitespace-pre-line text-[var(--text-secondary)] max-md:hidden">{brief.summaryAr}</p>
      )}
    </section>
  );
}

function SystemCard({ overview }: { overview: ExecutiveOverview }) {
  const facts = [
    { label: 'حسابات سوشيال متصلة', value: overview.connectedPlatformsCount },
    { label: 'مفاتيح سليمة في الخزنة', value: `${overview.healthyCredentialsCount} / ${overview.configuredCredentialsCount}` },
    { label: 'جهات في قائمة المنع', value: overview.globalSuppressionsCount },
  ];
  return (
    <section aria-label="النظام والأمان" className="glass-panel rise-in rounded-[1.75rem] p-4 md:p-6">
      <h2 className="text-xl">النظام والأمان</h2>
      <dl className="mt-4 space-y-2 text-xs">
        {facts.map((fact) => (
          <div key={fact.label} className="flex items-center justify-between">
            <dt className="text-[var(--text-secondary)]">{fact.label}</dt>
            <dd className="ltr-value font-bold">{fact.value}</dd>
          </div>
        ))}
      </dl>
      <div className="mt-4 space-y-2 border-t border-[var(--glass-border)] pt-4 text-xs max-md:hidden">
        {overview.recentAuditLogs.slice(0, AUDIT_ROWS).map((log) => (
          <div key={log.id} className="flex items-center justify-between gap-3">
            <span className="ltr-value truncate">{log.action}</span>
            <span className="ltr-value shrink-0 text-[var(--text-muted)]">
              {new Date(log.createdAt).toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' })}
            </span>
          </div>
        ))}
      </div>
    </section>
  );
}
