import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { motion, AnimatePresence } from 'motion/react';
import {
  Activity,
  CheckCircle2,
  Clock,
  Cpu,
  ExternalLink,
  Globe,
  Mail,
  MapPin,
  MessageCircle,
  Phone,
  Play,
  Presentation,
  RefreshCw,
  Radar,
  ShieldCheck,
  Sparkles,
  UserCheck,
  X,
  AlertTriangle,
} from 'lucide-react';
import { GlassCard, StatusBadge } from '../../components/ui/GlassPrimitives';
import { getWorkspaceTheme } from '../../lib/workspaceTheme';
import {
  api,
  ApiError,
  type AgentRunItem,
  type LeadEvaluationDetail,
  type PipelineEventItem,
  type RunBatchItem,
  type WorkspaceSummary,
} from '../../lib/api';

interface AgentPipelinePageProps {
  workspaces: WorkspaceSummary[];
  incomingEvents: PipelineEventItem[];
  reconnectCounter: number;
  onDataChanged: () => void;
  onOpenPendingDecisions: () => void;
  onOpenPitches?: () => void;
}

const STATIONS = [
  { key: 'Scout', labelAr: '1. Lead Scout', sub: 'اكتشاف وجمع' },
  { key: 'DigitalAudit', labelAr: '2. الفحص الرقمي', sub: 'SSL · SEO · سرعة' },
  { key: 'FilterScoring', labelAr: '3. الفرز والتقييم', sub: '0–100% بأدلة' },
  { key: 'Pitching', labelAr: '4. مؤهل (>50%)', sub: 'جاهز للـ Pitch' },
  { key: 'PendingOwner', labelAr: 'بانتظار قرارك (≤50%)', sub: 'مراجعة المالك' },
] as const;

interface LiveLeadCardState {
  leadId: string;
  leadName: string;
  workspaceSlug: string;
  station: string;
  score: number | null;
  summary: string;
  lastSeq: number;
}

export function AgentPipelinePage({
  workspaces,
  incomingEvents,
  reconnectCounter,
  onDataChanged,
  onOpenPendingDecisions,
  onOpenPitches,
}: AgentPipelinePageProps) {
  const [batch, setBatch] = useState<RunBatchItem | null>(null);
  const [eventsByRun, setEventsByRun] = useState<Record<string, PipelineEventItem[]>>({});
  const [starting, setStarting] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [inspector, setInspector] = useState<LeadEvaluationDetail | null>(null);
  const [inspectorLoading, setInspectorLoading] = useState(false);
  const [generatingPitch, setGeneratingPitch] = useState(false);

  async function handleGeneratePitchFromInspector() {
    if (!inspector) return;
    setGeneratingPitch(true);
    try {
      await api.generateLeadPitch(inspector.workspaceSlug, inspector.leadId);
      setInspector(null);
      onDataChanged();
      onOpenPitches?.();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر توليد العرض التقديمي.');
    } finally {
      setGeneratingPitch(false);
    }
  }
  const lastSeqByRunRef = useRef<Record<string, number>>({});

  const hydrateBatch = useCallback(async () => {
    try {
      const latest = await api.getLatestBatch();
      setBatch(latest);
      if (!latest) return;

      const updated: Record<string, PipelineEventItem[]> = {};
      for (const run of latest.runs) {
        const evts = await api.getRunEventsAfter(run.id, 0);
        updated[run.id] = evts;
        lastSeqByRunRef.current[run.id] = evts.length > 0 ? evts[evts.length - 1].sequence : 0;
      }
      setEventsByRun(updated);
    } catch {
      // ignore transient load issue
    }
  }, []);

  useEffect(() => {
    hydrateBatch();
  }, [hydrateBatch]);

  // Cursor-based replay on SignalR reconnect so zero events are ever lost!
  useEffect(() => {
    if (reconnectCounter === 0 || !batch) return;
    (async () => {
      for (const run of batch.runs) {
        const after = lastSeqByRunRef.current[run.id] ?? 0;
        const missed = await api.getRunEventsAfter(run.id, after).catch(() => []);
        if (missed.length > 0) {
          setEventsByRun((prev) => {
            const cur = prev[run.id] ?? [];
            const ids = new Set(cur.map((e) => e.sequence));
            const merged = [...cur, ...missed.filter((m) => !ids.has(m.sequence))].sort((a, b) => a.sequence - b.sequence);
            lastSeqByRunRef.current[run.id] = merged[merged.length - 1].sequence;
            return { ...prev, [run.id]: merged };
          });
        }
      }
      const latest = await api.getLatestBatch().catch(() => null);
      if (latest) setBatch(latest);
    })();
  }, [reconnectCounter]);

  // Merge real-time SignalR pipeline.event messages live
  useEffect(() => {
    if (incomingEvents.length === 0) return;
    const latestEvt = incomingEvents[0];
    setEventsByRun((prev) => {
      const cur = prev[latestEvt.runId] ?? [];
      if (cur.some((e) => e.sequence === latestEvt.sequence)) return prev;
      const merged = [...cur, latestEvt].sort((a, b) => a.sequence - b.sequence);
      lastSeqByRunRef.current[latestEvt.runId] = merged[merged.length - 1].sequence;
      return { ...prev, [latestEvt.runId]: merged };
    });

    if (isCompletedOrFailed(latestEvt.eventType)) {
      api.getLatestBatch().then((b) => {
        if (b) setBatch(b);
        onDataChanged();
      }).catch(() => {});
    }
  }, [incomingEvents]);

  // Gentle poll while any run is active (safety net alongside SignalR)
  const anyRunning = Boolean(batch?.runs.some((r) => r.status === 'Running' || r.status === 'Queued'));
  useEffect(() => {
    if (!anyRunning) return;
    const timer = setInterval(async () => {
      const latest = await api.getLatestBatch().catch(() => null);
      if (latest) {
        setBatch(latest);
        for (const run of latest.runs) {
          const after = lastSeqByRunRef.current[run.id] ?? 0;
          const missed = await api.getRunEventsAfter(run.id, after).catch(() => []);
          if (missed.length > 0) {
            setEventsByRun((prev) => {
              const cur = prev[run.id] ?? [];
              const seqs = new Set(cur.map((e) => e.sequence));
              const merged = [...cur, ...missed.filter((m) => !seqs.has(m.sequence))].sort((a, b) => a.sequence - b.sequence);
              lastSeqByRunRef.current[run.id] = merged[merged.length - 1].sequence;
              return { ...prev, [run.id]: merged };
            });
          }
        }
        if (!latest.runs.some((r) => r.status === 'Running' || r.status === 'Queued')) {
          onDataChanged();
        }
      }
    }, 1800);
    return () => clearInterval(timer);
  }, [anyRunning, onDataChanged]);

  async function handleRunLeads(slugs?: string[]) {
    setStarting(true);
    setError(null);
    try {
      const created = await api.startRunBatch(slugs, 4);
      setBatch(created);
      const fresh: Record<string, PipelineEventItem[]> = {};
      for (const r of created.runs) {
        fresh[r.id] = [];
        lastSeqByRunRef.current[r.id] = 0;
      }
      setEventsByRun(fresh);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر بدء تشغيل الوكلاء.');
    } finally {
      setStarting(false);
    }
  }

  async function openLeadInspector(leadId: string) {
    setInspectorLoading(true);
    setError(null);
    try {
      setInspector(await api.getLeadEvaluation(leadId));
    } catch (err) {
      setInspector(null);
      setError(
        err instanceof ApiError
          ? `${err.message} (إذا كان هذا العميل من تشغيل قديم تم تنظيفه، اضغط «تشغيل هذه المساحة فقط» لجلب عملاء جدد).`
          : 'تعذر تحميل تفاصيل العميل.'
      );
    } finally {
      setInspectorLoading(false);
    }
  }

  // Derive live lead card states per workspace swimlane strictly from real events
  const laneData = useMemo(() => {
    return workspaces.map((ws) => {
      const run: AgentRunItem | undefined = batch?.runs.find((r) => r.workspaceSlug === ws.slug);
      const evts = run ? (eventsByRun[run.id] ?? []) : [];
      const cardMap = new Map<string, LiveLeadCardState>();
      for (const e of evts) {
        if (!e.leadId || !e.leadName) continue;
        const prev = cardMap.get(e.leadId);
        cardMap.set(e.leadId, {
          leadId: e.leadId,
          leadName: e.leadName,
          workspaceSlug: ws.slug,
          station: e.toStage,
          score: e.score ?? prev?.score ?? null,
          summary: e.summary,
          lastSeq: e.sequence,
        });
      }
      return {
        ws,
        run,
        events: evts,
        cards: Array.from(cardMap.values()),
      };
    });
  }, [workspaces, batch, eventsByRun]);

  return (
    <div className="space-y-5">
      {/* Command Header */}
      <div className="glass-hero-card relative overflow-hidden rounded-[2rem] p-6">
        <div
          aria-hidden="true"
          className="pointer-events-none absolute -top-16 -start-16 h-52 w-52 rounded-full bg-[var(--ai-cyan)] opacity-20 blur-3xl"
        />
        <div className="relative flex flex-col justify-between gap-4 lg:flex-row lg:items-center">
          <div>
            <div className="mb-2 inline-flex items-center gap-2 rounded-full border border-[var(--ai-cyan)]/40 bg-[var(--ai-cyan)]/15 px-3 py-1 text-xs font-bold text-[var(--ai-cyan)]">
              <Radar className="h-3.5 w-3.5" />
              <span>Real-Time Multi-Agent Pipeline · 3 مسارات متوازية ومعزولة ($0)</span>
            </div>
            <h2 className="text-2xl font-extrabold">محرك جلب وتدقيق وتقييم العملاء الحي</h2>
            <p className="mt-1 max-w-2xl text-xs opacity-85 sm:text-sm">
              ضغطة واحدة تُطلق 3 وكلاء بالتوازي (PHAROSLINE · SuperMalaab · DentTag) عبر Overture مصر + الفحص الرقمي الحتمي + Sellbird Adapter. الحركة تحدث حصراً على أحداث SignalR الحقيقية.
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-2.5">
            <button
              onClick={() => handleRunLeads()}
              disabled={starting || anyRunning}
              className="flex items-center gap-2 rounded-2xl bg-[#F8F3E8] px-5 py-3 text-xs font-extrabold text-[#11100E] shadow-xl transition hover:scale-[1.02] disabled:opacity-60"
            >
              {anyRunning || starting ? <RefreshCw className="h-4 w-4 animate-spin" /> : <Play className="h-4 w-4 fill-current" />}
              <span>{anyRunning ? 'الوكلاء الثلاثة يعملون الآن...' : 'تشغيل الكل الآن (Run Leads)'}</span>
            </button>
            <button
              onClick={onOpenPendingDecisions}
              className="flex items-center gap-1.5 rounded-2xl border border-white/25 bg-black/30 px-4 py-3 text-xs font-bold text-white backdrop-blur-md hover:bg-black/45"
            >
              <UserCheck className="h-4 w-4 text-[var(--pharos-amber-bright)]" />
              <span>بانتظار قرارك (≤50%)</span>
            </button>
          </div>
        </div>
      </div>

      {error && (
        <div className="flex items-center gap-2 rounded-2xl border border-red-500/35 bg-red-500/12 px-4 py-3 text-xs font-bold text-red-400">
          <AlertTriangle className="h-4 w-4 shrink-0" />
          <span>{error}</span>
        </div>
      )}

      {/* 3 Parallel Isolated Swimlanes */}
      <div className="space-y-4">
        {laneData.map(({ ws, run, events, cards }) => {
          const theme = getWorkspaceTheme(ws.slug);
          const isRunning = run?.status === 'Running' || run?.status === 'Queued';

          return (
            <GlassCard key={ws.id} strong accentColor={theme.accent} className="space-y-4 p-5 ps-6">
              {/* Swimlane Header */}
              <div className="flex flex-wrap items-center justify-between gap-3">
                <div className="flex flex-wrap items-center gap-2.5">
                  <span
                    className="ltr-value rounded-full px-3 py-0.5 text-[11px] font-extrabold"
                    style={{ backgroundColor: theme.accent, color: theme.accentText }}
                  >
                    {ws.nameEn}
                  </span>
                  <h3 className="text-base font-extrabold">{ws.nameAr}</h3>
                  {isRunning ? (
                    <span className="ai-pulse-ring inline-flex items-center gap-1.5 rounded-full bg-[var(--ai-cyan)]/15 px-3 py-1 text-[11px] font-bold text-[var(--ai-cyan)]">
                      <Cpu className="h-3.5 w-3.5 animate-spin" />
                      يعمل لحظياً الآن
                    </span>
                  ) : (
                    <StatusBadge
                      status={run?.status === 'Completed' ? 'Connected' : run?.status === 'Failed' ? 'Error' : 'NotConnected'}
                      label={
                        run?.status === 'Completed'
                          ? `اكتمل (${cards.filter((c) => c.station === 'Pitching').length} مؤهل · ${cards.filter((c) => c.station === 'PendingOwner').length} لقرارك)`
                          : run?.status === 'PausedBudget'
                            ? 'متوقف لسقف الميزانية'
                            : run?.status === 'Failed'
                              ? 'فشل معزول'
                              : 'ساكن — اضغط تشغيل'
                      }
                    />
                  )}
                </div>

                <div className="flex items-center gap-2">
                  {run && (
                    <span className="ltr-value text-[11px] text-[var(--text-muted)]">
                      Events: {events.length} · Audited: {run.leadsAudited}
                    </span>
                  )}
                  <button
                    onClick={() => handleRunLeads([ws.slug])}
                    disabled={starting || isRunning}
                    className="glass-pill flex items-center gap-1 rounded-xl px-3 py-1.5 text-[11px] font-bold disabled:opacity-50"
                  >
                    <Play className="h-3 w-3" style={{ color: theme.accent }} />
                    تشغيل هذه المساحة فقط
                  </button>
                </div>
              </div>

              {/* Animated Visual Pipeline Track (Zero fake motion when idle!) */}
              <div className="relative">
                {/* Connecting Track Rail */}
                <div className="pointer-events-none absolute top-9 right-8 left-8 hidden h-1 overflow-hidden rounded-full bg-[var(--glass-border)] lg:block">
                  {isRunning && (
                    <motion.div
                      className="h-full w-1/3 rounded-full"
                      style={{ background: `linear-gradient(90deg, transparent, var(--ai-cyan), ${theme.accent}, transparent)` }}
                      animate={{ x: ['260%', '-120%'] }}
                      transition={{ duration: 1.8, repeat: Infinity, ease: 'linear' }}
                    />
                  )}
                </div>

                {/* 5 Visual Stations */}
                <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-5">
                  {STATIONS.map((st) => {
                    const stationCards = cards.filter((c) => c.station === st.key);
                    const overflowCount = stationCards.length > 40 ? stationCards.length - 40 : 0;
                    const visibleCards = stationCards.slice(0, 40);

                    return (
                      <div
                        key={st.key}
                        className={`relative rounded-2xl border p-3 transition ${
                          isRunning && stationCards.length > 0
                            ? 'border-[var(--ai-cyan)]/45 bg-[var(--ai-cyan)]/5'
                            : 'border-[var(--glass-border)] bg-[var(--glass-surface-subtle)]'
                        }`}
                      >
                        <div className="mb-2.5 flex items-center justify-between gap-1">
                          <div>
                            <div className="text-xs font-extrabold">{st.labelAr}</div>
                            <div className="text-[10px] text-[var(--text-muted)]">{st.sub}</div>
                          </div>
                          <span className="ltr-value rounded-full bg-black/25 px-2 py-0.5 text-[10px] font-extrabold">
                            {stationCards.length}
                          </span>
                        </div>

                        <div className="min-h-[84px] space-y-2">
                          <AnimatePresence mode="popLayout">
                            {visibleCards.map((card) => (
                              <motion.button
                                key={card.leadId}
                                layout
                                layoutId={`lead-${ws.slug}-${card.leadId}`}
                                initial={{ opacity: 0, scale: 0.92 }}
                                animate={{ opacity: 1, scale: 1 }}
                                exit={{ opacity: 0, scale: 0.92 }}
                                transition={{ type: 'spring', stiffness: 360, damping: 28 }}
                                onClick={() => openLeadInspector(card.leadId)}
                                className="glass-panel w-full rounded-xl p-2.5 text-start text-[11px] transition hover:border-[var(--pharos-amber)]/60"
                              >
                                <div className="flex items-start justify-between gap-1.5">
                                  <span className="line-clamp-1 font-bold">{card.leadName}</span>
                                  {card.score !== null && (
                                    <span
                                      className={`ltr-value shrink-0 rounded-md px-1.5 py-0.5 text-[10px] font-extrabold ${
                                        card.score > 50
                                          ? 'bg-emerald-500/20 text-emerald-400'
                                          : 'bg-amber-500/20 text-amber-400'
                                      }`}
                                    >
                                      {card.score}%
                                    </span>
                                  )}
                                </div>
                                <div className="mt-1 line-clamp-1 text-[10px] text-[var(--text-muted)]">
                                  {card.summary}
                                </div>
                                <div className="mt-1 text-[9px] font-semibold text-[var(--pharos-amber)]">
                                  اضغط لفتح الإيميل والرقم والسوشيال والتقرير ←
                                </div>
                              </motion.button>
                            ))}
                          </AnimatePresence>

                          {overflowCount > 0 && (
                            <div className="rounded-xl bg-black/20 py-1.5 text-center text-[10px] font-bold text-[var(--text-secondary)]">
                              +{overflowCount} كارت إضافي
                            </div>
                          )}

                          {stationCards.length === 0 && (
                            <div className="flex h-[76px] items-center justify-center rounded-xl border border-dashed border-[var(--glass-border)] text-[10px] text-[var(--text-muted)]">
                              {isRunning ? 'بانتظار الدفعة...' : '—'}
                            </div>
                          )}
                        </div>
                      </div>
                    );
                  })}
                </div>
              </div>

              {/* Latest Event Ticker */}
              {events.length > 0 && (
                <div className="flex items-center justify-between gap-2 rounded-2xl border border-[var(--glass-border)] bg-black/15 px-3.5 py-2 text-[11px]">
                  <div className="flex min-w-0 items-center gap-2">
                    <Activity className="h-3.5 w-3.5 shrink-0 text-[var(--ai-cyan)]" />
                    <span className="ltr-value font-mono text-[10px] text-[var(--text-muted)]">
                      #{events[events.length - 1].sequence}
                    </span>
                    <span className="truncate text-[var(--text-secondary)]">{events[events.length - 1].summary}</span>
                  </div>
                  <span className="ltr-value shrink-0 text-[10px] text-emerald-400">$0.00</span>
                </div>
              )}
            </GlassCard>
          );
        })}
      </div>

      {/* Lead Evaluation & Agent Inspector Drawer */}
      {(inspector || inspectorLoading) && (
        <div className="fixed inset-0 z-50 flex justify-end bg-black/65 backdrop-blur-sm">
          <div className="glass-panel-strong h-full w-full max-w-xl overflow-y-auto p-6 text-xs">
            {inspectorLoading || !inspector ? (
              <div className="py-16 text-center text-sm text-[var(--text-secondary)]">جاري تحميل تقرير الوكلاء...</div>
            ) : (
              <div className="space-y-5">
                <div className="flex items-start justify-between gap-3 border-b border-[var(--glass-border)] pb-4">
                  <div>
                    <div className="flex items-center gap-2">
                      <span className="ltr-value rounded-full bg-[var(--pharos-amber-soft)] px-2.5 py-0.5 text-[11px] font-extrabold text-[var(--pharos-amber)]">
                        {inspector.currentScore ?? 0}%
                      </span>
                      <StatusBadge status={inspector.stage === 'Pitching' ? 'Connected' : 'Warning'} label={inspector.stage} />
                    </div>
                    <h3 className="mt-2 text-xl font-extrabold">{inspector.businessName}</h3>
                    <p className="text-[var(--text-secondary)]">
                      {inspector.industry} · {inspector.city} · <span className="ltr-value">{inspector.sourceType}</span> · <span className="ltr-value">{inspector.model}</span>
                    </p>
                    <button
                      onClick={handleGeneratePitchFromInspector}
                      disabled={generatingPitch}
                      className="mt-3 flex items-center gap-1.5 rounded-xl bg-[var(--pharos-amber)] px-3.5 py-2 text-xs font-extrabold text-[#11100E] shadow transition hover:brightness-110 disabled:opacity-60"
                    >
                      <Presentation className="h-3.5 w-3.5" />
                      <span>{generatingPitch ? 'جاري توليد العرض (8 شرائح)...' : 'توليد العرض التقديمي والإيميل الآن'}</span>
                    </button>
                  </div>
                  <button onClick={() => setInspector(null)} className="glass-pill rounded-xl p-2">
                    <X className="h-4 w-4" />
                  </button>
                </div>

                {/* Direct Contact Info, Website & Social Media Accounts */}
                <div className="space-y-3 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-4">
                  <div className="flex items-center justify-between">
                    <h4 className="font-extrabold">بيانات التواصل والموقع وحسابات السوشيال ميديا</h4>
                    <span className="ltr-value text-[10px] text-[var(--text-muted)]">
                      {inspector.contacts.length} تواصل · {inspector.links.length} رابط
                    </span>
                  </div>

                  {/* Direct Emails, Phones & WhatsApp */}
                  {inspector.contacts.length > 0 ? (
                    <div className="flex flex-wrap gap-2">
                      {inspector.contacts.map((c) => {
                        const isEmail = c.channel === 'Email';
                        const isWa = c.channel === 'WhatsApp';
                        const cleanDigits = c.value.replace(/[^\d]/g, '');
                        return (
                          <div key={c.id} className="flex items-center gap-1.5">
                            <a
                              href={isEmail ? `mailto:${c.value}` : `tel:${c.value}`}
                              className="glass-pill flex items-center gap-1.5 rounded-xl px-3 py-1.5 font-bold hover:border-[var(--pharos-amber)]"
                            >
                              {isEmail ? (
                                <Mail className="h-3.5 w-3.5 text-[var(--pharos-amber)]" />
                              ) : (
                                <Phone className="h-3.5 w-3.5 text-[var(--pharos-amber)]" />
                              )}
                              <span className="ltr-value">{c.value}</span>
                            </a>
                            {(isWa || (!isEmail && cleanDigits.startsWith('201'))) && (
                              <a
                                href={`https://wa.me/${cleanDigits}`}
                                target="_blank"
                                rel="noreferrer"
                                className="flex items-center gap-1 rounded-xl border border-emerald-500/40 bg-emerald-500/15 px-2.5 py-1.5 font-bold text-emerald-400 hover:bg-emerald-500/25"
                              >
                                <MessageCircle className="h-3.5 w-3.5" />
                                <span>واتساب</span>
                              </a>
                            )}
                          </div>
                        );
                      })}
                    </div>
                  ) : (
                    <div className="text-[11px] text-[var(--text-muted)]">
                      لم يُنشر بريد أو رقم مباشر في الصفحة العامة — استخدم رابط الموقع أو السوشيال أو خرائط جوجل أدناه للتحقق الفوري.
                    </div>
                  )}

                  {/* Website, Social Media & Google Maps Links */}
                  {inspector.links.length > 0 && (
                    <div className="flex flex-wrap gap-2 pt-1">
                      {inspector.links.map((lk) => {
                        const p = lk.platform.toLowerCase();
                        const badgeClass =
                          p === 'facebook'
                            ? 'border-blue-500/35 bg-blue-500/12 text-blue-400'
                            : p === 'instagram'
                              ? 'border-pink-500/35 bg-pink-500/12 text-pink-400'
                              : p === 'linkedin'
                                ? 'border-sky-500/35 bg-sky-500/12 text-sky-400'
                                : p === 'whatsapp'
                                  ? 'border-emerald-500/35 bg-emerald-500/12 text-emerald-400'
                                  : p === 'googlemaps'
                                    ? 'border-amber-500/35 bg-amber-500/12 text-amber-400'
                                    : 'glass-pill';
                        return (
                          <a
                            key={lk.id}
                            href={lk.url}
                            target="_blank"
                            rel="noreferrer"
                            className={`flex items-center gap-1.5 rounded-xl border px-3 py-1.5 font-bold transition hover:brightness-110 ${badgeClass}`}
                          >
                            {p === 'googlemaps' ? (
                              <MapPin className="h-3.5 w-3.5" />
                            ) : p === 'whatsapp' ? (
                              <MessageCircle className="h-3.5 w-3.5" />
                            ) : (
                              <Globe className="h-3.5 w-3.5" />
                            )}
                            <span>{lk.label}</span>
                            <ExternalLink className="h-3 w-3 opacity-75" />
                          </a>
                        );
                      })}
                    </div>
                  )}
                </div>

                {/* Verified Profile & Facts */}
                {inspector.facts.length > 0 && (
                  <div className="space-y-1.5 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3.5">
                    <h4 className="font-extrabold">نبذة وحقائق موثّقة عن النشاط</h4>
                    {inspector.facts.slice(0, 4).map((f) => (
                      <div key={f.id} className="text-[11px] text-[var(--text-secondary)]">
                        <span className="font-bold text-[var(--text-primary)]">• </span>
                        {f.value}{' '}
                        <a href={f.sourceUrl} target="_blank" rel="noreferrer" className="ltr-value text-[10px] text-[var(--pharos-amber)] underline">
                          ({f.sourceName})
                        </a>
                      </div>
                    ))}
                  </div>
                )}

                {/* Recommended Offer & Rationale */}
                <div className="rounded-2xl border border-[var(--pharos-amber)]/35 bg-[var(--pharos-amber-soft)] p-4">
                  <div className="flex items-center gap-1.5 font-extrabold text-[var(--pharos-amber)]">
                    <Sparkles className="h-4 w-4" />
                    <span>ما يمكننا تقديمه تحديداً: {inspector.recommendedOfferName}</span>
                  </div>
                  <p className="mt-1.5 text-[var(--text-secondary)]">{inspector.rationale}</p>
                  {inspector.weaknesses.length > 0 && (
                    <ul className="mt-2.5 list-disc space-y-1 ps-4 text-[var(--text-primary)]">
                      {inspector.weaknesses.map((w, i) => (
                        <li key={i}>{w}</li>
                      ))}
                    </ul>
                  )}
                </div>

                {/* 5-Criterion Transparent Score Breakdown */}
                <div>
                  <h4 className="mb-2 font-extrabold">تفصيل التقييم الشفاف (0–100% بالأدلة)</h4>
                  <div className="space-y-2">
                    {inspector.scoreBreakdown.map((item) => (
                      <div key={item.criterion} className="rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3">
                        <div className="flex items-center justify-between">
                          <span className="ltr-value font-bold">{item.criterion} (Weight {item.weight}%)</span>
                          <span className="ltr-value font-extrabold text-[var(--pharos-amber)]">{item.rawScore} / 5</span>
                        </div>
                        <p className="mt-1 text-[11px] text-[var(--text-secondary)]">{item.reason}</p>
                      </div>
                    ))}
                  </div>
                </div>

                {/* Deterministic Digital Audit Technical Findings */}
                {inspector.audit && (
                  <div>
                    <h4 className="mb-2 flex items-center gap-1.5 font-extrabold">
                      <ShieldCheck className="h-4 w-4 text-[var(--ai-cyan)]" />
                      نتيجة الفحص الرقمي الحتمي (C# Digital Audit)
                    </h4>
                    <div className="grid grid-cols-2 gap-2 sm:grid-cols-3">
                      <div className="glass-pill rounded-xl p-2.5 text-center">
                        <div className="text-[10px] text-[var(--text-muted)]">HTTPS</div>
                        <div className="font-extrabold">{inspector.audit.hasHttps ? '✅ آمن' : '❌ غير آمن'}</div>
                      </div>
                      <div className="glass-pill rounded-xl p-2.5 text-center">
                        <div className="text-[10px] text-[var(--text-muted)]">السرعة (TTFB)</div>
                        <div className="ltr-value font-extrabold">{inspector.audit.ttfbMs} ms</div>
                      </div>
                      <div className="glass-pill rounded-xl p-2.5 text-center">
                        <div className="text-[10px] text-[var(--text-muted)]">الموبايل & SEO</div>
                        <div className="font-extrabold">
                          {inspector.audit.hasMobileViewport ? '📱' : '❌'} / {inspector.audit.hasSeoMeta ? 'SEO ✅' : 'SEO ❌'}
                        </div>
                      </div>
                    </div>
                  </div>
                )}

                {/* Agent Execution Steps & Cost */}
                <div>
                  <h4 className="mb-2 flex items-center gap-1.5 font-extrabold">
                    <Clock className="h-4 w-4 text-[var(--text-muted)]" />
                    خطوات الوكلاء والتكلفة
                  </h4>
                  <div className="space-y-1.5">
                    {inspector.steps.map((s) => (
                      <div key={s.id} className="flex items-center justify-between rounded-xl border border-[var(--glass-border)] px-3 py-2">
                        <div className="flex items-center gap-2">
                          <CheckCircle2 className="h-3.5 w-3.5 text-emerald-400" />
                          <span className="ltr-value font-bold">{s.agent}</span>
                          <span className="text-[11px] text-[var(--text-secondary)]">{s.summary}</span>
                        </div>
                        <span className="ltr-value text-[10px] font-bold text-emerald-400">${s.costUsd.toFixed(4)}</span>
                      </div>
                    ))}
                  </div>
                </div>
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );
}

function isCompletedOrFailed(eventType: string): boolean {
  return eventType === 'RunCompleted' || eventType === 'RunFailed' || eventType === 'LeadScored';
}
