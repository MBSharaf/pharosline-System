import { useEffect, useState, type FormEvent } from 'react';
import {
  CheckCircle2,
  Database,
  Globe,
  Link2,
  Plus,
  Scale,
  ShieldAlert,
  SlidersHorizontal,
  Sparkles,
} from 'lucide-react';
import { GlassCard, MetricRing, StatusBadge } from '../../components/ui/GlassPrimitives';
import { api, ApiError, type WorkspaceDetail } from '../../lib/api';
import { LeadsManagerPanel } from '../crm/LeadsManagerPanel';
import { DealsKanbanPanel } from '../crm/DealsKanbanPanel';

export type WsTab = 'overview' | 'leads' | 'deals' | 'connections' | 'catalog' | 'settings' | 'roadmap';

interface WorkspaceDetailPageProps {
  slug: string;
  initialTab?: WsTab;
  onTabChange?: (tab: WsTab) => void;
  onChanged: () => void;
}

export function WorkspaceDetailPage({ slug, initialTab = 'leads', onTabChange, onChanged }: WorkspaceDetailPageProps) {
  const [detail, setDetail] = useState<WorkspaceDetail | null>(null);
  const [activeTab, setActiveTab] = useState<WsTab>(initialTab);
  const [loading, setLoading] = useState(true);
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  // Settings form state
  const [approvalRequired, setApprovalRequired] = useState(true);
  const [dailyRunTime, setDailyRunTime] = useState('07:00');
  const [dailyLeadLimit, setDailyLeadLimit] = useState(20);
  const [dailySendLimit, setDailySendLimit] = useState(5);
  const [passThreshold, setPassThreshold] = useState(50);
  const [aiRoute, setAiRoute] = useState('zero-cost-auto');

  // Legal review form
  const [legalNote, setLegalNote] = useState('');
  const [enableCorporate, setEnableCorporate] = useState(false);

  // Add service form
  const [svcNameAr, setSvcNameAr] = useState('');
  const [svcNameEn, setSvcNameEn] = useState('');
  const [svcPrice, setSvcPrice] = useState('15000');
  const [svcSummary, setSvcSummary] = useState('');

  // Connect account form
  const [accPlatform, setAccPlatform] = useState('Gmail');
  const [accExternalId, setAccExternalId] = useState('');
  const [accDisplayName, setAccDisplayName] = useState('');
  const [accHandle, setAccHandle] = useState('');

  async function load() {
    setLoading(true);
    setError(null);
    try {
      const data = await api.getWorkspaceDetail(slug);
      setDetail(data);
      setApprovalRequired(data.settings.approvalRequired);
      setDailyRunTime(data.settings.dailyRunTimeCairo);
      setDailyLeadLimit(data.settings.dailyLeadLimit);
      setDailySendLimit(data.settings.dailySendLimit);
      setPassThreshold(data.settings.defaultLeadPassThreshold);
      setAiRoute(data.settings.defaultAiModelRoute);
      setLegalNote(data.settings.legalReviewNote ?? '');
      setEnableCorporate(data.settings.corporateOutreachEnabled);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر تحميل بيانات المساحة.');
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    setActiveTab(initialTab);
  }, [initialTab]);

  useEffect(() => {
    load();
  }, [slug]);

  function selectTab(tab: WsTab) {
    setActiveTab(tab);
    onTabChange?.(tab);
  }

  async function handleSaveSettings(e: FormEvent) {
    e.preventDefault();
    setNotice(null);
    setError(null);
    try {
      await api.updateWorkspaceSettings(slug, {
        approvalRequired,
        dailyRunTimeCairo: dailyRunTime,
        dailyLeadLimit,
        dailySendLimit,
        passThreshold,
        defaultAiModelRoute: aiRoute,
      });
      setNotice('تم حفظ إعدادات المساحة بنجاح.');
      await load();
      onChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'فشل الحفظ.');
    }
  }

  async function handleLegalSubmit(e: FormEvent) {
    e.preventDefault();
    setNotice(null);
    setError(null);
    try {
      await api.recordLegalReview(slug, legalNote, enableCorporate);
      setNotice('تم توثيق المراجعة القانونية (قانون 151/2020) بنجاح.');
      await load();
      onChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر توثيق المراجعة.');
    }
  }

  async function handleToggleKillSwitch() {
    if (!detail) return;
    setNotice(null);
    await api.setWorkspaceKillSwitch(slug, !detail.settings.sendingPaused, 'Owner manual toggle');
    await load();
    onChanged();
  }

  async function handleAddService(e: FormEvent) {
    e.preventDefault();
    setError(null);
    try {
      await api.createServiceOffer(slug, {
        nameAr: svcNameAr,
        nameEn: svcNameEn || svcNameAr,
        priceAmount: Number(svcPrice) || 0,
        currencyCode: 'EGP',
        billingCycle: 'OneTime',
        summaryAr: svcSummary,
      });
      setSvcNameAr('');
      setSvcNameEn('');
      setSvcSummary('');
      setNotice('تمت إضافة الخدمة إلى كتالوج المساحة.');
      await load();
      onChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'فشل إضافة الخدمة.');
    }
  }

  async function handleAddAccount(e: FormEvent) {
    e.preventDefault();
    setError(null);
    try {
      await api.connectAccount(slug, {
        credentialId: null,
        platform: accPlatform,
        externalAccountId: accExternalId,
        displayName: accDisplayName,
        handleOrEmail: accHandle || null,
        composioConnectionId: null,
      });
      setAccExternalId('');
      setAccDisplayName('');
      setAccHandle('');
      setNotice('تم تسجيل الحساب — يرجى تأكيد الهوية الفعلية لتفعيل قفل الحساب (Account Identity Lock).');
      await load();
      onChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'فشل ربط الحساب.');
    }
  }

  if (loading) {
    return (
      <GlassCard className="p-10 text-center text-sm text-[var(--text-secondary)]">
        جاري تحميل مساحة العمل المعزولة...
      </GlassCard>
    );
  }

  if (!detail) {
    return <GlassCard className="p-8 text-center text-sm text-red-400">{error ?? 'المساحة غير متاحة.'}</GlassCard>;
  }

  const accent = detail.summary.accentHex;
  const weights = detail.activeIcp ? (JSON.parse(detail.activeIcp.weightsJson) as Record<string, number>) : null;

  return (
    <div className="space-y-5">
      {/* Workspace Header */}
      <GlassCard strong accentColor={accent} className="ps-6">
        <div className="flex flex-col justify-between gap-4 md:flex-row md:items-center">
          <div>
            <div className="flex flex-wrap items-center gap-2">
              <span
                className="ltr-value rounded-full px-3 py-0.5 text-xs font-bold"
                style={{ backgroundColor: `${accent}24`, color: accent }}
              >
                /api/w/{detail.summary.slug}
              </span>
              <StatusBadge
                status={detail.settings.sendingPaused ? 'Paused' : 'Ready'}
                label={detail.settings.sendingPaused ? 'إيقاف طوارئ مفعل' : 'معزول ونشط'}
              />
            </div>
            <h2 className="mt-2 text-2xl font-extrabold">{detail.summary.nameAr}</h2>
            <p className="mt-1 text-sm text-[var(--text-secondary)]">{detail.summary.descriptionAr}</p>
          </div>

          <button
            onClick={handleToggleKillSwitch}
            className={`flex items-center gap-2 self-start rounded-2xl border px-4 py-2.5 text-xs font-bold transition md:self-auto ${
              detail.settings.sendingPaused
                ? 'border-red-500/50 bg-red-500/20 text-red-300'
                : 'border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] hover:border-red-500/40'
            }`}
          >
            <ShieldAlert className="h-4 w-4" />
            {detail.settings.sendingPaused ? 'استئناف الإرسال للمساحة' : 'إيقاف طوارئ للمساحة'}
          </button>
        </div>

        {/* Workspace Tabs */}
        <div className="mt-5 flex flex-wrap gap-2 border-t border-[var(--glass-border)] pt-4">
          {(
            [
              ['leads', `العملاء المحتملين (Leads · ${detail.summary.leadsCount})`],
              ['deals', `الصفقات (Kanban · ${detail.summary.openDealsCount})`],
              ['connections', `الحسابات والسوشيال (${detail.connectedAccounts.length})`],
              ['overview', 'نظرة عامة وICP'],
              ['catalog', `كتالوج الخدمات (${detail.services.length})`],
              ['settings', 'الإعدادات والقانون (PDPL)'],
              ['roadmap', 'المراحل القادمة (2.3–2.10)'],
            ] as Array<[WsTab, string]>
          ).map(([key, label]) => (
            <button
              key={key}
              onClick={() => selectTab(key)}
              className={`rounded-xl px-3.5 py-2 text-xs font-bold transition ${
                activeTab === key
                  ? 'text-[#121110] shadow'
                  : 'glass-pill text-[var(--text-secondary)] hover:text-[var(--text-primary)]'
              }`}
              style={activeTab === key ? { backgroundColor: accent } : undefined}
            >
              {label}
            </button>
          ))}
        </div>
      </GlassCard>

      {notice && (
        <div className="rounded-2xl border border-emerald-500/30 bg-emerald-500/10 px-4 py-3 text-xs font-semibold text-emerald-300">
          {notice}
        </div>
      )}
      {error && (
        <div className="rounded-2xl border border-red-500/30 bg-red-500/10 px-4 py-3 text-xs font-semibold text-red-300">
          {error}
        </div>
      )}

      {activeTab === 'leads' && (
        <LeadsManagerPanel
          slug={slug}
          workspaceId={detail.summary.id}
          accent={accent}
          services={detail.services}
          onDataChanged={async () => {
            await load();
            onChanged();
          }}
          onJumpToDeals={() => selectTab('deals')}
        />
      )}

      {activeTab === 'deals' && (
        <DealsKanbanPanel
          slug={slug}
          accent={accent}
          onDataChanged={async () => {
            await load();
            onChanged();
          }}
        />
      )}

      {activeTab === 'overview' && (
        <div className="grid grid-cols-1 gap-4 lg:grid-cols-12">
          <GlassCard className="lg:col-span-7">
            <div className="mb-4 flex items-center justify-between">
              <h3 className="flex items-center gap-2 text-base font-bold">
                <Sparkles className="h-4 w-4" style={{ color: accent }} />
                أوزان تقييم العملاء (ICP v{detail.activeIcp?.version ?? 1})
              </h3>
              <span className="ltr-value text-xs text-[var(--text-muted)]">
                Threshold &gt; {detail.settings.defaultLeadPassThreshold}%
              </span>
            </div>

            {weights && (
              <div className="grid grid-cols-3 gap-4 sm:grid-cols-5">
                <MetricRing value={weights.icpFit ?? 30} label="ملاءمة ICP" color={accent} />
                <MetricRing value={weights.digitalNeed ?? 25} label="الاحتياج الرقمي" color={accent} />
                <MetricRing value={weights.buyingPower ?? 20} label="القدرة الشرائية" color={accent} />
                <MetricRing value={weights.reachability ?? 15} label="الوصول القانوني" color={accent} />
                <MetricRing value={weights.timing ?? 10} label="التوقيت" color={accent} />
              </div>
            )}

            <div className="mt-5 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-4 text-xs">
              <div className="mb-1.5 font-bold text-[var(--text-primary)]">الهوية الرسمية ونبرة الخطاب</div>
              <p className="text-[var(--text-secondary)]">{detail.brand.toneAr}</p>
              <div className="mt-3 flex flex-wrap gap-4 text-[11px] text-[var(--text-muted)]">
                <span className="ltr-value flex items-center gap-1">
                  <Globe className="h-3.5 w-3.5" /> {detail.brand.websiteUrl}
                </span>
                <span className="ltr-value">{detail.brand.officialEmail}</span>
                <span className="ltr-value">{detail.brand.officialPhone}</span>
              </div>
            </div>
          </GlassCard>

          <GlassCard className="lg:col-span-5">
            <h3 className="mb-3 flex items-center gap-2 text-base font-bold">
              <Database className="h-4 w-4" style={{ color: accent }} />
              مصادر جلب العملاء المجانية ($0)
            </h3>
            <div className="space-y-2.5">
              {detail.leadSources.map((src) => (
                <div
                  key={src.id}
                  className="flex items-center justify-between rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] px-3.5 py-2.5 text-xs"
                >
                  <div>
                    <div className="font-bold">{src.displayNameAr}</div>
                    <div className="ltr-value text-[11px] text-[var(--text-muted)]">
                      {src.sourceKey} · Max {src.dailyQuota}/day
                    </div>
                  </div>
                  <StatusBadge status={src.isEnabled ? 'Ready' : 'NotConnected'} label={src.isEnabled ? 'مفعّل' : 'معلّق حتى 2.3'} />
                </div>
              ))}
            </div>
          </GlassCard>
        </div>
      )}

      {activeTab === 'settings' && (
        <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
          <GlassCard>
            <h3 className="mb-4 flex items-center gap-2 text-base font-bold">
              <SlidersHorizontal className="h-4 w-4" style={{ color: accent }} />
              ضوابط التشغيل والـ Approval Toggle
            </h3>
            <form onSubmit={handleSaveSettings} className="space-y-4 text-xs">
              <label className="flex cursor-pointer items-center justify-between rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3.5">
                <div>
                  <div className="font-bold">طلب موافقتي قبل الإرسال (Approval Toggle)</div>
                  <div className="text-[11px] text-[var(--text-muted)]">
                    الافتراضي مُفعَّل: فوق 50% يتجهز تلقائياً وينتظر تأكيدك قبل الإرسال.
                  </div>
                </div>
                <input
                  type="checkbox"
                  checked={approvalRequired}
                  onChange={(e) => setApprovalRequired(e.target.checked)}
                  className="h-5 w-5 accent-[var(--pharos-amber)]"
                />
              </label>

              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="mb-1 block text-[var(--text-secondary)]">وقت التشغيل اليومي (القاهرة)</label>
                  <input
                    type="text"
                    value={dailyRunTime}
                    onChange={(e) => setDailyRunTime(e.target.value)}
                    className="pharos-input ltr-value w-full rounded-xl px-3 py-2"
                  />
                </div>
                <div>
                  <label className="mb-1 block text-[var(--text-secondary)]">حد التأهل التلقائي (%)</label>
                  <input
                    type="number"
                    min={10}
                    max={95}
                    value={passThreshold}
                    onChange={(e) => setPassThreshold(Number(e.target.value))}
                    className="pharos-input ltr-value w-full rounded-xl px-3 py-2"
                  />
                </div>
                <div>
                  <label className="mb-1 block text-[var(--text-secondary)]">الحد اليومي للـ Leads</label>
                  <input
                    type="number"
                    min={1}
                    max={200}
                    value={dailyLeadLimit}
                    onChange={(e) => setDailyLeadLimit(Number(e.target.value))}
                    className="pharos-input ltr-value w-full rounded-xl px-3 py-2"
                  />
                </div>
                <div>
                  <label className="mb-1 block text-[var(--text-secondary)]">الحد اليومي للإرسال (Warm-up)</label>
                  <input
                    type="number"
                    min={1}
                    max={50}
                    value={dailySendLimit}
                    onChange={(e) => setDailySendLimit(Number(e.target.value))}
                    className="pharos-input ltr-value w-full rounded-xl px-3 py-2"
                  />
                </div>
              </div>

              <div>
                <label className="mb-1 block text-[var(--text-secondary)]">مسار الذكاء الاصطناعي</label>
                <select
                  value={aiRoute}
                  onChange={(e) => setAiRoute(e.target.value)}
                  className="pharos-input w-full rounded-xl px-3 py-2.5"
                >
                  <option value="zero-cost-auto">مجاني تلقائي ($0: Ollama / Gemini Free / Groq Free)</option>
                  <option value="ollama-local">Ollama محلي فقط (خصوصية كاملة 100%)</option>
                  <option value="sellbird-local">Sellbird / Local CLI Adapter</option>
                  <option value="claude-tiered">Claude API (اختياري لاحقاً)</option>
                </select>
              </div>

              <button
                type="submit"
                className="rounded-2xl px-5 py-2.5 text-xs font-bold text-[#121110]"
                style={{ backgroundColor: accent }}
              >
                حفظ إعدادات المساحة
              </button>
            </form>
          </GlassCard>

          <GlassCard>
            <h3 className="mb-4 flex items-center gap-2 text-base font-bold">
              <Scale className="h-4 w-4 text-amber-400" />
              بوابة الامتثال القانوني (قانون 151 لسنة 2020)
            </h3>
            <p className="mb-4 text-xs leading-relaxed text-[var(--text-secondary)]">
              التواصل مع إيميلات الشركات العامة (<span className="ltr-value">CorporateChannel</span>) مقفول افتراضياً في الـ Backend حتى تسجّل ملخص رأي المحامي هنا.
            </p>
            <form onSubmit={handleLegalSubmit} className="space-y-3 text-xs">
              <textarea
                rows={3}
                value={legalNote}
                onChange={(e) => setLegalNote(e.target.value)}
                placeholder="ملخص رأي المحامي وتاريخ المراجعة القانونية..."
                className="pharos-input w-full rounded-2xl p-3"
              />
              <label className="flex items-center gap-2">
                <input
                  type="checkbox"
                  checked={enableCorporate}
                  onChange={(e) => setEnableCorporate(e.target.checked)}
                  className="h-4 w-4 accent-[var(--pharos-amber)]"
                />
                <span>فتح قناة إيميلات الشركات العامة (تظل خاضعة لموافقتي قبل الإرسال)</span>
              </label>
              <button
                type="submit"
                className="rounded-2xl border border-amber-500/40 bg-amber-500/15 px-4 py-2 font-bold text-amber-300"
              >
                توثيق المراجعة القانونية
              </button>
            </form>
          </GlassCard>
        </div>
      )}

      {activeTab === 'catalog' && (
        <div className="grid grid-cols-1 gap-4 lg:grid-cols-12">
          <GlassCard className="lg:col-span-7">
            <h3 className="mb-4 text-base font-bold">كتالوج الخدمات والأسعار المعتمد (مصدر الحقيقة لوكيل العروض)</h3>
            <div className="space-y-2.5">
              {detail.services.map((s) => (
                <div
                  key={s.id}
                  className="flex flex-col justify-between gap-2 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3.5 sm:flex-row sm:items-center"
                >
                  <div>
                    <div className="font-bold">{s.nameAr}</div>
                    <div className="text-xs text-[var(--text-secondary)]">{s.summaryAr}</div>
                  </div>
                  <div className="ltr-value shrink-0 text-end">
                    <span className="text-base font-extrabold" style={{ color: accent }}>
                      {s.priceAmount.toLocaleString()} {s.currencyCode}
                    </span>
                    <div className="text-[10px] text-[var(--text-muted)]">{s.billingCycle}</div>
                  </div>
                </div>
              ))}
            </div>
          </GlassCard>

          <GlassCard className="lg:col-span-5">
            <h3 className="mb-3 flex items-center gap-2 text-base font-bold">
              <Plus className="h-4 w-4" style={{ color: accent }} />
              إضافة خدمة أو باقة جديدة
            </h3>
            <form onSubmit={handleAddService} className="space-y-3 text-xs">
              <input
                required
                value={svcNameAr}
                onChange={(e) => setSvcNameAr(e.target.value)}
                placeholder="اسم الخدمة بالعربية"
                className="pharos-input w-full rounded-xl px-3 py-2.5"
              />
              <input
                value={svcNameEn}
                onChange={(e) => setSvcNameEn(e.target.value)}
                placeholder="Service Name (English)"
                className="pharos-input ltr-value w-full rounded-xl px-3 py-2.5"
              />
              <input
                type="number"
                min={0}
                value={svcPrice}
                onChange={(e) => setSvcPrice(e.target.value)}
                placeholder="السعر بالجنيه المصري"
                className="pharos-input ltr-value w-full rounded-xl px-3 py-2.5"
              />
              <textarea
                rows={2}
                value={svcSummary}
                onChange={(e) => setSvcSummary(e.target.value)}
                placeholder="وصف مختصر يظهر في العروض التقديمية"
                className="pharos-input w-full rounded-xl p-3"
              />
              <button
                type="submit"
                className="w-full rounded-2xl py-2.5 font-bold text-[#121110]"
                style={{ backgroundColor: accent }}
              >
                حفظ في كتالوج المساحة
              </button>
            </form>
          </GlassCard>
        </div>
      )}

      {activeTab === 'connections' && (
        <div className="grid grid-cols-1 gap-4 lg:grid-cols-12">
          <GlassCard className="lg:col-span-7">
            <h3 className="mb-3 flex items-center gap-2 text-base font-bold">
              <Link2 className="h-4 w-4" style={{ color: accent }} />
              الحسابات المربوطة بهذه المساحة (Account Identity Lock)
            </h3>
            {detail.connectedAccounts.length === 0 ? (
              <div className="rounded-2xl border border-dashed border-[var(--glass-border)] p-6 text-center text-xs text-[var(--text-muted)]">
                لا توجد حسابات مربوطة لهذه المساحة بعد. أضف حساب Gmail أو سوشيال ثم أكّد هويته الفعلية لمنع النشر على حساب خطأ.
              </div>
            ) : (
              <div className="space-y-3">
                {detail.connectedAccounts.map((acc) => (
                  <div
                    key={acc.id}
                    className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3.5 text-xs"
                  >
                    <div>
                      <div className="flex items-center gap-2">
                        <span className="font-bold">{acc.displayName}</span>
                        <span className="ltr-value rounded-md bg-black/20 px-2 py-0.5 text-[10px]">{acc.platform}</span>
                      </div>
                      <div className="ltr-value mt-1 text-[11px] text-[var(--text-muted)]">
                        ID: {acc.externalAccountId} {acc.handleOrEmail ? `· ${acc.handleOrEmail}` : ''}
                      </div>
                    </div>
                    <div className="flex items-center gap-2">
                      <StatusBadge
                        status={acc.status}
                        label={acc.ownerConfirmedAt ? 'مؤكد ومتصل' : 'بانتظار تأكيد الهوية'}
                      />
                      {!acc.ownerConfirmedAt ? (
                        <button
                          onClick={async () => {
                            await api.confirmAccount(slug, acc.id);
                            await load();
                            onChanged();
                          }}
                          className="flex items-center gap-1 rounded-xl bg-emerald-500/20 px-3 py-1.5 font-bold text-emerald-300"
                        >
                          <CheckCircle2 className="h-3.5 w-3.5" />
                          تأكيد الحساب
                        </button>
                      ) : (
                        <button
                          onClick={async () => {
                            await api.disconnectAccount(slug, acc.id);
                            await load();
                            onChanged();
                          }}
                          className="rounded-xl border border-red-500/30 px-3 py-1.5 text-red-300"
                        >
                          فصل
                        </button>
                      )}
                    </div>
                  </div>
                ))}
              </div>
            )}
          </GlassCard>

          <GlassCard className="lg:col-span-5">
            <h3 className="mb-3 text-base font-bold">تسجيل حساب منصة للمساحة</h3>
            <form onSubmit={handleAddAccount} className="space-y-3 text-xs">
              <select
                value={accPlatform}
                onChange={(e) => setAccPlatform(e.target.value)}
                className="pharos-input w-full rounded-xl px-3 py-2.5"
              >
                <option value="Gmail">Gmail (عبر Composio / SMTP مجاني)</option>
                <option value="Instagram">Instagram Business / Creator</option>
                <option value="Facebook">Facebook Page</option>
                <option value="LinkedIn">LinkedIn Page / Profile</option>
                <option value="WhatsAppAssisted">WhatsApp (مسار مُساعَد)</option>
              </select>
              <input
                required
                value={accDisplayName}
                onChange={(e) => setAccDisplayName(e.target.value)}
                placeholder="اسم الحساب الفعلي الظاهر (مثلاً: PHAROSLINE Official)"
                className="pharos-input w-full rounded-xl px-3 py-2.5"
              />
              <input
                required
                value={accExternalId}
                onChange={(e) => setAccExternalId(e.target.value)}
                placeholder="External Account ID / Email"
                className="pharos-input ltr-value w-full rounded-xl px-3 py-2.5"
              />
              <input
                value={accHandle}
                onChange={(e) => setAccHandle(e.target.value)}
                placeholder="Handle أو Email (اختياري)"
                className="pharos-input ltr-value w-full rounded-xl px-3 py-2.5"
              />
              <button
                type="submit"
                className="w-full rounded-2xl py-2.5 font-bold text-[#121110]"
                style={{ backgroundColor: accent }}
              >
                إضافة الحساب للمساحة
              </button>
            </form>
          </GlassCard>
        </div>
      )}

      {activeTab === 'roadmap' && (
        <GlassCard>
          <h3 className="mb-3 text-base font-bold">الوحدات المجدولة لهذه المساحة حسب خطة التنفيذ المرحلية</h3>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-3">
            {[
              ['2.2', 'Leads & Deals CRM', 'إدخال يدوي، CSV، فورم الموقع، Kanban الصفقات، والمتابعات'],
              ['2.3', 'Agent Pipeline الحي', '3 وكلاء بالتوازي + الفحص الرقمي + Sellbird Adapter + الأنيميشن الحي'],
              ['2.4', 'Pitch & Presentations', 'توليد إيميلات وعروض ويب تفاعلية + PDF عربي + شاشة الموافقات'],
              ['2.5', 'Outreach & Unified Inbox', 'بوابة الإرسال + Playbooks واتساب ومكالمات + استقبال الردود + التقرير الصباحي'],
              ['2.8', 'Content Studio', 'Reels / Posts / Carousels + مراحل مرئية + flow-video Bridge + Composio'],
              ['2.9', 'Marketing Tab & Learning', 'Marketing Skills + حملات المواسم + حلقة التعلم الذاتي للـ ICP'],
            ].map(([phase, title, desc]) => (
              <div key={phase} className="glass-pill rounded-2xl p-4">
                <span className="ltr-value text-[11px] font-bold" style={{ color: accent }}>
                  Phase {phase}
                </span>
                <div className="mt-1 font-bold">{title}</div>
                <p className="mt-1 text-xs text-[var(--text-secondary)]">{desc}</p>
              </div>
            ))}
          </div>
        </GlassCard>
      )}
    </div>
  );
}
