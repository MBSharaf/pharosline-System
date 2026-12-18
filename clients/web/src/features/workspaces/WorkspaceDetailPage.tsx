import { lazy, Suspense, useEffect, useState, type FormEvent } from 'react';
import {
  Briefcase,
  CheckCircle2,
  Database,
  Facebook,
  Globe,
  Instagram,
  Link2,
  Linkedin,
  Lock,
  Mail,
  MessageCircle,
  Package,
  Pencil,
  Plus,
  RefreshCw,
  Scale,
  ShieldAlert,
  ShieldCheck,
  SlidersHorizontal,
  Sparkles,
  Trash2,
  Users,
  ExternalLink,
} from 'lucide-react';
import { GlassCard, MetricRing, StatusBadge } from '../../components/ui/GlassPrimitives';
import { TactileMetricCard } from '../../components/ui/BentoWidgets';
import { api, ApiError, type ContentStageUpdatedEvent, type ServiceOffer, type WorkspaceDetail } from '../../lib/api';
import { getWorkspaceTheme } from '../../lib/workspaceTheme';
import { LeadsManagerPanel } from '../crm/LeadsManagerPanel';
import { DECK_TEMPLATE_OPTIONS } from '../pitches/SlideDeckRenderer';

const tabLoading = (
  <div role="status" className="py-16 text-center text-sm text-[var(--text-secondary)]">
    جاري التحميل...
  </div>
);
const DealsKanbanPanel = lazy(async () => ({ default: (await import('../crm/DealsKanbanPanel')).DealsKanbanPanel }));
const PitchesApprovalPage = lazy(async () => ({ default: (await import('../pitches/PitchesApprovalPage')).PitchesApprovalPage }));
const ContentStudioPage = lazy(async () => ({ default: (await import('../content/ContentStudioPage')).ContentStudioPage }));
const WorkspaceMarketingPage = lazy(async () => ({ default: (await import('../marketing/WorkspaceMarketingPage')).WorkspaceMarketingPage }));
const IcpLearningPanel = lazy(async () => ({ default: (await import('../learning/IcpLearningPanel')).IcpLearningPanel }));

export type WsTab = 'leads' | 'pitches' | 'deals' | 'content' | 'marketing' | 'connections' | 'overview' | 'catalog' | 'settings';

interface WorkspaceDetailPageProps {
  slug: string;
  activeTab: WsTab;
  isDark: boolean;
  lastContentStageEvent?: ContentStageUpdatedEvent | null;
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

export function WorkspaceDetailPage({ slug, activeTab, isDark, lastContentStageEvent, onTabChange, onChanged }: WorkspaceDetailPageProps) {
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

  // Add / Edit service form
  const [editingServiceId, setEditingServiceId] = useState<string | null>(null);
  const [svcNameAr, setSvcNameAr] = useState('');
  const [svcNameEn, setSvcNameEn] = useState('');
  const [svcPrice, setSvcPrice] = useState('18000');
  const [svcCurrency, setSvcCurrency] = useState('EGP');
  const [svcCycle, setSvcCycle] = useState('OneTime');
  const [svcActive, setSvcActive] = useState(true);
  const [svcSummary, setSvcSummary] = useState('');

  // Connect account form
  const [accPlatform, setAccPlatform] = useState('Gmail');
  const [accExternalId, setAccExternalId] = useState('');
  const [accDisplayName, setAccDisplayName] = useState('');
  const [accHandle, setAccHandle] = useState('');
  const [accComposioConnId, setAccComposioConnId] = useState('');
  const [socialBusy, setSocialBusy] = useState(false);
  const [confirmingAccountId, setConfirmingAccountId] = useState<string | null>(null);

  // Editable Real Project Dossier & Portfolio (drives Emails + PDFs!)
  const [brandTagline, setBrandTagline] = useState('');
  const [brandWhoWeAre, setBrandWhoWeAre] = useState('');
  const [brandWhatWeDo, setBrandWhatWeDo] = useState('');
  const [brandDefaultTemplate, setBrandDefaultTemplate] = useState('bento-modern');
  const [brandModulesText, setBrandModulesText] = useState('');
  const [brandPortfolioText, setBrandPortfolioText] = useState('');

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
      setBrandTagline(data.brand.taglineAr ?? '');
      setBrandWhoWeAre(data.brand.whoWeAreAr ?? '');
      setBrandWhatWeDo(data.brand.whatWeDoAr ?? '');
      setBrandDefaultTemplate(data.brand.defaultDeckTemplate || 'bento-modern');
      try {
        const mods = JSON.parse(data.brand.productModulesJson || '[]') as Array<{ title: string; description: string }>;
        setBrandModulesText(mods.map((m) => `${m.title} | ${m.description}`).join('\n'));
      } catch {
        setBrandModulesText('');
      }
      try {
        const ports = JSON.parse(data.brand.portfolioItemsJson || '[]') as Array<{ name: string; category: string; summary: string }>;
        setBrandPortfolioText(ports.map((p) => `${p.name} | ${p.category} | ${p.summary}`).join('\n'));
      } catch {
        setBrandPortfolioText('');
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر تحميل بيانات المساحة.');
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    load();
  }, [slug]);

  async function handleSaveBrandDossier(e: FormEvent) {
    e.preventDefault();
    if (!detail) return;
    setError(null);
    setNotice(null);
    try {
      const modules = brandModulesText
        .split('\n')
        .map((line) => line.trim())
        .filter(Boolean)
        .map((line) => {
          const [title, ...rest] = line.split('|');
          return { title: (title ?? '').trim(), description: rest.join('|').trim() || (title ?? '').trim(), metric: '' };
        });

      const portfolio = brandPortfolioText
        .split('\n')
        .map((line) => line.trim())
        .filter(Boolean)
        .map((line) => {
          const [name, category, ...rest] = line.split('|');
          return {
            name: (name ?? '').trim(),
            category: (category ?? 'منتج فعلي').trim(),
            summary: rest.join('|').trim() || (name ?? '').trim(),
            outcome: 'منتج / عمل فعلي موثق',
          };
        });

      await api.updateBrandProfile(slug, {
        displayName: detail.brand.displayName,
        websiteUrl: detail.brand.websiteUrl,
        officialEmail: detail.brand.officialEmail,
        officialPhone: detail.brand.officialPhone,
        toneAr: detail.brand.toneAr,
        taglineAr: brandTagline,
        whoWeAreAr: brandWhoWeAre,
        whatWeDoAr: brandWhatWeDo,
        productModulesJson: JSON.stringify(modules),
        portfolioItemsJson: JSON.stringify(portfolio),
        targetPainPointsJson: detail.brand.targetPainPointsJson,
        defaultDeckTemplate: brandDefaultTemplate,
      });
      setNotice('تم تحديث ملف المشروع وسابقة الأعمال وقالب الـ PDF الافتراضي — ستظهر فوراً في كل إيميل وعرض جديد!');
      await load();
      onChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر حفظ ملف الهوية وسابقة الأعمال.');
    }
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

  function startEditService(s: ServiceOffer) {
    setEditingServiceId(s.id);
    setSvcNameAr(s.nameAr);
    setSvcNameEn(s.nameEn);
    setSvcPrice(String(s.priceAmount));
    setSvcCurrency(s.currencyCode || 'EGP');
    setSvcCycle(s.billingCycle || 'OneTime');
    setSvcActive(s.isActive);
    setSvcSummary(s.summaryAr);
  }

  function resetServiceForm() {
    setEditingServiceId(null);
    setSvcNameAr('');
    setSvcNameEn('');
    setSvcPrice('18000');
    setSvcCurrency('EGP');
    setSvcCycle('OneTime');
    setSvcActive(true);
    setSvcSummary('');
  }

  async function handleAddService(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      if (editingServiceId) {
        await api.updateService(slug, editingServiceId, {
          nameAr: svcNameAr,
          nameEn: svcNameEn || svcNameAr,
          priceAmount: Number(svcPrice) || 0,
          currencyCode: svcCurrency,
          billingCycle: svcCycle,
          summaryAr: svcSummary,
          isActive: svcActive,
        });
        setNotice('تم تحديث الخدمة والأسعار في كتالوج المساحة بنجاح.');
      } else {
        await api.createServiceOffer(slug, {
          nameAr: svcNameAr,
          nameEn: svcNameEn || svcNameAr,
          priceAmount: Number(svcPrice) || 0,
          currencyCode: svcCurrency,
          billingCycle: svcCycle,
          summaryAr: svcSummary,
        });
        setNotice('تمت إضافة الخدمة إلى كتالوج المساحة.');
      }
      resetServiceForm();
      await load();
      onChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'فشل حفظ الخدمة.');
    }
  }

  async function handleDeleteService(id: string) {
    setError(null);
    setNotice(null);
    try {
      await api.deleteService(slug, id);
      if (editingServiceId === id) resetServiceForm();
      setNotice('تم حذف / تعطيل الخدمة من الكتالوج.');
      await load();
      onChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر حذف الخدمة.');
    }
  }

  async function handleAddAccount(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      await api.connectAccount(slug, {
        credentialId: null,
        platform: accPlatform,
        externalAccountId: accExternalId,
        displayName: accDisplayName,
        handleOrEmail: accHandle || null,
        composioConnectionId: accComposioConnId.trim() || null,
      });
      setAccExternalId('');
      setAccDisplayName('');
      setAccHandle('');
      setAccComposioConnId('');
      setNotice('تم تسجيل الحساب — راجع بيانات الهوية ثم اضغط «تأكيد الهوية وقفله» لتفعيل Account Identity Lock.');
      await load();
      onChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'فشل ربط الحساب.');
    }
  }

  async function handleStartComposioOAuth(platform: string) {
    setSocialBusy(true);
    setError(null);
    setNotice(null);
    try {
      const res = await api.startSocialOAuth(slug, platform);
      if (res.succeeded && res.redirectUrl) {
        window.open(res.redirectUrl, '_blank', 'noopener,noreferrer');
        setNotice(
          `تم فتح نافذة ربط ${platform} عبر Composio الخاص بمساحة ${detail?.summary.nameAr ?? slug}. بعد إتمام التوثيق أضف الحساب أو اضغط فحص الصلاحية.`
        );
      } else {
        setError(res.errorMessage ?? `تعذّر بدء ربط ${platform} عبر Composio.`);
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذّر بدء ربط Composio.');
    } finally {
      setSocialBusy(false);
    }
  }

  async function handleCheckSocialHealth() {
    setSocialBusy(true);
    setError(null);
    setNotice(null);
    try {
      const report = await api.checkSocialHealth(slug);
      setNotice(
        `اكتمل فحص ${report.checkedCount} حساب في هذه المساحة: ${report.connectedCount} متصل · ${report.expiredCount} منتهي الصلاحية · ${report.errorCount} خطأ.`
      );
      await load();
      onChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذّر فحص صلاحية حسابات السوشيال.');
    } finally {
      setSocialBusy(false);
    }
  }

  async function handleSyncSocialInbox() {
    setSocialBusy(true);
    setError(null);
    setNotice(null);
    try {
      const res = await api.syncSocialInbox(slug);
      setNotice(
        `تم فحص الصلاحية ومزامنة السوشيال (${res.accountsPolled} حساب نشط): ${res.newMessagesIngested} رسالة جديدة · ${res.deduplicatedCount} مكررة تم تجاوزها · ${res.expiredDetectedCount} حساب منتهي.`
      );
      await load();
      onChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذّر مزامنة رسائل السوشيال.');
    } finally {
      setSocialBusy(false);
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
          onJumpToPitches={() => onTabChange('pitches')}
        />
      )}

      <Suspense fallback={tabLoading}>
      {activeTab === 'pitches' && (
        <PitchesApprovalPage
          workspaces={[]}
          fixedWorkspaceSlug={slug}
          servicesCatalog={detail.services.filter((s) => s.isActive)}
          onDataChanged={async () => {
            await load();
            onChanged();
          }}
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

      {activeTab === 'content' && (
        <ContentStudioPage
          slug={slug}
          workspaceNameAr={detail.summary.nameAr}
          accent={theme.accent}
          accentText={theme.accentText}
          connectedAccounts={detail.connectedAccounts}
          lastStageEvent={lastContentStageEvent ?? null}
          onDataChanged={async () => {
            await load();
            onChanged();
          }}
        />
      )}

      {activeTab === 'marketing' && (
        <WorkspaceMarketingPage
          slug={slug}
          workspaceNameAr={detail.summary.nameAr}
          accent={theme.accent}
          accentText={theme.accentText}
          onDataChanged={async () => {
            await load();
            onChanged();
          }}
        />
      )}

      </Suspense>

      {activeTab === 'connections' && (
        <div className="space-y-5">
          {/* Phase 2.7: Workspace-Isolated Composio & Health Control Strip */}
          <GlassCard strong className="flex flex-col justify-between gap-3 p-4 sm:flex-row sm:items-center">
            <div className="space-y-1">
              <div className="flex items-center gap-2 text-xs font-extrabold text-[var(--ai-cyan)]">
                <ShieldCheck className="h-4 w-4" />
                <span>عزل تام لحساب Composio وهوية السوشيال لهذه المساحة (المرحلة 2.7)</span>
              </div>
              <p className="text-[11px] text-[var(--text-secondary)]">
                كل منصة هنا مربوطة بمفتاح Composio المستقل لـ <strong>{detail.summary.nameAr}</strong> فقط؛ لا يمكن لأي مساحة الوصول لحسابات مساحة أخرى، ويكتشف النظام انتهاء الصلاحية (`Expired`) تلقائياً كل 10 دقائق.
              </p>
            </div>
            <div className="flex flex-wrap items-center gap-2 text-xs">
              <button
                onClick={handleCheckSocialHealth}
                disabled={socialBusy}
                className="glass-pill flex items-center gap-1.5 rounded-xl px-3.5 py-2 font-bold disabled:opacity-50"
              >
                <ShieldCheck className="h-3.5 w-3.5 text-emerald-400" />
                <span>فحص الصلاحية وقفل الهوية</span>
              </button>
              <button
                onClick={handleSyncSocialInbox}
                disabled={socialBusy}
                className="flex items-center gap-1.5 rounded-xl px-3.5 py-2 font-extrabold shadow transition hover:brightness-110 disabled:opacity-50"
                style={{ backgroundColor: theme.accent, color: theme.accentText }}
              >
                <RefreshCw className={`h-3.5 w-3.5 ${socialBusy ? 'animate-spin' : ''}`} />
                <span>مزامنة رسائل السوشيال الآن</span>
              </button>
            </div>
          </GlassCard>

          {/* Platform Glass Grid (Gmail, IG, FB, LinkedIn, WhatsApp) */}
          <div className="grid grid-cols-1 gap-3.5 sm:grid-cols-2 lg:grid-cols-5">
            {PLATFORM_CARDS.map((p) => {
              const Icon = p.icon;
              const matched = detail.connectedAccounts.find((a) => a.platform === p.key);
              const badgeStatus = !matched
                ? 'NotConnected'
                : matched.status === 'Expired'
                  ? 'Expired'
                  : matched.status === 'Error'
                    ? 'Error'
                    : matched.ownerConfirmedAt && matched.status === 'Connected'
                      ? 'Connected'
                      : 'Warning';
              const badgeLabel = !matched
                ? 'غير مربوط'
                : matched.status === 'Expired'
                  ? 'منتهي الصلاحية ⚠'
                  : matched.status === 'Error'
                    ? 'خطأ هوية / اتصال'
                    : matched.ownerConfirmedAt && matched.status === 'Connected'
                      ? 'متصل ومقفل ✓'
                      : 'بانتظار تأكيد';
              const supportsComposio = p.key !== 'WhatsAppAssisted';

              return (
                <GlassCard key={p.key} accentColor={p.color} className="flex flex-col justify-between p-4 pe-5">
                  <div>
                    <div className="flex items-center justify-between gap-1">
                      <span
                        className="flex h-9 w-9 items-center justify-center rounded-2xl"
                        style={{ backgroundColor: `${p.color}22`, color: p.color }}
                      >
                        <Icon className="h-4 w-4" />
                      </span>
                      <StatusBadge status={badgeStatus} label={badgeLabel} />
                    </div>
                    <h4 className="mt-3 text-sm font-extrabold">{p.label}</h4>
                    <p className="mt-1 text-[11px] leading-relaxed text-[var(--text-muted)]">{p.desc}</p>
                    {matched?.lastError && (
                      <div className="mt-2 rounded-lg border border-red-500/30 bg-red-500/10 px-2 py-1 text-[10px] text-red-300">
                        {matched.lastError}
                      </div>
                    )}
                  </div>
                  <div className="mt-3 space-y-1.5">
                    {supportsComposio && (
                      <button
                        onClick={() => handleStartComposioOAuth(p.key)}
                        disabled={socialBusy}
                        className="flex w-full items-center justify-center gap-1 rounded-xl border border-[var(--glass-border)] bg-white/8 py-1.5 text-[11px] font-extrabold transition hover:bg-white/15 disabled:opacity-50"
                      >
                        <ExternalLink className="h-3 w-3" />
                        <span>{matched?.status === 'Expired' ? 'إعادة الربط (Composio)' : 'ربط عبر Composio'}</span>
                      </button>
                    )}
                    <button
                      onClick={() => setAccPlatform(p.key)}
                      className="glass-pill w-full rounded-xl py-1.5 text-[11px] font-bold"
                    >
                      {matched ? matched.displayName : 'إضافة يدوية ↓'}
                    </button>
                  </div>
                </GlassCard>
              );
            })}
          </div>

          <div className="grid grid-cols-1 gap-4 lg:grid-cols-12">
            <GlassCard className="lg:col-span-7">
              <h3 className="mb-3 flex items-center gap-2 text-base font-extrabold">
                <Lock className="h-4 w-4" style={{ color: theme.accent }} />
                الحسابات المسجّلة لهذه المساحة (Account Identity Lock)
              </h3>
              {detail.connectedAccounts.length === 0 ? (
                <div className="rounded-2xl border border-dashed border-[var(--glass-border)] p-8 text-center text-xs text-[var(--text-muted)]">
                  لا توجد حسابات مربوطة لهذه المساحة بعد. اضغط «ربط عبر Composio» أو أضف الحساب يدوياً من النموذج المجاور لتأكيد هويته.
                </div>
              ) : (
                <div className="space-y-3">
                  {detail.connectedAccounts.map((acc) => {
                    const isExpired = acc.status === 'Expired';
                    const isError = acc.status === 'Error';
                    const isConfirmedActive = Boolean(acc.ownerConfirmedAt) && acc.status === 'Connected';
                    const isConfirmStepOpen = confirmingAccountId === acc.id;

                    return (
                      <div
                        key={acc.id}
                        className={`space-y-2.5 rounded-2xl border p-3.5 text-xs ${
                          isExpired
                            ? 'border-amber-500/45 bg-amber-500/8'
                            : isError
                              ? 'border-red-500/45 bg-red-500/8'
                              : 'border-[var(--glass-border)] bg-[var(--glass-surface-subtle)]'
                        }`}
                      >
                        <div className="flex flex-wrap items-center justify-between gap-3">
                          <div>
                            <div className="flex flex-wrap items-center gap-2">
                              <span className="font-extrabold">{acc.displayName}</span>
                              <span className="ltr-value rounded-md bg-black/25 px-2 py-0.5 text-[10px] font-bold">
                                {acc.platform}
                              </span>
                              {acc.composioConnectionId && (
                                <span className="ltr-value rounded-md bg-[var(--ai-cyan)]/15 px-2 py-0.5 text-[10px] text-[var(--ai-cyan)]">
                                  Composio: {acc.composioConnectionId.slice(0, 12)}…
                                </span>
                              )}
                            </div>
                            <div className="ltr-value mt-1 text-[11px] text-[var(--text-muted)]">
                              ID: {acc.externalAccountId} {acc.handleOrEmail ? `· ${acc.handleOrEmail}` : ''}
                            </div>
                            <div className="mt-1 flex flex-wrap gap-3 text-[10px] text-[var(--text-muted)]">
                              {acc.tokenExpiresAt && (
                                <span className={isExpired ? 'font-bold text-amber-400' : ''}>
                                  صلاحية التوكن: {new Date(acc.tokenExpiresAt).toLocaleString('en-GB')}
                                </span>
                              )}
                              {acc.lastCheckedAt && (
                                <span>آخر فحص: {new Date(acc.lastCheckedAt).toLocaleTimeString('en-GB')}</span>
                              )}
                            </div>
                            {acc.lastError && (
                              <div className="mt-1.5 text-[11px] font-bold text-red-400">{acc.lastError}</div>
                            )}
                          </div>
                          <div className="flex flex-wrap items-center gap-2">
                            <StatusBadge
                              status={acc.status}
                              label={
                                isExpired
                                  ? 'Expired (منتهي)'
                                  : isError
                                    ? 'Error'
                                    : isConfirmedActive
                                      ? 'مؤكد ومقفل ✓'
                                      : 'بانتظار تأكيد الهوية'
                              }
                            />
                            {isExpired && acc.platform !== 'WhatsAppAssisted' && (
                              <button
                                onClick={() => handleStartComposioOAuth(acc.platform)}
                                disabled={socialBusy}
                                className="rounded-xl bg-amber-500 px-3 py-1.5 font-extrabold text-[#121110]"
                              >
                                إعادة التوثيق
                              </button>
                            )}
                            {!acc.ownerConfirmedAt ? (
                              <button
                                onClick={() => setConfirmingAccountId(isConfirmStepOpen ? null : acc.id)}
                                className="flex items-center gap-1 rounded-xl bg-emerald-500 px-3 py-1.5 font-bold text-[#121110]"
                              >
                                <CheckCircle2 className="h-3.5 w-3.5" />
                                مراجعة وتأكيد الهوية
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

                        {/* Account Identity Lock Explicit Verification Box */}
                        {isConfirmStepOpen && !acc.ownerConfirmedAt && (
                          <div className="rounded-xl border border-emerald-500/40 bg-emerald-500/10 p-3 text-[11px]">
                            <div className="font-extrabold text-emerald-300">
                              تأكيد قفل هوية الحساب (Account Identity Lock) لمساحة «{detail.summary.nameAr}»
                            </div>
                            <p className="mt-1 text-[var(--text-secondary)]">
                              تحقق من أن هذا الحساب الفعلي يخص <strong>{detail.summary.nameAr}</strong> تحديداً وليس مشروعاً آخر قبل فتح الإرسال والردود:
                            </p>
                            <div className="ltr-value mt-2 grid grid-cols-1 gap-1 rounded-lg bg-black/25 p-2 text-[10px] sm:grid-cols-3">
                              <div>Name: <strong>{acc.displayName}</strong></div>
                              <div>Handle: <strong>{acc.handleOrEmail ?? '—'}</strong></div>
                              <div>External ID: <strong>{acc.externalAccountId}</strong></div>
                            </div>
                            <div className="mt-2.5 flex justify-end gap-2">
                              <button
                                onClick={() => setConfirmingAccountId(null)}
                                className="glass-pill rounded-lg px-3 py-1 font-bold"
                              >
                                إلغاء
                              </button>
                              <button
                                onClick={async () => {
                                  await api.confirmAccount(slug, acc.id);
                                  setConfirmingAccountId(null);
                                  setNotice(`تم تأكيد وقفل هوية حساب ${acc.platform} (${acc.displayName}) على هذه المساحة بنجاح.`);
                                  await load();
                                  onChanged();
                                }}
                                className="rounded-lg bg-emerald-500 px-3.5 py-1 font-extrabold text-[#121110]"
                              >
                                أؤكد أنه حساب {detail.summary.nameEn} ✓
                              </button>
                            </div>
                          </div>
                        )}
                      </div>
                    );
                  })}
                </div>
              )}
            </GlassCard>

            <GlassCard strong className="lg:col-span-5">
              <h3 className="mb-1 text-base font-extrabold">ربط حساب سوشيال / بريد جديد</h3>
              <p className="mb-3 text-[11px] text-[var(--text-muted)]">
                يُربط تلقائياً بمفتاح Composio الخاص بهذه المساحة فقط (يُمنع استخدام مفتاح مساحة أخرى).
              </p>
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
                  placeholder="اسم الصفحة أو الحساب الفعلي (مثال: DentTag Official)"
                  className="pharos-input w-full rounded-xl px-3 py-2.5"
                />
                <input
                  required
                  value={accExternalId}
                  onChange={(e) => setAccExternalId(e.target.value)}
                  placeholder="External Page/Account ID أو البريد"
                  className="pharos-input ltr-value w-full rounded-xl px-3 py-2.5"
                />
                <input
                  value={accHandle}
                  onChange={(e) => setAccHandle(e.target.value)}
                  placeholder="@handle أو Email (اختياري)"
                  className="pharos-input ltr-value w-full rounded-xl px-3 py-2.5"
                />
                <input
                  value={accComposioConnId}
                  onChange={(e) => setAccComposioConnId(e.target.value)}
                  placeholder="Composio Connection ID (اختياري — لفحص الصلاحية والردود)"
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

          {/* Phase 2.10: ICP Self-Learning Loop, Proposals Diff & 1-Click Rollback */}
          <Suspense fallback={tabLoading}>
            <IcpLearningPanel
            slug={slug}
            accent={theme.accent}
            accentText={theme.accentText}
            onIcpChanged={async () => {
              await load();
              onChanged();
            }}
          />
          </Suspense>

          {/* Editable Real Project Dossier, Product Modules & Portfolio (Feeds Emails + PDFs) */}
          <GlassCard strong className="lg:col-span-12">
            <h3 className="mb-1 text-base font-extrabold">
              ملف المشروع الحقيقي، مزايا التطبيق/النظام، وسابقة الأعمال (مصدر الإيميلات والـ PDF)
            </h3>
            <p className="mb-4 text-xs text-[var(--text-secondary)]">
              كل معلومة هنا حقيقية وقابلة للتعديل بالكامل من طرفك، وتُستخدم مباشرة في كتابة الإيميلات المخصصة وشرائح الـ PDF لهذا المشروع فقط.
            </p>
            <form onSubmit={handleSaveBrandDossier} className="grid grid-cols-1 gap-3.5 text-xs lg:grid-cols-2">
              <div>
                <label className="mb-1 block font-bold">الشعار التعريفي للمشروع (Tagline)</label>
                <input value={brandTagline} onChange={(e) => setBrandTagline(e.target.value)} className="pharos-input w-full rounded-xl px-3 py-2.5" />
              </div>
              <div>
                <label className="mb-1 block font-bold">قالب الـ PDF الافتراضي لهذا المشروع</label>
                <select value={brandDefaultTemplate} onChange={(e) => setBrandDefaultTemplate(e.target.value)} className="pharos-input w-full rounded-xl px-3 py-2.5">
                  {DECK_TEMPLATE_OPTIONS.map((t) => (
                    <option key={t.key} value={t.key}>
                      {t.labelAr} — {t.descAr}
                    </option>
                  ))}
                </select>
              </div>
              <div>
                <label className="mb-1 block font-bold">من نحن (Who We Are)</label>
                <textarea rows={3} value={brandWhoWeAre} onChange={(e) => setBrandWhoWeAre(e.target.value)} className="pharos-input w-full rounded-xl p-3" />
              </div>
              <div>
                <label className="mb-1 block font-bold">ماذا نقدم تحديداً (What We Do)</label>
                <textarea rows={3} value={brandWhatWeDo} onChange={(e) => setBrandWhatWeDo(e.target.value)} className="pharos-input w-full rounded-xl p-3" />
              </div>
              <div>
                <label className="mb-1 block font-bold">وحدات ومزايا النظام / التطبيق (سطر لكل ميزة: العنوان | الوصف)</label>
                <textarea rows={4} value={brandModulesText} onChange={(e) => setBrandModulesText(e.target.value)} className="pharos-input w-full rounded-xl p-3" />
              </div>
              <div>
                <label className="mb-1 block font-bold">سابقة الأعمال / المنتجات الحقيقية (سطر لكل عمل: الاسم | التصنيف | الوصف)</label>
                <textarea rows={4} value={brandPortfolioText} onChange={(e) => setBrandPortfolioText(e.target.value)} className="pharos-input w-full rounded-xl p-3" />
              </div>
              <div className="lg:col-span-2">
                <button
                  type="submit"
                  className="rounded-2xl px-6 py-2.5 text-xs font-extrabold shadow transition hover:brightness-110"
                  style={{ backgroundColor: theme.accent, color: theme.accentText }}
                >
                  حفظ ملف المشروع وسابقة الأعمال
                </button>
              </div>
            </form>
          </GlassCard>
        </div>
      )}

      {activeTab === 'catalog' && (
        <div className="grid grid-cols-1 gap-4 lg:grid-cols-12">
          <GlassCard className="lg:col-span-7">
            <h3 className="mb-4 text-base font-extrabold">كتالوج الخدمات والأسعار المعتمد (مصدر الحقيقة الوحيد للعروض)</h3>
            <div className="space-y-2.5">
              {detail.services.map((s) => (
                <div
                  key={s.id}
                  className={`flex flex-col justify-between gap-2 rounded-2xl border p-4 sm:flex-row sm:items-center ${
                    s.isActive
                      ? 'border-[var(--glass-border)] bg-[var(--glass-surface-subtle)]'
                      : 'border-dashed border-white/10 bg-black/15 opacity-60'
                  }`}
                >
                  <div>
                    <div className="flex items-center gap-2">
                      <span className="font-extrabold">{s.nameAr}</span>
                      <span className="ltr-value text-[10px] text-[var(--text-muted)]">({s.nameEn})</span>
                      {!s.isActive && <StatusBadge status="NotConnected" label="معطّلة" />}
                    </div>
                    <div className="mt-0.5 text-xs text-[var(--text-secondary)]">{s.summaryAr}</div>
                  </div>
                  <div className="flex items-center gap-3">
                    <div className="ltr-value shrink-0 text-end">
                      <span className="text-base font-extrabold" style={{ color: theme.accent }}>
                        {s.priceAmount.toLocaleString()} {s.currencyCode}
                      </span>
                      <div className="text-[10px] text-[var(--text-muted)]">{s.billingCycle}</div>
                    </div>
                    <div className="flex items-center gap-1">
                      <button
                        onClick={() => startEditService(s)}
                        className="glass-pill rounded-xl p-2 text-[var(--text-secondary)] hover:text-[var(--pharos-amber)]"
                        title="تعديل"
                      >
                        <Pencil className="h-3.5 w-3.5" />
                      </button>
                      <button
                        onClick={() => handleDeleteService(s.id)}
                        className="glass-pill rounded-xl p-2 text-[var(--text-secondary)] hover:text-red-400"
                        title="حذف / تعطيل"
                      >
                        <Trash2 className="h-3.5 w-3.5" />
                      </button>
                    </div>
                  </div>
                </div>
              ))}
            </div>
          </GlassCard>

          <GlassCard strong className="lg:col-span-5">
            <div className="mb-3 flex items-center justify-between">
              <h3 className="flex items-center gap-2 text-base font-extrabold">
                <Plus className="h-4 w-4" style={{ color: theme.accent }} />
                {editingServiceId ? 'تعديل الخدمة المحددة' : 'إضافة خدمة أو باقة جديدة'}
              </h3>
              {editingServiceId && (
                <button onClick={resetServiceForm} className="text-xs font-bold text-[var(--text-muted)] underline">
                  إلغاء التعديل
                </button>
              )}
            </div>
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
              <div className="grid grid-cols-3 gap-2">
                <input
                  type="number"
                  min={0}
                  value={svcPrice}
                  onChange={(e) => setSvcPrice(e.target.value)}
                  placeholder="السعر"
                  className="pharos-input ltr-value rounded-xl px-3 py-2.5"
                />
                <select value={svcCurrency} onChange={(e) => setSvcCurrency(e.target.value)} className="pharos-input ltr-value rounded-xl px-2.5 py-2.5">
                  <option value="EGP">EGP</option>
                  <option value="USD">USD</option>
                  <option value="SAR">SAR</option>
                </select>
                <select value={svcCycle} onChange={(e) => setSvcCycle(e.target.value)} className="pharos-input ltr-value rounded-xl px-2.5 py-2.5">
                  <option value="OneTime">OneTime</option>
                  <option value="Monthly">Monthly</option>
                  <option value="Commission">Commission</option>
                  <option value="Trial">Trial</option>
                </select>
              </div>
              <textarea
                rows={2}
                value={svcSummary}
                onChange={(e) => setSvcSummary(e.target.value)}
                placeholder="وصف مختصر يظهر في العروض التقديمية"
                className="pharos-input w-full rounded-xl p-3"
              />
              {editingServiceId && (
                <label className="flex items-center gap-2 text-xs">
                  <input type="checkbox" checked={svcActive} onChange={(e) => setSvcActive(e.target.checked)} className="h-4 w-4 accent-[var(--pharos-amber)]" />
                  <span>الخدمة مفعّلة في العروض الجديدة</span>
                </label>
              )}
              <button
                type="submit"
                className="w-full rounded-2xl py-2.5 font-extrabold shadow transition hover:brightness-110"
                style={{ backgroundColor: theme.accent, color: theme.accentText }}
              >
                {editingServiceId ? 'تحديث الخدمة في الكتالوج' : 'حفظ في كتالوج المساحة'}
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
