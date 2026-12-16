import { useEffect, useState, type FormEvent } from 'react';
import {
  Briefcase,
  CheckCircle2,
  Database,
  Facebook,
  Globe,
  Instagram,
  Link2,
  Linkedin,
  Mail,
  MessageCircle,
  Package,
  Plus,
  Scale,
  ShieldAlert,
  SlidersHorizontal,
  Sparkles,
  Users,
} from 'lucide-react';
import { GlassCard, MetricRing, StatusBadge } from '../../components/ui/GlassPrimitives';
import { TactileMetricCard } from '../../components/ui/BentoWidgets';
import { api, ApiError, type WorkspaceDetail } from '../../lib/api';
import { getWorkspaceTheme } from '../../lib/workspaceTheme';
import { LeadsManagerPanel } from '../crm/LeadsManagerPanel';
import { DealsKanbanPanel } from '../crm/DealsKanbanPanel';

export type WsTab = 'leads' | 'deals' | 'connections' | 'overview' | 'catalog' | 'settings';

interface WorkspaceDetailPageProps {
  slug: string;
  activeTab: WsTab;
  isDark: boolean;
  onTabChange: (tab: WsTab) => void;
  onChanged: () => void;
}

const PLATFORM_CARDS = [
  { key: 'Gmail', label: 'Gmail / البريد الرسمي', desc: 'إرسال العروض واستقبال الردود عبر Composio أو SMTP المجاني', color: '#EA4335', icon: Mail },
  { key: 'Instagram', label: 'Instagram Business', desc: 'نشر الريلز والبوستات وسحب الرسائل والتعليقات', color: '#E1306C', icon: Instagram },
  { key: 'Facebook', label: 'Facebook Page', desc: 'نشر المحتوى وإدارة رسائل الإعلانات والتعليقات', color: '#1877F2', icon: Facebook },
  { key: 'LinkedIn', label: 'LinkedIn Page / Profile', desc: 'نشر المحتوى الاحترافي والتواصل المُساعَد الآمن', color: '#0A66C2', icon: Linkedin },
  { key: 'WhatsAppAssisted', label: 'WhatsApp (سوق مصر)', desc: 'تواصل فوري مُساعَد بضغطة زر للعملاء في مصر', color: '#25D366', icon: MessageCircle },
];

export function WorkspaceDetailPage({ slug, activeTab, isDark, onTabChange, onChanged }: WorkspaceDetailPageProps) {
  const [detail, setDetail] = useState<WorkspaceDetail | null>(null);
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
  const [svcPrice, setSvcPrice] = useState('18000');
  const [svcSummary, setSvcSummary] = useState('');

  // Connect account form
  const [accPlatform, setAccPlatform] = useState('Gmail');
  const [accExternalId, setAccExternalId] = useState('');
  const [accDisplayName, setAccDisplayName] = useState('');
  const [accHandle, setAccHandle] = useState('');

  const theme = getWorkspaceTheme(slug);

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
    load();
  }, [slug]);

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
      setNotice('تم تسجيل الحساب — اضغط «تأكيد الهوية» لتفعيل قفل الحساب (Account Identity Lock).');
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

  const weights = detail.activeIcp ? (JSON.parse(detail.activeIcp.weightsJson) as Record<string, number>) : null;

  return (
    <div className="space-y-5">
      {/* Sleek Workspace Glass Hero Banner (No redundant duplicate 7-button row!) */}
      <div
        className="relative overflow-hidden rounded-[2rem] border p-5 sm:p-6"
        style={{
          background: isDark ? theme.cardGradientDark : theme.cardGradientLight,
          borderColor: theme.borderGlow,
          boxShadow: theme.shadowGlow,
        }}
      >
        <div className="relative flex flex-col justify-between gap-4 sm:flex-row sm:items-center">
          <div>
            <div className="flex flex-wrap items-center gap-2">
              <span
                className="ltr-value rounded-full px-3 py-0.5 text-[11px] font-extrabold"
                style={{ backgroundColor: theme.accent, color: theme.accentText }}
              >
                /api/w/{detail.summary.slug}
              </span>
              <StatusBadge
                status={detail.settings.sendingPaused ? 'Paused' : 'Ready'}
                label={detail.settings.sendingPaused ? 'إيقاف طوارئ مفعل' : 'مساحة معزولة بالكامل'}
              />
            </div>
            <h2 className="mt-2 text-2xl font-extrabold">{detail.summary.nameAr}</h2>
            <p className="mt-1 text-xs text-[var(--text-secondary)] sm:text-sm">{detail.summary.descriptionAr}</p>
          </div>

          <button
            onClick={handleToggleKillSwitch}
            className={`flex items-center gap-2 self-start rounded-2xl border px-4 py-2.5 text-xs font-bold backdrop-blur-md transition sm:self-auto ${
              detail.settings.sendingPaused
                ? 'border-red-500/60 bg-red-500/20 text-red-300'
                : 'glass-pill text-[var(--text-primary)] hover:border-red-500/40'
            }`}
          >
            <ShieldAlert className="h-4 w-4" />
            {detail.settings.sendingPaused ? 'استئناف الإرسال للمساحة' : 'إيقاف طوارئ للمساحة'}
          </button>
        </div>
      </div>

      {/* Compact 4-Card Workspace Bento KPI Strip */}
      <div className="grid grid-cols-2 gap-3.5 xl:grid-cols-4">
        <TactileMetricCard
          title="العملاء المحتملين (Leads)"
          value={detail.summary.leadsCount}
          subtitle="بانتظار التقييم أو المتابعة"
          percent={Math.min(100, Math.max(12, detail.summary.leadsCount * 5))}
          accentColor={theme.accent}
          icon={<Users className="h-4 w-4" />}
        />
        <TactileMetricCard
          title="الصفقات المفتوحة (Kanban)"
          value={detail.summary.openDealsCount}
          subtitle="متابعة وإغلاق الصفقات"
          percent={detail.summary.openDealsCount > 0 ? 68 : 10}
          accentColor="#10B981"
          icon={<Briefcase className="h-4 w-4" />}
        />
        <TactileMetricCard
          title="حسابات السوشيال المتصلة"
          value={detail.connectedAccounts.length}
          subtitle="مربوطة بـ Account Identity Lock"
          percent={Math.min(100, Math.max(15, detail.connectedAccounts.length * 25))}
          accentColor="#22D3EE"
          icon={<Link2 className="h-4 w-4" />}
        />
        <TactileMetricCard
          title="كتالوج الخدمات المعتمد"
          value={detail.services.length}
          subtitle={`القبول التلقائي > ${detail.settings.defaultLeadPassThreshold}%`}
          percent={100}
          badgeText={`${detail.settings.defaultLeadPassThreshold}%`}
          accentColor="#DD9933"
          icon={<Package className="h-4 w-4" />}
        />
      </div>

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

      {activeTab === 'leads' && (
        <LeadsManagerPanel
          slug={slug}
          workspaceId={detail.summary.id}
          accent={theme.accent}
          accentText={theme.accentText}
          services={detail.services}
          onDataChanged={async () => {
            await load();
            onChanged();
          }}
          onJumpToDeals={() => onTabChange('deals')}
        />
      )}

      {activeTab === 'deals' && (
        <DealsKanbanPanel
          slug={slug}
          accent={theme.accent}
          accentText={theme.accentText}
          onDataChanged={async () => {
            await load();
            onChanged();
          }}
        />
      )}

      {activeTab === 'connections' && (
        <div className="space-y-5">
          {/* Platform Glass Grid (Gmail, IG, FB, LinkedIn, WhatsApp) */}
          <div className="grid grid-cols-1 gap-3.5 sm:grid-cols-2 lg:grid-cols-5">
            {PLATFORM_CARDS.map((p) => {
              const Icon = p.icon;
              const matched = detail.connectedAccounts.find((a) => a.platform === p.key);
              return (
                <GlassCard key={p.key} accentColor={p.color} className="flex flex-col justify-between p-4 pe-5">
                  <div>
                    <div className="flex items-center justify-between">
                      <span
                        className="flex h-9 w-9 items-center justify-center rounded-2xl"
                        style={{ backgroundColor: `${p.color}22`, color: p.color }}
                      >
                        <Icon className="h-4 w-4" />
                      </span>
                      <StatusBadge
                        status={matched ? (matched.ownerConfirmedAt ? 'Connected' : 'Warning') : 'NotConnected'}
                        label={matched ? (matched.ownerConfirmedAt ? 'متصل' : 'بانتظار تأكيد') : 'غير مربوط'}
                      />
                    </div>
                    <h4 className="mt-3 text-sm font-extrabold">{p.label}</h4>
                    <p className="mt-1 text-[11px] leading-relaxed text-[var(--text-muted)]">{p.desc}</p>
                  </div>
                  <button
                    onClick={() => setAccPlatform(p.key)}
                    className="glass-pill mt-3 w-full rounded-xl py-1.5 text-[11px] font-bold"
                  >
                    {matched ? matched.displayName : 'تحديد للربط ↓'}
                  </button>
                </GlassCard>
              );
            })}
          </div>

          <div className="grid grid-cols-1 gap-4 lg:grid-cols-12">
            <GlassCard className="lg:col-span-7">
              <h3 className="mb-3 flex items-center gap-2 text-base font-extrabold">
                <Link2 className="h-4 w-4" style={{ color: theme.accent }} />
                الحسابات المسجّلة لهذه المساحة (Account Identity Lock)
              </h3>
              {detail.connectedAccounts.length === 0 ? (
                <div className="rounded-2xl border border-dashed border-[var(--glass-border)] p-8 text-center text-xs text-[var(--text-muted)]">
                  لا توجد حسابات مربوطة لهذه المساحة بعد. اختر منصة من الأعلى وأضف حسابها الفعلي لتأكيده.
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
                          <span className="ltr-value rounded-md bg-black/25 px-2 py-0.5 text-[10px] font-bold">
                            {acc.platform}
                          </span>
                        </div>
                        <div className="ltr-value mt-1 text-[11px] text-[var(--text-muted)]">
                          ID: {acc.externalAccountId} {acc.handleOrEmail ? `· ${acc.handleOrEmail}` : ''}
                        </div>
                      </div>
                      <div className="flex items-center gap-2">
                        <StatusBadge
                          status={acc.status}
                          label={acc.ownerConfirmedAt ? 'مؤكد ومقفل' : 'بانتظار تأكيد الهوية'}
                        />
                        {!acc.ownerConfirmedAt ? (
                          <button
                            onClick={async () => {
                              await api.confirmAccount(slug, acc.id);
                              await load();
                              onChanged();
                            }}
                            className="flex items-center gap-1 rounded-xl bg-emerald-500 px-3 py-1.5 font-bold text-[#121110]"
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
                            className="rounded-xl border border-red-500/35 px-3 py-1.5 font-semibold text-red-400"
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

            <GlassCard strong className="lg:col-span-5">
              <h3 className="mb-3 text-base font-extrabold">ربط حساب سوشيال / بريد جديد</h3>
              <form onSubmit={handleAddAccount} className="space-y-3 text-xs">
                <select
                  value={accPlatform}
                  onChange={(e) => setAccPlatform(e.target.value)}
                  className="pharos-input w-full rounded-xl px-3 py-2.5"
                >
                  {PLATFORM_CARDS.map((p) => (
                    <option key={p.key} value={p.key}>
                      {p.label}
                    </option>
                  ))}
                </select>
                <input
                  required
                  value={accDisplayName}
                  onChange={(e) => setAccDisplayName(e.target.value)}
                  placeholder="اسم الحساب الفعلي (مثال: PHAROSLINE Official)"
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
                  className="w-full rounded-2xl py-2.5 font-extrabold shadow transition hover:brightness-110"
                  style={{ backgroundColor: theme.accent, color: theme.accentText }}
                >
                  إضافة الحساب لهذه المساحة
                </button>
              </form>
            </GlassCard>
          </div>
        </div>
      )}

      {activeTab === 'overview' && (
        <div className="grid grid-cols-1 gap-4 lg:grid-cols-12">
          <GlassCard className="lg:col-span-7">
            <div className="mb-4 flex items-center justify-between">
              <h3 className="flex items-center gap-2 text-base font-extrabold">
                <Sparkles className="h-4 w-4" style={{ color: theme.accent }} />
                أوزان تقييم العملاء (ICP v{detail.activeIcp?.version ?? 1})
              </h3>
              <span className="ltr-value text-xs font-bold text-[var(--text-muted)]">
                Auto-Pitch &gt; {detail.settings.defaultLeadPassThreshold}%
              </span>
            </div>

            {weights && (
              <div className="grid grid-cols-3 gap-4 sm:grid-cols-5">
                <MetricRing value={weights.icpFit ?? 30} label="ملاءمة ICP" color={theme.accent} />
                <MetricRing value={weights.digitalNeed ?? 25} label="الاحتياج الرقمي" color={theme.accent} />
                <MetricRing value={weights.buyingPower ?? 20} label="القدرة الشرائية" color={theme.accent} />
                <MetricRing value={weights.reachability ?? 15} label="الوصول القانوني" color={theme.accent} />
                <MetricRing value={weights.timing ?? 10} label="التوقيت" color={theme.accent} />
              </div>
            )}

            <div className="mt-5 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-4 text-xs">
              <div className="mb-1.5 font-bold">الهوية الرسمية ونبرة الخطاب</div>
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
            <h3 className="mb-3 flex items-center gap-2 text-base font-extrabold">
              <Database className="h-4 w-4" style={{ color: theme.accent }} />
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
                  <StatusBadge status={src.isEnabled ? 'Ready' : 'NotConnected'} label={src.isEnabled ? 'مفعّل' : 'المرحلة 2.3'} />
                </div>
              ))}
            </div>
          </GlassCard>
        </div>
      )}

      {activeTab === 'catalog' && (
        <div className="grid grid-cols-1 gap-4 lg:grid-cols-12">
          <GlassCard className="lg:col-span-7">
            <h3 className="mb-4 text-base font-extrabold">كتالوج الخدمات والأسعار المعتمد</h3>
            <div className="space-y-2.5">
              {detail.services.map((s) => (
                <div
                  key={s.id}
                  className="flex flex-col justify-between gap-2 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-4 sm:flex-row sm:items-center"
                >
                  <div>
                    <div className="font-extrabold">{s.nameAr}</div>
                    <div className="mt-0.5 text-xs text-[var(--text-secondary)]">{s.summaryAr}</div>
                  </div>
                  <div className="ltr-value shrink-0 text-end">
                    <span className="text-base font-extrabold" style={{ color: theme.accent }}>
                      {s.priceAmount.toLocaleString()} {s.currencyCode}
                    </span>
                    <div className="text-[10px] text-[var(--text-muted)]">{s.billingCycle}</div>
                  </div>
                </div>
              ))}
            </div>
          </GlassCard>

          <GlassCard strong className="lg:col-span-5">
            <h3 className="mb-3 flex items-center gap-2 text-base font-extrabold">
              <Plus className="h-4 w-4" style={{ color: theme.accent }} />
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
                className="w-full rounded-2xl py-2.5 font-extrabold shadow transition hover:brightness-110"
                style={{ backgroundColor: theme.accent, color: theme.accentText }}
              >
                حفظ في كتالوج المساحة
              </button>
            </form>
          </GlassCard>
        </div>
      )}

      {activeTab === 'settings' && (
        <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
          <GlassCard>
            <h3 className="mb-4 flex items-center gap-2 text-base font-extrabold">
              <SlidersHorizontal className="h-4 w-4" style={{ color: theme.accent }} />
              ضوابط التشغيل والـ Approval Toggle
            </h3>
            <form onSubmit={handleSaveSettings} className="space-y-4 text-xs">
              <label className="flex cursor-pointer items-center justify-between rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3.5">
                <div>
                  <div className="font-bold">طلب موافقتي قبل الإرسال (Approval Toggle)</div>
                  <div className="text-[11px] text-[var(--text-muted)]">
                    فوق 50% يتجهز تلقائياً وينتظر تأكيدك قبل الإرسال.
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
                  <input value={dailyRunTime} onChange={(e) => setDailyRunTime(e.target.value)} className="pharos-input ltr-value w-full rounded-xl px-3 py-2" />
                </div>
                <div>
                  <label className="mb-1 block text-[var(--text-secondary)]">حد التأهل التلقائي (%)</label>
                  <input type="number" min={10} max={95} value={passThreshold} onChange={(e) => setPassThreshold(Number(e.target.value))} className="pharos-input ltr-value w-full rounded-xl px-3 py-2" />
                </div>
                <div>
                  <label className="mb-1 block text-[var(--text-secondary)]">الحد اليومي للـ Leads</label>
                  <input type="number" min={1} max={200} value={dailyLeadLimit} onChange={(e) => setDailyLeadLimit(Number(e.target.value))} className="pharos-input ltr-value w-full rounded-xl px-3 py-2" />
                </div>
                <div>
                  <label className="mb-1 block text-[var(--text-secondary)]">الحد اليومي للإرسال</label>
                  <input type="number" min={1} max={50} value={dailySendLimit} onChange={(e) => setDailySendLimit(Number(e.target.value))} className="pharos-input ltr-value w-full rounded-xl px-3 py-2" />
                </div>
              </div>

              <select value={aiRoute} onChange={(e) => setAiRoute(e.target.value)} className="pharos-input w-full rounded-xl px-3 py-2.5">
                <option value="zero-cost-auto">مجاني تلقائي ($0: Ollama / Gemini Free / Groq Free)</option>
                <option value="ollama-local">Ollama محلي فقط</option>
                <option value="sellbird-local">Sellbird / Local CLI Adapter</option>
                <option value="claude-tiered">Claude API (اختياري لاحقاً)</option>
              </select>

              <button
                type="submit"
                className="rounded-2xl px-5 py-2.5 text-xs font-extrabold shadow"
                style={{ backgroundColor: theme.accent, color: theme.accentText }}
              >
                حفظ إعدادات المساحة
              </button>
            </form>
          </GlassCard>

          <GlassCard>
            <h3 className="mb-4 flex items-center gap-2 text-base font-extrabold">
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
                <span>فتح قناة إيميلات الشركات العامة (تظل خاضعة لموافقتي)</span>
              </label>
              <button
                type="submit"
                className="rounded-2xl border border-amber-500/40 bg-amber-500/15 px-4 py-2 font-bold text-amber-400"
              >
                توثيق المراجعة القانونية
              </button>
            </form>
          </GlassCard>
        </div>
      )}
    </div>
  );
}
