import { useCallback, useEffect, useMemo, useRef, useState, type FormEvent } from 'react';
import { motion } from 'motion/react';
import {
  Archive,
  Calendar,
  Check,
  CheckCircle2,
  ChevronLeft,
  ChevronRight,
  Clock,
  Copy,
  Cpu,
  FileImage,
  FileVideo,
  Film,
  GripVertical,
  KeyRound,
  Layers,
  LayoutList,
  Loader2,
  Play,
  Plus,
  RefreshCw,
  Save,
  Send,
  ShieldAlert,
  ShieldCheck,
  Sparkles,
  Trash2,
  Upload,
  Wand2,
  X,
} from 'lucide-react';
import { GlassCard, StatusBadge } from '../../components/ui/GlassPrimitives';
import {
  api,
  ApiError,
  type BridgeStatus,
  type BridgeTokenRotated,
  type CarouselSlideItem,
  type ConnectedAccount,
  type ContentItemDetail,
  type ContentItemSummary,
  type ContentStageUpdatedEvent,
} from '../../lib/api';

interface ContentStudioPageProps {
  slug: string;
  workspaceNameAr: string;
  accent: string;
  accentText: string;
  connectedAccounts: ConnectedAccount[];
  lastStageEvent: ContentStageUpdatedEvent | null;
  onDataChanged: () => void;
}

const KIND_META: Record<string, { labelAr: string; icon: typeof Film; badgeCls: string }> = {
  Post: { labelAr: 'Post · منشور', icon: FileImage, badgeCls: 'bg-amber-500/20 text-amber-300 border-amber-500/40' },
  Carousel: { labelAr: 'Carousel · شرائح', icon: Layers, badgeCls: 'bg-cyan-500/20 text-cyan-300 border-cyan-500/40' },
  Reel: { labelAr: 'Reel · فيديو ريلز', icon: Film, badgeCls: 'bg-pink-500/20 text-pink-300 border-pink-500/40' },
};

function parseSlidesSafe(raw: string): CarouselSlideItem[] {
  try {
    const parsed = JSON.parse(raw);
    if (Array.isArray(parsed)) {
      return parsed.map((s, idx) => ({
        slideNumber: Number(s.slideNumber ?? idx + 1),
        headline: String(s.headline ?? ''),
        body: String(s.body ?? ''),
        visualHint: String(s.visualHint ?? ''),
      }));
    }
  } catch {
    // ignore
  }
  return [];
}

function toLocalDateKey(iso: string | Date): string {
  const d = typeof iso === 'string' ? new Date(iso) : iso;
  const y = d.getFullYear();
  const m = String(d.getMonth() + 1).padStart(2, '0');
  const day = String(d.getDate()).padStart(2, '0');
  return `${y}-${m}-${day}`;
}

export function ContentStudioPage({
  slug,
  workspaceNameAr,
  accent,
  accentText,
  connectedAccounts,
  lastStageEvent,
  onDataChanged,
}: ContentStudioPageProps) {
  const [viewMode, setViewMode] = useState<'studio' | 'calendar'>('studio');
  const [kindFilter, setKindFilter] = useState('All');
  const [items, setItems] = useState<ContentItemSummary[]>([]);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [detail, setDetail] = useState<ContentItemDetail | null>(null);
  const [bridgeStatus, setBridgeStatus] = useState<BridgeStatus | null>(null);

  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  // Create Modal
  const [showCreate, setShowCreate] = useState(false);
  const [newKind, setNewKind] = useState<'Post' | 'Carousel' | 'Reel'>('Reel');
  const [newTitle, setNewTitle] = useState('');
  const [newTopic, setNewTopic] = useState('');
  const [newPlatform, setNewPlatform] = useState('Instagram');
  const [newLang, setNewLang] = useState<'ar' | 'en'>('ar');
  const [newPlannedDate, setNewPlannedDate] = useState(() => {
    const tmrw = new Date(Date.now() + 86400_000);
    return toLocalDateKey(tmrw);
  });

  // Bridge Token Setup Modal
  const [showBridgeModal, setShowBridgeModal] = useState(false);
  const [rotatedToken, setRotatedToken] = useState<BridgeTokenRotated | null>(null);

  // Editable Version State
  const [hookText, setHookText] = useState('');
  const [slides, setSlides] = useState<CarouselSlideItem[]>([]);
  const [captionText, setCaptionText] = useState('');
  const [hashtagsCsv, setHashtagsCsv] = useState('');
  const [flowVideoPrompt, setFlowVideoPrompt] = useState('');
  const [feedbackNote, setFeedbackNote] = useState('');

  // Schedule & Publish Controls
  const [publishAccountId, setPublishAccountId] = useState('');
  const [scheduleDateTime, setScheduleDateTime] = useState(() => {
    const dt = new Date(Date.now() + 3600_000 * 3);
    return dt.toISOString().slice(0, 16);
  });

  // Drag & Drop Calendar state
  const [calendarOffsetDays, setCalendarOffsetDays] = useState(0);
  const [dragItemId, setDragItemId] = useState<string | null>(null);
  const [dragOverDateKey, setDragOverDateKey] = useState<string | null>(null);
  const fileInputRef = useRef<HTMLInputElement>(null);

  const publishableAccounts = useMemo(
    () => connectedAccounts.filter((a) => ['Facebook', 'Instagram', 'LinkedIn'].includes(a.platform)),
    [connectedAccounts]
  );

  useEffect(() => {
    if (publishableAccounts.length > 0 && !publishableAccounts.some((a) => a.id === publishAccountId)) {
      const preferred = publishableAccounts.find((a) => a.ownerConfirmedAt && a.status === 'Connected') ?? publishableAccounts[0];
      setPublishAccountId(preferred.id);
    }
  }, [publishableAccounts, publishAccountId]);

  const loadList = useCallback(async () => {
    setLoading(true);
    try {
      const [list, bStatus] = await Promise.all([
        api.listContentItems(slug, kindFilter),
        api.getBridgeStatus().catch(() => null),
      ]);
      setItems(list);
      if (bStatus) setBridgeStatus(bStatus);
      if (list.length > 0 && (!selectedId || !list.some((x) => x.id === selectedId))) {
        setSelectedId(list[0].id);
      } else if (list.length === 0) {
        setSelectedId(null);
        setDetail(null);
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر تحميل استوديو المحتوى.');
    } finally {
      setLoading(false);
    }
  }, [slug, kindFilter, selectedId]);

  const loadDetail = useCallback(
    async (itemId: string) => {
      try {
        const d = await api.getContentDetail(slug, itemId);
        setDetail(d);
        const latest = d.versions[0];
        if (latest) {
          setHookText(latest.hookText);
          setSlides(parseSlidesSafe(latest.scriptOrSlidesJson));
          setCaptionText(latest.captionText);
          setHashtagsCsv(latest.hashtagsCsv);
          setFlowVideoPrompt(latest.flowVideoPrompt ?? '');
        } else {
          setHookText('');
          setSlides([]);
          setCaptionText('');
          setHashtagsCsv('');
          setFlowVideoPrompt('');
        }
      } catch (err) {
        setError(err instanceof ApiError ? err.message : 'تعذر فتح تفاصيل المحتوى.');
      }
    },
    [slug]
  );

  useEffect(() => {
    setSelectedId(null);
    setDetail(null);
  }, [slug]);

  useEffect(() => {
    loadList();
  }, [loadList]);

  useEffect(() => {
    if (selectedId) loadDetail(selectedId);
  }, [selectedId, loadDetail]);

  // Live SignalR `content.stage.updated` real-time animation sync!
  useEffect(() => {
    if (!lastStageEvent || lastStageEvent.workspaceSlug !== slug) return;
    loadList();
    if (selectedId === lastStageEvent.contentItemId) {
      loadDetail(lastStageEvent.contentItemId);
    }
  }, [lastStageEvent, slug, selectedId, loadList, loadDetail]);

  const latestVersion = detail?.versions[0] ?? null;
  const serializedSlides = useMemo(() => JSON.stringify(slides), [slides]);
  const isDirty = Boolean(
    latestVersion &&
      (hookText.trim() !== latestVersion.hookText.trim() ||
        serializedSlides !== latestVersion.scriptOrSlidesJson.trim() ||
        captionText.trim() !== latestVersion.captionText.trim() ||
        hashtagsCsv.trim() !== latestVersion.hashtagsCsv.trim() ||
        (flowVideoPrompt.trim() || '') !== (latestVersion.flowVideoPrompt?.trim() || ''))
  );

  async function handleCreateContent(e: FormEvent) {
    e.preventDefault();
    if (!newTitle.trim()) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const plannedIso = new Date(`${newPlannedDate}T12:00:00`).toISOString();
      const created = await api.createContentItem(slug, {
        kind: newKind,
        title: newTitle.trim(),
        topic: newTopic.trim() || newTitle.trim(),
        targetPlatform: newPlatform,
        language: newLang,
        plannedAt: plannedIso,
        autoGenerateDraft: true,
      });
      setShowCreate(false);
      setNewTitle('');
      setNewTopic('');
      setSelectedId(created.summary.id);
      setDetail(created);
      setNotice(`تم إنشاء «${created.summary.title}» وتشغيل مراحل التوليد الذكي ($0) بنجاح!`);
      await loadList();
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر إنشاء المحتوى.');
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
      const updated = await api.generateContentDraft(slug, detail.summary.id, newLang, feedbackNote.trim() || null);
      setDetail(updated);
      setFeedbackNote('');
      setNotice('تم تشغيل خط الإنتاج الذكي وتوليد نسخة جديدة محدثة عبر SignalR!');
      await loadList();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر إعادة التوليد.');
    } finally {
      setBusy(false);
    }
  }

  async function handleSaveVersion() {
    if (!detail) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const updated = await api.updateContentVersion(slug, detail.summary.id, {
        hookText,
        scriptOrSlidesJson: serializedSlides,
        captionText,
        hashtagsCsv,
        flowVideoPrompt: flowVideoPrompt.trim() || null,
      });
      setDetail(updated);
      setNotice('تم حفظ التعديلات وتحديث ContentHash (أي موافقة سابقة تُلغى تلقائياً لحمايتك).');
      await loadList();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر حفظ التعديلات.');
    } finally {
      setBusy(false);
    }
  }

  async function handleFileUpload(file: File | null) {
    if (!detail || !file) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const updated = await api.uploadContentAsset(slug, detail.summary.id, file);
      setDetail(updated);
      setNotice(`تم رفع الملف (${file.name}) بنجاح وإكمال مرحلة التصميم/الفيديو!`);
      await loadList();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر رفع ملف الوسائط.');
    } finally {
      setBusy(false);
      if (fileInputRef.current) fileInputRef.current.value = '';
    }
  }

  async function handleApprove() {
    if (!detail) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const updated = await api.approveContentItem(slug, detail.summary.id);
      setDetail(updated);
      setNotice('تمت موافقة المالك وقفل ContentHash — المحتوى جاهز الآن للجدولة والنشر عبر Composio.');
      await loadList();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر اعتماد المحتوى.');
    } finally {
      setBusy(false);
    }
  }

  async function handlePublishOrSchedule(publishNow: boolean) {
    if (!detail || !publishAccountId) {
      setError('اختر حساب سوشيال مؤكّد (Facebook / Instagram / LinkedIn) أولاً من تبويب «السوشيال والحسابات».');
      return;
    }
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const scheduledIso = publishNow ? null : new Date(scheduleDateTime).toISOString();
      const idemKey = `pub:${slug}:${detail.summary.id}:${latestVersion?.contentHash.slice(0, 10) ?? 'v1'}:${publishAccountId}`;
      const res = await api.publishOrScheduleContent(
        slug,
        detail.summary.id,
        { accountId: publishAccountId, scheduledAt: scheduledIso, publishNow },
        idemKey
      );

      if (res.published) {
        setNotice(
          res.deduplicated
            ? 'تمت حماية النشر بـ Idempotency — هذا المحتوى منشور بالفعل مسبقاً (صفر تكرار!).'
            : `تم نشر ${detail.summary.kind} بنجاح عبر Composio على ${res.job?.platform ?? 'الحساب المؤكد'}!`
        );
      } else if (res.scheduled) {
        setNotice(
          res.deduplicated
            ? 'المحتوى مجدول مسبقاً في التقويم بنفس المفتاح.'
            : `تمت الجدولة بنجاح في التقويم — سيتولى Hangfire النشر عبر Composio في الموعد المحدد.`
        );
      } else {
        setError(`${res.blockCode ? `[${res.blockCode}] ` : ''}${res.blockReasonAr ?? 'تعذر النشر.'}`);
      }

      if (res.item) setDetail(res.item);
      await loadList();
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر جدولة/نشر المحتوى.');
    } finally {
      setBusy(false);
    }
  }

  async function handleCreateFlowVideoBridgeJob() {
    if (!detail) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      await api.createBridgeJob(slug, detail.summary.id, {
        skillName: 'flow-video',
        customPrompt: flowVideoPrompt.trim() || null,
      });
      setNotice('تم تجهيز مهمة `flow-video` على Pharos.Bridge بحالة «بانتظار موافقتك» — اضغط موافقة لتشغيلها على جهازك.');
      await loadDetail(detail.summary.id);
      await loadList();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر إنشاء مهمة flow-video.');
    } finally {
      setBusy(false);
    }
  }

  async function handleApproveBridgeJob(jobId: string) {
    if (!detail) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      await api.approveBridgeJob(slug, jobId);
      setNotice('تمت موافقتك على خطوة `flow-video` — سيلتقطها Pharos.Bridge تلقائياً من جهازك المحلي.');
      await loadDetail(detail.summary.id);
      await loadList();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر اعتماد مهمة Bridge.');
    } finally {
      setBusy(false);
    }
  }

  async function handleCancelBridgeJob(jobId: string) {
    if (!detail) return;
    setBusy(true);
    setError(null);
    try {
      await api.cancelBridgeJob(slug, jobId);
      setNotice('تم إلغاء مهمة Bridge — يمكنك رفع الفيديو يدوياً فوراً من نفس الشاشة.');
      await loadDetail(detail.summary.id);
      await loadList();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر إلغاء المهمة.');
    } finally {
      setBusy(false);
    }
  }

  async function handleDropOnDate(dateKey: string) {
    setDragOverDateKey(null);
    if (!dragItemId) return;
    const item = items.find((i) => i.id === dragItemId);
    setDragItemId(null);
    if (!item || item.status === 'Published') return;
    try {
      const targetIso = new Date(`${dateKey}T12:00:00`).toISOString();
      await api.rescheduleContentItem(slug, item.id, targetIso);
      setNotice(`تم نقل «${item.title}» في التقويم إلى يوم ${dateKey} بنجاح!`);
      await loadList();
      if (selectedId === item.id) await loadDetail(item.id);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر تغيير الموعد في التقويم.');
    }
  }

  const calendarDays = useMemo(() => {
    const start = new Date();
    start.setHours(0, 0, 0, 0);
    start.setDate(start.getDate() + calendarOffsetDays);
    return Array.from({ length: 14 }, (_, i) => {
      const d = new Date(start);
      d.setDate(start.getDate() + i);
      return {
        dateKey: toLocalDateKey(d),
        dayName: d.toLocaleDateString('ar-EG', { weekday: 'short' }),
        dayNum: d.getDate(),
        monthName: d.toLocaleDateString('ar-EG', { month: 'short' }),
      };
    });
  }, [calendarOffsetDays]);

  return (
    <div className="space-y-4">
      {/* Header Glass Control Strip */}
      <GlassCard strong className="p-5">
        <div className="flex flex-col justify-between gap-4 lg:flex-row lg:items-center">
          <div>
            <div className="flex items-center gap-2 text-xs font-extrabold text-[var(--ai-ink)]">
              <Film className="h-4 w-4" />
              <span>استوديو المحتوى المعزول — {workspaceNameAr} (المرحلة 2.8 · \$0)</span>
            </div>
            <h3 className="mt-1 text-lg font-extrabold">Posts · Carousels · Reels + أنيميشن المراحل الـ 7 + `flow-video`</h3>
            <p className="mt-0.5 text-xs text-[var(--text-secondary)]">
              إنتاج محتوى مخصص لهوية هذا المشروع فقط، تقويم سحب وإفلات، وجسر `Pharos.Bridge` المحلي الآمن مع مسار رفع يدوي فوري.
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-2 text-xs">
            <button
              onClick={() => setShowBridgeModal(true)}
              className={`flex items-center gap-1.5 rounded-xl border px-3 py-2 font-bold transition ${
                bridgeStatus?.workerOnline
                  ? 'border-emerald-500/45 bg-emerald-500/15 text-emerald-300'
                  : 'glass-pill border-[var(--glass-border)] text-[var(--text-secondary)]'
              }`}
            >
              <Cpu className="h-3.5 w-3.5" />
              <span>Pharos.Bridge: {bridgeStatus?.workerOnline ? 'متصل ✓' : 'غير متصل (مسار يدوي جاهز)'}</span>
            </button>

            <div className="nav-pill-track flex items-center rounded-xl p-1">
              <button
                onClick={() => setViewMode('studio')}
                className={`flex items-center gap-1 rounded-lg px-3 py-1.5 font-bold ${
                  viewMode === 'studio' ? 'shadow' : 'text-[var(--text-secondary)]'
                }`}
                style={viewMode === 'studio' ? { backgroundColor: accent, color: accentText } : undefined}
              >
                <LayoutList className="h-3.5 w-3.5" />
                <span>الاستوديو</span>
              </button>
              <button
                onClick={() => setViewMode('calendar')}
                className={`flex items-center gap-1 rounded-lg px-3 py-1.5 font-bold ${
                  viewMode === 'calendar' ? 'shadow' : 'text-[var(--text-secondary)]'
                }`}
                style={viewMode === 'calendar' ? { backgroundColor: accent, color: accentText } : undefined}
              >
                <Calendar className="h-3.5 w-3.5" />
                <span>تقويم Drag &amp; Drop</span>
              </button>
            </div>

            <button
              onClick={() => setShowCreate(true)}
              className="flex items-center gap-1.5 rounded-xl px-4 py-2 font-extrabold shadow transition hover:brightness-110"
              style={{ backgroundColor: accent, color: accentText }}
            >
              <Plus className="h-4 w-4" />
              <span>محتوى جديد</span>
            </button>
          </div>
        </div>

        {/* Kind Filter Pills */}
        <div className="mt-4 flex flex-wrap items-center justify-between gap-2 border-t border-[var(--glass-border)] pt-3 text-xs">
          <div className="flex flex-wrap gap-1.5">
            {(['All', 'Post', 'Carousel', 'Reel'] as const).map((k) => (
              <button
                key={k}
                onClick={() => setKindFilter(k)}
                className={`rounded-xl px-3 py-1.5 font-bold ${
                  kindFilter === k ? 'border border-[var(--ai-cyan)]/55 bg-[var(--ai-cyan)]/15 text-[var(--ai-ink)]' : 'glass-pill'
                }`}
              >
                {k === 'All' ? `الكل (${items.length})` : KIND_META[k].labelAr}
              </button>
            ))}
          </div>
          <button onClick={loadList} className="glass-pill flex items-center gap-1 rounded-xl px-3 py-1.5 font-bold">
            <RefreshCw className="h-3.5 w-3.5" /> تحديث
          </button>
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

      {/* === MODE B: DRAG & DROP CONTENT CALENDAR === */}
      {viewMode === 'calendar' && (
        <GlassCard strong className="space-y-4 p-5">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div>
              <h4 className="text-sm font-extrabold">تقويم السحب والإفلات (14 يوم) — اسحب أي بوست أو ريل ليوم آخر لتغيير موعده</h4>
              <p className="text-[11px] text-[var(--text-muted)]">
                المحتوى المنشور بالفعل مقفل ولا يمكن تحريكه؛ باقي العناصر تتحدث مواعيد جدولتها فوراً في قاعدة البيانات.
              </p>
            </div>
            <div className="flex items-center gap-1.5 text-xs">
              <button
                onClick={() => setCalendarOffsetDays((d) => d - 7)}
                className="glass-pill flex items-center gap-1 rounded-xl px-3 py-1.5 font-bold"
              >
                <ChevronRight className="h-4 w-4" /> الأسبوع السابق
              </button>
              <button onClick={() => setCalendarOffsetDays(0)} className="glass-pill rounded-xl px-3 py-1.5 font-bold">
                اليوم
              </button>
              <button
                onClick={() => setCalendarOffsetDays((d) => d + 7)}
                className="glass-pill flex items-center gap-1 rounded-xl px-3 py-1.5 font-bold"
              >
                الأسبوع التالي <ChevronLeft className="h-4 w-4" />
              </button>
            </div>
          </div>

          <div className="grid grid-cols-1 gap-2.5 sm:grid-cols-2 lg:grid-cols-7">
            {calendarDays.map((day) => {
              const dayItems = items.filter((i) => i.plannedAt && toLocalDateKey(i.plannedAt) === day.dateKey);
              const isOver = dragOverDateKey === day.dateKey;
              return (
                <div
                  key={day.dateKey}
                  onDragOver={(e) => {
                    e.preventDefault();
                    setDragOverDateKey(day.dateKey);
                  }}
                  onDragLeave={() => setDragOverDateKey((cur) => (cur === day.dateKey ? null : cur))}
                  onDrop={(e) => {
                    e.preventDefault();
                    handleDropOnDate(day.dateKey);
                  }}
                  className={`min-h-[155px] rounded-2xl border p-2.5 transition ${
                    isOver
                      ? 'border-[var(--ai-cyan)] bg-[var(--ai-cyan)]/15 shadow-lg'
                      : 'border-[var(--glass-border)] bg-[var(--glass-surface-subtle)]'
                  }`}
                >
                  <div className="mb-2 flex items-center justify-between border-b border-[var(--glass-border)] pb-1.5 text-[11px]">
                    <span className="font-extrabold">{day.dayName}</span>
                    <span className="ltr-value rounded-md bg-[var(--glass-surface-subtle)] px-1.5 py-0.5 text-[10px] font-bold">
                      {day.dayNum} {day.monthName}
                    </span>
                  </div>
                  <div className="space-y-1.5">
                    {dayItems.length === 0 ? (
                      <div className="py-6 text-center text-[10px] text-[var(--text-muted)]">اسحب محتوى هنا</div>
                    ) : (
                      dayItems.map((ci) => {
                        const km = KIND_META[ci.kind] ?? KIND_META.Post;
                        const canDrag = ci.status !== 'Published';
                        return (
                          <div
                            key={ci.id}
                            draggable={canDrag}
                            onDragStart={() => setDragItemId(ci.id)}
                            onClick={() => {
                              setSelectedId(ci.id);
                              setViewMode('studio');
                            }}
                            className={`cursor-pointer rounded-xl border p-2 text-[11px] transition hover:brightness-110 ${
                              canDrag ? 'cursor-grab active:cursor-grabbing' : ''
                            } border-[var(--glass-border)] bg-[var(--glass-surface-subtle)]`}
                          >
                            <div className="flex items-center justify-between gap-1">
                              <span className={`rounded border px-1.5 py-0.5 text-[9px] font-bold ${km.badgeCls}`}>
                                {ci.kind}
                              </span>
                              {canDrag && <GripVertical className="h-3 w-3 text-[var(--text-muted)]" />}
                            </div>
                            <div className="mt-1 line-clamp-2 font-bold leading-snug">{ci.title}</div>
                            <div className="mt-1 flex items-center justify-between text-[9px] text-[var(--text-muted)]">
                              <span>{ci.targetPlatform}</span>
                              <span>{ci.completedStagesCount}/7</span>
                            </div>
                          </div>
                        );
                      })
                    )}
                  </div>
                </div>
              );
            })}
          </div>
        </GlassCard>
      )}

      {/* === MODE A: STUDIO + 7-STAGE LIVE PIPELINE ANIMATION === */}
      {viewMode === 'studio' && (
        <>
          {loading ? (
            <GlassCard className="p-10 text-center text-xs text-[var(--text-muted)]">جاري تحميل استوديو المحتوى...</GlassCard>
          ) : items.length === 0 ? (
            <GlassCard className="p-10 text-center">
              <Film className="mx-auto h-10 w-10 text-[var(--ai-ink)]" />
              <h4 className="mt-3 text-base font-extrabold">استوديو محتوى «{workspaceNameAr}» جاهز للانطلاق</h4>
              <p className="mx-auto mt-1 max-w-md text-xs text-[var(--text-secondary)]">
                اضغط «محتوى جديد» لإنشاء أول Post أو Carousel أو Reel مخصص بالكامل لهوية هذا المشروع مع أنيميشن المراحل الـ 7 الحي.
              </p>
            </GlassCard>
          ) : (
            <div className="grid grid-cols-1 gap-4 xl:grid-cols-12">
              {/* Content Items Queue */}
              <div className="space-y-2 xl:col-span-4">
                {items.map((ci) => {
                  const active = ci.id === selectedId;
                  const km = KIND_META[ci.kind] ?? KIND_META.Post;
                  return (
                    <button
                      key={ci.id}
                      onClick={() => setSelectedId(ci.id)}
                      className={`w-full rounded-2xl border p-4 text-start transition ${
                        active
                          ? 'glass-panel-strong border-[var(--ai-cyan)]/60 shadow-lg'
                          : 'glass-panel border-[var(--glass-border)] hover:border-[var(--pharos-amber)]/35'
                      }`}
                    >
                      <div className="flex items-center justify-between gap-2">
                        <span className={`rounded-lg border px-2 py-0.5 text-[10px] font-extrabold ${km.badgeCls}`}>
                          {km.labelAr}
                        </span>
                        <StatusBadge
                          status={
                            ci.status === 'Published' || ci.isApproved
                              ? 'Connected'
                              : ci.status === 'Scheduled'
                                ? 'Ready'
                                : 'Warning'
                          }
                          label={
                            ci.status === 'Published'
                              ? 'تم النشر ✓'
                              : ci.status === 'Scheduled'
                                ? 'مجدول'
                                : ci.isApproved
                                  ? 'معتمد ✓'
                                  : 'قيد التجهيز'
                          }
                        />
                      </div>
                      <div className="mt-2 text-sm font-extrabold">{ci.title}</div>
                      <div className="mt-0.5 line-clamp-1 text-[11px] text-[var(--text-secondary)]">{ci.topic}</div>
                      <div className="mt-2.5 flex items-center justify-between text-[10px] text-[var(--text-muted)]">
                        <span>{ci.targetPlatform} · v{ci.latestVersion}</span>
                        <span className="ltr-value font-extrabold text-[var(--ai-ink)]">
                          {ci.completedStagesCount}/7 مراحل
                        </span>
                      </div>
                    </button>
                  );
                })}
              </div>

              {/* Active Content Studio Workbench */}
              <div className="space-y-4 xl:col-span-8">
                {!detail ? (
                  <GlassCard className="p-10 text-center text-xs text-[var(--text-muted)]">اختر محتوى من القائمة.</GlassCard>
                ) : (
                  <>
                    {/* LIVE 7-STAGE ANIMATED PRODUCTION PIPELINE */}
                    <GlassCard strong accentColor={accent} className="space-y-4 p-5 ps-6">
                      <div className="flex flex-wrap items-start justify-between gap-3">
                        <div>
                          <div className="flex flex-wrap items-center gap-2">
                            <span className={`rounded-lg border px-2.5 py-0.5 text-[10px] font-extrabold ${(KIND_META[detail.summary.kind] ?? KIND_META.Post).badgeCls}`}>
                              {detail.summary.kind}
                            </span>
                            <span className="ltr-value rounded-lg bg-[var(--glass-surface-subtle)] px-2 py-0.5 text-[10px] font-bold">
                              {detail.summary.targetPlatform}
                            </span>
                            {latestVersion && (
                              <span className="ltr-value text-[10px] text-[var(--text-muted)]">
                                {latestVersion.modelUsed} · Hash {latestVersion.contentHash.slice(0, 8)}
                              </span>
                            )}
                          </div>
                          <h3 className="mt-2 text-lg font-extrabold">{detail.summary.title}</h3>
                          <p className="text-xs text-[var(--text-secondary)]">{detail.summary.topic}</p>
                        </div>

                        <div className="flex flex-wrap items-center gap-2 text-xs">
                          <button
                            onClick={handleApprove}
                            disabled={busy || !latestVersion || isDirty}
                            className="flex items-center gap-1.5 rounded-xl bg-emerald-500 px-3.5 py-2 font-extrabold text-[#11100E] shadow transition hover:brightness-110 disabled:opacity-50"
                          >
                            <Check className="h-4 w-4" />
                            <span>{detail.summary.isApproved && !isDirty ? 'معتمد ✓' : 'موافقة واعتماد'}</span>
                          </button>
                          <button
                            onClick={async () => {
                              await api.archiveContentItem(slug, detail.summary.id);
                              setNotice('تمت أرشفة المحتوى.');
                              setSelectedId(null);
                              await loadList();
                            }}
                            disabled={busy}
                            className="glass-pill rounded-xl p-2 text-[var(--text-muted)] hover:text-red-400"
                            title="أرشفة"
                          >
                            <Archive className="h-4 w-4" />
                          </button>
                        </div>
                      </div>

                      {/* 7 Animated Stage Nodes */}
                      <div className="space-y-2">
                        <div className="flex items-center justify-between text-[11px] font-bold">
                          <span className="flex items-center gap-1.5 text-[var(--ai-ink)]">
                            <Sparkles className="h-3.5 w-3.5" />
                            <span>خط سير الإنتاج الحي (7 مراحل متصلة لحظياً عبر SignalR)</span>
                          </span>
                          <span className="ltr-value text-[var(--text-muted)]">
                            {detail.summary.completedStagesCount} / 7
                          </span>
                        </div>

                        <div className="grid grid-cols-2 gap-2 sm:grid-cols-4 lg:grid-cols-7">
                          {detail.stages.map((st) => {
                            const done = st.status === 'Completed';
                            const running = st.status === 'Running';
                            const failed = st.status === 'Failed';
                            return (
                              <motion.div
                                key={st.stageOrder}
                                layout
                                initial={{ opacity: 0.7, scale: 0.96 }}
                                animate={{ opacity: 1, scale: running ? 1.03 : 1 }}
                                transition={{ type: 'spring', stiffness: 320, damping: 24 }}
                                className={`relative overflow-hidden rounded-2xl border p-2.5 text-center text-[10px] ${
                                  done
                                    ? 'border-emerald-500/45 bg-emerald-500/12'
                                    : running
                                      ? 'ai-pulse-ring border-[var(--ai-cyan)]/70 bg-[var(--ai-cyan)]/15'
                                      : failed
                                        ? 'border-red-500/50 bg-red-500/12'
                                        : 'border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] opacity-75'
                                }`}
                              >
                                <div className="mx-auto mb-1.5 flex h-6 w-6 items-center justify-center rounded-full text-[11px] font-extrabold bg-[var(--glass-surface-subtle)]">
                                  {done ? (
                                    <CheckCircle2 className="h-4 w-4 text-emerald-400" />
                                  ) : running ? (
                                    <Loader2 className="h-3.5 w-3.5 animate-spin text-[var(--ai-ink)]" />
                                  ) : failed ? (
                                    <ShieldAlert className="h-3.5 w-3.5 text-red-400" />
                                  ) : (
                                    <span>{st.stageOrder}</span>
                                  )}
                                </div>
                                <div className="font-extrabold leading-tight">{st.labelAr}</div>
                                <div className="mt-1.5 h-1 w-full overflow-hidden rounded-full bg-[var(--glass-surface-subtle)]">
                                  <motion.div
                                    className="h-full rounded-full"
                                    animate={{ width: `${st.progressPercent}%` }}
                                    transition={{ duration: 0.45 }}
                                    style={{
                                      backgroundColor: done ? '#10B981' : running ? '#22D3EE' : failed ? '#EF4444' : '#64748B',
                                    }}
                                  />
                                </div>
                              </motion.div>
                            );
                          })}
                        </div>
                      </div>

                      {/* Regenerate with Feedback */}
                      <div className="flex flex-wrap items-center gap-2 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3 text-xs">
                        <input
                          value={feedbackNote}
                          onChange={(e) => setFeedbackNote(e.target.value)}
                          placeholder="ملاحظة للوكيل لتطوير المسودة (مثال: خلّي الـ Hook أقوى وركز على عرض رمضان)..."
                          className="pharos-input min-w-[200px] flex-1 rounded-xl px-3 py-2"
                        />
                        <button
                          onClick={handleRegenerate}
                          disabled={busy}
                          className="flex items-center gap-1.5 rounded-xl bg-[var(--ai-cyan)] px-4 py-2 font-extrabold text-[#0B0A09] disabled:opacity-50"
                        >
                          <Wand2 className="h-3.5 w-3.5" />
                          <span>تشغيل التوليد الذكي (\$0)</span>
                        </button>
                      </div>
                    </GlassCard>

                    {/* MULTI-FORMAT CONTENT EDITOR (Hook + Slides/Scenes + Caption + Hashtags) */}
                    <GlassCard className="space-y-3.5 p-5 text-xs">
                      <div className="flex items-center justify-between">
                        <h4 className="font-extrabold">محرر المحتوى ({detail.summary.kind})</h4>
                        {isDirty && (
                          <button
                            onClick={handleSaveVersion}
                            disabled={busy}
                            className="flex items-center gap-1.5 rounded-xl px-3.5 py-1.5 font-extrabold shadow"
                            style={{ backgroundColor: accent, color: accentText }}
                          >
                            <Save className="h-3.5 w-3.5" />
                            <span>حفظ التعديلات</span>
                          </button>
                        )}
                      </div>

                      <div>
                        <label className="mb-1 block font-bold text-[var(--text-secondary)]">1. الجملة الافتتاحية (Hook)</label>
                        <input
                          value={hookText}
                          onChange={(e) => setHookText(e.target.value)}
                          className="pharos-input w-full rounded-xl px-3.5 py-2.5 font-bold"
                        />
                      </div>

                      {/* Slides / Reel Scenes Editor */}
                      <div className="space-y-2">
                        <div className="flex items-center justify-between">
                          <label className="font-bold text-[var(--text-secondary)]">
                            2. {detail.summary.kind === 'Carousel' ? 'شرائح الكاروسيل' : detail.summary.kind === 'Reel' ? 'مشاهد وسكربت الريل' : 'هيكل البوست'} ({slides.length})
                          </label>
                          <button
                            onClick={() =>
                              setSlides((prev) => [
                                ...prev,
                                { slideNumber: prev.length + 1, headline: `شريحة ${prev.length + 1}`, body: '', visualHint: '' },
                              ])
                            }
                            className="glass-pill flex items-center gap-1 rounded-lg px-2.5 py-1 text-[11px] font-bold"
                          >
                            <Plus className="h-3 w-3" /> إضافة شريحة / مشهد
                          </button>
                        </div>
                        <div className="grid grid-cols-1 gap-2.5 md:grid-cols-2">
                          {slides.map((sl, idx) => (
                            <div
                              key={idx}
                              className="space-y-1.5 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3"
                            >
                              <div className="flex items-center justify-between gap-2">
                                <span className="ltr-value rounded bg-[var(--glass-surface-subtle)] px-2 py-0.5 text-[10px] font-extrabold text-[var(--ai-ink)]">
                                  #{idx + 1}
                                </span>
                                {slides.length > 1 && (
                                  <button
                                    onClick={() => setSlides((prev) => prev.filter((_, i) => i !== idx))}
                                    className="text-[var(--text-muted)] hover:text-red-400"
                                  >
                                    <Trash2 className="h-3.5 w-3.5" />
                                  </button>
                                )}
                              </div>
                              <input
                                value={sl.headline}
                                onChange={(e) =>
                                  setSlides((prev) => prev.map((x, i) => (i === idx ? { ...x, headline: e.target.value } : x)))
                                }
                                placeholder="عنوان الشريحة / المشهد"
                                className="pharos-input w-full rounded-lg px-2.5 py-1.5 font-bold"
                              />
                              <textarea
                                rows={2}
                                value={sl.body}
                                onChange={(e) =>
                                  setSlides((prev) => prev.map((x, i) => (i === idx ? { ...x, body: e.target.value } : x)))
                                }
                                placeholder="النص..."
                                className="pharos-input w-full rounded-lg p-2"
                              />
                              <input
                                value={sl.visualHint}
                                onChange={(e) =>
                                  setSlides((prev) => prev.map((x, i) => (i === idx ? { ...x, visualHint: e.target.value } : x)))
                                }
                                placeholder="توجيه التصميم / المشهد البصري"
                                className="pharos-input w-full rounded-lg px-2.5 py-1 text-[11px] text-[var(--text-muted)]"
                              />
                            </div>
                          ))}
                        </div>
                      </div>

                      <div className="grid grid-cols-1 gap-3 lg:grid-cols-2">
                        <div>
                          <label className="mb-1 block font-bold text-[var(--text-secondary)]">3. الكابشن (Caption)</label>
                          <textarea
                            rows={5}
                            value={captionText}
                            onChange={(e) => setCaptionText(e.target.value)}
                            className="pharos-input w-full rounded-xl p-3 leading-relaxed"
                          />
                        </div>
                        <div className="space-y-3">
                          <div>
                            <label className="mb-1 block font-bold text-[var(--text-secondary)]">الهاشتاجات (Hashtags)</label>
                            <input
                              value={hashtagsCsv}
                              onChange={(e) => setHashtagsCsv(e.target.value)}
                              className="pharos-input w-full rounded-xl px-3 py-2"
                            />
                          </div>
                          <div>
                            <div className="mb-1 flex items-center justify-between">
                              <label className="font-bold text-[var(--text-secondary)]">برومبت `flow-video` (للمسار الآلي أو اليدوي)</label>
                              <button
                                onClick={() => {
                                  navigator.clipboard.writeText(flowVideoPrompt);
                                  setNotice('تم نسخ برومبت flow-video!');
                                }}
                                className="flex items-center gap-1 text-[10px] font-bold text-[var(--ai-ink)]"
                              >
                                <Copy className="h-3 w-3" /> نسخ البرومبت
                              </button>
                            </div>
                            <textarea
                              rows={3}
                              value={flowVideoPrompt}
                              onChange={(e) => setFlowVideoPrompt(e.target.value)}
                              className="pharos-input ltr-value w-full rounded-xl p-2.5 text-[11px]"
                            />
                          </div>
                        </div>
                      </div>
                    </GlassCard>

                    {/* STAGE 4: PHAROS.BRIDGE (`flow-video`) + INSTANT MANUAL UPLOAD FALLBACK */}
                    <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
                      <GlassCard className="space-y-3 p-4 text-xs">
                        <div className="flex items-center justify-between">
                          <span className="flex items-center gap-1.5 font-extrabold text-[var(--ai-ink)]">
                            <Cpu className="h-4 w-4" />
                            <span>إنتاج الفيديو عبر `Pharos.Bridge` (`flow-video`)</span>
                          </span>
                          <StatusBadge
                            status={bridgeStatus?.workerOnline ? 'Connected' : 'NotConnected'}
                            label={bridgeStatus?.workerOnline ? 'Bridge متصل' : 'Bridge مغلق'}
                          />
                        </div>
                        <p className="text-[11px] text-[var(--text-secondary)]">
                          اتصال صادر فقط من جهازك المحلي مع Allowlist لـ `flow-video` فقط — لا تُنفَّذ أي خطوة قبل ضغطة موافقتك هنا.
                        </p>
                        <button
                          onClick={handleCreateFlowVideoBridgeJob}
                          disabled={busy || !latestVersion}
                          className="flex w-full items-center justify-center gap-1.5 rounded-xl border border-[var(--ai-cyan)]/45 bg-[var(--ai-cyan)]/15 py-2 font-extrabold text-[var(--ai-ink)] transition hover:bg-[var(--ai-cyan)]/25 disabled:opacity-50"
                        >
                          <Play className="h-3.5 w-3.5" />
                          <span>تجهيز مهمة `flow-video` على Pharos.Bridge</span>
                        </button>

                        {detail.bridgeJobs.length > 0 && (
                          <div className="space-y-2 pt-1">
                            {detail.bridgeJobs.slice(0, 3).map((bj) => (
                              <div
                                key={bj.id}
                                className="space-y-1.5 rounded-xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-2.5 text-[11px]"
                              >
                                <div className="flex items-center justify-between gap-2">
                                  <span className="ltr-value font-extrabold">{bj.skillName}</span>
                                  <StatusBadge
                                    status={
                                      bj.status === 'Completed'
                                        ? 'Connected'
                                        : bj.status === 'Failed'
                                          ? 'Error'
                                          : 'Warning'
                                    }
                                    label={bj.status}
                                  />
                                </div>
                                {bj.errorMessage && <div className="text-[10px] text-red-400">{bj.errorMessage}</div>}
                                {bj.status === 'PendingApproval' && (
                                  <div className="flex gap-1.5 pt-1">
                                    <button
                                      disabled={busy}
                                      onClick={() => handleApproveBridgeJob(bj.id)}
                                      className="rounded-lg bg-emerald-500 px-3 py-1 text-[10px] font-extrabold text-[#11100E]"
                                    >
                                      موافقة وتشغيل على جهازي ✓
                                    </button>
                                    <button
                                      disabled={busy}
                                      onClick={() => handleCancelBridgeJob(bj.id)}
                                      className="glass-pill rounded-lg px-2.5 py-1 text-[10px] font-bold"
                                    >
                                      إلغاء (مسار يدوي)
                                    </button>
                                  </div>
                                )}
                              </div>
                            ))}
                          </div>
                        )}
                      </GlassCard>

                      {/* Manual Fallback Asset Uploader */}
                      <GlassCard className="space-y-3 p-4 text-xs">
                        <div className="flex items-center justify-between">
                          <span className="flex items-center gap-1.5 font-extrabold">
                            <Upload className="h-4 w-4 text-[var(--amber-ink)]" />
                            <span>المسار اليدوي البديل والملفات المرفقة ({latestVersion?.assets.length ?? 0})</span>
                          </span>
                        </div>
                        <p className="text-[11px] text-[var(--text-secondary)]">
                          لو جهازك مقفول أو أنتجت الفيديو/الصور بنفسك، ارفعها هنا فوراً (`MP4 / MOV / PNG / JPG / WEBP`) لإكمال المرحلة 4.
                        </p>
                        <input
                          ref={fileInputRef}
                          type="file"
                          accept=".png,.jpg,.jpeg,.webp,.gif,.mp4,.mov,.webm"
                          onChange={(e) => handleFileUpload(e.target.files?.[0] ?? null)}
                          className="hidden"
                        />
                        <button
                          onClick={() => fileInputRef.current?.click()}
                          disabled={busy || !latestVersion}
                          className="glass-pill flex w-full items-center justify-center gap-1.5 rounded-xl border-dashed py-2.5 font-bold hover:border-[var(--pharos-amber)]/60 disabled:opacity-50"
                        >
                          <Upload className="h-4 w-4 text-[var(--amber-ink)]" />
                          <span>رفع صورة أو فيديو ريل يدوياً</span>
                        </button>

                        {latestVersion && latestVersion.assets.length > 0 && (
                          <div className="space-y-1.5">
                            {latestVersion.assets.map((a) => (
                              <a
                                key={a.id}
                                href={a.downloadUrl}
                                target="_blank"
                                rel="noreferrer"
                                className="flex items-center justify-between rounded-xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] px-3 py-2 text-[11px] hover:border-[var(--ai-cyan)]/45"
                              >
                                <span className="flex items-center gap-2 truncate">
                                  {a.contentType.startsWith('video') ? (
                                    <FileVideo className="h-3.5 w-3.5 text-pink-400" />
                                  ) : (
                                    <FileImage className="h-3.5 w-3.5 text-emerald-400" />
                                  )}
                                  <span className="truncate font-bold">{a.fileName}</span>
                                </span>
                                <span className="ltr-value shrink-0 text-[10px] text-[var(--text-muted)]">
                                  {a.source} · {Math.max(1, Math.round(a.sizeBytes / 1024))} KB
                                </span>
                              </a>
                            ))}
                          </div>
                        )}
                      </GlassCard>
                    </div>

                    {/* STAGES 6 & 7: COMPOSIO IDEMPOTENT PUBLISH + ACCOUNT IDENTITY LOCK */}
                    <GlassCard strong className="space-y-3.5 p-5 text-xs">
                      <div className="flex flex-wrap items-center justify-between gap-2 border-b border-[var(--glass-border)] pb-3">
                        <div className="flex items-center gap-1.5 font-extrabold text-emerald-400">
                          <ShieldCheck className="h-4 w-4" />
                          <span>النشر والجدولة عبر Composio (تأكيد هوية الحساب + Idempotency مرة واحدة بالظبط)</span>
                        </div>
                        {detail.summary.isApproved ? (
                          <span className="rounded-lg bg-emerald-500/20 px-2.5 py-0.5 text-[10px] font-extrabold text-emerald-300">
                            المحتوى معتمد وجاهز ✓
                          </span>
                        ) : (
                          <span className="rounded-lg bg-amber-500/20 px-2.5 py-0.5 text-[10px] font-extrabold text-amber-300">
                            اعتمد المحتوى أولاً قبل النشر
                          </span>
                        )}
                      </div>

                      <div className="grid grid-cols-1 gap-3 md:grid-cols-12">
                        <div className="md:col-span-5">
                          <label className="mb-1 block font-bold text-[var(--text-secondary)]">حساب النشر المؤكد (لهذه المساحة فقط)</label>
                          <select
                            value={publishAccountId}
                            onChange={(e) => setPublishAccountId(e.target.value)}
                            className="pharos-input w-full rounded-xl px-3 py-2.5"
                          >
                            {publishableAccounts.length === 0 ? (
                              <option value="">لا يوجد حساب Facebook/IG/LinkedIn مربوط بعد</option>
                            ) : (
                              publishableAccounts.map((a) => (
                                <option key={a.id} value={a.id}>
                                  {a.platform} — {a.displayName} ({a.status === 'Connected' && a.ownerConfirmedAt ? 'مؤكد ✓' : a.status})
                                </option>
                              ))
                            )}
                          </select>
                        </div>

                        <div className="md:col-span-4">
                          <label className="mb-1 block font-bold text-[var(--text-secondary)]">موعد الجدولة (للنشر المجدول)</label>
                          <input
                            type="datetime-local"
                            value={scheduleDateTime}
                            onChange={(e) => setScheduleDateTime(e.target.value)}
                            className="pharos-input ltr-value w-full rounded-xl px-3 py-2"
                          />
                        </div>

                        <div className="flex items-end gap-2 md:col-span-3">
                          <button
                            onClick={() => handlePublishOrSchedule(false)}
                            disabled={busy || !detail.summary.isApproved || isDirty || !publishAccountId}
                            className="glass-pill flex flex-1 items-center justify-center gap-1 rounded-xl py-2.5 font-bold disabled:opacity-45"
                          >
                            <Clock className="h-3.5 w-3.5 text-[var(--amber-ink)]" />
                            <span>جدولة</span>
                          </button>
                          <button
                            onClick={() => handlePublishOrSchedule(true)}
                            disabled={busy || !detail.summary.isApproved || isDirty || !publishAccountId}
                            className="flex flex-1 items-center justify-center gap-1 rounded-xl bg-emerald-500 py-2.5 font-extrabold text-[#11100E] shadow disabled:opacity-45"
                          >
                            <Send className="h-3.5 w-3.5" />
                            <span>نشر الآن</span>
                          </button>
                        </div>
                      </div>

                      {detail.publishJobs.length > 0 && (
                        <div className="space-y-1.5 pt-1">
                          <div className="text-[11px] font-bold text-[var(--text-muted)]">سجل مهام النشر والـ Idempotency</div>
                          {detail.publishJobs.map((j) => (
                            <div
                              key={j.id}
                              className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] px-3 py-2 text-[11px]"
                            >
                              <div className="flex flex-wrap items-center gap-2">
                                <StatusBadge
                                  status={j.status === 'Published' ? 'Connected' : j.status === 'Failed' ? 'Error' : 'Warning'}
                                  label={j.status}
                                />
                                <span className="font-bold">{j.platform} · {j.accountDisplayName}</span>
                                {j.externalPostId && <span className="ltr-value text-[10px] text-emerald-400">ID: {j.externalPostId}</span>}
                                {j.errorMessage && <span className="text-red-400">— {j.errorMessage}</span>}
                              </div>
                              <span className="ltr-value text-[10px] text-[var(--text-muted)]">
                                {j.publishedAt
                                  ? `نُشر ${new Date(j.publishedAt).toLocaleString('en-GB')}`
                                  : `مجدول ${new Date(j.scheduledAt).toLocaleString('en-GB')}`}
                              </span>
                            </div>
                          ))}
                        </div>
                      )}
                    </GlassCard>
                  </>
                )}
              </div>
            </div>
          )}
        </>
      )}

      {/* MODAL: Create New Content Item */}
      {showCreate && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/65 p-4 backdrop-blur-sm">
          <GlassCard strong className="w-full max-w-lg space-y-4 p-6">
            <div className="flex items-center justify-between">
              <h3 className="text-base font-extrabold">إنشاء محتوى جديد — {workspaceNameAr}</h3>
              <button onClick={() => setShowCreate(false)} className="rounded-lg p-1 hover:bg-[var(--glass-surface-subtle)]">
                <X className="h-4 w-4" />
              </button>
            </div>
            <form onSubmit={handleCreateContent} className="space-y-3 text-xs">
              <div className="grid grid-cols-3 gap-2">
                {(['Post', 'Carousel', 'Reel'] as const).map((k) => (
                  <button
                    key={k}
                    type="button"
                    onClick={() => setNewKind(k)}
                    className={`rounded-xl border py-2.5 font-extrabold transition ${
                      newKind === k ? 'border-[var(--ai-cyan)] bg-[var(--ai-cyan)]/20 text-[var(--ai-ink)]' : 'glass-pill'
                    }`}
                  >
                    {KIND_META[k].labelAr}
                  </button>
                ))}
              </div>
              <input
                required
                value={newTitle}
                onChange={(e) => setNewTitle(e.target.value)}
                placeholder="عنوان المحتوى (مثال: 3 أخطاء تضيّع حالات الزيركون في معمل الأسنان)"
                className="pharos-input w-full rounded-xl px-3.5 py-2.5 font-bold"
              />
              <textarea
                rows={3}
                value={newTopic}
                onChange={(e) => setNewTopic(e.target.value)}
                placeholder="تفاصيل الفكرة أو العرض الذي نركز عليه (اختياري)..."
                className="pharos-input w-full rounded-xl p-3"
              />
              <div className="grid grid-cols-3 gap-2">
                <select value={newPlatform} onChange={(e) => setNewPlatform(e.target.value)} className="pharos-input rounded-xl px-3 py-2">
                  <option value="Instagram">Instagram</option>
                  <option value="Facebook">Facebook</option>
                  <option value="LinkedIn">LinkedIn</option>
                </select>
                <select value={newLang} onChange={(e) => setNewLang(e.target.value as 'ar' | 'en')} className="pharos-input rounded-xl px-3 py-2">
                  <option value="ar">العربية</option>
                  <option value="en">English</option>
                </select>
                <input
                  type="date"
                  value={newPlannedDate}
                  onChange={(e) => setNewPlannedDate(e.target.value)}
                  className="pharos-input ltr-value rounded-xl px-2.5 py-2"
                />
              </div>
              <div className="flex justify-end gap-2 pt-2">
                <button type="button" onClick={() => setShowCreate(false)} className="glass-pill rounded-xl px-4 py-2 font-bold">
                  إلغاء
                </button>
                <button
                  type="submit"
                  disabled={busy}
                  className="flex items-center gap-1.5 rounded-xl px-5 py-2 font-extrabold shadow disabled:opacity-50"
                  style={{ backgroundColor: accent, color: accentText }}
                >
                  <Wand2 className="h-3.5 w-3.5" />
                  <span>إنشاء وتوليد المراحل الـ 7</span>
                </button>
              </div>
            </form>
          </GlassCard>
        </div>
      )}

      {/* MODAL: Pharos.Bridge Local Worker Token & Setup */}
      {showBridgeModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/65 p-4 backdrop-blur-sm">
          <GlassCard strong className="w-full max-w-lg space-y-4 p-6 text-xs">
            <div className="flex items-center justify-between">
              <h3 className="flex items-center gap-2 text-base font-extrabold">
                <Cpu className="h-5 w-5 text-[var(--ai-ink)]" />
                <span>إعداد جسر `Pharos.Bridge` المحلي (`flow-video`)</span>
              </h3>
              <button onClick={() => setShowBridgeModal(false)} className="rounded-lg p-1 hover:bg-[var(--glass-surface-subtle)]">
                <X className="h-4 w-4" />
              </button>
            </div>
            <p className="leading-relaxed text-[var(--text-secondary)]">
              يعمل `Pharos.Bridge` على جهازك باتصال صادر فقط (بدون فتح أي بورت)، ومقيد بـ Allowlist صارمة تشغّل مهارة{' '}
              <strong className="ltr-value text-[var(--ai-ink)]">flow-video</strong> فقط بعد موافقتك الصريحة على كل مهمة.
            </p>
            <div className="rounded-xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3 space-y-1">
              <div>الحالة: <strong>{bridgeStatus?.workerOnline ? `متصل (${bridgeStatus.lastWorkerName})` : 'غير متصل حالياً'}</strong></div>
              <div>المهارات المسموحة: <strong className="ltr-value">{bridgeStatus?.allowedSkills.join(', ') || 'flow-video'}</strong></div>
              <div>مهام بانتظار الموافقة: <strong>{bridgeStatus?.pendingApprovalCount ?? 0}</strong> · في الانتظار: <strong>{bridgeStatus?.queuedCount ?? 0}</strong></div>
            </div>

            <button
              onClick={async () => {
                const tok = await api.rotateBridgeToken();
                setRotatedToken(tok);
                const st = await api.getBridgeStatus();
                setBridgeStatus(st);
              }}
              className="flex w-full items-center justify-center gap-1.5 rounded-xl bg-[var(--pharos-amber)] py-2.5 font-extrabold text-[#11100E]"
            >
              <KeyRound className="h-4 w-4" />
              <span>{bridgeStatus?.hasTokenConfigured ? 'تجديد Bridge Token جديد' : 'توليد Bridge Token لأول مرة'}</span>
            </button>

            {rotatedToken && (
              <div className="space-y-2 rounded-xl border border-emerald-500/40 bg-emerald-500/12 p-3">
                <div className="font-extrabold text-emerald-300">انسخ التوكن الآن (لن يظهر مرة أخرى):</div>
                <div className="ltr-value break-all rounded-lg bg-[var(--glass-surface-subtle)] p-2 font-mono text-[11px] text-emerald-200">
                  {rotatedToken.plaintextTokenOnce}
                </div>
                <div className="ltr-value rounded-lg bg-[var(--glass-surface-subtle)] p-2 font-mono text-[10px] text-[var(--text-secondary)]">
                  $env:PHAROS_BRIDGE_TOKEN=&quot;{rotatedToken.plaintextTokenOnce}&quot;; dotnet run --project src/Pharos.Bridge
                </div>
              </div>
            )}
          </GlassCard>
        </div>
      )}
    </div>
  );
}
