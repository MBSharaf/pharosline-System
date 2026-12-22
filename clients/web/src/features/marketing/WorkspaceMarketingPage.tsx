import { useCallback, useEffect, useState, type FormEvent } from 'react';
import {
  Archive,
  Calendar,
  Check,
  Gift,
  Layers,
  Megaphone,
  Plus,
  RefreshCw,
  Rocket,
  ShieldCheck,
  Sparkles,
  Trash2,
  TrendingUp,
  Wand2,
} from 'lucide-react';
import { GlassCard, StatusBadge } from '../../components/ui/GlassPrimitives';
import {
  api,
  ApiError,
  type CampaignItem,
  type MarketingPlanItem,
  type MarketingSkillItem,
  type SeasonalEventItem,
} from '../../lib/api';

interface WorkspaceMarketingPageProps {
  slug: string;
  workspaceNameAr: string;
  accent: string;
  accentText: string;
  onDataChanged: () => void;
}

const PLAN_TYPE_LABELS: Record<string, string> = {
  Seasonal: 'حملة موسم (رمضان / مواسم مصر)',
  PaidAds: 'استراتيجية إعلانات ممولة (Paid Ads)',
  Growth90d: 'خطة نمو 90 يوماً (Solo Founder)',
};

const PROVENANCE_BADGE: Record<string, { labelAr: string; cls: string }> = {
  YourData: { labelAr: 'من بياناتك ✓', cls: 'border-emerald-500/45 bg-emerald-500/15 text-emerald-300' },
  Source: { labelAr: 'مصدر موثق', cls: 'border-cyan-500/45 bg-cyan-500/15 text-cyan-300' },
  Assumption: { labelAr: 'افتراض تخطيطي', cls: 'border-amber-500/45 bg-amber-500/15 text-amber-300' },
};

export function WorkspaceMarketingPage({
  slug,
  workspaceNameAr,
  accent,
  accentText,
  onDataChanged,
}: WorkspaceMarketingPageProps) {
  const [plans, setPlans] = useState<MarketingPlanItem[]>([]);
  const [campaigns, setCampaigns] = useState<CampaignItem[]>([]);
  const [skills, setSkills] = useState<MarketingSkillItem[]>([]);
  const [seasons, setSeasons] = useState<SeasonalEventItem[]>([]);
  const [selectedPlanId, setSelectedPlanId] = useState<string | null>(null);

  // Generator controls
  const [planType, setPlanType] = useState<'Seasonal' | 'PaidAds' | 'Growth90d'>('Seasonal');
  const [seasonId, setSeasonId] = useState<string>('');
  const [objective, setObjective] = useState('');
  const [budgetEgp, setBudgetEgp] = useState('6000');
  const [selectedSkillIds, setSelectedSkillIds] = useState<string[]>([]);

  // Quick Campaign Creator
  const [campName, setCampName] = useState('');
  const [campChannel, setCampChannel] = useState('Meta Ads + WhatsApp');
  const [campStarts, setCampStarts] = useState('2027-01-20');
  const [campEnds, setCampEnds] = useState('2027-02-20');
  const [campBudget, setCampBudget] = useState('5000');
  const [campOffer, setCampOffer] = useState('');

  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const loadAll = useCallback(async () => {
    setLoading(true);
    try {
      const [pList, cList, skList, seList] = await Promise.all([
        api.listWorkspaceMarketingPlans(slug),
        api.listWorkspaceCampaigns(slug),
        api.listMarketingSkills(),
        api.listSeasonalEvents(),
      ]);
      setPlans(pList);
      setCampaigns(cList);
      setSkills(skList.filter((s) => s.isActive));
      setSeasons(seList);
      if (seList.length > 0 && !seasonId) setSeasonId(seList[0].id);
      if (pList.length > 0 && (!selectedPlanId || !pList.some((x) => x.id === selectedPlanId))) {
        setSelectedPlanId(pList[0].id);
      } else if (pList.length === 0) {
        setSelectedPlanId(null);
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر تحميل قسم التسويق الذكي.');
    } finally {
      setLoading(false);
    }
  }, [slug, seasonId, selectedPlanId]);

  useEffect(() => {
    setSelectedPlanId(null);
    loadAll();
  }, [slug]);

  const selectedPlan = plans.find((p) => p.id === selectedPlanId) ?? plans[0] ?? null;

  async function handleGeneratePlan(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const created = await api.generateWorkspaceMarketingPlan(slug, {
        planType,
        targetObjective: objective.trim() || `نمو عملاء ومبيعات ${workspaceNameAr}`,
        budgetEgp: Number(budgetEgp) || 0,
        seasonalEventId: planType === 'Seasonal' && seasonId ? seasonId : null,
        skillIds: selectedSkillIds.length > 0 ? selectedSkillIds : null,
      });
      setSelectedPlanId(created.id);
      setNotice(`تم توليد خطة «${created.title}» بتطبيق ${created.skillsUsed.length} مهارة تسويق وبشفافية كاملة لكل رقم!`);
      await loadAll();
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر توليد خطة التسويق.');
    } finally {
      setBusy(false);
    }
  }

  async function handlePromotePlanToCampaign(plan: MarketingPlanItem) {
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const matchedSeason = seasons.find((s) => s.id === plan.seasonalEventId);
      const start = matchedSeason?.startsOn ?? new Date(Date.now() + 86400_000 * 7).toISOString().slice(0, 10);
      const end = matchedSeason?.endsOn ?? new Date(Date.now() + 86400_000 * 37).toISOString().slice(0, 10);
      await api.createWorkspaceCampaign(slug, {
        marketingPlanId: plan.id,
        seasonalEventId: plan.seasonalEventId,
        name: plan.title,
        channel: plan.content.channelsAndBudget[0]?.channel ?? 'Meta Ads + Organic',
        objective: plan.targetObjective,
        startsOn: start,
        endsOn: end,
        budgetEgp: plan.budgetEgp > 0 ? plan.budgetEgp : 5000,
        creativeAngles: plan.content.creativeIdeas.map((c) => c.titleAr),
        offerDiscountAr: plan.content.offersAndDiscounts[0]?.discountOrIncentiveAr ?? 'عرض موسمي مخصص',
      });
      setNotice('تم تحويل الخطة إلى حملة مجدولة في التقويم الموحد — يمكنك فحص التعارضات والميزانية الآن في Marketing Hub!');
      await loadAll();
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر تحويل الخطة لحملة.');
    } finally {
      setBusy(false);
    }
  }

  async function handleCreateCampaign(e: FormEvent) {
    e.preventDefault();
    if (!campName.trim()) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      await api.createWorkspaceCampaign(slug, {
        marketingPlanId: selectedPlan?.id ?? null,
        seasonalEventId: seasonId || null,
        name: campName.trim(),
        channel: campChannel,
        objective: campName.trim(),
        startsOn: campStarts,
        endsOn: campEnds,
        budgetEgp: Number(campBudget) || 0,
        creativeAngles: [],
        offerDiscountAr: campOffer.trim(),
      });
      setCampName('');
      setCampOffer('');
      setNotice('تمت إضافة الحملة لجدول هذه المساحة وتحديث Marketing Hub تلقائياً.');
      await loadAll();
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر إنشاء الحملة.');
    } finally {
      setBusy(false);
    }
  }

  return (
    <div className="space-y-4">
      {/* Marketing Agent Generator Card */}
      <GlassCard strong accentColor={accent} className="space-y-4 p-5 ps-6">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div>
            <div className="flex items-center gap-2 text-xs font-extrabold text-[var(--ai-ink)]">
              <Megaphone className="h-4 w-4" />
              <span>وكيل التسويق الذكي (Marketing Agent) — {workspaceNameAr} · \$0</span>
            </div>
            <h3 className="mt-1 text-lg font-extrabold">خطط إعلانات ممولة، نمو 90 يوم، وحملات مواسم مصر بوسوم شفافية لكل رقم</h3>
          </div>
          <button onClick={loadAll} className="glass-pill flex items-center gap-1 rounded-xl px-3 py-1.5 text-xs font-bold">
            <RefreshCw className="h-3.5 w-3.5" /> تحديث
          </button>
        </div>

        <form onSubmit={handleGeneratePlan} className="space-y-3 text-xs">
          <div className="grid grid-cols-1 gap-2.5 md:grid-cols-12">
            <div className="md:col-span-4">
              <label className="mb-1 block font-bold text-[var(--text-secondary)]">نوع الخطة</label>
              <select
                value={planType}
                onChange={(e) => setPlanType(e.target.value as 'Seasonal' | 'PaidAds' | 'Growth90d')}
                className="pharos-input w-full rounded-xl px-3 py-2.5 font-bold"
              >
                <option value="Seasonal">حملة موسم (رمضان / مواسم مصر)</option>
                <option value="PaidAds">استراتيجية إعلانات ممولة (Paid Ads)</option>
                <option value="Growth90d">خطة نمو 90 يوماً (Solo Founder)</option>
              </select>
            </div>

            {planType === 'Seasonal' && (
              <div className="md:col-span-4">
                <label className="mb-1 block font-bold text-[var(--text-secondary)]">الموسم المصري المستهدف</label>
                <select
                  value={seasonId}
                  onChange={(e) => setSeasonId(e.target.value)}
                  className="pharos-input w-full rounded-xl px-3 py-2.5"
                >
                  {seasons.map((s) => (
                    <option key={s.id} value={s.id}>
                      {s.nameAr} ({s.startsOn}) {s.isWithinAlertWindow ? `— متبقي ${s.daysUntilStart} يوم!` : ''}
                    </option>
                  ))}
                </select>
              </div>
            )}

            <div className={planType === 'Seasonal' ? 'md:col-span-4' : 'md:col-span-5'}>
              <label className="mb-1 block font-bold text-[var(--text-secondary)]">الميزانية المقترحة (EGP)</label>
              <input
                type="number"
                min={0}
                step={500}
                value={budgetEgp}
                onChange={(e) => setBudgetEgp(e.target.value)}
                className="pharos-input ltr-value w-full rounded-xl px-3 py-2.5 font-bold"
              />
            </div>

            <div className="md:col-span-12">
              <label className="mb-1 block font-bold text-[var(--text-secondary)]">الهدف التسويقي المحدد (اختياري)</label>
              <input
                value={objective}
                onChange={(e) => setObjective(e.target.value)}
                placeholder={`مثال: جذب أول 10 عملاء في موسم رمضان لمشروع ${workspaceNameAr}...`}
                className="pharos-input w-full rounded-xl px-3.5 py-2.5"
              />
            </div>
          </div>

          {/* Marketing Skills Selector */}
          {skills.length > 0 && (
            <div className="space-y-1.5">
              <div className="text-[11px] font-bold text-[var(--text-muted)]">
                مهارات التسويق (`MarketingSkills`) المطبّقة في الخطة (اتركها فارغة للاختيار التلقائي الأنسب):
              </div>
              <div className="flex flex-wrap gap-1.5">
                {skills.map((sk) => {
                  const picked = selectedSkillIds.includes(sk.id);
                  return (
                    <button
                      key={sk.id}
                      type="button"
                      onClick={() =>
                        setSelectedSkillIds((prev) =>
                          prev.includes(sk.id) ? prev.filter((id) => id !== sk.id) : [...prev, sk.id]
                        )
                      }
                      className={`rounded-xl border px-2.5 py-1.5 text-[11px] font-bold transition ${
                        picked
                          ? 'border-[var(--ai-cyan)] bg-[var(--ai-cyan)]/20 text-[var(--ai-ink)]'
                          : 'glass-pill border-[var(--glass-border)] text-[var(--text-secondary)]'
                      }`}
                    >
                      {sk.name} <span className="ltr-value opacity-70">v{sk.version}</span>
                    </button>
                  );
                })}
              </div>
            </div>
          )}

          <button
            type="submit"
            disabled={busy}
            className="flex items-center gap-2 rounded-2xl px-5 py-2.5 font-extrabold shadow transition hover:brightness-110 disabled:opacity-50"
            style={{ backgroundColor: accent, color: accentText }}
          >
            <Wand2 className="h-4 w-4" />
            <span>{busy ? 'جاري بناء خطة التسويق الموثقة...' : 'توليد خطة تسويق مخصصة بوسوم الشفافية ($0)'}</span>
          </button>
        </form>
      </GlassCard>

      {notice && (
        <div className="rounded-2xl border border-emerald-500/35 bg-emerald-500/12 px-4 py-3 text-xs font-bold text-emerald-400">
          {notice}
        </div>
      )}
      {error && (
        <div className="rounded-2xl border border-red-500/35 bg-red-500/12 px-4 py-3 text-xs font-bold text-red-400">
          {error}
        </div>
      )}

      {/* Plans List + Detailed Provenance Viewer */}
      {loading ? (
        <GlassCard className="p-8 text-center text-xs text-[var(--text-muted)]">جاري تحميل خطط وحملات المشروع...</GlassCard>
      ) : (
        <div className="grid grid-cols-1 gap-4 xl:grid-cols-12">
          {/* Left: Generated Plans */}
          <div className="space-y-2.5 xl:col-span-4">
            <div className="px-1 text-xs font-extrabold text-[var(--text-secondary)]">الخطط المحفوظة ({plans.length})</div>
            {plans.length === 0 ? (
              <GlassCard className="p-6 text-center text-xs text-[var(--text-muted)]">
                لم يتم توليد خطة تسويق لهذا المشروع بعد. اختر نوع الخطة بالأعلى واضغط توليد.
              </GlassCard>
            ) : (
              plans.map((p) => (
                <button
                  key={p.id}
                  onClick={() => setSelectedPlanId(p.id)}
                  className={`w-full rounded-2xl border p-4 text-start transition ${
                    selectedPlan?.id === p.id
                      ? 'glass-panel-strong border-[var(--ai-cyan)]/60 shadow-lg'
                      : 'glass-panel border-[var(--glass-border)] hover:border-[var(--pharos-amber)]/35'
                  }`}
                >
                  <div className="flex items-center justify-between gap-2">
                    <span className="rounded-lg bg-[var(--glass-surface-subtle)] px-2 py-0.5 text-[10px] font-extrabold text-[var(--ai-ink)]">
                      {PLAN_TYPE_LABELS[p.planType] ?? p.planType}
                    </span>
                    <StatusBadge status={p.status === 'Approved' ? 'Connected' : 'Warning'} label={p.status === 'Approved' ? 'معتمدة ✓' : 'مسودة'} />
                  </div>
                  <div className="mt-2 text-sm font-extrabold">{p.title}</div>
                  <div className="mt-1 flex items-center justify-between text-[11px] text-[var(--text-muted)]">
                    <span className="ltr-value font-bold text-[var(--amber-ink)]">{p.budgetEgp.toLocaleString()} EGP</span>
                    <span>{p.skillsUsed.length} Skills</span>
                  </div>
                </button>
              ))
            )}
          </div>

          {/* Right: Plan Full Detail with Provenance Badges */}
          <div className="space-y-4 xl:col-span-8">
            {!selectedPlan ? (
              <GlassCard className="p-8 text-center text-xs text-[var(--text-muted)]">
                اختر خطة لعرض المؤشرات والأفكار الإبداعية والعروض والجدول الزمني.
              </GlassCard>
            ) : (
              <GlassCard strong className="space-y-4 p-5 text-xs">
                <div className="flex flex-wrap items-start justify-between gap-3 border-b border-[var(--glass-border)] pb-3">
                  <div>
                    <div className="flex flex-wrap items-center gap-1.5">
                      {selectedPlan.seasonalEventNameAr && (
                        <span className="rounded-lg border border-amber-500/40 bg-amber-500/15 px-2.5 py-0.5 text-[10px] font-extrabold text-amber-300">
                          {selectedPlan.seasonalEventNameAr}
                        </span>
                      )}
                      <span className="ltr-value text-[10px] text-[var(--text-muted)]">{selectedPlan.modelUsed}</span>
                    </div>
                    <h4 className="mt-1.5 text-base font-extrabold">{selectedPlan.title}</h4>
                    <p className="mt-1 leading-relaxed text-[var(--text-secondary)]">{selectedPlan.content.executiveSummaryAr}</p>
                  </div>
                  <div className="flex flex-wrap gap-1.5">
                    {selectedPlan.status !== 'Approved' && (
                      <button
                        disabled={busy}
                        onClick={async () => {
                          await api.approveWorkspaceMarketingPlan(slug, selectedPlan.id);
                          setNotice('تم اعتماد خطة التسويق بنجاح.');
                          await loadAll();
                          onDataChanged();
                        }}
                        className="flex items-center gap-1 rounded-xl bg-emerald-500 px-3 py-1.5 font-extrabold text-[#11100E]"
                      >
                        <Check className="h-3.5 w-3.5" /> اعتماد
                      </button>
                    )}
                    <button
                      disabled={busy}
                      onClick={() => handlePromotePlanToCampaign(selectedPlan)}
                      className="flex items-center gap-1 rounded-xl px-3 py-1.5 font-extrabold shadow"
                      style={{ backgroundColor: accent, color: accentText }}
                    >
                      <Rocket className="h-3.5 w-3.5" /> تحويل لحملة بالتقويم
                    </button>
                    <button
                      disabled={busy}
                      onClick={async () => {
                        await api.archiveWorkspaceMarketingPlan(slug, selectedPlan.id);
                        await loadAll();
                      }}
                      className="glass-pill rounded-xl p-1.5 text-[var(--text-muted)] hover:text-red-400"
                      title="أرشفة"
                    >
                      <Archive className="h-4 w-4" />
                    </button>
                  </div>
                </div>

                {/* Skills Used Traceability */}
                {selectedPlan.skillsUsed.length > 0 && (
                  <div className="flex flex-wrap items-center gap-1.5">
                    <span className="text-[11px] font-bold text-[var(--text-muted)]">الـ Skills المطبّقة:</span>
                    {selectedPlan.skillsUsed.map((sk) => (
                      <span key={sk.id} className="rounded-lg border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] px-2 py-0.5 text-[10px] font-bold">
                        {sk.name} (v{sk.version})
                      </span>
                    ))}
                  </div>
                )}

                {/* Transparent Provenance Metrics Grid */}
                <div className="space-y-2">
                  <div className="flex items-center justify-between">
                    <span className="flex items-center gap-1.5 font-extrabold">
                      <ShieldCheck className="h-4 w-4 text-emerald-400" />
                      <span>الأرقام والمؤشرات (بوسم مصدر شفاف 100%)</span>
                    </span>
                  </div>
                  <div className="grid grid-cols-1 gap-2.5 sm:grid-cols-2">
                    {selectedPlan.content.metrics.map((m, idx) => {
                      const badge = PROVENANCE_BADGE[m.provenance] ?? PROVENANCE_BADGE.Assumption;
                      return (
                        <div key={idx} className="rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3">
                          <div className="flex items-center justify-between gap-2">
                            <span className="font-bold text-[var(--text-secondary)]">{m.labelAr}</span>
                            <span className={`shrink-0 rounded-md border px-2 py-0.5 text-[10px] font-extrabold ${badge.cls}`}>
                              {badge.labelAr}
                            </span>
                          </div>
                          <div className="mt-1 text-sm font-extrabold">{m.valueText}</div>
                          <div className="mt-1 text-[10px] text-[var(--text-muted)]">{m.evidenceNote}</div>
                        </div>
                      );
                    })}
                  </div>
                </div>

                {/* Channels & Budget Split */}
                <div className="space-y-2">
                  <div className="flex items-center gap-1.5 font-extrabold">
                    <TrendingUp className="h-4 w-4 text-[var(--amber-ink)]" />
                    <span>توزيع الميزانية على القنوات</span>
                  </div>
                  <div className="space-y-2">
                    {selectedPlan.content.channelsAndBudget.map((ch, idx) => (
                      <div key={idx} className="rounded-xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3">
                        <div className="flex items-center justify-between gap-2">
                          <span className="font-extrabold">{ch.channel}</span>
                          <span className="ltr-value font-extrabold text-[var(--amber-ink)]">
                            {ch.allocationEgp.toLocaleString()} EGP ({ch.percentShare}%)
                          </span>
                        </div>
                        <div className="mt-1 text-[11px] text-[var(--text-secondary)]">{ch.objectiveAr}</div>
                      </div>
                    ))}
                  </div>
                </div>

                {/* Creatives + Offers Split */}
                <div className="grid grid-cols-1 gap-3 lg:grid-cols-2">
                  <div className="space-y-2">
                    <div className="flex items-center gap-1.5 font-extrabold">
                      <Sparkles className="h-4 w-4 text-[var(--ai-ink)]" />
                      <span>الأفكار الإبداعية (Creatives)</span>
                    </div>
                    {selectedPlan.content.creativeIdeas.map((cr, idx) => (
                      <div key={idx} className="rounded-xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3">
                        <div className="flex items-center justify-between gap-2">
                          <span className="font-extrabold">{cr.titleAr}</span>
                          <span className="ltr-value rounded bg-[var(--glass-surface-subtle)] px-1.5 py-0.5 text-[10px] font-bold">{cr.format}</span>
                        </div>
                        <div className="mt-1 text-[11px] text-[var(--ai-ink)]">Hook: {cr.hookAr}</div>
                        <div className="mt-0.5 text-[10px] text-[var(--text-muted)]">{cr.angleAr}</div>
                      </div>
                    ))}
                  </div>

                  <div className="space-y-2">
                    <div className="flex items-center gap-1.5 font-extrabold">
                      <Gift className="h-4 w-4 text-emerald-400" />
                      <span>العروض والخصومات المقترحة</span>
                    </div>
                    {selectedPlan.content.offersAndDiscounts.map((of, idx) => (
                      <div key={idx} className="rounded-xl border border-emerald-500/30 bg-emerald-500/8 p-3">
                        <div className="font-extrabold text-emerald-300">{of.offerNameAr}</div>
                        <div className="mt-1 text-[11px]">{of.discountOrIncentiveAr}</div>
                        <div className="mt-1 text-[10px] text-[var(--text-muted)]">
                          الشريحة: {of.targetSegmentAr} · الصلاحية: {of.validityAr}
                        </div>
                      </div>
                    ))}
                  </div>
                </div>

                {/* Weekly Timeline */}
                <div className="space-y-2">
                  <div className="flex items-center gap-1.5 font-extrabold">
                    <Calendar className="h-4 w-4 text-[var(--amber-ink)]" />
                    <span>الجدول الزمني للتنفيذ</span>
                  </div>
                  <div className="grid grid-cols-1 gap-2.5 md:grid-cols-3">
                    {selectedPlan.content.timelineWeeks.map((wk, idx) => (
                      <div key={idx} className="rounded-xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3">
                        <div className="font-extrabold text-[var(--amber-ink)]">{wk.weekLabel}</div>
                        <div className="text-[11px] font-bold">{wk.phaseAr}</div>
                        <ul className="mt-1.5 list-disc space-y-1 ps-4 text-[11px] text-[var(--text-secondary)]">
                          {wk.actionsAr.map((a, i) => (
                            <li key={i}>{a}</li>
                          ))}
                        </ul>
                      </div>
                    ))}
                  </div>
                </div>
              </GlassCard>
            )}
          </div>
        </div>
      )}

      {/* Workspace Campaigns Schedule & Quick Add */}
      <GlassCard className="space-y-3 p-5 text-xs">
        <div className="flex items-center justify-between">
          <h4 className="flex items-center gap-1.5 text-sm font-extrabold">
            <Layers className="h-4 w-4" style={{ color: accent }} />
            حملات هذه المساحة ({campaigns.length}) — تظهر تلقائياً في Marketing Hub لكشف التعارض
          </h4>
        </div>

        <form onSubmit={handleCreateCampaign} className="grid grid-cols-1 gap-2 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3 md:grid-cols-12">
          <input
            required
            value={campName}
            onChange={(e) => setCampName(e.target.value)}
            placeholder="اسم الحملة (مثال: حملة بطولات رمضان المبكرة)"
            className="pharos-input rounded-xl px-3 py-2 md:col-span-3"
          />
          <input
            value={campChannel}
            onChange={(e) => setCampChannel(e.target.value)}
            placeholder="القناة"
            className="pharos-input rounded-xl px-3 py-2 md:col-span-2"
          />
          <input type="date" value={campStarts} onChange={(e) => setCampStarts(e.target.value)} className="pharos-input ltr-value rounded-xl px-2 py-2 md:col-span-2" />
          <input type="date" value={campEnds} onChange={(e) => setCampEnds(e.target.value)} className="pharos-input ltr-value rounded-xl px-2 py-2 md:col-span-2" />
          <input type="number" min={0} value={campBudget} onChange={(e) => setCampBudget(e.target.value)} placeholder="EGP" className="pharos-input ltr-value rounded-xl px-2.5 py-2 md:col-span-1" />
          <button
            type="submit"
            disabled={busy}
            className="flex items-center justify-center gap-1 rounded-xl font-extrabold md:col-span-2"
            style={{ backgroundColor: accent, color: accentText }}
          >
            <Plus className="h-3.5 w-3.5" /> إضافة حملة
          </button>
        </form>

        {campaigns.length > 0 && (
          <div className="space-y-2">
            {campaigns.map((c) => (
              <div
                key={c.id}
                className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] px-3.5 py-2.5"
              >
                <div>
                  <div className="flex flex-wrap items-center gap-2">
                    <span className="font-extrabold">{c.name}</span>
                    <span className="rounded bg-[var(--glass-surface-subtle)] px-2 py-0.5 text-[10px]">{c.channel}</span>
                    <StatusBadge status={c.status === 'Active' ? 'Connected' : 'Warning'} label={c.status} />
                  </div>
                  <div className="ltr-value mt-0.5 text-[11px] text-[var(--text-muted)]">
                    {c.startsOn} → {c.endsOn} · {c.budgetEgp.toLocaleString()} EGP
                    {c.offerDiscountAr ? ` · ${c.offerDiscountAr}` : ''}
                  </div>
                </div>
                <div className="flex items-center gap-1.5">
                  <button
                    onClick={async () => {
                      const next = c.status === 'Active' ? 'Planned' : 'Active';
                      await api.updateWorkspaceCampaign(slug, c.id, {
                        name: c.name,
                        channel: c.channel,
                        objective: c.objective,
                        startsOn: c.startsOn,
                        endsOn: c.endsOn,
                        budgetEgp: c.budgetEgp,
                        offerDiscountAr: c.offerDiscountAr,
                        status: next,
                      });
                      await loadAll();
                      onDataChanged();
                    }}
                    className="glass-pill rounded-lg px-2.5 py-1 text-[11px] font-bold"
                  >
                    {c.status === 'Active' ? 'إرجاع لمخططة' : 'تفعيل الآن'}
                  </button>
                  <button
                    onClick={async () => {
                      await api.deleteWorkspaceCampaign(slug, c.id);
                      await loadAll();
                      onDataChanged();
                    }}
                    className="glass-pill rounded-lg p-1.5 text-[var(--text-muted)] hover:text-red-400"
                  >
                    <Trash2 className="h-3.5 w-3.5" />
                  </button>
                </div>
              </div>
            ))}
          </div>
        )}
      </GlassCard>
    </div>
  );
}
