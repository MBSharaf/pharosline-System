import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import {
  Archive,
  Check,
  CheckCircle2,
  ChevronLeft,
  ChevronRight,
  Copy,
  ExternalLink,
  Eye,
  FileDown,
  FileText,
  Instagram,
  Keyboard,
  Linkedin,
  Mail,
  MessageCircle,
  Palette,
  Phone,
  Presentation,
  RefreshCw,
  Save,
  Send,
  ShieldAlert,
  ShieldCheck,
  Sparkles,
  Wand2,
} from 'lucide-react';
import { GlassCard, StatusBadge } from '../../components/ui/GlassPrimitives';
import { DECK_TEMPLATE_OPTIONS, SlideDeckRenderer } from './SlideDeckRenderer';
import {
  api,
  ApiError,
  type PitchDetail,
  type PitchSummary,
  type ServiceOffer,
  type WorkspaceOutreachSummary,
  type WorkspaceSummary,
} from '../../lib/api';

interface PitchesApprovalPageProps {
  workspaces: WorkspaceSummary[];
  fixedWorkspaceSlug?: string;
  servicesCatalog?: ServiceOffer[];
  onDataChanged: () => void;
}

type EditorTab = 'email' | 'whatsapp' | 'social' | 'call' | 'slides';

function countWords(text: string): number {
  const trimmed = text.trim();
  if (!trimmed) return 0;
  return trimmed.split(/\s+/).length;
}

export function PitchesApprovalPage({
  workspaces,
  fixedWorkspaceSlug,
  servicesCatalog,
  onDataChanged,
}: PitchesApprovalPageProps) {
  const [filterWs, setFilterWs] = useState(fixedWorkspaceSlug ?? 'all');
  const [filterStatus, setFilterStatus] = useState('all');
  const [pitches, setPitches] = useState<PitchSummary[]>([]);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [detail, setDetail] = useState<PitchDetail | null>(null);
  const [selectedVersionIdx, setSelectedVersionIdx] = useState(0);
  const [editorTab, setEditorTab] = useState<EditorTab>('email');
  const [slideIdx, setSlideIdx] = useState(0);

  // Editable form state
  const [subject, setSubject] = useState('');
  const [bodyContent, setBodyContent] = useState('');
  const [whatsAppScript, setWhatsAppScript] = useState('');
  const [callScript, setCallScript] = useState('');

  // Regenerate controls
  const [feedbackNote, setFeedbackNote] = useState('');
  const [regenLang, setRegenLang] = useState<'ar' | 'en'>('ar');
  const [regenOfferId, setRegenOfferId] = useState<string>('');
  const [wsServices, setWsServices] = useState<ServiceOffer[]>(servicesCatalog ?? []);

  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [outreachSummary, setOutreachSummary] = useState<WorkspaceOutreachSummary | null>(null);
  const [assistedNotes, setAssistedNotes] = useState('');
  const [sendGateBlock, setSendGateBlock] = useState<{ code: string; reason: string } | null>(null);
  const feedbackInputRef = useRef<HTMLInputElement>(null);

  useEffect(() => {
    if (fixedWorkspaceSlug) setFilterWs(fixedWorkspaceSlug);
  }, [fixedWorkspaceSlug]);

  const loadList = useCallback(async () => {
    setLoading(true);
    try {
      const list = await api.listPitches(fixedWorkspaceSlug ?? filterWs, filterStatus);
      setPitches(list);
      if (list.length > 0 && (!selectedId || !list.some((p) => p.pitchId === selectedId))) {
        setSelectedId(list[0].pitchId);
      } else if (list.length === 0) {
        setSelectedId(null);
        setDetail(null);
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر تحميل قائمة العروض.');
    } finally {
      setLoading(false);
    }
  }, [fixedWorkspaceSlug, filterWs, filterStatus, selectedId]);

  useEffect(() => {
    loadList();
  }, [filterWs, filterStatus, fixedWorkspaceSlug]);

  const loadDetail = useCallback(async (pitchId: string) => {
    try {
      const d = await api.getPitchDetail(pitchId);
      setDetail(d);
      setSelectedVersionIdx(0);
      setSlideIdx(0);
      const latest = d.versions[0];
      if (latest) {
        setSubject(latest.subject);
        setBodyContent(latest.bodyContent);
        setWhatsAppScript(latest.whatsAppScript);
        setCallScript(latest.callScript);
        setRegenLang(latest.language === 'en' ? 'en' : 'ar');
      }
      setRegenOfferId(d.serviceOfferId ?? '');
      setSendGateBlock(null);
      if (!servicesCatalog) {
        const wsDetail = await api.getWorkspaceDetail(d.workspaceSlug).catch(() => null);
        if (wsDetail) setWsServices(wsDetail.services.filter((s) => s.isActive));
      }
      const outSum = await api.getWorkspaceOutreach(d.workspaceSlug, d.pitchId).catch(() => null);
      setOutreachSummary(outSum);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر تحميل تفاصيل العرض.');
    }
  }, [servicesCatalog]);

  useEffect(() => {
    if (selectedId) loadDetail(selectedId);
  }, [selectedId, loadDetail]);

  const activeVersion = detail?.versions[selectedVersionIdx] ?? null;
  const isLatestVersion = selectedVersionIdx === 0;
  const activeSlides = activeVersion?.presentation?.slides ?? [];
  const currentWordCount = useMemo(() => countWords(bodyContent), [bodyContent]);
  const isDirty = Boolean(
    activeVersion &&
      isLatestVersion &&
      (subject !== activeVersion.subject ||
        bodyContent !== activeVersion.bodyContent ||
        whatsAppScript !== activeVersion.whatsAppScript ||
        callScript !== activeVersion.callScript)
  );

  async function handleBatchGenerate() {
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const res = await api.generateBatchPitches(fixedWorkspaceSlug ?? filterWs, 'ar', 8);
      if (res.generatedCount > 0) {
        setNotice(`تم توليد ${res.generatedCount} عرض تقديمي وإيميل مخصص من كتالوج الخدمات والحقائق الموثقة ($0)!`);
      } else {
        setNotice('كل العملاء المؤهلين (Pitching) لديهم عروض جاهزة بالفعل، أو شغّل Run Leads لجلب عملاء مؤهلين جدد.');
      }
      await loadList();
      if (res.pitchIds[0]) setSelectedId(res.pitchIds[0]);
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر توليد العروض.');
    } finally {
      setBusy(false);
    }
  }

  async function handleSaveEdit() {
    if (!detail || !activeVersion || !isLatestVersion) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const wasApproved = detail.status === 'Approved';
      const updated = await api.updatePitchContent(detail.workspaceSlug, detail.pitchId, {
        subject,
        bodyContent,
        whatsAppScript,
        callScript,
      });
      setDetail(updated);
      setNotice(
        wasApproved
          ? 'تم حفظ التعديلات وإعادة حساب ContentHash — وأُلغيت الموافقة السابقة تلقائياً لحمايتك من إرسال نص غير مراجَع.'
          : 'تم حفظ التعديلات وتحديث ContentHash بنجاح.'
      );
      await loadList();
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر حفظ التعديل.');
    } finally {
      setBusy(false);
    }
  }

  async function handleApprove() {
    if (!detail) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      if (isDirty) {
        await api.updatePitchContent(detail.workspaceSlug, detail.pitchId, {
          subject,
          bodyContent,
          whatsAppScript,
          callScript,
        });
      }
      const approved = await api.approvePitch(detail.workspaceSlug, detail.pitchId);
      setDetail(approved);
      setNotice(`تمت الموافقة الرسمية على عرض «${detail.leadBusinessName}» وتثبيت ContentHash (${approved.approvedContentHash?.slice(0, 10)}…).`);
      await loadList();
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر اعتماد العرض.');
    } finally {
      setBusy(false);
    }
  }

  async function handleRegenerate() {
    if (!detail) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const regen = await api.regeneratePitch(detail.workspaceSlug, detail.pitchId, {
        ownerFeedbackNote: feedbackNote.trim(),
        serviceOfferId: regenOfferId || null,
        language: regenLang,
      });
      setDetail(regen);
      setSelectedVersionIdx(0);
      setSlideIdx(0);
      if (regen.versions[0]) {
        setSubject(regen.versions[0].subject);
        setBodyContent(regen.versions[0].bodyContent);
        setWhatsAppScript(regen.versions[0].whatsAppScript);
        setCallScript(regen.versions[0].callScript);
      }
      setFeedbackNote('');
      setNotice(`تم توليد النسخة v${regen.versions[0]?.version} المحدثة مع عرض تقديمي جديد وموثق!`);
      await loadList();
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر إعادة التوليد.');
    } finally {
      setBusy(false);
    }
  }

  async function handleArchive() {
    if (!detail) return;
    setBusy(true);
    try {
      await api.archivePitch(detail.workspaceSlug, detail.pitchId);
      setNotice(`تمت أرشفة عرض «${detail.leadBusinessName}».`);
      setSelectedId(null);
      await loadList();
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر أرشفة العرض.');
    } finally {
      setBusy(false);
    }
  }

  async function handleSwitchTemplate(templateKey: string) {
    if (!detail || !isLatestVersion) return;
    setBusy(true);
    setError(null);
    try {
      const updated = await api.updatePitchTemplate(detail.workspaceSlug, detail.pitchId, templateKey);
      setDetail(updated);
      setNotice(`تم تغيير قالب العرض والـ PDF العربي إلى «${templateKey}» فوراً.`);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر تغيير قالب العرض.');
    } finally {
      setBusy(false);
    }
  }

  async function handleSendEmail() {
    if (!detail || !activeVersion) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    setSendGateBlock(null);
    try {
      const emailContact = detail.leadContacts.find((c) => c.channel.toLowerCase() === 'email');
      const idemKey = `ui-send:${detail.pitchId}:${activeVersion.contentHash.slice(0, 12)}:${Date.now()}`;
      const res = await api.sendPitchEmail(
        detail.workspaceSlug,
        detail.pitchId,
        { contactId: emailContact?.id ?? null, scheduleFollowUps: true, allowOutsideWorkingHoursManualSend: true },
        idemKey
      );
      if (res.sent) {
        setNotice(
          res.deduplicated
            ? 'تم منع الإرسال المكرر (Idempotency) — هذه الرسالة أُرسلت بالفعل مسبقاً.'
            : `تم إرسال الإيميل المعتمد بنجاح! وجُدولت ${res.followUpsScheduled} متابعات تلقائية آمنة (تتوقف تلقائياً فور الرد).`
        );
      } else {
        setSendGateBlock({
          code: res.blockCode ?? 'BLOCKED',
          reason: res.blockReasonAr ?? 'تم إيقاف الإرسال بواسطة SendingGate.',
        });
      }
      const outSum = await api.getWorkspaceOutreach(detail.workspaceSlug, detail.pitchId).catch(() => null);
      setOutreachSummary(outSum);
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر تنفيذ إرسال الإيميل.');
    } finally {
      setBusy(false);
    }
  }

  async function handleLogAssisted(
    channel: 'WhatsAppAssisted' | 'PhoneAssisted' | 'LinkedInAssisted' | 'InstagramAssisted',
    outcome: string
  ) {
    if (!detail) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      await api.logAssistedOutreach(detail.workspaceSlug, detail.pitchId, {
        channel,
        outcome,
        notes: assistedNotes.trim() || null,
      });
      setAssistedNotes('');
      setNotice(`تم تسجيل نتيجة التواصل المساعد (${channel} · ${outcome}) وتحديث السجل والصندوق الموحد بنجاح.`);
      const outSum = await api.getWorkspaceOutreach(detail.workspaceSlug, detail.pitchId).catch(() => null);
      setOutreachSummary(outSum);
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر تسجيل التواصل المساعد.');
    } finally {
      setBusy(false);
    }
  }

  // Fast Owner Keyboard Shortcuts (when not typing inside an input/textarea)
  useEffect(() => {
    function onKeyDown(e: KeyboardEvent) {
      const tag = (e.target as HTMLElement | null)?.tagName;
      if (tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT') return;
      if (e.metaKey || e.ctrlKey || e.altKey) return;

      const key = e.key.toLowerCase();
      if (key === 'a' && detail && !busy) {
        e.preventDefault();
        handleApprove();
      } else if (key === 'r' && detail) {
        e.preventDefault();
        feedbackInputRef.current?.focus();
      } else if (key === 'p' && activeVersion?.presentation) {
        e.preventDefault();
        window.open(activeVersion.presentation.publicSharePath, '_blank', 'noopener,noreferrer');
      } else if ((key === 'j' || key === 'k') && pitches.length > 1) {
        e.preventDefault();
        const curIdx = pitches.findIndex((p) => p.pitchId === selectedId);
        const nextIdx = key === 'j' ? (curIdx + 1) % pitches.length : (curIdx - 1 + pitches.length) % pitches.length;
        setSelectedId(pitches[nextIdx].pitchId);
      }
    }
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [detail, activeVersion, busy, pitches, selectedId]);

  const primaryWhatsApp = detail?.leadContacts.find((c) => c.channel === 'WhatsApp' || c.channel === 'Phone')?.value;

  return (
    <div className="space-y-5">
      {/* Executive Header */}
      <GlassCard strong className="p-5">
        <div className="flex flex-col justify-between gap-4 lg:flex-row lg:items-center">
          <div>
            <div className="flex items-center gap-2 text-xs font-bold text-[var(--amber-ink)]">
              <Presentation className="h-4 w-4" />
              <span>محرك العروض التقديمية، الـ PDF العربي، والموافقات السريعة (المرحلة 2.4)</span>
            </div>
            <h2 className="mt-1 text-xl font-extrabold">استوديو العروض والموافقات ({pitches.length})</h2>
            <p className="mt-1 text-xs text-[var(--text-secondary)]">
              كل إيميل (≤150 كلمة) وكل عرض تقديمي (8 شرائح) مرتبط بحقائق موثقة (`FactId`) وأسعار الكتالوج الرسمية فقط. أي تعديل بعد الموافقة يُلغي الموافقة آلياً.
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <button
              onClick={handleBatchGenerate}
              disabled={busy}
              className="flex items-center gap-2 rounded-2xl bg-[var(--pharos-amber)] px-4 py-2.5 text-xs font-extrabold text-[#11100E] shadow-lg transition hover:brightness-110 disabled:opacity-60"
            >
              {busy ? <RefreshCw className="h-4 w-4 animate-spin" /> : <Wand2 className="h-4 w-4" />}
              <span>توليد عروض لكل المؤهلين الآن</span>
            </button>
          </div>
        </div>

        {/* Filter Bar + Keyboard Shortcuts Strip */}
        <div className="mt-4 flex flex-wrap items-center justify-between gap-3 border-t border-[var(--glass-border)] pt-3.5 text-xs">
          <div className="flex flex-wrap items-center gap-1.5">
            {!fixedWorkspaceSlug && (
              <>
                <button
                  onClick={() => setFilterWs('all')}
                  className={`rounded-xl px-3 py-1.5 font-bold ${filterWs === 'all' ? 'bg-[var(--pharos-amber)] text-[#11100E]' : 'glass-pill'}`}
                >
                  كل المشاريع
                </button>
                {workspaces.map((ws) => (
                  <button
                    key={ws.id}
                    onClick={() => setFilterWs(ws.slug)}
                    className={`rounded-xl px-3 py-1.5 font-bold ${filterWs === ws.slug ? 'bg-[var(--pharos-amber)] text-[#11100E]' : 'glass-pill'}`}
                  >
                    {ws.nameEn}
                  </button>
                ))}
                <span className="mx-1 h-4 w-px bg-[var(--glass-border)]" />
              </>
            )}
            {[
              { key: 'all', label: 'الكل' },
              { key: 'AwaitingApproval', label: 'بانتظار الموافقة' },
              { key: 'Approved', label: 'معتمد ✓' },
            ].map((st) => (
              <button
                key={st.key}
                onClick={() => setFilterStatus(st.key)}
                className={`rounded-xl px-3 py-1.5 font-bold ${filterStatus === st.key ? 'bg-emerald-500/20 text-emerald-400 border border-emerald-500/40' : 'glass-pill'}`}
              >
                {st.label}
              </button>
            ))}
          </div>

          <div className="hidden items-center gap-2 text-[10px] text-[var(--text-muted)] xl:flex">
            <Keyboard className="h-3.5 w-3.5 text-[var(--amber-ink)]" />
            <span>اختصارات:</span>
            <kbd className="rounded bg-[var(--glass-surface-subtle)] px-1.5 py-0.5 font-mono">A</kbd> موافقة
            <kbd className="rounded bg-[var(--glass-surface-subtle)] px-1.5 py-0.5 font-mono">R</kbd> إعادة توليد
            <kbd className="rounded bg-[var(--glass-surface-subtle)] px-1.5 py-0.5 font-mono">P</kbd> عرض عام
            <kbd className="rounded bg-[var(--glass-surface-subtle)] px-1.5 py-0.5 font-mono">J/K</kbd> تنقّل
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

      {loading ? (
        <GlassCard className="p-10 text-center text-xs text-[var(--text-muted)]">جاري تحميل العروض...</GlassCard>
      ) : pitches.length === 0 ? (
        <GlassCard className="p-10 text-center">
          <Sparkles className="mx-auto h-10 w-10 text-[var(--amber-ink)]" />
          <h3 className="mt-3 text-base font-extrabold">لا توجد عروض تقديمية مُنشأة بعد</h3>
          <p className="mx-auto mt-1 max-w-md text-xs text-[var(--text-secondary)]">
            اضغط على زر «توليد عروض لكل المؤهلين الآن» ليقوم الوكيل بكتابة الإيميلات (≤150 كلمة) وبناء العروض التقديمية (8 شرائح بهوية المشروع) لكل الـ Leads المؤهلة تلقائياً.
          </p>
        </GlassCard>
      ) : (
        <div className="grid grid-cols-1 gap-4 xl:grid-cols-12">
          {/* Left Queue Column */}
          <div className="space-y-2.5 xl:col-span-4">
            {pitches.map((p) => {
              const active = p.pitchId === selectedId;
              return (
                <button
                  key={p.pitchId}
                  onClick={() => setSelectedId(p.pitchId)}
                  className={`w-full rounded-2xl border p-4 text-start transition ${
                    active
                      ? 'glass-panel-strong border-[var(--pharos-amber)]/65 shadow-lg'
                      : 'glass-panel border-[var(--glass-border)] hover:border-[var(--pharos-amber)]/35'
                  }`}
                >
                  <div className="flex items-start justify-between gap-2">
                    <div className="flex items-center gap-1.5">
                      <span className="h-2.5 w-2.5 rounded-full" style={{ backgroundColor: p.workspaceAccentHex }} />
                      <span className="text-[10px] font-bold text-[var(--text-muted)]">{p.workspaceNameAr}</span>
                      <span className="ltr-value rounded bg-[var(--glass-surface-subtle)] px-1.5 py-0.5 text-[10px]">v{p.latestVersion}</span>
                    </div>
                    <StatusBadge
                      status={p.status === 'Approved' ? 'Connected' : 'Warning'}
                      label={p.status === 'Approved' ? 'معتمد ✓' : 'بانتظار الموافقة'}
                    />
                  </div>
                  <div className="mt-2 text-sm font-extrabold">{p.leadBusinessName}</div>
                  <div className="mt-0.5 line-clamp-1 text-[11px] text-[var(--text-secondary)]">{p.subject}</div>
                  <div className="mt-2.5 flex flex-wrap items-center justify-between gap-2 text-[10px] text-[var(--text-muted)]">
                    <span className="ltr-value font-bold text-[var(--amber-ink)]">
                      {p.offerPriceAmount !== null ? `${p.offerPriceAmount.toLocaleString()} ${p.offerCurrencyCode ?? 'EGP'}` : 'من الكتالوج'}
                    </span>
                    <span className="flex items-center gap-2">
                      <span className="ltr-value">{p.emailWordCount} كلمة</span>
                      <span className="flex items-center gap-0.5 text-[var(--ai-ink)]">
                        <Eye className="h-3 w-3" /> {p.presentationViewCount}
                        {p.maxSlideReached > 0 ? ` (${p.maxSlideReached}/7)` : ''}
                      </span>
                    </span>
                  </div>
                </button>
              );
            })}
          </div>

          {/* Right Executive Pitch & Presentation Studio */}
          <div className="space-y-4 xl:col-span-8">
            {!detail || !activeVersion ? (
              <GlassCard className="p-10 text-center text-xs text-[var(--text-muted)]">
                اختر عرضاً من القائمة للمراجعة والموافقة.
              </GlassCard>
            ) : (
              <>
                <GlassCard strong accentColor={detail.workspaceAccentHex} className="space-y-4 p-5 ps-6">
                  {/* Top Pitch Title + Action Buttons */}
                  <div className="flex flex-col justify-between gap-3 border-b border-[var(--glass-border)] pb-4 sm:flex-row sm:items-start">
                    <div>
                      <div className="flex flex-wrap items-center gap-2">
                        <StatusBadge
                          status={detail.status === 'Approved' ? 'Connected' : 'Warning'}
                          label={detail.status === 'Approved' ? 'معتمد وجاهز للإرسال' : 'بانتظار موافقة المالك'}
                        />
                        <span className="ltr-value rounded-lg bg-[var(--glass-surface-subtle)] px-2 py-0.5 text-[10px] font-bold">
                          Hash: {activeVersion.contentHash.slice(0, 10)}…
                        </span>
                        <span className="ltr-value text-[10px] text-[var(--text-muted)]">
                          {activeVersion.modelUsed}
                        </span>
                      </div>
                      <h3 className="mt-2 text-lg font-extrabold">{detail.leadBusinessName}</h3>
                      <div className="text-xs text-[var(--text-secondary)]">
                        {detail.leadIndustry} · {detail.leadCity} · الباقة:{' '}
                        <strong className="text-[var(--amber-ink)]">
                          {activeVersion.offerSnapshot
                            ? `${activeVersion.offerSnapshot.nameAr} (${activeVersion.offerSnapshot.priceAmount.toLocaleString()} ${activeVersion.offerSnapshot.currencyCode})`
                            : '—'}
                        </strong>
                      </div>
                    </div>

                    <div className="flex flex-wrap gap-2">
                      {isLatestVersion && (
                        <button
                          onClick={handleApprove}
                          disabled={busy}
                          className="flex items-center gap-1.5 rounded-xl bg-emerald-500 px-4 py-2 text-xs font-extrabold text-[#11100E] shadow transition hover:brightness-110 disabled:opacity-60"
                        >
                          <Check className="h-4 w-4" />
                          <span>{detail.status === 'Approved' && !isDirty ? 'معتمد ✓' : 'موافقة (A)'}</span>
                        </button>
                      )}
                      {activeVersion.presentation && (
                        <>
                          <a
                            href={activeVersion.presentation.publicSharePath}
                            target="_blank"
                            rel="noreferrer"
                            className="glass-pill flex items-center gap-1.5 rounded-xl px-3 py-2 text-xs font-bold"
                          >
                            <ExternalLink className="h-3.5 w-3.5 text-[var(--amber-ink)]" />
                            <span>فتح العرض التفاعلي</span>
                          </a>
                          <button
                            onClick={() => {
                              const full = `${window.location.origin}${activeVersion.presentation!.publicSharePath}`;
                              navigator.clipboard.writeText(full);
                              setNotice(`تم نسخ رابط العرض العام: ${full}`);
                            }}
                            className="glass-pill flex items-center gap-1.5 rounded-xl px-3 py-2 text-xs font-bold"
                          >
                            <Copy className="h-3.5 w-3.5" />
                            <span>نسخ الرابط</span>
                          </button>
                          <a
                            href={api.getPresentationPdfUrl(detail.workspaceSlug, activeVersion.presentation.id)}
                            target="_blank"
                            rel="noreferrer"
                            className="flex items-center gap-1.5 rounded-xl border border-[var(--pharos-amber)]/45 bg-[var(--pharos-amber-soft)] px-3 py-2 text-xs font-extrabold text-[var(--amber-ink)]"
                          >
                            <FileDown className="h-3.5 w-3.5" />
                            <span>تحميل PDF عربي</span>
                          </a>
                        </>
                      )}
                      <button
                        onClick={handleArchive}
                        disabled={busy}
                        className="glass-pill rounded-xl p-2 text-[var(--text-muted)] hover:text-red-400"
                        title="أرشفة"
                      >
                        <Archive className="h-4 w-4" />
                      </button>
                    </div>
                  </div>

                  {/* Version Switcher & Live Presentation Telemetry */}
                  <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
                    <div className="flex flex-wrap items-center gap-1.5">
                      {detail.versions.map((v, idx) => (
                        <button
                          key={v.id}
                          onClick={() => {
                            setSelectedVersionIdx(idx);
                            setSubject(v.subject);
                            setBodyContent(v.bodyContent);
                            setWhatsAppScript(v.whatsAppScript);
                            setCallScript(v.callScript);
                            setSlideIdx(0);
                          }}
                          className={`ltr-value rounded-lg px-2.5 py-1 text-[11px] font-bold ${
                            selectedVersionIdx === idx
                              ? 'bg-[var(--pharos-amber)] text-[#11100E]'
                              : 'glass-pill'
                          }`}
                        >
                          v{v.version} ({v.language.toUpperCase()})
                        </button>
                      ))}
                    </div>

                    {activeVersion.presentation && (
                      <div className="flex items-center gap-3 rounded-xl border border-[var(--ai-cyan)]/30 bg-[var(--ai-cyan)]/10 px-3 py-1.5 text-[11px]">
                        <span className="flex items-center gap-1 font-bold text-[var(--ai-ink)]">
                          <Eye className="h-3.5 w-3.5" />
                          {activeVersion.presentation.viewCount} مشاهدة
                        </span>
                        <span className="text-[var(--text-secondary)]">
                          أقصى شريحة: <strong>{activeVersion.presentation.maxSlideReached}/{activeSlides.length || 7}</strong>
                        </span>
                      </div>
                    )}
                  </div>

                  {/* Editor Channel Tabs */}
                  <div className="flex flex-wrap gap-1.5 border-b border-[var(--glass-border)] pb-3 text-xs">
                    {[
                      { key: 'email' as const, label: `الإيميل (${currentWordCount}/150 كلمة)`, icon: Mail },
                      { key: 'slides' as const, label: `العرض التقديمي (${activeSlides.length} شرائح)`, icon: Presentation },
                      { key: 'whatsapp' as const, label: 'واتساب مُساعَد', icon: MessageCircle },
                      { key: 'social' as const, label: 'LinkedIn / IG مُساعَد', icon: Linkedin },
                      { key: 'call' as const, label: 'سكريبت المكالمة', icon: Phone },
                    ].map((t) => {
                      const Icon = t.icon;
                      return (
                        <button
                          key={t.key}
                          onClick={() => setEditorTab(t.key)}
                          className={`flex items-center gap-1.5 rounded-xl px-3.5 py-2 font-bold transition ${
                            editorTab === t.key
                              ? 'bg-[var(--pharos-amber)] text-[#11100E]'
                              : 'glass-pill text-[var(--text-secondary)]'
                          }`}
                        >
                          <Icon className="h-3.5 w-3.5" />
                          <span>{t.label}</span>
                        </button>
                      );
                    })}
                  </div>

                  {/* Tab 1: Email Editor */}
                  {editorTab === 'email' && (
                    <div className="space-y-3 text-xs">
                      <div>
                        <label className="mb-1 block font-bold text-[var(--text-secondary)]">عنوان الإيميل (Subject)</label>
                        <input
                          value={subject}
                          onChange={(e) => setSubject(e.target.value)}
                          disabled={!isLatestVersion}
                          className="pharos-input w-full rounded-xl px-3.5 py-2.5 font-bold"
                        />
                      </div>
                      <div>
                        <div className="mb-1 flex items-center justify-between">
                          <label className="font-bold text-[var(--text-secondary)]">نص الإيميل المخصص</label>
                          <span
                            className={`ltr-value rounded-md px-2 py-0.5 text-[10px] font-extrabold ${
                              currentWordCount > 150 ? 'bg-red-500/20 text-red-400' : 'bg-emerald-500/15 text-emerald-400'
                            }`}
                          >
                            {currentWordCount} / 150 words
                          </span>
                        </div>
                        <textarea
                          rows={9}
                          value={bodyContent}
                          onChange={(e) => setBodyContent(e.target.value)}
                          disabled={!isLatestVersion}
                          className="pharos-input w-full rounded-2xl p-3.5 leading-relaxed"
                        />
                      </div>
                    </div>
                  )}

                  {/* Tab 2: Interactive Multi-Template 8-Slide Preview Carousel */}
                  {editorTab === 'slides' && activeSlides.length > 0 && activeVersion.presentation && (
                    <div className="space-y-3.5">
                      {/* 3-Template Visual Switcher */}
                      <div className="flex flex-wrap items-center justify-between gap-2 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-2.5 text-xs">
                        <span className="flex items-center gap-1.5 font-extrabold">
                          <Palette className="h-3.5 w-3.5 text-[var(--amber-ink)]" />
                          <span>قالب الـ PDF والعرض التفاعلي (3 قوالب احترافية):</span>
                        </span>
                        <div className="flex flex-wrap gap-1.5">
                          {DECK_TEMPLATE_OPTIONS.map((tpl) => {
                            const selected = (activeVersion.presentation?.templateKey || 'bento-modern') === tpl.key;
                            return (
                              <button
                                key={tpl.key}
                                disabled={busy || !isLatestVersion}
                                onClick={() => handleSwitchTemplate(tpl.key)}
                                title={tpl.descAr}
                                className={`rounded-xl px-3 py-1.5 text-[11px] font-extrabold transition ${
                                  selected
                                    ? 'bg-[var(--pharos-amber)] text-[#11100E] shadow'
                                    : 'glass-pill text-[var(--text-secondary)] hover:text-[var(--text-primary)]'
                                }`}
                              >
                                {tpl.labelAr}
                              </button>
                            );
                          })}
                        </div>
                      </div>

                      <SlideDeckRenderer
                        slide={activeSlides[Math.min(slideIdx, activeSlides.length - 1)]}
                        totalSlides={activeSlides.length}
                        templateKey={activeVersion.presentation.templateKey}
                        workspaceSlug={detail.workspaceSlug}
                        workspaceNameAr={detail.workspaceNameAr}
                        workspaceNameEn={detail.workspaceSlug === 'denttag' ? 'DentTag' : detail.workspaceSlug === 'supermalaab' ? 'SuperMalaab' : 'PHAROSLINE'}
                        accentHex={detail.workspaceAccentHex}
                        targetBusinessName={detail.leadBusinessName}
                        targetCity={detail.leadCity}
                        officialWebsite={detail.workspaceSlug === 'denttag' ? 'https://denttag.com' : detail.workspaceSlug === 'supermalaab' ? 'https://supermalaab.com' : 'https://pharosline.com'}
                        officialEmail="pharosline.agency@gmail.com"
                        officialPhone="01017300040"
                        language={activeVersion.language}
                        compact
                      />

                      <div className="flex items-center justify-between gap-2 text-xs">
                        <button
                          onClick={() => setSlideIdx((i) => Math.max(0, i - 1))}
                          disabled={slideIdx === 0}
                          className="glass-pill flex items-center gap-1 rounded-xl px-3 py-1.5 font-bold disabled:opacity-40"
                        >
                          <ChevronRight className="h-4 w-4" /> الشريحة السابقة
                        </button>
                        <div className="flex gap-1.5">
                          {activeSlides.map((s, idx) => (
                            <button
                              key={s.slideNumber}
                              onClick={() => setSlideIdx(idx)}
                              className={`h-2.5 rounded-full transition-all ${
                                idx === slideIdx ? 'w-7 bg-[var(--pharos-amber)]' : 'w-2.5 bg-[var(--glass-border-strong)]'
                              }`}
                              title={s.title}
                            />
                          ))}
                        </div>
                        <button
                          onClick={() => setSlideIdx((i) => Math.min(activeSlides.length - 1, i + 1))}
                          disabled={slideIdx >= activeSlides.length - 1}
                          className="glass-pill flex items-center gap-1 rounded-xl px-3 py-1.5 font-bold disabled:opacity-40"
                        >
                          الشريحة التالية <ChevronLeft className="h-4 w-4" />
                        </button>
                      </div>
                    </div>
                  )}

                  {/* Tab 3: Assisted WhatsApp Script */}
                  {editorTab === 'whatsapp' && (
                    <div className="space-y-3 text-xs">
                      <textarea
                        rows={5}
                        value={whatsAppScript}
                        onChange={(e) => setWhatsAppScript(e.target.value)}
                        disabled={!isLatestVersion}
                        className="pharos-input w-full rounded-2xl p-3.5 leading-relaxed"
                      />
                      <div className="flex flex-wrap gap-2">
                        <button
                          onClick={() => {
                            const link = activeVersion.presentation
                              ? `\n${window.location.origin}${activeVersion.presentation.publicSharePath}`
                              : '';
                            navigator.clipboard.writeText(whatsAppScript + link);
                            setNotice('تم نسخ رسالة الواتساب مع رابط العرض التفاعلي!');
                          }}
                          className="glass-pill flex items-center gap-1.5 rounded-xl px-3.5 py-2 font-bold"
                        >
                          <Copy className="h-3.5 w-3.5" /> نسخ الرسالة + الرابط
                        </button>
                        {primaryWhatsApp && (
                          <a
                            href={`https://wa.me/${primaryWhatsApp.replace(/[^\d]/g, '')}?text=${encodeURIComponent(
                              whatsAppScript +
                                (activeVersion.presentation
                                  ? `\n${window.location.origin}${activeVersion.presentation.publicSharePath}`
                                  : '')
                            )}`}
                            target="_blank"
                            rel="noreferrer"
                            className="flex items-center gap-1.5 rounded-xl bg-emerald-500 px-4 py-2 font-extrabold text-[#11100E]"
                          >
                            <MessageCircle className="h-4 w-4" /> فتح واتساب جاهز ({primaryWhatsApp})
                          </a>
                        )}
                      </div>
                    </div>
                  )}

                  {/* Tab 3.5: Phase 2.7 LinkedIn & Instagram DM Assisted Playbooks */}
                  {editorTab === 'social' && (
                    <div className="space-y-3 text-xs">
                      {(() => {
                        const deckLink = activeVersion.presentation
                          ? `${window.location.origin}${activeVersion.presentation.publicSharePath}`
                          : '';
                        const linkedInLink = detail.leadLinks.find((k) => k.platform.toLowerCase().includes('linkedin'))?.url;
                        const instagramLink = detail.leadLinks.find((k) => k.platform.toLowerCase().includes('instagram'))?.url;
                        const linkedInDm = `أهلاً فريق ${detail.leadBusinessName}،\nأتابع نشاطكم في ${detail.leadCity} ولاحظنا فرصة عملية لتحسين النتائج عبر ${activeVersion.offerSnapshot?.nameAr ?? detail.workspaceNameAr}.\nجهّزنا لكم عرضاً مختصراً ومخصصاً باسمكم:\n${deckLink || '(رابط العرض التفاعلي)'}\nهل نرتب مكالمة سريعة 10 دقائق هذا الأسبوع؟`;
                        const instagramDm = `أهلاً بكم في ${detail.leadBusinessName} 👋\nجهّزنا لكم فكرة وعرضاً مختصراً من ${detail.workspaceNameAr} يناسب شغلكم مباشرة:\n${deckLink || '(رابط العرض التفاعلي)'}\nيسعدنا نسمع رأيكم هنا أو على الواتساب!`;

                        return (
                          <div className="grid grid-cols-1 gap-3 lg:grid-cols-2">
                            <div className="space-y-2.5 rounded-2xl border border-[#0A66C2]/35 bg-[#0A66C2]/8 p-3.5">
                              <div className="flex items-center justify-between">
                                <span className="flex items-center gap-1.5 font-extrabold text-[#60A5FA]">
                                  <Linkedin className="h-4 w-4" />
                                  <span>LinkedIn DM المُساعَد (آمن 100%)</span>
                                </span>
                                {linkedInLink && (
                                  <a
                                    href={linkedInLink}
                                    target="_blank"
                                    rel="noreferrer"
                                    className="flex items-center gap-1 text-[10px] font-bold text-[#60A5FA] underline"
                                  >
                                    <ExternalLink className="h-3 w-3" /> فتح الصفحة
                                  </a>
                                )}
                              </div>
                              <div className="whitespace-pre-wrap rounded-xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3 text-[11px] leading-relaxed">
                                {linkedInDm}
                              </div>
                              <div className="flex flex-wrap gap-2">
                                <button
                                  onClick={() => {
                                    navigator.clipboard.writeText(linkedInDm);
                                    setNotice('تم نسخ رسالة LinkedIn DM المخصصة!');
                                  }}
                                  className="glass-pill flex items-center gap-1 rounded-xl px-3 py-1.5 text-[11px] font-bold"
                                >
                                  <Copy className="h-3.5 w-3.5" /> نسخ رسالة LinkedIn
                                </button>
                                <button
                                  disabled={busy}
                                  onClick={() => handleLogAssisted('LinkedInAssisted', 'SentLinkedIn')}
                                  className="rounded-xl bg-[#0A66C2] px-3 py-1.5 text-[11px] font-extrabold text-white disabled:opacity-50"
                                >
                                  سجّل «تم الإرسال LinkedIn»
                                </button>
                              </div>
                            </div>

                            <div className="space-y-2.5 rounded-2xl border border-[#E1306C]/35 bg-[#E1306C]/8 p-3.5">
                              <div className="flex items-center justify-between">
                                <span className="flex items-center gap-1.5 font-extrabold text-[#F472B6]">
                                  <Instagram className="h-4 w-4" />
                                  <span>Instagram DM المُساعَد (بلا حظر)</span>
                                </span>
                                {instagramLink && (
                                  <a
                                    href={instagramLink}
                                    target="_blank"
                                    rel="noreferrer"
                                    className="flex items-center gap-1 text-[10px] font-bold text-[#F472B6] underline"
                                  >
                                    <ExternalLink className="h-3 w-3" /> فتح الحساب
                                  </a>
                                )}
                              </div>
                              <div className="whitespace-pre-wrap rounded-xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3 text-[11px] leading-relaxed">
                                {instagramDm}
                              </div>
                              <div className="flex flex-wrap gap-2">
                                <button
                                  onClick={() => {
                                    navigator.clipboard.writeText(instagramDm);
                                    setNotice('تم نسخ رسالة Instagram DM المخصصة!');
                                  }}
                                  className="glass-pill flex items-center gap-1 rounded-xl px-3 py-1.5 text-[11px] font-bold"
                                >
                                  <Copy className="h-3.5 w-3.5" /> نسخ رسالة Instagram
                                </button>
                                <button
                                  disabled={busy}
                                  onClick={() => handleLogAssisted('InstagramAssisted', 'SentInstagram')}
                                  className="rounded-xl bg-[#E1306C] px-3 py-1.5 text-[11px] font-extrabold text-white disabled:opacity-50"
                                >
                                  سجّل «تم الإرسال Instagram»
                                </button>
                              </div>
                            </div>
                          </div>
                        );
                      })()}
                    </div>
                  )}

                  {/* Tab 4: Call Script */}
                  {editorTab === 'call' && (
                    <div className="space-y-2 text-xs">
                      <textarea
                        rows={6}
                        value={callScript}
                        onChange={(e) => setCallScript(e.target.value)}
                        disabled={!isLatestVersion}
                        className="pharos-input w-full rounded-2xl p-3.5 leading-relaxed"
                      />
                    </div>
                  )}

                  {/* Save Edits Bar (triggers automatic Approval Invalidation!) */}
                  {isLatestVersion && isDirty && (
                    <div className="flex flex-wrap items-center justify-between gap-2 rounded-2xl border border-amber-500/40 bg-amber-500/12 px-4 py-2.5 text-xs">
                      <span className="font-bold text-amber-400">
                        لديك تعديلات غير محفوظة — حفظ التعديل يُحدّث `ContentHash` ويُلغي أي موافقة سابقة تلقائياً.
                      </span>
                      <button
                        onClick={handleSaveEdit}
                        disabled={busy}
                        className="flex items-center gap-1.5 rounded-xl bg-[var(--pharos-amber)] px-4 py-1.5 font-extrabold text-[#11100E]"
                      >
                        <Save className="h-3.5 w-3.5" /> حفظ التعديلات
                      </button>
                    </div>
                  )}

                  {/* Regenerate With Owner Feedback Note */}
                  <div className="rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3.5 text-xs">
                    <div className="mb-2 flex items-center gap-1.5 font-extrabold">
                      <RefreshCw className="h-3.5 w-3.5 text-[var(--ai-ink)]" />
                      <span>إعادة توليد نسخة جديدة بملاحظة المالك (R)</span>
                    </div>
                    <div className="grid grid-cols-1 gap-2 sm:grid-cols-12">
                      <input
                        ref={feedbackInputRef}
                        value={feedbackNote}
                        onChange={(e) => setFeedbackNote(e.target.value)}
                        placeholder="مثال: اجعل النبرة أكثر اختصاراً وركّز على سرعة التنفيذ قبل رمضان..."
                        className="pharos-input rounded-xl px-3 py-2 sm:col-span-6"
                      />
                      <select
                        value={regenOfferId}
                        onChange={(e) => setRegenOfferId(e.target.value)}
                        className="pharos-input rounded-xl px-2.5 py-2 sm:col-span-3"
                      >
                        <option value="">الباقة الحالية</option>
                        {wsServices.map((s) => (
                          <option key={s.id} value={s.id}>
                            {s.nameAr} ({s.priceAmount.toLocaleString()})
                          </option>
                        ))}
                      </select>
                      <select
                        value={regenLang}
                        onChange={(e) => setRegenLang(e.target.value as 'ar' | 'en')}
                        className="pharos-input rounded-xl px-2.5 py-2 sm:col-span-1"
                      >
                        <option value="ar">AR</option>
                        <option value="en">EN</option>
                      </select>
                      <button
                        onClick={handleRegenerate}
                        disabled={busy}
                        className="rounded-xl bg-[var(--ai-cyan)] px-3 py-2 font-extrabold text-[#0B0A09] sm:col-span-2 disabled:opacity-60"
                      >
                        إعادة توليد
                      </button>
                    </div>
                  </div>
                </GlassCard>

                {/* Phase 2.5: SendingGate Email Dispatch + Warm-up Meter + Assisted Playbooks */}
                <GlassCard strong className="space-y-4 p-5 text-xs">
                  <div className="flex flex-wrap items-center justify-between gap-2 border-b border-[var(--glass-border)] pb-3">
                    <div>
                      <div className="flex items-center gap-1.5 font-extrabold text-[var(--ai-ink)]">
                        <Send className="h-4 w-4" />
                        <span>بوابة الإرسال الآمن (SendingGate) والتواصل المساعد (المرحلة 2.5)</span>
                      </div>
                      <p className="mt-0.5 text-[11px] text-[var(--text-secondary)]">
                        يفحص النظام 6 قواعد قانونية وأمنية (إيقاف الطوارئ، قائمة المنع، أساس PDPL، التدفئة اليومية، رابط RFC 8058، وتطابق ContentHash) قبل خروج أي إيميل.
                      </p>
                    </div>
                    {outreachSummary?.todayQuota && (
                      <div className="rounded-xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] px-3 py-1.5 text-[11px]">
                        <span className="text-[var(--text-muted)]">تدفئة اليوم (مرحلة {outreachSummary.todayQuota.warmUpStage}): </span>
                        <strong className="ltr-value text-[var(--amber-ink)]">
                          {outreachSummary.todayQuota.sentCount} / {outreachSummary.todayQuota.dailyLimit}
                        </strong>
                        <span className="ms-2 text-[10px] text-[var(--text-muted)]">
                          {outreachSummary.todayQuota.accountOwnerConfirmed ? '✓ حساب مؤكد' : '⚠ غير مؤكد'}
                        </span>
                      </div>
                    )}
                  </div>

                  {sendGateBlock && (
                    <div className="flex items-start gap-2.5 rounded-2xl border border-red-500/40 bg-red-500/12 p-3.5 text-red-300">
                      <ShieldAlert className="mt-0.5 h-4 w-4 shrink-0 text-red-400" />
                      <div>
                        <div className="font-extrabold">أوقفت بوابة SendingGate الإرسال ({sendGateBlock.code})</div>
                        <div className="mt-0.5 text-[11px]">{sendGateBlock.reason}</div>
                      </div>
                    </div>
                  )}

                  <div className="grid grid-cols-1 gap-3 lg:grid-cols-2">
                    {/* Automated Safe Email Dispatch */}
                    <div className="space-y-2.5 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3.5">
                      <div className="font-extrabold">1) إرسال الإيميل المعتمد + متابعتين تلقائيتين (حد أقصى 2)</div>
                      <div className="text-[11px] text-[var(--text-secondary)]">
                        الإيميل المستهدف:{' '}
                        <strong className="ltr-value text-[var(--text-primary)]">
                          {detail.leadContacts.find((c) => c.channel.toLowerCase() === 'email')?.value ?? 'لا يوجد إيميل مسجل'}
                        </strong>
                      </div>
                      <button
                        onClick={handleSendEmail}
                        disabled={busy || detail.status !== 'Approved' || isDirty}
                        className="flex w-full items-center justify-center gap-2 rounded-xl bg-emerald-500 px-4 py-2.5 font-extrabold text-[#11100E] shadow transition hover:brightness-110 disabled:opacity-50"
                      >
                        <Mail className="h-4 w-4" />
                        <span>
                          {detail.status !== 'Approved' || isDirty
                            ? 'اعتمد العرض أولاً لتفعيل الإرسال'
                            : 'إرسال الإيميل الآن عبر SendingGate'}
                        </span>
                      </button>
                    </div>

                    {/* Egyptian Assisted WhatsApp / Phone Outcome Logger */}
                    <div className="space-y-2.5 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3.5">
                      <div className="font-extrabold">2) تسجيل نتيجة التواصل المساعد (واتساب / مكالمة مصرية)</div>
                      <input
                        value={assistedNotes}
                        onChange={(e) => setAssistedNotes(e.target.value)}
                        placeholder="ملاحظة سريعة بعد التواصل (اختياري)..."
                        className="pharos-input w-full rounded-xl px-3 py-1.5 text-[11px]"
                      />
                      <div className="flex flex-wrap gap-1.5">
                        {[
                          { key: 'SentWhatsApp', label: 'تم الإرسال واتساب', ch: 'WhatsAppAssisted' as const },
                          { key: 'SentLinkedIn', label: 'تم الإرسال LinkedIn', ch: 'LinkedInAssisted' as const },
                          { key: 'SentInstagram', label: 'تم الإرسال Instagram', ch: 'InstagramAssisted' as const },
                          { key: 'Replied', label: 'رد العميل', ch: 'WhatsAppAssisted' as const },
                          { key: 'Interested', label: 'مهتم ★', ch: 'WhatsAppAssisted' as const },
                          { key: 'QuoteRequested', label: 'طلب عرض سعر', ch: 'PhoneAssisted' as const },
                          { key: 'Busy', label: 'مشغول / معاودة', ch: 'PhoneAssisted' as const },
                          { key: 'NotInterested', label: 'غير مهتم', ch: 'PhoneAssisted' as const },
                        ].map((o) => (
                          <button
                            key={o.key}
                            disabled={busy}
                            onClick={() => handleLogAssisted(o.ch, o.key)}
                            className="glass-pill rounded-lg px-2.5 py-1 text-[11px] font-bold hover:border-[var(--pharos-amber)]/50 disabled:opacity-50"
                          >
                            {o.label}
                          </button>
                        ))}
                      </div>
                    </div>
                  </div>

                  {/* Outreach History & Scheduled Follow-ups */}
                  {outreachSummary && outreachSummary.messages.length > 0 && (
                    <div className="space-y-1.5 pt-1">
                      <div className="text-[11px] font-bold text-[var(--text-muted)]">
                        سجل الإرسال والمتابعات لهذا العرض ({outreachSummary.messages.length})
                      </div>
                      <div className="space-y-1.5">
                        {outreachSummary.messages.slice(0, 6).map((m) => (
                          <div
                            key={m.id}
                            className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] px-3 py-2 text-[11px]"
                          >
                            <div className="flex items-center gap-2">
                              <span className="ltr-value rounded bg-[var(--glass-surface-subtle)] px-1.5 py-0.5 text-[10px] font-bold">
                                Step {m.sequenceStep} · {m.channel}
                              </span>
                              <span className="font-bold">
                                {m.assistedOutcome ? `${m.status} (${m.assistedOutcome})` : m.status}
                              </span>
                              {m.blockReason && <span className="text-red-400">— {m.blockReason}</span>}
                            </div>
                            <span className="ltr-value text-[10px] text-[var(--text-muted)]">
                              {m.sentAt
                                ? `أُرسل ${new Date(m.sentAt).toLocaleString('en-GB', { hour: '2-digit', minute: '2-digit', day: '2-digit', month: 'short' })}`
                                : `مجدول ${new Date(m.scheduledAt).toLocaleDateString('en-GB')}`}
                            </span>
                          </div>
                        ))}
                      </div>
                    </div>
                  )}
                </GlassCard>

                {/* Grounded Evidence & Zero-Hallucination Audit Box */}
                <GlassCard className="p-4 text-xs">
                  <div className="mb-2.5 flex items-center justify-between">
                    <h4 className="flex items-center gap-1.5 font-extrabold">
                      <ShieldCheck className="h-4 w-4 text-emerald-400" />
                      الأدلة والحقائق المربوطة بهذا العرض (صفر اختلاق — {activeVersion.citedFactIds.length} FactIds)
                    </h4>
                    <span className="flex items-center gap-1 text-[10px] text-emerald-400">
                      <CheckCircle2 className="h-3.5 w-3.5" />
                      السعر مطابق للكتالوج
                    </span>
                  </div>
                  <div className="space-y-1.5">
                    {detail.leadFacts.slice(0, 6).map((f) => {
                      const cited = activeVersion.citedFactIds.includes(f.id);
                      return (
                        <div
                          key={f.id}
                          className={`flex items-start justify-between gap-2 rounded-xl border px-3 py-2 text-[11px] ${
                            cited
                              ? 'border-emerald-500/35 bg-emerald-500/8'
                              : 'border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] opacity-75'
                          }`}
                        >
                          <div>
                            <span className="font-bold text-[var(--text-primary)]">{f.value}</span>
                            <div className="mt-0.5 text-[10px] text-[var(--text-muted)]">
                              <FileText className="me-1 inline h-3 w-3" />
                              {f.sourceName} · <span className="ltr-value">{f.id.slice(0, 8)}</span>
                            </div>
                          </div>
                          {cited && (
                            <span className="shrink-0 rounded-md bg-emerald-500/20 px-2 py-0.5 text-[10px] font-bold text-emerald-400">
                              مُستشهَد به
                            </span>
                          )}
                        </div>
                      );
                    })}
                  </div>
                </GlassCard>
              </>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
