import { useEffect, useState } from 'react';
import {
  ArrowDownRight,
  ArrowUpRight,
  Brain,
  CheckCircle2,
  ChevronDown,
  ChevronUp,
  Compass,
  FileSearch,
  History,
  Minus,
  RotateCcw,
  ShieldCheck,
  Sparkles,
  XCircle,
} from 'lucide-react';
import { GlassCard, StatusBadge } from '../../components/ui/GlassPrimitives';
import {
  api,
  ApiError,
  type IcpChangeProposalItem,
  type IcpLearningOverview,
  type IcpVersionHistoryItem,
} from '../../lib/api';

interface IcpLearningPanelProps {
  slug: string;
  accent: string;
  accentText: string;
  onIcpChanged: () => Promise<void> | void;
}

interface ParsedWeights {
  icpFit: number;
  digitalNeed: number;
  buyingPower: number;
  reachability: number;
  timing: number;
}

function parseWeights(weightsJson: string): ParsedWeights {
  try {
    const parsed = JSON.parse(weightsJson) as Partial<ParsedWeights>;
    return {
      icpFit: parsed.icpFit ?? 30,
      digitalNeed: parsed.digitalNeed ?? 25,
      buyingPower: parsed.buyingPower ?? 20,
      reachability: parsed.reachability ?? 15,
      timing: parsed.timing ?? 10,
    };
  } catch {
    return { icpFit: 30, digitalNeed: 25, buyingPower: 20, reachability: 15, timing: 10 };
  }
}

function statusMeta(status: string): { badgeStatus: string; label: string } {
  switch (status) {
    case 'Approved':
      return { badgeStatus: 'Ready', label: 'مُعتمد ومُطبّق ✓' };
    case 'Rejected':
      return { badgeStatus: 'Error', label: 'مرفوض' };
    case 'RolledBack':
      return { badgeStatus: 'Pending', label: 'تم التراجع عنه' };
    default:
      return { badgeStatus: 'Pending', label: 'بانتظار موافقتك' };
  }
}

export function IcpLearningPanel({ slug, accent, accentText, onIcpChanged }: IcpLearningPanelProps) {
  const [overview, setOverview] = useState<IcpLearningOverview | null>(null);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [expandedEvidenceId, setExpandedEvidenceId] = useState<string | null>(null);

  async function loadOverview() {
    setLoading(true);
    setError(null);
    try {
      const data = await api.getWorkspaceLearningOverview(slug);
      setOverview(data);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذّر تحميل بيانات محرك التعلم الذاتي.');
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    setNotice(null);
    setError(null);
    setExpandedEvidenceId(null);
    loadOverview();
  }, [slug]);

  async function handleEvaluate() {
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const res = await api.evaluateIcpLearning(slug);
      if (!res.created) {
        setError(res.blockReasonAr ?? 'لم تكتمل الشروط الإحصائية بعد (10 صفقات مغلقة و3 رابحة).');
      } else {
        setNotice(
          `تم توليد اقتراح تحديث جديد لأوزان الـ ICP بناءً على ${res.sampleSize} صفقة (${res.wonCount} رابحة) — راجع الفروقات أدناه وقرّر الموافقة أو الرفض.`
        );
      }
      await loadOverview();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذّر تشغيل تحليل التعلم الذاتي.');
    } finally {
      setBusy(false);
    }
  }

  async function handleApprove(proposal: IcpChangeProposalItem) {
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const updated = await api.approveIcpProposal(slug, proposal.id);
      setOverview(updated);
      setNotice(
        `تم اعتماد الاقتراح وتفعيل النسخة ICP v${updated.activeVersion?.version ?? proposal.baseVersionNumber + 1} فوراً لوكلاء البحث والتقييم في هذه المساحة.`
      );
      await onIcpChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذّر اعتماد الاقتراح.');
    } finally {
      setBusy(false);
    }
  }

  async function handleReject(proposal: IcpChangeProposalItem) {
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const updated = await api.rejectIcpProposal(slug, proposal.id);
      setOverview(updated);
      setNotice('تم رفض الاقتراح والإبقاء على النسخة الحالية للـ ICP كما هي.');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذّر رفض الاقتراح.');
    } finally {
      setBusy(false);
    }
  }

  async function handleRollback(version: IcpVersionHistoryItem) {
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const updated = await api.rollbackIcpVersion(slug, version.id);
      setOverview(updated);
      setNotice(`تم التراجع الفوري (Rollback) واستعادة النسخة ICP v${version.version} بكامل أوزانها ومعاييرها.`);
      await onIcpChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذّر تنفيذ التراجع (Rollback).');
    } finally {
      setBusy(false);
    }
  }

  if (loading) {
    return (
      <GlassCard className="lg:col-span-12 p-6 text-center text-xs text-[var(--text-secondary)]">
        جاري تحميل محرك التعلم الذاتي للـ ICP وسجل النسخ...
      </GlassCard>
    );
  }

  if (!overview) {
    return null;
  }

  const closedPct = Math.min(100, Math.round((overview.closedDealsCount / overview.minimumClosedDeals) * 100));
  const wonPct = Math.min(100, Math.round((overview.wonDealsCount / overview.minimumWonDeals) * 100));

  return (
    <GlassCard strong className="lg:col-span-12 space-y-5">
      {/* Header + Action Button */}
      <div className="flex flex-col justify-between gap-4 border-b border-[var(--glass-border)] pb-4 lg:flex-row lg:items-center">
        <div>
          <div className="flex flex-wrap items-center gap-2">
            <Brain className="h-5 w-5 text-[var(--ai-ink)]" />
            <h3 className="text-base font-extrabold">محرك التعلم الذاتي للـ ICP (Self-Learning Loop)</h3>
            <span className="rounded-full border border-[var(--ai-cyan)]/35 bg-[var(--ai-cyan)]/10 px-2.5 py-0.5 text-[10px] font-bold text-[var(--ai-ink)]">
              حماية ±{overview.maxWeightDelta} نقطة
            </span>
            <span className="inline-flex items-center gap-1 rounded-full border border-emerald-500/35 bg-emerald-500/10 px-2.5 py-0.5 text-[10px] font-bold text-emerald-400">
              <Compass className="h-3 w-3" />
              {overview.explorationBudgetPercent}% ميزانية استكشاف دائمة
            </span>
          </div>
          <p className="mt-1.5 text-xs text-[var(--text-secondary)]">
            يتعلم المحرك من الصفقات المغلقة (Closed Won / Lost) داخل هذه المساحة فقط، ويقترح تعديل أوزان التقييم بدليل واضح —
            <strong> لا يُعدّل أي وزن تلقائياً إلا بعد موافقتك</strong> مع إمكانية التراجع لأي نسخة بضغطة زر.
          </p>
        </div>

        <button
          type="button"
          disabled={busy}
          onClick={handleEvaluate}
          className="inline-flex items-center justify-center gap-2 rounded-2xl px-4 py-2.5 text-xs font-extrabold shadow transition hover:brightness-110 disabled:opacity-60"
          style={{ backgroundColor: accent, color: accentText }}
        >
          <Sparkles className="h-4 w-4" />
          {busy ? 'جاري التحليل...' : 'تحليل الصفقات وتوليد اقتراح تعلم'}
        </button>
      </div>

      {/* Notices / Errors */}
      {notice && (
        <div className="rounded-2xl border border-emerald-500/35 bg-emerald-500/10 px-4 py-3 text-xs font-semibold text-emerald-300">
          {notice}
        </div>
      )}
      {error && (
        <div className="rounded-2xl border border-amber-500/40 bg-amber-500/10 px-4 py-3 text-xs font-semibold text-amber-300">
          {error}
        </div>
      )}

      {/* Sample Size Eligibility Progress Bars */}
      <div className="grid grid-cols-1 gap-3 md:grid-cols-3">
        <div className="rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3.5 text-xs">
          <div className="flex items-center justify-between font-bold">
            <span>الصفقات المغلقة (الحد الأدنى)</span>
            <span className="ltr-value font-extrabold" style={{ color: closedPct >= 100 ? '#10B981' : accent }}>
              {overview.closedDealsCount} / {overview.minimumClosedDeals}
            </span>
          </div>
          <div className="mt-2 h-2 overflow-hidden rounded-full bg-[var(--glass-surface-subtle)]">
            <div
              className="h-full rounded-full transition-all duration-500"
              style={{ width: `${closedPct}%`, backgroundColor: closedPct >= 100 ? '#10B981' : accent }}
            />
          </div>
          <div className="mt-1.5 text-[11px] text-[var(--text-muted)]">
            رابحة: {overview.wonDealsCount} · خاسرة: {overview.lostDealsCount}
          </div>
        </div>

        <div className="rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3.5 text-xs">
          <div className="flex items-center justify-between font-bold">
            <span>الصفقات الرابحة (Closed Won)</span>
            <span className="ltr-value font-extrabold" style={{ color: wonPct >= 100 ? '#10B981' : accent }}>
              {overview.wonDealsCount} / {overview.minimumWonDeals}
            </span>
          </div>
          <div className="mt-2 h-2 overflow-hidden rounded-full bg-[var(--glass-surface-subtle)]">
            <div
              className="h-full rounded-full transition-all duration-500"
              style={{ width: `${wonPct}%`, backgroundColor: wonPct >= 100 ? '#10B981' : accent }}
            />
          </div>
          <div className="mt-1.5 text-[11px] text-[var(--text-muted)]">
            مطلوب {overview.minimumWonDeals} صفقات رابحة على الأقل لاكتشاف نمط النجاح
          </div>
        </div>

        <div className="rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3.5 text-xs">
          <div className="flex items-center justify-between font-bold">
            <span className="flex items-center gap-1.5">
              <ShieldCheck className="h-4 w-4 text-[var(--ai-ink)]" />
              حالة الأهلية الإحصائية
            </span>
            <StatusBadge
              status={overview.isEligibleForProposal ? 'Ready' : 'Pending'}
              label={overview.isEligibleForProposal ? 'جاهز للتعلم ✓' : 'قيد جمع العينة'}
            />
          </div>
          <p className="mt-2 text-[11px] leading-relaxed text-[var(--text-secondary)]">
            {overview.isEligibleForProposal
              ? `النسخة النشطة حالياً: ICP v${overview.activeVersion?.version ?? 1}. يمكنك الآن تشغيل التحليل لتوليد اقتراح أوزان جديد.`
              : overview.ineligibilityReasonAr}
          </p>
        </div>
      </div>

      {/* Proposals List & Visual Diff */}
      <div className="space-y-3">
        <div className="flex items-center justify-between">
          <h4 className="flex items-center gap-2 text-sm font-extrabold">
            <FileSearch className="h-4 w-4" style={{ color: accent }} />
            اقتراحات تعديل الأوزان ({overview.proposals.length})
          </h4>
          <span className="text-[11px] text-[var(--text-muted)]">
            مجموع الأوزان يظل دائماً 100% · أقصى تعديل لأي معيار ±{overview.maxWeightDelta}
          </span>
        </div>

        {overview.proposals.length === 0 ? (
          <div className="rounded-2xl border border-dashed border-[var(--glass-border)] p-5 text-center text-xs text-[var(--text-muted)]">
            لا توجد اقتراحات تعلم بعد في هذه المساحة. عند إغلاق {overview.minimumClosedDeals} صفقات ({overview.minimumWonDeals} رابحة
            على الأقل)، اضغط «تحليل الصفقات وتوليد اقتراح تعلم» لمراجعة الفروقات والأدلة هنا.
          </div>
        ) : (
          <div className="space-y-4">
            {overview.proposals.map((p) => {
              const st = statusMeta(p.status);
              const isExpanded = expandedEvidenceId === p.id;
              return (
                <div
                  key={p.id}
                  className="rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-4 space-y-3.5"
                >
                  {/* Proposal top bar */}
                  <div className="flex flex-col justify-between gap-3 sm:flex-row sm:items-center">
                    <div className="space-y-1">
                      <div className="flex flex-wrap items-center gap-2">
                        <StatusBadge status={st.badgeStatus} label={st.label} />
                        <span className="ltr-value rounded-lg bg-[var(--glass-surface-subtle)] px-2 py-0.5 text-[11px] font-bold">
                          Base v{p.baseVersionNumber}
                          {p.appliedVersionNumber ? ` → v${p.appliedVersionNumber}` : ` → v${p.baseVersionNumber + 1}`}
                        </span>
                        <span className="text-[11px] text-[var(--text-muted)]">
                          العينة: {p.sampleSize} صفقة ({p.wonCount} رابحة / {p.lostCount} خاسرة)
                        </span>
                      </div>
                      <p className="text-xs leading-relaxed text-[var(--text-secondary)]">{p.summaryAr}</p>
                    </div>

                    {p.status === 'Pending' && (
                      <div className="flex flex-wrap items-center gap-2 shrink-0">
                        <button
                          type="button"
                          disabled={busy}
                          onClick={() => handleApprove(p)}
                          className="inline-flex items-center gap-1.5 rounded-xl bg-emerald-500 px-3.5 py-2 text-xs font-extrabold text-[#121110] transition hover:brightness-110 disabled:opacity-60"
                        >
                          <CheckCircle2 className="h-3.5 w-3.5" />
                          موافقة وتطبيق (إنشاء v{p.baseVersionNumber + 1})
                        </button>
                        <button
                          type="button"
                          disabled={busy}
                          onClick={() => handleReject(p)}
                          className="inline-flex items-center gap-1.5 rounded-xl border border-red-500/40 px-3 py-2 text-xs font-bold text-red-400 transition hover:bg-red-500/10 disabled:opacity-60"
                        >
                          <XCircle className="h-3.5 w-3.5" />
                          رفض
                        </button>
                      </div>
                    )}
                  </div>

                  {/* 5-Criterion Side-by-Side Diff Table */}
                  <div className="overflow-x-auto rounded-xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)]">
                    <table className="w-full text-right text-xs">
                      <thead>
                        <tr className="border-b border-[var(--glass-border)] text-[11px] text-[var(--text-muted)]">
                          <th className="px-3 py-2 font-bold">المعيار</th>
                          <th className="px-3 py-2 font-bold">الوزن الحالي</th>
                          <th className="px-3 py-2 font-bold">الوزن المقترح</th>
                          <th className="px-3 py-2 font-bold">التغيير (Delta)</th>
                          <th className="px-3 py-2 font-bold">إشارة الرابح vs الخاسر</th>
                          <th className="px-3 py-2 font-bold">سبب التعديل</th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-[var(--glass-border)]/50">
                        {p.weightDiffs.map((d) => {
                          const isUp = d.delta > 0;
                          const isDown = d.delta < 0;
                          return (
                            <tr key={d.criterion} className="hover:bg-[var(--glass-surface-subtle)]">
                              <td className="px-3 py-2 font-bold">{d.labelAr}</td>
                              <td className="ltr-value px-3 py-2 text-[var(--text-secondary)]">{d.oldWeight}%</td>
                              <td className="ltr-value px-3 py-2 font-extrabold">{d.newWeight}%</td>
                              <td className="px-3 py-2">
                                <span
                                  className={`ltr-value inline-flex items-center gap-0.5 rounded-lg px-2 py-0.5 text-[11px] font-extrabold ${
                                    isUp
                                      ? 'bg-emerald-500/15 text-emerald-400'
                                      : isDown
                                        ? 'bg-red-500/15 text-red-400'
                                        : 'bg-[var(--glass-surface-subtle)] text-[var(--text-muted)]'
                                  }`}
                                >
                                  {isUp && <ArrowUpRight className="h-3 w-3" />}
                                  {isDown && <ArrowDownRight className="h-3 w-3" />}
                                  {!isUp && !isDown && <Minus className="h-3 w-3" />}
                                  {isUp ? `+${d.delta}` : d.delta}
                                </span>
                              </td>
                              <td className="ltr-value px-3 py-2 text-[11px] text-[var(--text-muted)]">
                                Won {d.wonAvgSignal} · Lost {d.lostAvgSignal}
                              </td>
                              <td className="px-3 py-2 text-[11px] text-[var(--text-secondary)]">{d.reasonAr}</td>
                            </tr>
                          );
                        })}
                      </tbody>
                    </table>
                  </div>

                  {/* Expandable Evidences Toggle */}
                  <div>
                    <button
                      type="button"
                      onClick={() => setExpandedEvidenceId(isExpanded ? null : p.id)}
                      className="inline-flex items-center gap-1.5 text-[11px] font-bold text-[var(--ai-ink)] hover:underline"
                    >
                      {isExpanded ? <ChevronUp className="h-3.5 w-3.5" /> : <ChevronDown className="h-3.5 w-3.5" />}
                      {isExpanded ? 'إخفاء الصفقات الداعمة' : `عرض الصفقات الداعمة لهذا الاقتراح (${p.evidences.length} صفقة)`}
                    </button>

                    {isExpanded && (
                      <div className="mt-2.5 grid grid-cols-1 gap-2 md:grid-cols-2">
                        {p.evidences.map((ev) => {
                          const isWon = ev.result.toLowerCase() === 'won';
                          return (
                            <div
                              key={ev.id}
                              className="rounded-xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-2.5 text-[11px]"
                            >
                              <div className="flex items-center justify-between gap-2">
                                <span className="font-bold">
                                  {ev.industry} · {ev.city}
                                </span>
                                <span
                                  className={`rounded-md px-2 py-0.5 text-[10px] font-extrabold ${
                                    isWon ? 'bg-emerald-500/20 text-emerald-300' : 'bg-red-500/20 text-red-300'
                                  }`}
                                >
                                  {isWon ? 'Closed Won' : 'Closed Lost'}
                                </span>
                              </div>
                              <div className="mt-1 text-[var(--text-secondary)]">{ev.signalSummaryAr}</div>
                            </div>
                          );
                        })}
                      </div>
                    )}
                  </div>
                </div>
              );
            })}
          </div>
        )}
      </div>

      {/* Version History & 1-Click Rollback Table */}
      <div className="space-y-2.5 pt-2 border-t border-[var(--glass-border)]">
        <h4 className="flex items-center gap-2 text-sm font-extrabold">
          <History className="h-4 w-4" style={{ color: accent }} />
          سجل نسخ الـ ICP والتراجع الفوري (Version History &amp; Rollback)
        </h4>

        <div className="space-y-2">
          {overview.versionHistory.map((ver) => {
            const w = parseWeights(ver.weightsJson);
            return (
              <div
                key={ver.id}
                className={`flex flex-col justify-between gap-3 rounded-2xl border p-3.5 text-xs sm:flex-row sm:items-center ${
                  ver.isActive
                    ? 'border-emerald-500/45 bg-emerald-500/10'
                    : 'border-[var(--glass-border)] bg-[var(--glass-surface-subtle)]'
                }`}
              >
                <div className="space-y-1">
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="ltr-value text-sm font-extrabold">ICP v{ver.version}</span>
                    {ver.isActive ? (
                      <StatusBadge status="Ready" label="نشطة حالياً ✓" />
                    ) : (
                      <span className="rounded-lg bg-[var(--glass-surface-subtle)] px-2 py-0.5 text-[10px] text-[var(--text-muted)]">
                        نسخة سابقة محفوظة
                      </span>
                    )}
                    <span className="ltr-value text-[11px] text-[var(--text-muted)]">
                      {new Date(ver.createdAt).toLocaleString('en-GB')}
                    </span>
                  </div>
                  <div className="ltr-value flex flex-wrap gap-2 text-[11px] text-[var(--text-secondary)]">
                    <span>ICP Fit: <strong>{w.icpFit}%</strong></span>
                    <span>· Digital Need: <strong>{w.digitalNeed}%</strong></span>
                    <span>· Buying Power: <strong>{w.buyingPower}%</strong></span>
                    <span>· Reachability: <strong>{w.reachability}%</strong></span>
                    <span>· Timing: <strong>{w.timing}%</strong></span>
                  </div>
                </div>

                {!ver.isActive && (
                  <button
                    type="button"
                    disabled={busy}
                    onClick={() => handleRollback(ver)}
                    className="inline-flex items-center gap-1.5 rounded-xl border border-amber-500/45 bg-amber-500/15 px-3.5 py-2 text-xs font-extrabold text-amber-300 transition hover:bg-amber-500/25 disabled:opacity-60 shrink-0"
                  >
                    <RotateCcw className="h-3.5 w-3.5" />
                    تراجع لهذه النسخة (Rollback)
                  </button>
                )}
              </div>
            );
          })}
        </div>
      </div>
    </GlassCard>
  );
}
