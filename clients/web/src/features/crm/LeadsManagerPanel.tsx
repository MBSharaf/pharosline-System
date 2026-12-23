import { useEffect, useState, type ChangeEvent, type CSSProperties, type FormEvent } from 'react';
import {
  Ban,
  Briefcase,
  Copy,
  ExternalLink,
  FileSpreadsheet,
  Globe,
  MessageCircle,
  MoreHorizontal,
  Phone,
  Plus,
  Presentation,
  Search,
  SlidersHorizontal,
  Sparkles,
  Upload,
  UserPlus,
  X,
} from 'lucide-react';
import { FoldIconButton, FoldPanel } from '../../components/ui/FoldPanel';
import { GlassCard, StatusBadge } from '../../components/ui/GlassPrimitives';
import {
  api,
  ApiError,
  type CsvPreviewResult,
  type LeadDetail,
  type LeadListItem,
  type ServiceOffer,
} from '../../lib/api';

const STAGE_LABELS: Record<string, string> = {
  all: 'كل المراحل',
  Discovered: 'جديد',
  PendingOwner: 'بانتظار قرارك',
  Pitching: 'تجهيز عرض',
  Contacted: 'تم التواصل',
  Replied: 'رد علينا',
  Rejected: 'مرفوض',
};

const ACCEPTED_SCORE = 50;

interface LeadsManagerPanelProps {
  slug: string;
  workspaceId: string;
  accent: string;
  accentText: string;
  services: ServiceOffer[];
  onDataChanged: () => void;
  onJumpToDeals: () => void;
  onJumpToPitches?: () => void;
}

const SAMPLE_CSV: Record<string, string> = {
  pharosline: `اسم الشركة,القطاع,المدينة,الموقع,الإيميل,الموبايل,فيسبوك,ملاحظات
مطعم كرم الشام فرع مدينة نصر,مطاعم,القاهرة,https://karamelsham-demo.eg,info@karamelsham-demo.eg,01012345678,https://facebook.com/karamelsham,يحتاج نظام طلبات وبوت واتساب قبل رمضان
عيادة رويال دنتال,عيادات,الجيزة,https://royaldental-demo.eg,contact@royaldental-demo.eg,+20 111 222 3344,https://facebook.com/royaldental,حجز مواعيد وCRM
مطعم كرم الشام (مكرر للتجربة),مطاعم,القاهرة,,dup@test.eg,00201012345678,,سيتم اكتشافه كمكرر تلقائياً`,
  supermalaab: `اسم الشركة,القطاع,المدينة,الموقع,الإيميل,الموبايل,إنستجرام,ملاحظات
ملعب أرينا التجمع الخامس,ملاعب كرة قدم,القاهرة,,booking@arena5-demo.eg,01022334455,https://instagram.com/arena5,مرشح لبطولة رمضان
نادي بادل زون الشيخ زايد,ملاعب بادل,الجيزة,,,+20 122 334 4556,https://instagram.com/padelzone,3 ملاعب بادل بدون حجز إلكتروني`,
  denttag: `اسم الشركة,القطاع,المدينة,الموقع,الإيميل,الموبايل,فيسبوك,ملاحظات
معمل النور لتركيبات الأسنان,معامل أسنان,القاهرة,,,01055667788,https://facebook.com/alnoorlab,12 فني - مرشح قوي لتجربة 30 يوم
معمل دلتا كاد كام,معامل أسنان,المنصورة,,lab@deltacad-demo.eg,+20 109 887 7665,,يستخدم شيتات إكسل حالياً`,
  yallabroker: `اسم الشركة,القطاع,المدينة,الموقع,الإيميل,الموبايل,فيسبوك,ملاحظات
شركة تطوير للتجربة,شركات تطوير عقاري,القاهرة الجديدة,https://developer-demo.eg,sales@developer-demo.eg,01012340000,,مشروعين سكنيين`,
};

export function LeadsManagerPanel({
  slug,
  workspaceId,
  accent,
  accentText,
  services,
  onDataChanged,
  onJumpToDeals,
  onJumpToPitches,
}: LeadsManagerPanelProps) {
  const [leads, setLeads] = useState<LeadListItem[]>([]);
  const [search, setSearch] = useState('');
  const [stageFilter, setStageFilter] = useState('all');
  const [loading, setLoading] = useState(true);
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  // Phone toolbar: one panel open at a time
  const [mobilePanel, setMobilePanel] = useState<'filter' | 'more' | null>(null);

  // Modals / Drawers
  const [showAddModal, setShowAddModal] = useState(false);
  const [showCsvModal, setShowCsvModal] = useState(false);
  const [selectedLead, setSelectedLead] = useState<LeadDetail | null>(null);
  const [selectedEval, setSelectedEval] = useState<import('../../lib/api').LeadEvaluationDetail | null>(null);

  // Add Lead form
  const [bizName, setBizName] = useState('');
  const [industry, setIndustry] = useState('');
  const [city, setCity] = useState('القاهرة');
  const [website, setWebsite] = useState('');
  const [email, setEmail] = useState('');
  const [phone, setPhone] = useState('');
  const [decisionMaker, setDecisionMaker] = useState('');
  const [permissionBasis, setPermissionBasis] = useState('None');
  const [facebookUrl, setFacebookUrl] = useState('');
  const [instagramUrl, setInstagramUrl] = useState('');
  const [linkedInUrl, setLinkedInUrl] = useState('');
  const [notes, setNotes] = useState('');

  // CSV Wizard state
  const [csvText, setCsvText] = useState('');
  const [csvPreview, setCsvPreview] = useState<CsvPreviewResult | null>(null);
  const [csvBasis, setCsvBasis] = useState('None');
  const [csvLoading, setCsvLoading] = useState(false);

  // Quick Deal conversion inside drawer
  const [dealServiceId, setDealServiceId] = useState('');
  const [dealValue, setDealValue] = useState('18000');
  const [auditingNow, setAuditingNow] = useState(false);
  const [generatingPitch, setGeneratingPitch] = useState(false);

  async function handleGeneratePitchForLead(leadId: string) {
    setGeneratingPitch(true);
    setError(null);
    try {
      const p = await api.generateLeadPitch(slug, leadId);
      setNotice(`تم توليد العرض التقديمي (8 شرائح) والإيميل لـ «${p.leadBusinessName}»! يمكنك مراجعته واعتماده الآن.`);
      setSelectedLead(null);
      onDataChanged();
      onJumpToPitches?.();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر توليد العرض التقديمي.');
    } finally {
      setGeneratingPitch(false);
    }
  }

  async function handleAuditSingleLead(leadId: string) {
    setAuditingNow(true);
    setError(null);
    try {
      const res = await api.auditLeadNow(slug, leadId);
      setNotice(`اكتمل الفحص والتقييم: ${res.currentScore ?? 0}% (${res.stage}) — الخدمة الأنسب: ${res.recommendedOfferName ?? '—'}`);
      await openLead(leadId);
      await loadLeads();
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر فحص وتقييم العميل.');
    } finally {
      setAuditingNow(false);
    }
  }

  async function loadLeads() {
    setLoading(true);
    try {
      const items = await api.listLeads(slug, stageFilter, search);
      setLeads(items);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر تحميل العملاء.');
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    loadLeads();
  }, [slug, stageFilter]);

  async function openLead(id: string) {
    setError(null);
    setSelectedEval(null);
    const [detail, evalDetail] = await Promise.all([
      api.getLeadDetail(slug, id),
      api.getLeadEvaluation(id).catch(() => null),
    ]);
    setSelectedLead(detail);
    setSelectedEval(evalDetail);
    if (services[0]) {
      setDealServiceId(services[0].id);
      setDealValue(String(services[0].priceAmount || 18000));
    }
  }

  async function handleCreateManual(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      await api.createManualLead(slug, {
        businessName: bizName,
        industry,
        city,
        websiteUrl: website || null,
        email: email || null,
        phone: phone || null,
        whatsApp: phone || null,
        decisionMakerName: decisionMaker || null,
        preferredChannel: phone ? 'WhatsAppAssisted' : 'Email',
        permissionBasis,
        consentEvidence: 'إدخال يدوي من المالك',
        facebookUrl: facebookUrl || null,
        instagramUrl: instagramUrl || null,
        linkedInUrl: linkedInUrl || null,
        notes: notes || null,
        nextAction: 'مراجعة وتأهيل أولي',
        nextActionAt: new Date(Date.now() + 86400000).toISOString(),
      });
      setShowAddModal(false);
      setBizName('');
      setIndustry('');
      setWebsite('');
      setEmail('');
      setPhone('');
      setDecisionMaker('');
      setFacebookUrl('');
      setInstagramUrl('');
      setLinkedInUrl('');
      setNotes('');
      setNotice('تمت إضافة العميل المحتمل بنجاح مع فحص التكرار.');
      await loadLeads();
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر حفظ العميل.');
    }
  }

  function handleCsvFileUpload(e: ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;
    const reader = new FileReader();
    reader.onload = () => setCsvText(String(reader.result ?? ''));
    reader.readAsText(file, 'utf-8');
  }

  async function handlePreviewCsv() {
    setCsvLoading(true);
    setError(null);
    try {
      const preview = await api.previewCsvImport(slug, csvText);
      setCsvPreview(preview);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'فشل قراءة ملف CSV.');
    } finally {
      setCsvLoading(false);
    }
  }

  async function handleCommitCsv() {
    setCsvLoading(true);
    setError(null);
    try {
      const res = await api.commitCsvImport(slug, csvText, csvBasis, 'استيراد CSV من لوحة التحكم');
      setShowCsvModal(false);
      setCsvPreview(null);
      setCsvText('');
      setNotice(
        `تم استيراد ${res.importedCount} عميل جديد بنجاح (تخطي ${res.skippedDuplicates} مكرر، ${res.skippedSuppressed} ممنوع، ${res.skippedInvalid} غير مكتمل).`
      );
      await loadLeads();
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'فشل استيراد CSV.');
    } finally {
      setCsvLoading(false);
    }
  }

  async function handleConvertToDeal(lead: LeadDetail) {
    setError(null);
    try {
      await api.createDeal(slug, {
        leadId: lead.summary.id,
        serviceOfferId: dealServiceId || null,
        title: `صفقة — ${lead.summary.businessName}`,
        value: Number(dealValue) || 0,
        currencyCode: 'EGP',
        nextAction: 'أول تواصل وعرض مقترح',
        nextActionAt: new Date(Date.now() + 86400000).toISOString(),
      });
      setNotice(`تم تحويل "${lead.summary.businessName}" إلى صفقة جديدة في Kanban!`);
      await openLead(lead.summary.id);
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر إنشاء الصفقة.');
    }
  }

  async function handleSuppressContact(channel: string, value: string) {
    await api.addSuppression(channel, value, 'تمت الإضافة من بطاقة العميل', workspaceId);
    setNotice('تمت إضافة وسيلة التواصل لقائمة المنع العالمية (SHA-256 Hash) لجميع المشاريع الثلاثة.');
    if (selectedLead) await openLead(selectedLead.summary.id);
    await loadLeads();
    onDataChanged();
  }

  const webFormEndpoint = `${window.location.origin}/api/public/w/${slug}/lead-form`;

  function copyFormLink() {
    navigator.clipboard?.writeText(webFormEndpoint);
    setNotice(`تم نسخ رابط WebForm العام لهذه المساحة: ${webFormEndpoint}`);
  }

  function openCsvImport() {
    setCsvText(SAMPLE_CSV[slug] ?? SAMPLE_CSV.pharosline);
    setCsvPreview(null);
    setShowCsvModal(true);
  }

  return (
    <div className="space-y-4">
      {/* Phone toolbar */}
      <GlassCard className="p-3 md:hidden">
        <form
          role="search"
          onSubmit={(e) => {
            e.preventDefault();
            loadLeads();
          }}
          className="flex items-center gap-2"
        >
          <div className="relative min-w-0 flex-1">
            <Search className="pointer-events-none absolute top-1/2 start-3.5 h-4 w-4 -translate-y-1/2 text-[var(--text-muted)]" />
            <input
              type="search"
              enterKeyHint="search"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              aria-label="بحث في العملاء"
              placeholder="ابحث عن عميل..."
              className="pharos-input h-11 w-full rounded-2xl pe-3 ps-10 text-base"
            />
          </div>
          <FoldIconButton
            label="فلترة حسب المرحلة"
            panelId="leads-filter"
            open={mobilePanel === 'filter'}
            onToggle={() => setMobilePanel((p) => (p === 'filter' ? null : 'filter'))}
            activeCount={stageFilter === 'all' ? 0 : 1}
          >
            <SlidersHorizontal className="h-5 w-5" />
          </FoldIconButton>
        </form>

        <FoldPanel id="leads-filter" open={mobilePanel === 'filter'}>
          <div className="flex flex-wrap gap-2 pt-3">
            {Object.entries(STAGE_LABELS).map(([stage, label], index) => (
              <button
                key={stage}
                onClick={() => {
                  setStageFilter(stage);
                  setMobilePanel(null);
                }}
                aria-pressed={stageFilter === stage}
                className={`fold-item min-h-10 rounded-full px-4 text-xs font-bold transition active:scale-95 ${
                  stageFilter === stage ? 'shadow' : 'bg-[var(--glass-surface-subtle)] text-[var(--text-secondary)]'
                }`}
                style={
                  { '--i': index, ...(stageFilter === stage && { backgroundColor: accent, color: accentText }) } as CSSProperties
                }
              >
                {label}
              </button>
            ))}
          </div>
        </FoldPanel>

        <div className="mt-2.5 flex items-center gap-2">
          <button
            onClick={() => setShowAddModal(true)}
            className="flex h-11 flex-1 items-center justify-center gap-2 rounded-2xl text-sm font-extrabold shadow transition active:scale-[0.98]"
            style={{ backgroundColor: accent, color: accentText }}
          >
            <UserPlus className="h-4.5 w-4.5" />
            إضافة عميل
          </button>
          <FoldIconButton
            label="إجراءات أخرى"
            panelId="leads-more"
            open={mobilePanel === 'more'}
            onToggle={() => setMobilePanel((p) => (p === 'more' ? null : 'more'))}
          >
            <MoreHorizontal className="h-5 w-5" />
          </FoldIconButton>
        </div>

        <FoldPanel id="leads-more" open={mobilePanel === 'more'}>
          <div className="grid grid-cols-2 gap-2 pt-2.5">
            <button
              onClick={() => {
                openCsvImport();
                setMobilePanel(null);
              }}
              className="fold-item flex min-h-12 items-center justify-center gap-2 rounded-2xl bg-[var(--glass-surface-subtle)] text-xs font-bold transition active:scale-95"
            >
              <FileSpreadsheet className="h-4 w-4 text-emerald-400" />
              استيراد CSV
            </button>
            <button
              onClick={() => {
                copyFormLink();
                setMobilePanel(null);
              }}
              className="fold-item flex min-h-12 items-center justify-center gap-2 rounded-2xl bg-[var(--glass-surface-subtle)] text-xs font-bold transition active:scale-95"
              style={{ '--i': 1 } as CSSProperties}
            >
              <Copy className="h-4 w-4 text-[var(--amber-ink)]" />
              رابط فورم الموقع
            </button>
          </div>
        </FoldPanel>
      </GlassCard>

      {/* Toolbar */}
      <GlassCard className="p-4 max-md:hidden">
        <div className="flex flex-col justify-between gap-3 lg:flex-row lg:items-center">
          <div className="flex flex-1 flex-wrap items-center gap-2">
            <div className="relative min-w-[220px] flex-1">
              <Search className="pointer-events-none absolute top-1/2 start-3 h-4 w-4 -translate-y-1/2 text-[var(--text-muted)]" />
              <input
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                onKeyDown={(e) => e.key === 'Enter' && loadLeads()}
                placeholder="بحث بالاسم، القطاع، المدينة، أو الدومين..."
                className="pharos-input w-full rounded-xl py-2 pe-3 ps-9 text-xs"
              />
            </div>
            <select
              value={stageFilter}
              onChange={(e) => setStageFilter(e.target.value)}
              className="pharos-input rounded-xl px-3 py-2 text-xs"
            >
              <option value="all">كل المراحل</option>
              <option value="Discovered">Discovered (جديد)</option>
              <option value="PendingOwner">PendingOwner (≤ 50%)</option>
              <option value="Pitching">Pitching</option>
              <option value="Contacted">Contacted</option>
              <option value="Replied">Replied</option>
              <option value="Rejected">Rejected</option>
            </select>
            <button onClick={loadLeads} className="glass-pill rounded-xl px-3.5 py-2 text-xs font-bold">
              بحث
            </button>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <button
              onClick={copyFormLink}
              className="glass-pill flex items-center gap-1.5 rounded-xl px-3 py-2 text-xs font-semibold"
              title={webFormEndpoint}
            >
              <Copy className="h-3.5 w-3.5 text-[var(--amber-ink)]" />
              رابط فورم الموقع
            </button>
            <button
              onClick={openCsvImport}
              className="glass-pill flex items-center gap-1.5 rounded-xl px-3.5 py-2 text-xs font-bold"
            >
              <FileSpreadsheet className="h-4 w-4 text-emerald-400" />
              استيراد CSV
            </button>
            <button
              onClick={() => setShowAddModal(true)}
              className="flex items-center gap-1.5 rounded-xl px-4 py-2 text-xs font-extrabold shadow transition hover:brightness-110"
              style={{ backgroundColor: accent, color: accentText }}
            >
              <UserPlus className="h-4 w-4" />
              إضافة Lead يدوياً
            </button>
          </div>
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

      {/* Leads Table */}
      <GlassCard>
        <div className="mb-3 flex items-center justify-between">
          <h3 className="text-base font-bold">قائمة العملاء المحتملين ({leads.length})</h3>
          <span className="text-xs text-[var(--text-muted)] max-md:hidden">انقر على أي عميل لفتح البطاقة الكاملة والروابط والتحويل لصفقة</span>
        </div>

        {loading ? (
          <div className="py-10 text-center text-xs text-[var(--text-muted)]">جاري التحميل...</div>
        ) : leads.length === 0 ? (
          <div className="flex flex-col items-center justify-center rounded-3xl border border-dashed border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] px-6 py-12 text-center">
            <div
              className="mb-3 flex h-14 w-14 items-center justify-center rounded-2xl shadow-lg"
              style={{ backgroundColor: `${accent}22`, color: accent }}
            >
              <UserPlus className="h-6 w-6" />
            </div>
            <p className="text-base font-extrabold">ابدأ ببناء قائمة العملاء المحتملين لهذه المساحة</p>
            <p className="mt-1.5 max-w-md text-xs text-[var(--text-secondary)]">
              أضف أول عميل يدوياً أو استورد ملف CSV عربي مع تطبيع أرقام مصر وكشف التكرار الفوري.
            </p>
            <div className="mt-5 flex flex-wrap justify-center gap-2.5">
              <button
                onClick={() => setShowAddModal(true)}
                className="flex items-center gap-1.5 rounded-2xl px-5 py-2.5 text-xs font-extrabold shadow"
                style={{ backgroundColor: accent, color: accentText }}
              >
                <Plus className="h-4 w-4" />
                إضافة أول عميل يدوياً
              </button>
              <button
                onClick={openCsvImport}
                className="glass-pill flex items-center gap-1.5 rounded-2xl px-4 py-2.5 text-xs font-bold"
              >
                <FileSpreadsheet className="h-4 w-4 text-emerald-400" />
                جرّب استيراد عينة CSV مصرية جاهزة
              </button>
            </div>
          </div>
        ) : (
          <>
          {/* Phone cards */}
          <ul className="space-y-2.5 md:hidden">
            {leads.map((l) => (
              <li
                key={l.id}
                className="relative rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3.5 transition active:scale-[0.98]"
              >
                <div className="flex items-start justify-between gap-3">
                  <button onClick={() => openLead(l.id)} className="min-w-0 text-start after:absolute after:inset-0 after:rounded-2xl">
                    <span className="block text-sm leading-snug font-extrabold">{l.businessName}</span>
                    <span className="mt-0.5 block text-[11px] text-[var(--text-muted)]">
                      {[l.industry, l.city].filter(Boolean).join(' · ')}
                    </span>
                  </button>
                  {l.currentScore !== null && (
                    <span
                      className={`ltr-value shrink-0 rounded-xl px-2.5 py-1 text-xs font-extrabold ${
                        l.currentScore > ACCEPTED_SCORE ? 'bg-emerald-500/20 text-emerald-400' : 'bg-amber-500/20 text-amber-400'
                      }`}
                    >
                      {l.currentScore}%
                    </span>
                  )}
                </div>
                <div className="mt-2.5 flex items-center justify-between gap-2 text-[11px]">
                  <span className="ltr-value min-w-0 truncate font-semibold">{l.primaryPhone ?? l.primaryEmail ?? ''}</span>
                  <span className="flex shrink-0 items-center gap-1.5">
                    {l.hasSuppressedContact && <StatusBadge status="Error" label="ممنوع" />}
                    <span className="rounded-full border border-[var(--glass-border)] px-2.5 py-0.5 font-bold text-[var(--text-secondary)]">
                      {STAGE_LABELS[l.stage] ?? l.stage}
                    </span>
                  </span>
                </div>
              </li>
            ))}
          </ul>
          <div className="overflow-x-auto max-md:hidden">
            <table className="w-full text-start text-xs">
              <thead>
                <tr className="border-b border-[var(--glass-border)] text-[var(--text-muted)]">
                  <th className="py-2.5 text-start font-semibold">الشركة / النشاط</th>
                  <th className="py-2.5 text-start font-semibold">القطاع والمدينة</th>
                  <th className="py-2.5 text-start font-semibold">التواصل</th>
                  <th className="py-2.5 text-start font-semibold">أساس التواصل</th>
                  <th className="py-2.5 text-start font-semibold">التقييم</th>
                  <th className="py-2.5 text-start font-semibold">المرحلة</th>
                  <th className="py-2.5 text-start font-semibold">المصدر</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-[var(--glass-border)]">
                {leads.map((l) => (
                  <tr
                    key={l.id}
                    onClick={() => openLead(l.id)}
                    className="cursor-pointer transition hover:bg-[var(--glass-surface-subtle)]"
                  >
                    <td className="py-3">
                      <div className="flex items-center gap-2 font-bold">
                        <span>{l.businessName}</span>
                        {l.hasSuppressedContact && <StatusBadge status="Error" label="ممنوع" />}
                      </div>
                      {l.websiteDomain && (
                        <div className="ltr-value text-[11px] text-[var(--text-muted)]">{l.websiteDomain}</div>
                      )}
                    </td>
                    <td className="py-3 text-[var(--text-secondary)]">
                      <div>{l.industry}</div>
                      <div className="text-[11px] text-[var(--text-muted)]">{l.city}</div>
                    </td>
                    <td className="py-3 text-[11px] text-[var(--text-secondary)]">
                      <div className="space-y-1">
                        {l.primaryPhone && <div className="ltr-value font-semibold text-[var(--text-primary)]">{l.primaryPhone}</div>}
                        {l.primaryEmail && <div className="ltr-value text-[var(--text-muted)]">{l.primaryEmail}</div>}
                        {!l.primaryPhone && !l.primaryEmail && (
                          <div className="text-[10px] text-[var(--text-muted)]">تحقق عبر الروابط</div>
                        )}
                        {l.links && l.links.length > 0 && (
                          <div className="flex flex-wrap gap-1 pt-0.5" onClick={(e) => e.stopPropagation()}>
                            {l.links.slice(0, 4).map((lk) => (
                              <a
                                key={lk.id}
                                href={lk.url}
                                target="_blank"
                                rel="noreferrer"
                                className="rounded-md border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] px-1.5 py-0.5 text-[10px] font-bold hover:border-[var(--pharos-amber)]"
                              >
                                {lk.label}
                              </a>
                            ))}
                          </div>
                        )}
                      </div>
                    </td>
                    <td className="py-3">
                      <StatusBadge
                        status={l.activePermissionBasis === 'ExplicitConsent' ? 'Connected' : 'NotConnected'}
                        label={l.activePermissionBasis}
                      />
                    </td>
                    <td className="py-3">
                      {l.currentScore !== null ? (
                        <span
                          className={`ltr-value rounded-lg px-2 py-0.5 text-[11px] font-extrabold ${
                            l.currentScore > 50 ? 'bg-emerald-500/20 text-emerald-400' : 'bg-amber-500/20 text-amber-400'
                          }`}
                        >
                          {l.currentScore}%
                        </span>
                      ) : (
                        <span className="text-[11px] text-[var(--text-muted)]">—</span>
                      )}
                    </td>
                    <td className="py-3">
                      <span className="ltr-value rounded-lg border border-[var(--glass-border)] px-2 py-0.5 text-[11px] font-semibold">
                        {l.stage}
                      </span>
                    </td>
                    <td className="ltr-value py-3 text-[11px] text-[var(--text-muted)]">{l.sourceType}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          </>
        )}
      </GlassCard>

      {/* Enriched Lead Profile Drawer */}
      {selectedLead && (
        <div className="fixed inset-0 z-50 flex justify-end bg-black/60 backdrop-blur-sm">
          <div className="glass-panel-strong h-full w-full max-w-xl overflow-y-auto p-6">
            <div className="flex items-start justify-between gap-3 border-b border-[var(--glass-border)] pb-4">
              <div>
                <h3 className="text-xl font-extrabold">{selectedLead.summary.businessName}</h3>
                <p className="mt-1 text-xs text-[var(--text-secondary)]">
                  {selectedLead.summary.industry} · {selectedLead.summary.city} ·{' '}
                  <span className="ltr-value">{selectedLead.dedupeKey}</span>
                </p>
              </div>
              <button onClick={() => setSelectedLead(null)} className="glass-pill rounded-xl p-2">
                <X className="h-4 w-4" />
              </button>
            </div>

            <div className="mt-5 space-y-5 text-xs">
              {/* Instant Digital Audit & AI Score Trigger */}
              <div className="flex flex-wrap items-center justify-between gap-2 rounded-2xl border border-[var(--ai-cyan)]/35 bg-[var(--ai-cyan)]/10 p-3.5">
                <div>
                  <div className="flex items-center gap-1.5 font-extrabold text-[var(--ai-ink)]">
                    <Sparkles className="h-4 w-4" />
                    <span>
                      التقييم الحالي:{' '}
                      <span className="ltr-value">
                        {selectedLead.summary.currentScore !== null ? `${selectedLead.summary.currentScore}%` : 'لم يُقيَّم بعد'}
                      </span>
                    </span>
                  </div>
                  <div className="mt-0.5 text-[11px] text-[var(--text-secondary)]">
                    يفحص الموقع تقنياً ويقيّم الملاءمة (0–100%) ويقترح الخدمة الأنسب من الكتالوج مجاناً ($0).
                  </div>
                </div>
                <div className="flex flex-wrap gap-2">
                  <button
                    onClick={() => handleAuditSingleLead(selectedLead.summary.id)}
                    disabled={auditingNow}
                    className="rounded-xl bg-[var(--ai-cyan)] px-3.5 py-2 text-xs font-extrabold text-[#0B0A09] disabled:opacity-60"
                  >
                    {auditingNow ? 'جاري الفحص...' : 'فحص وتقييم الآن'}
                  </button>
                  <button
                    onClick={() => handleGeneratePitchForLead(selectedLead.summary.id)}
                    disabled={generatingPitch}
                    className="flex items-center gap-1.5 rounded-xl bg-[var(--pharos-amber)] px-3.5 py-2 text-xs font-extrabold text-[#11100E] disabled:opacity-60"
                  >
                    <Presentation className="h-3.5 w-3.5" />
                    {generatingPitch ? 'جاري التوليد...' : 'توليد عرض تقديمي + إيميل'}
                  </button>
                </div>
              </div>

              {/* AI Analysis & Recommended Service Offer */}
              {selectedEval && (selectedEval.recommendedOfferName || selectedEval.weaknesses.length > 0) && (
                <div className="rounded-2xl border border-[var(--pharos-amber)]/35 bg-[var(--pharos-amber-soft)] p-4">
                  <div className="flex items-center gap-1.5 font-extrabold text-[var(--amber-ink)]">
                    <Sparkles className="h-4 w-4" />
                    <span>ما يمكننا تقديمه: {selectedEval.recommendedOfferName ?? '—'}</span>
                  </div>
                  {selectedEval.rationale && (
                    <p className="mt-1.5 text-[var(--text-secondary)]">{selectedEval.rationale}</p>
                  )}
                  {selectedEval.weaknesses.length > 0 && (
                    <ul className="mt-2 list-disc space-y-1 ps-4 text-[var(--text-primary)]">
                      {selectedEval.weaknesses.map((w, i) => (
                        <li key={i}>{w}</li>
                      ))}
                    </ul>
                  )}
                </div>
              )}

              {/* Verified Facts & Profile */}
              {selectedLead.facts.length > 0 && (
                <div className="space-y-1.5 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3.5">
                  <h4 className="font-bold">نبذة وحقائق موثّقة عن الشركة</h4>
                  {selectedLead.facts.slice(0, 5).map((f) => (
                    <div key={f.id} className="text-[11px] text-[var(--text-secondary)]">
                      • {f.value}{' '}
                      <a href={f.sourceUrl} target="_blank" rel="noreferrer" className="ltr-value text-[10px] text-[var(--amber-ink)] underline">
                        ({f.sourceName})
                      </a>
                    </div>
                  ))}
                </div>
              )}

              {/* Clickable Links */}
              <div>
                <h4 className="mb-2 font-bold">الروابط المباشرة والسوشيال ميديا</h4>
                <div className="flex flex-wrap gap-2">
                  {selectedLead.links.map((lk) => (
                    <a
                      key={lk.id}
                      href={lk.url}
                      target="_blank"
                      rel="noreferrer"
                      className="glass-pill flex items-center gap-1.5 rounded-xl px-3 py-2 font-semibold hover:border-[var(--pharos-amber)]"
                    >
                      <Globe className="h-3.5 w-3.5 text-[var(--amber-ink)]" />
                      <span>{lk.label}</span>
                      <ExternalLink className="h-3 w-3 text-[var(--text-muted)]" />
                    </a>
                  ))}
                  {selectedLead.summary.primaryWhatsApp && (
                    <a
                      href={`https://wa.me/${selectedLead.summary.primaryWhatsApp.replace(/[^\d]/g, '')}`}
                      target="_blank"
                      rel="noreferrer"
                      className="flex items-center gap-1.5 rounded-xl border border-emerald-500/40 bg-emerald-500/15 px-3 py-2 font-bold text-emerald-300"
                    >
                      <MessageCircle className="h-3.5 w-3.5" />
                      <span>فتح واتساب (مُساعَد)</span>
                    </a>
                  )}
                  {selectedLead.summary.primaryPhone && (
                    <a
                      href={`tel:${selectedLead.summary.primaryPhone}`}
                      className="glass-pill flex items-center gap-1.5 rounded-xl px-3 py-2 font-semibold"
                    >
                      <Phone className="h-3.5 w-3.5 text-[var(--amber-ink)]" />
                      <span className="ltr-value">{selectedLead.summary.primaryPhone}</span>
                    </a>
                  )}
                </div>
              </div>

              {/* Contacts & PDPL Permission Basis */}
              <div>
                <h4 className="mb-2 font-bold">جهات الاتصال وأسس التواصل القانونية (PDPL)</h4>
                <div className="space-y-2">
                  {selectedLead.contacts.map((c) => (
                    <div
                      key={c.id}
                      className="flex flex-wrap items-center justify-between gap-2 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3"
                    >
                      <div>
                        <div className="flex items-center gap-2">
                          <span className="ltr-value font-bold">{c.value}</span>
                          <span className="rounded bg-[var(--glass-surface-subtle)] px-1.5 py-0.5 text-[10px]">{c.channel}</span>
                          {c.personName && <span className="text-[11px] text-[var(--amber-ink)]">({c.personName})</span>}
                        </div>
                        <div className="mt-1 text-[11px] text-[var(--text-muted)]">
                          الأساس: <span className="ltr-value font-semibold">{c.activePermissionBasis}</span>
                          {c.permissionEvidence ? ` — ${c.permissionEvidence}` : ''}
                        </div>
                      </div>
                      {c.isSuppressed ? (
                        <StatusBadge status="Error" label="مدرج بالمنع العالمي" />
                      ) : (
                        <button
                          onClick={() => handleSuppressContact(c.channel, c.value)}
                          className="flex items-center gap-1 rounded-xl border border-red-500/30 px-2.5 py-1.5 text-[11px] text-red-300 hover:bg-red-500/10"
                        >
                          <Ban className="h-3 w-3" />
                          منع عالمياً
                        </button>
                      )}
                    </div>
                  ))}
                </div>
              </div>

              {selectedLead.notes && (
                <div className="rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3.5">
                  <div className="mb-1 font-bold">ملاحظات</div>
                  <p className="text-[var(--text-secondary)]">{selectedLead.notes}</p>
                </div>
              )}

              {/* Convert to Deal */}
              <div className="rounded-2xl border border-[var(--pharos-amber)]/30 bg-[var(--pharos-amber-soft)] p-4">
                <div className="mb-2 flex items-center justify-between">
                  <span className="flex items-center gap-1.5 font-bold">
                    <Briefcase className="h-4 w-4 text-[var(--amber-ink)]" />
                    تحويل هذا العميل إلى صفقة (CRM Kanban)
                  </span>
                  {selectedLead.deals.length > 0 && (
                    <button onClick={onJumpToDeals} className="underline">
                      عرض الصفقات ({selectedLead.deals.length})
                    </button>
                  )}
                </div>
                <div className="grid grid-cols-1 gap-2 sm:grid-cols-2">
                  <select
                    value={dealServiceId}
                    onChange={(e) => {
                      setDealServiceId(e.target.value);
                      const match = services.find((s) => s.id === e.target.value);
                      if (match) setDealValue(String(match.priceAmount));
                    }}
                    className="pharos-input rounded-xl px-3 py-2"
                  >
                    <option value="">اختر الخدمة/الباقة</option>
                    {services.map((s) => (
                      <option key={s.id} value={s.id}>
                        {s.nameAr} ({s.priceAmount.toLocaleString()} {s.currencyCode})
                      </option>
                    ))}
                  </select>
                  <input
                    type="number"
                    value={dealValue}
                    onChange={(e) => setDealValue(e.target.value)}
                    placeholder="قيمة الصفقة (EGP)"
                    className="pharos-input ltr-value rounded-xl px-3 py-2"
                  />
                </div>
                <button
                  onClick={() => handleConvertToDeal(selectedLead)}
                  className="mt-3 flex w-full items-center justify-center gap-1.5 rounded-xl py-2.5 font-extrabold"
                  style={{ backgroundColor: accent, color: accentText }}
                >
                  <Plus className="h-4 w-4" />
                  إنشاء صفقة وبدء المتابعة
                </button>
              </div>
            </div>
          </div>
        </div>
      )}

      {/* Add Manual Lead Modal */}
      {showAddModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/65 p-4 backdrop-blur-sm">
          <div className="glass-panel-strong max-h-[90vh] w-full max-w-xl overflow-y-auto rounded-3xl p-6">
            <div className="mb-4 flex items-center justify-between">
              <h3 className="text-lg font-extrabold">إضافة عميل محتمل (Lead) يدوياً</h3>
              <button onClick={() => setShowAddModal(false)} className="glass-pill rounded-xl p-1.5">
                <X className="h-4 w-4" />
              </button>
            </div>
            <form onSubmit={handleCreateManual} className="grid grid-cols-1 gap-3 text-xs sm:grid-cols-2">
              <input required value={bizName} onChange={(e) => setBizName(e.target.value)} placeholder="اسم الشركة / المعمل / الملعب *" className="pharos-input rounded-xl px-3 py-2.5 sm:col-span-2" />
              <input value={industry} onChange={(e) => setIndustry(e.target.value)} placeholder="القطاع (مطاعم، معامل أسنان، ملاعب...)" className="pharos-input rounded-xl px-3 py-2.5" />
              <input value={city} onChange={(e) => setCity(e.target.value)} placeholder="المدينة" className="pharos-input rounded-xl px-3 py-2.5" />
              <input value={phone} onChange={(e) => setPhone(e.target.value)} placeholder="الموبايل / واتساب (مثال: 01017300040)" className="pharos-input ltr-value rounded-xl px-3 py-2.5" />
              <input value={email} onChange={(e) => setEmail(e.target.value)} placeholder="الإيميل (اختياري)" className="pharos-input ltr-value rounded-xl px-3 py-2.5" />
              <input value={website} onChange={(e) => setWebsite(e.target.value)} placeholder="الموقع الإلكتروني (https://...)" className="pharos-input ltr-value rounded-xl px-3 py-2.5" />
              <input value={decisionMaker} onChange={(e) => setDecisionMaker(e.target.value)} placeholder="اسم صاحب القرار (يدوي فقط — لا يُرسل للـ AI)" className="pharos-input rounded-xl px-3 py-2.5" />
              <input value={facebookUrl} onChange={(e) => setFacebookUrl(e.target.value)} placeholder="رابط فيسبوك" className="pharos-input ltr-value rounded-xl px-3 py-2.5" />
              <input value={instagramUrl} onChange={(e) => setInstagramUrl(e.target.value)} placeholder="رابط إنستجرام" className="pharos-input ltr-value rounded-xl px-3 py-2.5" />
              <input value={linkedInUrl} onChange={(e) => setLinkedInUrl(e.target.value)} placeholder="رابط لينكدإن" className="pharos-input ltr-value rounded-xl px-3 py-2.5" />
              <select value={permissionBasis} onChange={(e) => setPermissionBasis(e.target.value)} className="pharos-input rounded-xl px-3 py-2.5">
                <option value="None">أساس التواصل: غير محدد (None)</option>
                <option value="InboundInitiated">العميل تواصل معنا أولاً (Inbound)</option>
                <option value="ExplicitConsent">موافقة صريحة (ExplicitConsent)</option>
                <option value="ExistingRelationship">علاقة قائمة (ExistingRelationship)</option>
                <option value="CorporateChannel">قناة شركة عامة (CorporateChannel)</option>
              </select>
              <textarea rows={2} value={notes} onChange={(e) => setNotes(e.target.value)} placeholder="ملاحظات..." className="pharos-input rounded-xl p-3 sm:col-span-2" />
              <button type="submit" className="rounded-2xl py-3 font-extrabold sm:col-span-2" style={{ backgroundColor: accent, color: accentText }}>
                حفظ العميل المحتمل
              </button>
            </form>
          </div>
        </div>
      )}

      {/* CSV Import Wizard Modal */}
      {showCsvModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/65 p-4 backdrop-blur-sm">
          <div className="glass-panel-strong max-h-[90vh] w-full max-w-3xl overflow-y-auto rounded-3xl p-6">
            <div className="mb-4 flex items-center justify-between">
              <h3 className="flex items-center gap-2 text-lg font-extrabold">
                <FileSpreadsheet className="h-5 w-5 text-emerald-400" />
                استيراد عملاء عبر CSV (معاينة ذكية + منع التكرار + تطبيع أرقام مصر)
              </h3>
              <button onClick={() => setShowCsvModal(false)} className="glass-pill rounded-xl p-1.5">
                <X className="h-4 w-4" />
              </button>
            </div>

            <div className="space-y-4 text-xs">
              <div className="flex flex-wrap items-center gap-2">
                <label className="glass-pill flex cursor-pointer items-center gap-1.5 rounded-xl px-3.5 py-2 font-bold">
                  <Upload className="h-4 w-4 text-[var(--amber-ink)]" />
                  رفع ملف CSV (UTF-8)
                  <input type="file" accept=".csv,text/csv" onChange={handleCsvFileUpload} className="hidden" />
                </label>
                <select value={csvBasis} onChange={(e) => setCsvBasis(e.target.value)} className="pharos-input rounded-xl px-3 py-2">
                  <option value="None">أساس التواصل: None</option>
                  <option value="ExplicitConsent">ExplicitConsent</option>
                  <option value="ExistingRelationship">ExistingRelationship</option>
                  <option value="CorporateChannel">CorporateChannel</option>
                </select>
                <button
                  onClick={handlePreviewCsv}
                  disabled={csvLoading || !csvText.trim()}
                  className="rounded-xl px-4 py-2 font-extrabold"
                  style={{ backgroundColor: accent, color: accentText }}
                >
                  {csvLoading ? 'جاري الفحص...' : 'معاينة وكشف التكرار'}
                </button>
              </div>

              <textarea
                rows={6}
                value={csvText}
                onChange={(e) => setCsvText(e.target.value)}
                placeholder="الصق بيانات CSV هنا (يدعم الأعمدة العربية والإنجليزية)..."
                className="pharos-input ltr-value w-full rounded-2xl p-3 font-mono text-[11px]"
              />

              {csvPreview && (
                <div className="space-y-3">
                  <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
                    <div className="glass-pill rounded-xl p-3 text-center">
                      <div className="ltr-value text-lg font-extrabold text-emerald-400">{csvPreview.validCount}</div>
                      <div className="text-[11px]">صالح للاستيراد</div>
                    </div>
                    <div className="glass-pill rounded-xl p-3 text-center">
                      <div className="ltr-value text-lg font-extrabold text-amber-400">{csvPreview.duplicateCount}</div>
                      <div className="text-[11px]">مكرر (سيتم تخطيه)</div>
                    </div>
                    <div className="glass-pill rounded-xl p-3 text-center">
                      <div className="ltr-value text-lg font-extrabold text-red-400">{csvPreview.suppressedCount}</div>
                      <div className="text-[11px]">ممنوع عالمياً</div>
                    </div>
                    <div className="glass-pill rounded-xl p-3 text-center">
                      <div className="ltr-value text-lg font-extrabold text-[var(--text-muted)]">{csvPreview.invalidCount}</div>
                      <div className="text-[11px]">غير مكتمل</div>
                    </div>
                  </div>

                  <div className="max-h-52 overflow-y-auto rounded-2xl border border-[var(--glass-border)]">
                    <table className="w-full text-start text-[11px]">
                      <thead className="bg-[var(--glass-surface-subtle)] text-[var(--text-muted)]">
                        <tr>
                          <th className="p-2">#</th>
                          <th className="p-2">الشركة</th>
                          <th className="p-2">الهاتف المطبّع</th>
                          <th className="p-2">الحالة</th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-[var(--glass-border)]">
                        {csvPreview.rows.slice(0, 50).map((r) => (
                          <tr key={r.rowNumber}>
                            <td className="ltr-value p-2">{r.rowNumber}</td>
                            <td className="p-2 font-semibold">{r.businessName || '—'}</td>
                            <td className="ltr-value p-2">{r.normalizedPhone ?? '—'}</td>
                            <td className="p-2">
                              <StatusBadge
                                status={r.status === 'Valid' ? 'Connected' : r.status === 'Suppressed' ? 'Error' : 'Warning'}
                                label={r.issue ?? 'جاهز'}
                              />
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>

                  <button
                    onClick={handleCommitCsv}
                    disabled={csvLoading || csvPreview.validCount === 0}
                    className="w-full rounded-2xl bg-emerald-500 py-3 font-bold text-[#121110] disabled:opacity-50"
                  >
                    تأكيد استيراد {csvPreview.validCount} عميل صالح الآن
                  </button>
                </div>
              )}
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
