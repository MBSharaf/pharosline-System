import { useCallback, useEffect, useState } from 'react';
import {
  Activity,
  Briefcase,
  Inbox,
  KeyRound,
  Link2,
  Mic,
  RefreshCw,
  ShieldAlert,
  ShieldCheck,
  Sparkles,
  Sun,
  Users,
  Volume2,
  Wallet,
} from 'lucide-react';
import { GlassCard } from '../../components/ui/GlassPrimitives';
import {
  PrismaticWorkspaceCard,
  SplitDonutChart,
  TactileMetricCard,
  VelocityBarChart,
} from '../../components/ui/BentoWidgets';
import { api, type DailyBriefItem, type ExecutiveOverview, type LiveOpsAlert } from '../../lib/api';
import { firstBrief } from '../../lib/homePrefetch';
import type { WsTab } from '../workspaces/WorkspaceDetailPage';

interface ExecutiveOverviewPageProps {
  overview: ExecutiveOverview;
  liveAlerts: LiveOpsAlert[];
  isDark: boolean;
  onSelectWorkspace: (slug: string, tab?: WsTab) => void;
  onOpenPipeline: () => void;
  onOpenInbox: () => void;
  onOpenVault: () => void;
  onOpenFawzy: () => void;
  onSpeakMorningBrief: () => void;
  onToggleFawzyMic: () => void;
  fawzyListening: boolean;
  onToggleGlobalKillSwitch: () => void;
}

export function ExecutiveOverviewPage({
  overview,
  liveAlerts,
  isDark,
  onSelectWorkspace,
  onOpenPipeline,
  onOpenInbox,
  onOpenVault,
  onOpenFawzy,
  onSpeakMorningBrief,
  onToggleFawzyMic,
  fawzyListening,
  onToggleGlobalKillSwitch,
}: ExecutiveOverviewPageProps) {
  const [brief, setBrief] = useState<DailyBriefItem | null>(null);
  const [refreshingBrief, setRefreshingBrief] = useState(false);

  const loadBrief = useCallback(async (force = false) => {
    setRefreshingBrief(true);
    try {
      const data = force ? await api.refreshTodayMorningBrief() : await firstBrief();
      setBrief(data);
    } catch {
      // ignore non-blocking error
    } finally {
      setRefreshingBrief(false);
    }
  }, []);

  useEffect(() => {
    loadBrief(false);
  }, [loadBrief]);
  const barData = overview.workspaces.map((ws) => ({
    label: ws.slug === 'pharosline' ? 'PHAROSLINE' : ws.slug === 'supermalaab' ? 'SuperMalaab' : 'DentTag',
    value: Math.max(ws.leadsCount + ws.openDealsCount * 3, ws.activeServicesCount),
    sublabel: `${ws.leadsCount} Lead · ${ws.openDealsCount} صفقة`,
    color: ws.accentHex,
  }));

  const donutSegments = overview.workspaces.map((ws) => ({
    label: ws.nameEn,
    value: ws.leadsCount + ws.openDealsCount,
    color: ws.accentHex,
  }));

  const credHealthPct =
    overview.configuredCredentialsCount > 0
      ? (overview.healthyCredentialsCount / overview.configuredCredentialsCount) * 100
      : 100;

  return (
    <div className="space-y-6">
      {/* Row 1: Signature Hero Bento (8 cols) + Floating 3D AI Avatar Widget (4 cols) */}
      <div className="grid grid-cols-1 gap-5 xl:grid-cols-12">
        <div className="glass-hero-card relative overflow-hidden rounded-[2rem] p-4 md:p-8 xl:col-span-8">
          <div
            aria-hidden="true"
            className="pointer-events-none absolute -top-24 -end-20 h-64 w-64 rounded-full bg-[var(--pharos-amber)] opacity-25 blur-3xl"
          />
          <div className="relative flex h-full flex-col justify-between gap-2.5 md:gap-6">
            {/* Phones show the buttons only; the emergency stop moves below the everyday actions */}
            <div className="flex flex-wrap items-center justify-between gap-3 max-md:order-last">
              <div className="inline-flex items-center max-md:hidden gap-2 rounded-full border border-white/20 bg-white/10 px-3.5 py-1 text-xs font-bold backdrop-blur-md">
                <Sparkles className="h-3.5 w-3.5 text-[var(--pharos-amber-bright)]" />
                <span>PHAROSLINE Agency OS · 100% Free $0 Stack</span>
              </div>
              <button
                onClick={onToggleGlobalKillSwitch}
                className={`flex items-center gap-1.5 rounded-full border px-3.5 py-1.5 text-xs font-bold backdrop-blur-md transition max-md:min-h-11 max-md:w-full max-md:justify-center max-md:rounded-2xl ${
                  overview.globalSendingPaused
                    ? 'border-red-400/70 bg-red-500/30 text-white'
                    : 'border-white/20 bg-black/25 text-white/90 hover:bg-black/40'
                }`}
              >
                <ShieldAlert className="h-3.5 w-3.5" />
                {overview.globalSendingPaused ? 'إيقاف الطوارئ العام مُفعَّل' : 'زر الطوارئ العام'}
              </button>
            </div>

            <div className="max-md:hidden">
              <div className="text-xs font-semibold opacity-80">إجمالي قيمة الصفقات المفتوحة عبر التلات مشاريع</div>
              <div className="ltr-value mt-1 flex items-baseline gap-2.5 text-4xl font-extrabold tracking-tight sm:text-5xl">
                <span>{overview.openPipelineValueEgp.toLocaleString()}</span>
                <span className="text-lg font-bold opacity-80">EGP</span>
              </div>
              <p className="mt-2 max-w-xl text-xs leading-relaxed opacity-85 sm:text-sm">
                مركز قيادة موحد ومعزول بالكامل لـ PHAROSLINE وSuperMalaab وDentTag — الـ Leads، الصفقات، السوشيال، والخزنة المشفّرة في مكان واحد.
              </p>
            </div>

            <div className="grid grid-cols-2 gap-2.5 md:flex md:flex-wrap md:items-center md:gap-3">
              <button
                onClick={onOpenPipeline}
                className="max-md:col-span-2 max-md:min-h-12 rounded-2xl bg-[#F8F3E8] px-5 py-2.5 text-xs font-extrabold text-[#121110] shadow-lg transition hover:scale-[1.02]"
              >
                ▶ تشغيل الوكلاء الحي (Run Leads)
              </button>
              <button
                onClick={() => onSelectWorkspace('pharosline', 'leads')}
                className="rounded-2xl border border-white/25 bg-white/12 px-4 max-md:min-h-12 py-2.5 text-xs font-bold text-white backdrop-blur-md transition hover:bg-white/20"
              >
                إدارة الـ Leads
              </button>
              <button
                onClick={onOpenVault}
                className="flex items-center justify-center gap-1.5 rounded-2xl border border-white/20 bg-black/30 px-4 max-md:min-h-12 max-md:px-2 py-2.5 text-xs font-bold text-white backdrop-blur-md transition hover:bg-black/45"
              >
                <KeyRound className="h-3.5 w-3.5 text-[var(--pharos-amber-bright)]" />
                خزنة الـ APIs وComposio
              </button>
            </div>
          </div>
        </div>

        <div className="xl:col-span-4">
          {/* Clean Executive Command & Live Alerts Card (Fawzy roams freely on the screen floor — ZERO box around him!) */}
          <GlassCard strong className="flex h-full flex-col justify-between gap-4 p-4 md:p-5">
            <div className="space-y-2.5">
              <div className="flex items-center justify-between max-md:hidden">
                <div className="flex items-center gap-2">
                  <span className="flex h-9 w-9 items-center justify-center rounded-2xl bg-[var(--ai-cyan)]/15 text-[var(--ai-cyan)]">
                    <Mic className="h-4 w-4" />
                  </span>
                  <div>
                    <div className="text-sm font-extrabold">غرفة قيادة «فوزي»</div>
                    <div className="text-[11px] text-[var(--text-muted)]">النائب التنفيذي الحر · RAG + SQL + ذاكرة طويلة</div>
                  </div>
                </div>
                <span className="rounded-full bg-emerald-500/15 px-2.5 py-0.5 text-[10px] font-extrabold text-emerald-400">
                  جاهز
                </span>
              </div>

              <p className="text-xs leading-relaxed text-[var(--text-secondary)] max-md:hidden">
                «فوزي» واقف حر ويتحرك معاك على الشاشة — قولي <strong>«يا فوزي»</strong> أو اضغط عليه لفتح المحادثة الصوتية وتدريب ملفات الشركة.
              </p>

              <div className="flex flex-wrap gap-2.5 md:gap-2 md:pt-1">
                <button
                  onClick={onToggleFawzyMic}
                  className={`max-md:min-h-12 flex w-full items-center justify-center gap-1.5 rounded-xl px-3 py-2 text-xs font-extrabold transition ${
                    fawzyListening
                      ? 'bg-[var(--ai-cyan)] text-[#0B0A09] shadow'
                      : 'border border-[var(--ai-cyan)]/45 bg-[var(--ai-cyan)]/15 text-[var(--ai-cyan)] hover:bg-[var(--ai-cyan)]/25'
                  }`}
                >
                  <Mic className="h-3.5 w-3.5" />
                  <span>{fawzyListening ? 'فوزي سامعك الآن — قول «يا فوزي» 🎙️' : 'شغّل المايك وقول «يا فوزي»'}</span>
                </button>
                <button
                  onClick={onSpeakMorningBrief}
                  className="flex flex-1 items-center justify-center gap-1.5 rounded-xl max-md:min-h-12 bg-[var(--pharos-amber)] px-3 py-2 text-xs font-extrabold text-[#11100E] shadow transition hover:brightness-110"
                >
                  <Volume2 className="h-3.5 w-3.5" />
                  <span>اسمع تقرير اليوم</span>
                </button>
                <button
                  onClick={onOpenFawzy}
                  className="glass-pill flex flex-1 items-center justify-center gap-1.5 rounded-xl px-3 py-2 text-xs font-bold max-md:min-h-12"
                >
                  <Sparkles className="h-3.5 w-3.5 text-[var(--ai-cyan)]" />
                  <span>لوحة فوزي والـ RAG</span>
                </button>
              </div>
            </div>

            {/* On phones this appears only when there is a real alert */}
            <div
              className={`space-y-1.5 border-t border-[var(--glass-border)] pt-3 ${liveAlerts.length === 0 ? 'max-md:hidden' : ''}`}
            >
              <div className="flex items-center justify-between text-[11px] font-bold text-[var(--text-muted)]">
                <span className="flex items-center gap-1">
                  <Activity className="h-3.5 w-3.5 text-[var(--ai-cyan)]" /> التنبيهات اللحظية
                </span>
                <span className="ltr-value">{liveAlerts.length}</span>
              </div>
              {liveAlerts.length === 0 ? (
                <div className="rounded-xl bg-black/15 px-3 py-2 text-[11px] text-[var(--text-secondary)]">
                  لديك <strong>{overview.totalLeadsCount}</strong> عميل محتمل و<strong>{overview.openDealsCount}</strong> صفقة مفتوحة و<strong>{overview.unreadInboxCount}</strong> رسائل جديدة بتكلفة <span className="ltr-value font-bold text-emerald-400">$0</span>.
                </div>
              ) : (
                <div className="space-y-1">
                  {liveAlerts.slice(0, 2).map((a, idx) => (
                    <div key={idx} className="truncate rounded-xl bg-black/15 px-3 py-1.5 text-[11px] text-[var(--text-secondary)]">
                      • {a.messageAr}
                    </div>
                  ))}
                </div>
              )}
            </div>
          </GlassCard>
        </div>
      </div>

      {/* Row 1.5: Daily SQL-Verified Morning Brief (Phase 2.5) */}
      {brief && (
        <GlassCard strong className="p-5">
          <div className="flex flex-wrap items-center justify-between gap-3 border-b border-[var(--glass-border)] pb-3">
            <div className="flex items-center gap-2.5">
              <span className="flex h-9 w-9 items-center justify-center rounded-2xl bg-[var(--pharos-amber-soft)] text-[var(--pharos-amber)]">
                <Sun className="h-4 w-4" />
              </span>
              <div>
                <div className="flex flex-wrap items-center gap-2">
                  <h3 className="text-sm font-extrabold">الملخص الصباحي اليومي الموثّق ({brief.dateCairo})</h3>
                  {brief.verifiedMatch && (
                    <span className="inline-flex items-center gap-1 rounded-full bg-emerald-500/15 px-2.5 py-0.5 text-[10px] font-extrabold text-emerald-400">
                      <ShieldCheck className="h-3 w-3" /> أرقام مطابقة 100% لقاعدة البيانات
                    </span>
                  )}
                </div>
                <p className="text-[11px] text-[var(--text-muted)]">
                  المصدر: <span className="ltr-value">{brief.generatedBy}</span> · التحديث:{' '}
                  <span className="ltr-value">
                    {new Date(brief.generatedAt).toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' })}
                  </span>
                </p>
              </div>
            </div>

            <div className="flex items-center gap-2">
              <button
                onClick={onOpenInbox}
                className="flex items-center gap-1.5 rounded-xl bg-[var(--ai-cyan)]/15 px-3 py-1.5 text-xs font-extrabold text-[var(--ai-cyan)] transition hover:bg-[var(--ai-cyan)]/25"
              >
                <Inbox className="h-3.5 w-3.5" />
                <span>صندوق الرسائل ({brief.metrics.unreadInboxTotal})</span>
              </button>
              <button
                onClick={() => loadBrief(true)}
                disabled={refreshingBrief}
                className="glass-pill flex items-center gap-1.5 rounded-xl px-3 py-1.5 text-xs font-bold disabled:opacity-50"
              >
                <RefreshCw className={`h-3.5 w-3.5 ${refreshingBrief ? 'animate-spin' : ''}`} />
                <span>تحديث</span>
              </button>
            </div>
          </div>

          <div className="mt-3.5 grid grid-cols-2 gap-2.5 sm:grid-cols-3 lg:grid-cols-6">
            {[
              { label: 'عملاء اليوم', value: brief.metrics.newLeadsTodayTotal, color: 'text-[var(--pharos-amber)]' },
              { label: 'إيميلات اليوم', value: brief.metrics.emailsSentTodayTotal, color: 'text-emerald-400' },
              { label: 'تواصل مساعد', value: brief.metrics.assistedTouchesTodayTotal, color: 'text-teal-400' },
              { label: 'فرص ساخنة', value: brief.metrics.hotRepliesTotal, color: 'text-[var(--ai-cyan)]' },
              { label: 'بانتظار قرارك', value: brief.metrics.pendingOwnerDecisionsTotal, color: 'text-amber-400' },
              { label: 'مشاهدات العروض', value: brief.metrics.presentationViewsTodayTotal, color: 'text-purple-400' },
            ].map((stat) => (
              <div
                key={stat.label}
                className="rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] px-3 py-2 text-center"
              >
                <div className={`ltr-value text-lg font-extrabold ${stat.color}`}>{stat.value}</div>
                <div className="text-[10px] font-bold text-[var(--text-muted)]">{stat.label}</div>
              </div>
            ))}
          </div>

          <div className="mt-3 whitespace-pre-line max-md:hidden rounded-2xl border border-[var(--glass-border)] bg-black/15 p-3.5 text-xs leading-relaxed text-[var(--text-secondary)]">
            {brief.summaryAr}
          </div>
        </GlassCard>
      )}

      {/* Row 2: 4 Tactile KPI Metric Cards (Ref-4 Side Strip + Circular Rings) */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <TactileMetricCard
          title="إجمالي العملاء المحتملين (Leads)"
          value={overview.totalLeadsCount}
          subtitle="عبر PHAROSLINE · SuperMalaab · DentTag"
          percent={Math.min(100, Math.max(15, overview.totalLeadsCount * 2))}
          accentColor="#DD9933"
          icon={<Users className="h-5 w-5" />}
        />
        <TactileMetricCard
          title="الصفقات النشطة (CRM Kanban)"
          value={overview.openDealsCount}
          subtitle={`متابعات متأخرة: ${overview.overdueFollowUpsCount}`}
          percent={overview.openDealsCount > 0 ? 72 : 12}
          accentColor="#10B981"
          icon={<Briefcase className="h-5 w-5" />}
        />
        <TactileMetricCard
          title="حسابات السوشيال والخزنة"
          value={`${overview.connectedPlatformsCount} / ${overview.configuredCredentialsCount}`}
          subtitle="حسابات متصلة · مفاتيح مشفرة بالخزنة"
          percent={credHealthPct}
          accentColor="#22D3EE"
          icon={<Link2 className="h-5 w-5" />}
        />
        <TactileMetricCard
          title="الميزانية والتكلفة الشهرية"
          value="$0"
          subtitle={`قائمة المنع العالمية: ${overview.globalSuppressionsCount}`}
          percent={100}
          badgeText="FREE"
          accentColor="#76ABAE"
          icon={<Wallet className="h-5 w-5" />}
        />
      </div>

      {/* Row 3: 3 Prismatic Luxury Workspace Cards (Ref-2 Company Cards + Ref-3 Wallet Cards) */}
      <div>
        <div className="mb-3.5 flex items-center justify-between">
          <div>
            <h3 className="text-lg font-extrabold">مساحات العمل الثلاث المعزولة</h3>
            <p className="text-xs text-[var(--text-muted)]">
              كل مشروع يملك قاعدة Leads، صفقات، حسابات سوشيال، ومفتاح Composio مستقل تماماً
            </p>
          </div>
        </div>

        <div className="grid grid-cols-1 gap-4 md:grid-cols-3">
          {overview.workspaces.map((ws) => (
            <PrismaticWorkspaceCard
              key={ws.id}
              ws={ws}
              isDark={isDark}
              onOpenTab={(tab) => onSelectWorkspace(ws.slug, tab)}
            />
          ))}
        </div>
      </div>

      {/* Row 4: Visual Analytics Bento (Bar Chart + Split Donut Chart) */}
      <div className="grid grid-cols-1 gap-5 lg:grid-cols-12">
        <div className="lg:col-span-7">
          <VelocityBarChart
            title="نشاط المساحات ومؤشر الزخم (Agency Pulse)"
            subtitle="مقارنة تفاعلية للنشاط والخدمات والعملاء عبر المشاريع الثلاثة"
            data={barData}
          />
        </div>
        <div className="lg:col-span-5">
          <SplitDonutChart
            title="توزيع الفرص حسب المشروع"
            centerValue={String(overview.totalLeadsCount + overview.openDealsCount)}
            centerLabel="إجمالي الفرص"
            segments={donutSegments}
          />
        </div>
      </div>

      {/* Row 5: Sleek Compact Glass Security Timeline */}
      <GlassCard>
        <div className="mb-4 flex items-center justify-between">
          <div className="flex items-center gap-2.5">
            <span className="flex h-9 w-9 items-center justify-center rounded-2xl bg-emerald-500/15 text-emerald-400">
              <ShieldCheck className="h-4 w-4" />
            </span>
            <div>
              <h3 className="text-sm font-extrabold">سجل الأمان والتدقيق اللحظي (Audit Trail)</h3>
              <p className="text-[11px] text-[var(--text-muted)]">
                آخر الأحداث المسجّلة مع حجب تلقائي لكلمات المرور والمفاتيح السرية
              </p>
            </div>
          </div>
          <span className="glass-pill ltr-value rounded-full px-3 py-1 text-[11px] font-bold">
            {overview.recentAuditLogs.length} events
          </span>
        </div>

        <div className="grid grid-cols-1 gap-2 sm:grid-cols-2 lg:grid-cols-3">
          {overview.recentAuditLogs.slice(0, 6).map((log) => (
            <div
              key={log.id}
              className="flex items-center justify-between gap-2 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] px-3.5 py-2.5 text-xs"
            >
              <div className="min-w-0">
                <div className="ltr-value truncate font-bold text-[var(--pharos-amber)]">{log.action}</div>
                <div className="ltr-value truncate text-[10px] text-[var(--text-muted)]">
                  {log.actor} · {log.targetType}
                </div>
              </div>
              <span className="ltr-value shrink-0 text-[10px] text-[var(--text-muted)]">
                {new Date(log.createdAt).toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' })}
              </span>
            </div>
          ))}
        </div>
      </GlassCard>
    </div>
  );
}
