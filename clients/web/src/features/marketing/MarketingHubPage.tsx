import { useCallback, useEffect, useState, type FormEvent } from 'react';
import {
  AlertTriangle,
  BellRing,
  BookOpen,
  Calendar,
  Compass,
  Edit3,
  Plus,
  RefreshCw,
  ShieldCheck,
  Sparkles,
  Trash2,
  TrendingUp,
  X,
} from 'lucide-react';
import { GlassCard, StatusBadge } from '../../components/ui/GlassPrimitives';
import { TactileMetricCard } from '../../components/ui/BentoWidgets';
import { api, ApiError, type SeasonalEventItem, type UnifiedMarketingHub } from '../../lib/api';

interface MarketingHubPageProps {
  onOpenWorkspaceMarketing: (slug: string) => void;
}

export function MarketingHubPage({ onOpenWorkspaceMarketing }: MarketingHubPageProps) {
  const [hub, setHub] = useState<UnifiedMarketingHub | null>(null);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  // Add Skill Modal
  const [showAddSkill, setShowAddSkill] = useState(false);
  const [skName, setSkName] = useState('');
  const [skSlug, setSkSlug] = useState('');
  const [skCat, setSkCat] = useState('Seasonal');
  const [skVer, setSkVer] = useState('1.0.0');
  const [skSource, setSkSource] = useState('Owner Claude Marketing Skills');
  const [skLicense, setSkLicense] = useState('Internal / MIT');
  const [skMd, setSkMd] = useState('');

  // Edit Season Modal
  const [editingSeason, setEditingSeason] = useState<SeasonalEventItem | null>(null);
  const [seNameAr, setSeNameAr] = useState('');
  const [seStarts, setSeStarts] = useState('');
  const [seEnds, setSeEnds] = useState('');
  const [seAlertDays, setSeAlertDays] = useState('60');
  const [seNotes, setSeNotes] = useState('');

  const loadHub = useCallback(async () => {
    setLoading(true);
    try {
      setHub(await api.getUnifiedMarketingHub());
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر تحميل Marketing Hub الموحد.');
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    loadHub();
  }, [loadHub]);

  async function handleCheck60DayAlerts() {
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const res = await api.checkSeasonalAlerts(true);
      setNotice(
        res.alertsTriggeredCount > 0
          ? `تم فحص تقويم مواسم مصر وبث ${res.alertsTriggeredCount} تنبيه 60-يوم لحظي عبر SignalR (${res.alertedSeasonSlugs.join(', ')})!`
          : 'لا توجد مواسم جديدة تدخل نافذة الـ 60 يوماً اليوم.'
      );
      await loadHub();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر فحص تنبيهات المواسم.');
    } finally {
      setBusy(false);
    }
  }

  async function handleAddSkill(e: FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      await api.createMarketingSkill({
        slug: skSlug.trim() || skName.trim().toLowerCase().replace(/[^a-z0-9]+/g, '-'),
        name: skName.trim(),
        category: skCat,
        version: skVer.trim() || '1.0.0',
        sourceRef: skSource.trim() || 'Owner Claude Skills',
        license: skLicense.trim() || 'Internal',
        instructionsMarkdown: skMd.trim(),
      });
      setShowAddSkill(false);
      setSkName('');
      setSkSlug('');
      setSkMd('');
      setNotice('تم تسجيل مهارة التسويق الجديدة في السجل وتفعيلها لوكيل التسويق!');
      await loadHub();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر إضافة مهارة التسويق.');
    } finally {
      setBusy(false);
    }
  }

  async function handleSaveSeasonEdit(e: FormEvent) {
    e.preventDefault();
    if (!editingSeason) return;
    setBusy(true);
    setError(null);
    try {
      await api.updateSeasonalEvent(editingSeason.id, {
        slug: editingSeason.slug,
        nameAr: seNameAr.trim(),
        nameEn: editingSeason.nameEn,
        category: editingSeason.category,
        startsOn: seStarts,
        endsOn: seEnds,
        isDateEstimated: editingSeason.isDateEstimated,
        alertDaysBefore: Number(seAlertDays) || 60,
        notesAr: seNotes.trim(),
      });
      setEditingSeason(null);
      setNotice('تم تحديث تواريخ الموسم الهجري/الميلادي في تقويم مصر بنجاح.');
      await loadHub();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر تحديث الموسم.');
    } finally {
      setBusy(false);
    }
  }

  if (loading && !hub) {
    return <GlassCard className="p-10 text-center text-xs text-[var(--text-muted)]">جاري تحميل Marketing Hub الموحد...</GlassCard>;
  }

  if (!hub) {
    return <GlassCard className="p-10 text-center text-xs text-red-400">{error ?? 'تعذر تحميل Marketing Hub.'}</GlassCard>;
  }

  return (
    <div className="space-y-5">
      {/* Hero Banner */}
      <GlassCard strong className="p-5">
        <div className="flex flex-col justify-between gap-4 lg:flex-row lg:items-center">
          <div>
            <div className="flex flex-wrap items-center gap-2 text-xs font-extrabold text-[var(--pharos-amber)]">
              <Compass className="h-4 w-4" />
              <span>Marketing Hub الموحد — رؤية استراتيجية للمشاريع الثلاثة (المرحلة 2.9)</span>
              <span className="inline-flex items-center gap-1 rounded-full border border-emerald-500/40 bg-emerald-500/15 px-2.5 py-0.5 text-[10px] text-emerald-300">
                <ShieldCheck className="h-3 w-3" /> معزول 100% عن بيانات الـ Leads (Zero-PII)
              </span>
            </div>
            <h2 className="mt-1 text-xl font-extrabold">تقويم الحملات الموحد، مقارنة الميزانيات، مواسم مصر، وكاشف التعارض</h2>
            <p className="mt-0.5 text-xs text-[var(--text-secondary)]">
              يجمع خطط وحملات PHAROSLINE وSuperMalaab وDentTag في خريطة واحدة لكشف تعارض المواعيد وضغط التشغيل قبل وقوعه.
            </p>
          </div>
          <div className="flex flex-wrap items-center gap-2 text-xs">
            <button
              onClick={handleCheck60DayAlerts}
              disabled={busy}
              className="flex items-center gap-1.5 rounded-xl bg-[var(--pharos-amber)] px-4 py-2 font-extrabold text-[#11100E] shadow transition hover:brightness-110 disabled:opacity-50"
            >
              <BellRing className="h-4 w-4" />
              <span>فحص تنبيهات الـ 60 يوماً</span>
            </button>
            <button onClick={loadHub} className="glass-pill flex items-center gap-1.5 rounded-xl px-3.5 py-2 font-bold">
              <RefreshCw className="h-3.5 w-3.5" /> تحديث
            </button>
          </div>
        </div>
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

      {/* 4 Executive Strategic KPIs */}
      <div className="grid grid-cols-2 gap-3.5 xl:grid-cols-4">
        <TactileMetricCard
          title="إجمالي الميزانيات المخططة (EGP)"
          value={hub.totalPlannedBudgetAllWorkspacesEgp.toLocaleString()}
          subtitle="عبر المشاريع الثلاثة معاً"
          percent={Math.min(100, Math.max(12, Math.round((hub.totalPlannedBudgetAllWorkspacesEgp / 30000) * 100)))}
          accentColor="#DD9933"
          icon={<TrendingUp className="h-4 w-4" />}
        />
        <TactileMetricCard
          title="الحملات المخططة والنشطة"
          value={hub.totalActiveOrPlannedCampaigns}
          subtitle="تقويم استراتيجي موحد"
          percent={Math.min(100, Math.max(15, hub.totalActiveOrPlannedCampaigns * 20))}
          accentColor="#10B981"
          icon={<Calendar className="h-4 w-4" />}
        />
        <TactileMetricCard
          title="مواسم مصر خلال 60 يوماً"
          value={hub.upcomingAlertSeasonsCount}
          subtitle={`تاريخ القاهرة: ${hub.todayCairo}`}
          percent={hub.upcomingAlertSeasonsCount > 0 ? 85 : 20}
          accentColor="#22D3EE"
          icon={<BellRing className="h-4 w-4" />}
        />
        <TactileMetricCard
          title="تعارضات المواعيد والميزانية"
          value={hub.conflictsCount}
          subtitle={hub.conflictsCount === 0 ? 'لا يوجد تضارب حالياً ✓' : 'تحتاج مراجعة المؤسس!'}
          percent={hub.conflictsCount > 0 ? 90 : 10}
          accentColor={hub.conflictsCount > 0 ? '#EF4444' : '#10B981'}
          icon={<AlertTriangle className="h-4 w-4" />}
        />
      </div>

      {/* Conflict & Overload Detector Panel */}
      {hub.conflicts.length > 0 && (
        <GlassCard strong className="space-y-2.5 border-amber-500/45 bg-amber-500/8 p-5 text-xs">
          <div className="flex items-center gap-2 text-sm font-extrabold text-amber-300">
            <AlertTriangle className="h-4 w-4" />
            <span>كاشف التعارض وضغط التشغيل والميزانية ({hub.conflicts.length})</span>
          </div>
          <div className="space-y-2">
            {hub.conflicts.map((cf, idx) => (
              <div
                key={idx}
                className={`rounded-2xl border p-3.5 ${
                  cf.severity === 'critical'
                    ? 'border-red-500/45 bg-red-500/12 text-red-200'
                    : 'border-amber-500/40 bg-black/25 text-amber-200'
                }`}
              >
                <div className="flex items-center justify-between gap-2">
                  <span className="font-extrabold">{cf.titleAr}</span>
                  <span className="ltr-value rounded-md bg-black/30 px-2 py-0.5 text-[10px] font-bold">{cf.code}</span>
                </div>
                <p className="mt-1 text-[11px] leading-relaxed opacity-90">{cf.descriptionAr}</p>
              </div>
            ))}
          </div>
        </GlassCard>
      )}

      {/* 3-Workspace Strategic Comparison */}
      <div className="grid grid-cols-1 gap-4 lg:grid-cols-3">
        {hub.workspaces.map((ws) => {
          const sharePct =
            hub.totalPlannedBudgetAllWorkspacesEgp > 0
              ? Math.round((ws.totalPlannedBudgetEgp / hub.totalPlannedBudgetAllWorkspacesEgp) * 100)
              : 0;
          return (
            <GlassCard key={ws.workspaceId} accentColor={ws.accentHex} className="flex flex-col justify-between space-y-3 p-5 ps-6 text-xs">
              <div>
                <div className="flex items-center justify-between gap-2">
                  <span className="text-base font-extrabold">{ws.nameAr}</span>
                  <span className="ltr-value rounded-lg bg-black/25 px-2 py-0.5 text-[11px] font-extrabold" style={{ color: ws.accentHex }}>
                    {sharePct}% من الميزانية
                  </span>
                </div>
                <div className="mt-3 grid grid-cols-3 gap-2 text-center">
                  <div className="rounded-xl bg-[var(--glass-surface-subtle)] p-2">
                    <div className="ltr-value text-sm font-extrabold">{ws.plansCount}</div>
                    <div className="text-[10px] text-[var(--text-muted)]">الخطط</div>
                  </div>
                  <div className="rounded-xl bg-[var(--glass-surface-subtle)] p-2">
                    <div className="ltr-value text-sm font-extrabold">{ws.activeOrPlannedCampaignsCount}</div>
                    <div className="text-[10px] text-[var(--text-muted)]">الحملات</div>
                  </div>
                  <div className="rounded-xl bg-[var(--glass-surface-subtle)] p-2">
                    <div className="ltr-value text-sm font-extrabold">{ws.totalPlannedBudgetEgp.toLocaleString()}</div>
                    <div className="text-[10px] text-[var(--text-muted)]">EGP</div>
                  </div>
                </div>
                <div className="mt-3 h-2 w-full overflow-hidden rounded-full bg-black/30">
                  <div className="h-full rounded-full transition-all" style={{ width: `${Math.max(4, sharePct)}%`, backgroundColor: ws.accentHex }} />
                </div>
              </div>
              <button
                onClick={() => onOpenWorkspaceMarketing(ws.slug)}
                className="glass-pill w-full rounded-xl py-2 font-extrabold transition hover:brightness-110"
              >
                فتح وكيل التسويق لـ {ws.nameEn} ←
              </button>
            </GlassCard>
          );
        })}
      </div>

      {/* Unified Campaigns + Egypt Seasonal Calendar */}
      <div className="grid grid-cols-1 gap-4 xl:grid-cols-12">
        {/* Egypt Seasonal Calendar */}
        <GlassCard strong className="space-y-3 p-5 text-xs xl:col-span-6">
          <div className="flex items-center justify-between">
            <h3 className="flex items-center gap-2 text-sm font-extrabold">
              <Calendar className="h-4 w-4 text-[var(--pharos-amber)]" />
              <span>تقويم مواسم مصر وتنبيهات الـ 60 يوماً (تواريخ قابلة للتعديل)</span>
            </h3>
          </div>
          <div className="space-y-2.5">
            {hub.seasonalEvents.map((se) => (
              <div
                key={se.id}
                className={`rounded-2xl border p-3.5 ${
                  se.isWithinAlertWindow
                    ? 'border-[var(--ai-cyan)]/55 bg-[var(--ai-cyan)]/10'
                    : 'border-[var(--glass-border)] bg-[var(--glass-surface-subtle)]'
                }`}
              >
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div className="flex items-center gap-2">
                    <span className="font-extrabold">{se.nameAr}</span>
                    {se.isWithinAlertWindow && (
                      <span className="rounded-full bg-[var(--ai-cyan)] px-2 py-0.5 text-[10px] font-extrabold text-[#0B0A09]">
                        تنبيه 60 يوم · متبقي {se.daysUntilStart} يوم!
                      </span>
                    )}
                    {se.isDateEstimated && (
                      <span className="rounded bg-black/25 px-1.5 py-0.5 text-[9px] text-[var(--text-muted)]">هجري تقديري</span>
                    )}
                  </div>
                  <button
                    onClick={() => {
                      setEditingSeason(se);
                      setSeNameAr(se.nameAr);
                      setSeStarts(se.startsOn);
                      setSeEnds(se.endsOn);
                      setSeAlertDays(String(se.alertDaysBefore));
                      setSeNotes(se.notesAr);
                    }}
                    className="glass-pill flex items-center gap-1 rounded-lg px-2 py-1 text-[10px] font-bold"
                  >
                    <Edit3 className="h-3 w-3" /> تعديل التاريخ
                  </button>
                </div>
                <div className="ltr-value mt-1 text-[11px] font-bold text-[var(--pharos-amber)]">
                  {se.startsOn} → {se.endsOn} (تنبيه قبل {se.alertDaysBefore} يوم)
                </div>
                <p className="mt-1 text-[11px] leading-relaxed text-[var(--text-secondary)]">{se.notesAr}</p>
              </div>
            ))}
          </div>
        </GlassCard>

        {/* Unified Cross-Workspace Campaigns Timeline */}
        <GlassCard className="space-y-3 p-5 text-xs xl:col-span-6">
          <h3 className="flex items-center gap-2 text-sm font-extrabold">
            <Sparkles className="h-4 w-4 text-[var(--ai-cyan)]" />
            <span>خريطة الحملات الموحدة عبر الـ 3 مشاريع ({hub.unifiedCampaigns.length})</span>
          </h3>
          {hub.unifiedCampaigns.length === 0 ? (
            <div className="rounded-2xl border border-dashed border-[var(--glass-border)] p-8 text-center text-[var(--text-muted)]">
              لا توجد حملات مجدولة بعد. افتح تبويب «التسويق الذكي» داخل أي مشروع وولّد خطة رمضان ثم اضغط «تحويل لحملة بالتقويم».
            </div>
          ) : (
            <div className="space-y-2.5">
              {hub.unifiedCampaigns.map((c) => (
                <div
                  key={c.id}
                  className="rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3.5"
                >
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <div className="flex items-center gap-2">
                      <span className="h-2.5 w-2.5 rounded-full" style={{ backgroundColor: c.workspaceAccentHex }} />
                      <span className="font-extrabold">{c.name}</span>
                      <span className="rounded bg-black/25 px-2 py-0.5 text-[10px] font-bold">{c.workspaceNameAr}</span>
                    </div>
                    <StatusBadge status={c.status === 'Active' ? 'Connected' : 'Warning'} label={c.status} />
                  </div>
                  <div className="ltr-value mt-1.5 flex flex-wrap items-center justify-between gap-2 text-[11px] text-[var(--text-muted)]">
                    <span>{c.startsOn} → {c.endsOn} · {c.channel}</span>
                    <strong className="text-[var(--pharos-amber)]">{c.budgetEgp.toLocaleString()} EGP</strong>
                  </div>
                  {c.offerDiscountAr && (
                    <div className="mt-1 text-[11px] text-emerald-300">العرض: {c.offerDiscountAr}</div>
                  )}
                </div>
              ))}
            </div>
          )}
        </GlassCard>
      </div>

      {/* Marketing Skills Registry */}
      <GlassCard className="space-y-3 p-5 text-xs">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <div>
            <h3 className="flex items-center gap-2 text-sm font-extrabold">
              <BookOpen className="h-4 w-4 text-[var(--ai-cyan)]" />
              <span>سجل مهارات التسويق الموثّق (`MarketingSkills` — {hub.skills.length})</span>
            </h3>
            <p className="text-[11px] text-[var(--text-secondary)]">
              كل مهارة مسجّلة هنا بنسختها ومصدرها ورخصتها تُحقن تلقائياً داخل وكيل التسويق للمشاريع الثلاثة.
            </p>
          </div>
          <button
            onClick={() => setShowAddSkill(true)}
            className="flex items-center gap-1.5 rounded-xl bg-[var(--ai-cyan)] px-3.5 py-2 font-extrabold text-[#0B0A09]"
          >
            <Plus className="h-4 w-4" /> إضافة Marketing Skill
          </button>
        </div>

        <div className="grid grid-cols-1 gap-3 md:grid-cols-2 lg:grid-cols-3">
          {hub.skills.map((sk) => (
            <div key={sk.id} className="flex flex-col justify-between space-y-2 rounded-2xl border border-[var(--glass-border)] bg-black/20 p-3.5">
              <div>
                <div className="flex items-center justify-between gap-2">
                  <span className="font-extrabold">{sk.name}</span>
                  <span className="ltr-value rounded bg-white/10 px-1.5 py-0.5 text-[10px]">v{sk.version}</span>
                </div>
                <div className="ltr-value mt-0.5 text-[10px] text-[var(--text-muted)]">
                  {sk.slug} · {sk.category} · {sk.license}
                </div>
                <p className="mt-2 line-clamp-3 text-[11px] leading-relaxed text-[var(--text-secondary)]">
                  {sk.instructionsMarkdown}
                </p>
              </div>
              <div className="flex items-center justify-between border-t border-[var(--glass-border)] pt-2">
                <button
                  onClick={async () => {
                    await api.toggleMarketingSkill(sk.id, !sk.isActive);
                    await loadHub();
                  }}
                  className={`rounded-lg px-2.5 py-1 text-[10px] font-extrabold ${
                    sk.isActive ? 'bg-emerald-500/20 text-emerald-300' : 'bg-white/10 text-[var(--text-muted)]'
                  }`}
                >
                  {sk.isActive ? 'مفعّلة ✓' : 'معطّلة'}
                </button>
                <button
                  onClick={async () => {
                    await api.deleteMarketingSkill(sk.id);
                    await loadHub();
                  }}
                  className="rounded-lg p-1 text-[var(--text-muted)] hover:text-red-400"
                >
                  <Trash2 className="h-3.5 w-3.5" />
                </button>
              </div>
            </div>
          ))}
        </div>
      </GlassCard>

      {/* Modal: Add Custom Claude Marketing Skill */}
      {showAddSkill && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/65 p-4 backdrop-blur-sm">
          <GlassCard strong className="w-full max-w-lg space-y-3 p-6 text-xs">
            <div className="flex items-center justify-between">
              <h3 className="text-base font-extrabold">تسجيل مهارة تسويق جديدة (Claude Marketing Skill)</h3>
              <button onClick={() => setShowAddSkill(false)} className="rounded-lg p-1 hover:bg-white/10">
                <X className="h-4 w-4" />
              </button>
            </div>
            <form onSubmit={handleAddSkill} className="space-y-2.5">
              <input required value={skName} onChange={(e) => setSkName(e.target.value)} placeholder="اسم المهارة (مثال: Meta Ads Scaling Egypt)" className="pharos-input w-full rounded-xl px-3 py-2" />
              <div className="grid grid-cols-3 gap-2">
                <input value={skSlug} onChange={(e) => setSkSlug(e.target.value)} placeholder="slug (اختياري)" className="pharos-input ltr-value rounded-xl px-3 py-2" />
                <select value={skCat} onChange={(e) => setSkCat(e.target.value)} className="pharos-input rounded-xl px-2.5 py-2">
                  <option value="Seasonal">Seasonal</option>
                  <option value="PaidAds">PaidAds</option>
                  <option value="Growth90d">Growth90d</option>
                  <option value="Positioning">Positioning</option>
                  <option value="Creatives">Creatives</option>
                </select>
                <input value={skVer} onChange={(e) => setSkVer(e.target.value)} placeholder="1.0.0" className="pharos-input ltr-value rounded-xl px-3 py-2" />
              </div>
              <div className="grid grid-cols-2 gap-2">
                <input value={skSource} onChange={(e) => setSkSource(e.target.value)} placeholder="المصدر" className="pharos-input rounded-xl px-3 py-2" />
                <input value={skLicense} onChange={(e) => setSkLicense(e.target.value)} placeholder="الرخصة" className="pharos-input rounded-xl px-3 py-2" />
              </div>
              <textarea required rows={5} value={skMd} onChange={(e) => setSkMd(e.target.value)} placeholder="الصق تعليمات الـ Skill بصيغة Markdown هنا..." className="pharos-input w-full rounded-xl p-3" />
              <div className="flex justify-end gap-2 pt-1">
                <button type="button" onClick={() => setShowAddSkill(false)} className="glass-pill rounded-xl px-4 py-2 font-bold">إلغاء</button>
                <button type="submit" disabled={busy} className="rounded-xl bg-[var(--ai-cyan)] px-4 py-2 font-extrabold text-[#0B0A09]">حفظ وتفعيل المهارة</button>
              </div>
            </form>
          </GlassCard>
        </div>
      )}

      {/* Modal: Edit Egypt Seasonal Event Dates */}
      {editingSeason && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/65 p-4 backdrop-blur-sm">
          <GlassCard strong className="w-full max-w-md space-y-3 p-6 text-xs">
            <div className="flex items-center justify-between">
              <h3 className="text-base font-extrabold">تعديل تواريخ الموسم المصري</h3>
              <button onClick={() => setEditingSeason(null)} className="rounded-lg p-1 hover:bg-white/10">
                <X className="h-4 w-4" />
              </button>
            </div>
            <form onSubmit={handleSaveSeasonEdit} className="space-y-2.5">
              <input required value={seNameAr} onChange={(e) => setSeNameAr(e.target.value)} className="pharos-input w-full rounded-xl px-3 py-2 font-bold" />
              <div className="grid grid-cols-2 gap-2">
                <div>
                  <label className="mb-1 block text-[11px] font-bold text-[var(--text-muted)]">تاريخ البداية</label>
                  <input type="date" required value={seStarts} onChange={(e) => setSeStarts(e.target.value)} className="pharos-input ltr-value w-full rounded-xl px-3 py-2" />
                </div>
                <div>
                  <label className="mb-1 block text-[11px] font-bold text-[var(--text-muted)]">تاريخ النهاية</label>
                  <input type="date" required value={seEnds} onChange={(e) => setSeEnds(e.target.value)} className="pharos-input ltr-value w-full rounded-xl px-3 py-2" />
                </div>
              </div>
              <div>
                <label className="mb-1 block text-[11px] font-bold text-[var(--text-muted)]">التنبيه قبل الموسم بكم يوم؟</label>
                <input type="number" min={7} max={120} value={seAlertDays} onChange={(e) => setSeAlertDays(e.target.value)} className="pharos-input ltr-value w-full rounded-xl px-3 py-2" />
              </div>
              <textarea rows={3} value={seNotes} onChange={(e) => setSeNotes(e.target.value)} className="pharos-input w-full rounded-xl p-3" />
              <div className="flex justify-end gap-2 pt-1">
                <button type="button" onClick={() => setEditingSeason(null)} className="glass-pill rounded-xl px-4 py-2 font-bold">إلغاء</button>
                <button type="submit" disabled={busy} className="rounded-xl bg-[var(--pharos-amber)] px-4 py-2 font-extrabold text-[#11100E]">حفظ التعديلات</button>
              </div>
            </form>
          </GlassCard>
        </div>
      )}
    </div>
  );
}
