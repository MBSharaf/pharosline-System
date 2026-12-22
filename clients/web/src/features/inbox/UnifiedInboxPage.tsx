import { useCallback, useEffect, useState, type CSSProperties } from 'react';
import {
  CheckCircle2,
  Clock,
  ExternalLink,
  Eye,
  Inbox,
  Mail,
  MessageCircle,
  Plus,
  RefreshCw,
  Send,
  ShieldAlert,
  ShieldCheck,
  SlidersHorizontal,
  Sparkles,
  UserCheck,
  X,
} from 'lucide-react';
import { FoldIconButton, FoldPanel } from '../../components/ui/FoldPanel';
import { GlassCard, StatusBadge } from '../../components/ui/GlassPrimitives';
import {
  api,
  ApiError,
  type ConversationDetail,
  type ConversationListItem,
  type InboxMessageReceivedEvent,
  type WorkspaceSummary,
} from '../../lib/api';

interface UnifiedInboxPageProps {
  workspaces: WorkspaceSummary[];
  lastInboxEvent: InboxMessageReceivedEvent | null;
  onDataChanged: () => void;
}

const INTENT_META: Record<string, { labelAr: string; cls: string }> = {
  Interested: { labelAr: 'فرصة ساخنة · مهتم', cls: 'bg-emerald-500/20 text-emerald-400 border-emerald-500/40' },
  PricingInquiry: { labelAr: 'استفسار سعر', cls: 'bg-amber-500/20 text-amber-400 border-amber-500/40' },
  Question: { labelAr: 'سؤال واستفسار', cls: 'bg-cyan-500/20 text-cyan-300 border-cyan-500/40' },
  Deferral: { labelAr: 'تأجيل مؤقت', cls: 'bg-slate-500/20 text-slate-300 border-slate-500/40' },
  Rejection: { labelAr: 'رفض مهذب', cls: 'bg-rose-500/20 text-rose-400 border-rose-500/40' },
  Unsubscribe: { labelAr: 'إلغاء اشتراك (تم منعه)', cls: 'bg-red-500/25 text-red-400 border-red-500/50' },
  AutoReply: { labelAr: 'رد تلقائي', cls: 'bg-zinc-500/20 text-zinc-400 border-zinc-500/40' },
  Unknown: { labelAr: 'غير مصنف', cls: 'bg-[var(--glass-surface-subtle)] text-[var(--text-secondary)] border-[var(--glass-border)]' },
};

const PLATFORM_FILTERS = [
  { key: 'All', labelAr: 'كل المنصات' },
  { key: 'Email', labelAr: 'Email' },
  { key: 'Facebook', labelAr: 'Facebook' },
  { key: 'Instagram', labelAr: 'Instagram' },
  { key: 'WhatsApp', labelAr: 'WhatsApp' },
  { key: 'LinkedIn', labelAr: 'LinkedIn' },
] as const;

const INTENT_FILTERS = ['All', 'Interested', 'PricingInquiry', 'Question', 'Deferral', 'Unsubscribe'] as const;

const intentLabel = (intent: string) => (intent === 'All' ? 'كل النوايا' : INTENT_META[intent]?.labelAr ?? intent);

function computeMetaWindowBadge(c: ConversationListItem, nowMs: number): {
  isMeta: boolean;
  expired: boolean;
  labelAr: string;
  cls: string;
} | null {
  const isMeta = c.platform === 'Facebook' || c.platform === 'Instagram';
  if (!isMeta) return null;

  if (!c.metaWindowExpiresAt) {
    return {
      isMeta: true,
      expired: true,
      labelAr: 'نافذة Meta 24س مغلقة (لا توجد رسالة واردة)',
      cls: 'border-red-500/45 bg-red-500/15 text-red-300',
    };
  }

  const remainingSec = Math.floor((new Date(c.metaWindowExpiresAt).getTime() - nowMs) / 1000);
  if (remainingSec <= 0 || c.metaWindowExpired) {
    return {
      isMeta: true,
      expired: true,
      labelAr: 'انتهت نافذة 24 ساعة (Meta)',
      cls: 'border-red-500/50 bg-red-500/20 text-red-300',
    };
  }

  const hours = Math.floor(remainingSec / 3600);
  const mins = Math.floor((remainingSec % 3600) / 60);
  if (hours < 4) {
    return {
      isMeta: true,
      expired: false,
      labelAr: `نافذة Meta: متبقي ${hours}س ${mins}د (عاجل)`,
      cls: 'border-amber-500/45 bg-amber-500/15 text-amber-300',
    };
  }
  return {
    isMeta: true,
    expired: false,
    labelAr: `نافذة Meta: متبقي ${hours}س ${mins}د`,
    cls: 'border-emerald-500/40 bg-emerald-500/12 text-emerald-300',
  };
}

export function UnifiedInboxPage({ workspaces, lastInboxEvent, onDataChanged }: UnifiedInboxPageProps) {
  const [filterWs, setFilterWs] = useState('all');
  const [filterPlatform, setFilterPlatform] = useState('All');
  const [filterIntent, setFilterIntent] = useState('All');
  const [unreadOnly, setUnreadOnly] = useState(false);
  const [filtersOpen, setFiltersOpen] = useState(false);
  const [nowMs, setNowMs] = useState(() => Date.now());

  const [conversations, setConversations] = useState<ConversationListItem[]>([]);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [detail, setDetail] = useState<ConversationDetail | null>(null);
  const [replyText, setReplyText] = useState('');

  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  // Record / Test Inbound Reply Modal
  const [showIngest, setShowIngest] = useState(false);
  const [ingestWs, setIngestWs] = useState(workspaces[0]?.slug ?? 'pharosline');
  const [ingestPlatform, setIngestPlatform] = useState('Email');
  const [ingestSender, setIngestSender] = useState('');
  const [ingestName, setIngestName] = useState('');
  const [ingestSubject, setIngestSubject] = useState('Re: عرض PHAROSLINE التفاعلي');
  const [ingestBody, setIngestBody] = useState('');

  const loadList = useCallback(async () => {
    setLoading(true);
    try {
      const list = await api.listInboxConversations(filterWs, filterIntent, unreadOnly, filterPlatform);
      setConversations(list);
      if (list.length > 0 && (!selectedId || !list.some((c) => c.id === selectedId))) {
        setSelectedId(list[0].id);
      } else if (list.length === 0) {
        setSelectedId(null);
        setDetail(null);
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر تحميل صندوق الرسائل الموحد.');
    } finally {
      setLoading(false);
    }
  }, [filterWs, filterPlatform, filterIntent, unreadOnly, selectedId]);

  useEffect(() => {
    const timer = window.setInterval(() => setNowMs(Date.now()), 30000);
    return () => window.clearInterval(timer);
  }, []);

  const loadDetail = useCallback(async (id: string) => {
    try {
      const d = await api.getInboxConversationDetail(id);
      setDetail(d);
      setReplyText(d.summary.draftReplyText ?? '');
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر فتح المحادثة.');
    }
  }, [onDataChanged]);

  useEffect(() => {
    loadList();
  }, [loadList]);

  useEffect(() => {
    if (selectedId) loadDetail(selectedId);
  }, [selectedId, loadDetail]);

  // Refresh instantly when SignalR broadcasts a new inbound reply
  useEffect(() => {
    if (lastInboxEvent) {
      loadList();
      if (selectedId === lastInboxEvent.conversationId) {
        loadDetail(lastInboxEvent.conversationId);
      }
    }
  }, [lastInboxEvent, loadList, loadDetail, selectedId]);

  async function handleSendReply(manualAssistedOnly: boolean) {
    if (!detail || !replyText.trim()) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const updated = await api.sendInboxReply(detail.summary.workspaceSlug, detail.summary.id, replyText, manualAssistedOnly);
      setDetail(updated);
      setReplyText('');
      setNotice(
        manualAssistedOnly
          ? 'تم حفظ وتسجيل الرد اليدوي في سجل المحادثة بنجاح.'
          : 'تم إرسال الرد المعتمد من المالك بنجاح!'
      );
      await loadList();
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر إرسال الرد.');
    } finally {
      setBusy(false);
    }
  }

  async function handleIngestInbound(e: React.FormEvent) {
    e.preventDefault();
    if (!ingestSender.trim() || !ingestBody.trim()) return;
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const created = await api.ingestInboundReply(ingestWs, {
        platform: ingestPlatform,
        externalThreadId: `manual-in-${Date.now()}`,
        senderAddress: ingestSender.trim(),
        senderName: ingestName.trim() || ingestSender.trim(),
        subject: ingestSubject.trim() || 'رد عميل جديد',
        bodyText: ingestBody.trim(),
      });
      setShowIngest(false);
      setIngestSender('');
      setIngestName('');
      setIngestBody('');
      setSelectedId(created.summary.id);
      setDetail(created);
      setReplyText(created.summary.draftReplyText ?? '');
      setNotice(
        `تم استلام الرد وتصنيفه تلقائياً (${INTENT_META[created.summary.intent]?.labelAr ?? created.summary.intent}) وإيقاف أي متابعات مجدولة (Stop-on-Reply).`
      );
      await loadList();
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر تسجيل الرد الوارد.');
    } finally {
      setBusy(false);
    }
  }

  const activeFilters = [filterWs !== 'all', filterIntent !== 'All', filterPlatform !== 'All', unreadOnly].filter(Boolean).length;
  const mobileFilters = [
    {
      label: 'المشروع',
      value: filterWs,
      onChange: setFilterWs,
      options: [{ value: 'all', label: 'كل المشاريع' }, ...workspaces.map((ws) => ({ value: ws.slug, label: ws.nameAr }))],
    },
    {
      label: 'نوع الرد',
      value: filterIntent,
      onChange: setFilterIntent,
      options: INTENT_FILTERS.map((intent) => ({ value: intent, label: intentLabel(intent) })),
    },
    {
      label: 'المنصة',
      value: filterPlatform,
      onChange: setFilterPlatform,
      options: PLATFORM_FILTERS.map((pf) => ({ value: pf.key, label: pf.labelAr })),
    },
  ];

  function clearFilters() {
    setFilterWs('all');
    setFilterIntent('All');
    setFilterPlatform('All');
    setUnreadOnly(false);
  }

  return (
    <div className="space-y-4">
      {/* Phone toolbar */}
      <GlassCard strong className="p-3 md:hidden">
        <div className="flex items-center gap-2">
          <button
            onClick={() => setShowIngest(true)}
            className="flex h-11 flex-1 items-center justify-center gap-2 rounded-2xl bg-[var(--pharos-amber)] text-sm font-extrabold text-[#11100E] shadow transition active:scale-[0.98]"
          >
            <Plus className="h-4.5 w-4.5" />
            تسجيل رد
          </button>
          <button
            onClick={loadList}
            aria-label="تحديث"
            className="glass-pill flex h-11 w-11 shrink-0 items-center justify-center rounded-2xl transition active:scale-95"
          >
            <RefreshCw className={`h-5 w-5 ${loading ? 'animate-spin' : ''}`} />
          </button>
          <FoldIconButton
            label="فلترة الرسائل"
            panelId="inbox-filters"
            open={filtersOpen}
            onToggle={() => setFiltersOpen((open) => !open)}
            activeCount={activeFilters}
          >
            <SlidersHorizontal className="h-5 w-5" />
          </FoldIconButton>
        </div>

        <FoldPanel id="inbox-filters" open={filtersOpen}>
          <div className="space-y-2 pt-3">
            {mobileFilters.map((filter, index) => (
              <label
                key={filter.label}
                className="fold-item flex min-h-12 items-center justify-between gap-3 rounded-2xl bg-[var(--glass-surface-subtle)] px-4 text-xs font-bold text-[var(--text-secondary)]"
                style={{ '--i': index } as CSSProperties}
              >
                {filter.label}
                <select
                  value={filter.value}
                  onChange={(e) => filter.onChange(e.target.value)}
                  className="h-11 w-44 min-w-0 bg-transparent text-sm font-extrabold text-[var(--text-primary)] [&>option]:bg-[var(--bg-canvas)]"
                >
                  {filter.options.map((option) => (
                    <option key={option.value} value={option.value}>
                      {option.label}
                    </option>
                  ))}
                </select>
              </label>
            ))}
            <div className="fold-item flex items-center gap-2" style={{ '--i': mobileFilters.length } as CSSProperties}>
              <button
                role="switch"
                aria-checked={unreadOnly}
                onClick={() => setUnreadOnly((on) => !on)}
                className="flex min-h-12 flex-1 items-center justify-between rounded-2xl bg-[var(--glass-surface-subtle)] px-4 text-xs font-bold text-[var(--text-secondary)]"
              >
                غير المقروءة فقط
                <span
                  dir="ltr"
                  className={`flex h-6 w-10 items-center rounded-full p-0.5 transition-colors ${unreadOnly ? 'bg-[var(--pharos-amber)]' : 'bg-[var(--text-muted)]/40'}`}
                >
                  <span className={`h-5 w-5 rounded-full bg-white shadow transition-transform ${unreadOnly ? 'translate-x-4' : ''}`} />
                </span>
              </button>
              {activeFilters > 0 && (
                <button onClick={clearFilters} className="min-h-12 rounded-2xl px-4 text-xs font-bold text-[var(--amber-ink)]">
                  مسح الكل
                </button>
              )}
            </div>
          </div>
        </FoldPanel>
      </GlassCard>

      {/* Header Glass Bar */}
      <GlassCard strong className="p-5 max-md:hidden">
        <div className="flex flex-col justify-between gap-4 lg:flex-row lg:items-center">
          <div>
            <div className="flex items-center gap-2 text-xs font-bold text-[var(--ai-ink)]">
              <Inbox className="h-4 w-4" />
              <span>صندوق الرسائل الموحد (Unified Inbox) · AI Triage + Stop-on-Reply</span>
            </div>
            <h2 className="mt-1 text-xl font-extrabold">متابعة ردود العملاء والفرص الساخنة في مكان واحد</h2>
            <p className="mt-0.5 text-xs text-[var(--text-secondary)]">
              يُصنّف الذكاء الاصطناعي كل رد ويجهّز مسودة رد ذكية — ولا يُرسل أي رد إلا بعد موافقتك المباشرة، مع عرض مشاهدات العرض التقديمي لكل عميل.
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <button
              onClick={() => setShowIngest(true)}
              className="flex items-center gap-1.5 rounded-xl bg-[var(--pharos-amber)] px-4 py-2 text-xs font-extrabold text-[#11100E] shadow transition hover:brightness-110"
            >
              <Plus className="h-4 w-4" />
              <span>تسجيل رد وارد (سوشيال / واتساب / إيميل)</span>
            </button>
            <button
              onClick={loadList}
              className="glass-pill flex items-center gap-1.5 rounded-xl px-3.5 py-2 text-xs font-bold"
            >
              <RefreshCw className="h-3.5 w-3.5" /> تحديث
            </button>
          </div>
        </div>

        {/* Filters Strip */}
        <div className="mt-4 flex flex-wrap items-center justify-between gap-2 border-t border-[var(--glass-border)] pt-3.5 text-xs">
          <div className="flex flex-wrap items-center gap-1.5">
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
            {INTENT_FILTERS.map((intent) => (
              <button
                key={intent}
                onClick={() => setFilterIntent(intent)}
                className={`rounded-xl px-2.5 py-1.5 font-bold ${
                  filterIntent === intent ? 'border border-[var(--ai-cyan)]/50 bg-[var(--ai-cyan)]/15 text-[var(--ai-ink)]' : 'glass-pill'
                }`}
              >
                {intentLabel(intent)}
              </button>
            ))}
          </div>

          <div className="flex flex-wrap items-center gap-1.5">
            {PLATFORM_FILTERS.map((pf) => (
              <button
                key={pf.key}
                onClick={() => setFilterPlatform(pf.key)}
                className={`rounded-xl px-2.5 py-1.5 font-bold ${
                  filterPlatform === pf.key
                    ? 'border border-[var(--pharos-amber)]/60 bg-[var(--pharos-amber-soft)] text-[var(--amber-ink)]'
                    : 'glass-pill'
                }`}
              >
                {pf.labelAr}
              </button>
            ))}
          </div>

          <label className="flex cursor-pointer items-center gap-2 text-[11px] font-bold">
            <input
              type="checkbox"
              checked={unreadOnly}
              onChange={(e) => setUnreadOnly(e.target.checked)}
              className="accent-[var(--pharos-amber)]"
            />
            غير المقروءة فقط
          </label>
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

      {/* Main Split Inbox View */}
      {loading ? (
        <GlassCard className="p-10 text-center text-xs text-[var(--text-muted)]">جاري تحميل المحادثات...</GlassCard>
      ) : conversations.length === 0 ? (
        <GlassCard className="p-10 text-center">
          <Inbox className="mx-auto h-10 w-10 text-[var(--amber-ink)]" />
          <h3 className="mt-3 text-base font-extrabold">صندوق الرسائل نظيف حالياً</h3>
          <p className="mx-auto mt-1 max-w-md text-xs text-[var(--text-secondary)]">
            عند إرسال أي عرض عبر SendingGate أو تسجيل تواصل مساعد بالواتساب أو استلام رد من عميل، ستظهر المحادثة هنا فوراً مع تصنيف النية ومسودة رد ذكية.
          </p>
        </GlassCard>
      ) : (
        <div className="grid grid-cols-1 gap-4 xl:grid-cols-12">
          {/* Left Conversations Column */}
          <div className="space-y-2 xl:col-span-4">
            {conversations.map((c) => {
              const active = c.id === selectedId;
              const intentInfo = INTENT_META[c.intent] ?? INTENT_META.Unknown;
              return (
                <button
                  key={c.id}
                  onClick={() => setSelectedId(c.id)}
                  className={`w-full rounded-2xl border p-4 text-start transition ${
                    active
                      ? 'glass-panel-strong border-[var(--pharos-amber)]/65 shadow-lg'
                      : 'glass-panel border-[var(--glass-border)] hover:border-[var(--pharos-amber)]/35'
                  }`}
                >
                  <div className="flex items-center justify-between gap-2">
                    <div className="flex items-center gap-1.5">
                      <span className="h-2.5 w-2.5 rounded-full" style={{ backgroundColor: c.workspaceAccentHex }} />
                      <span className="text-[10px] font-bold text-[var(--text-muted)]">{c.workspaceNameAr}</span>
                      <span className="ltr-value rounded bg-[var(--glass-surface-subtle)] px-1.5 py-0.5 text-[10px]">{c.platform}</span>
                    </div>
                    {c.unreadCount > 0 && (
                      <span className="ltr-value rounded-full bg-[var(--ai-cyan)] px-2 py-0.5 text-[10px] font-extrabold text-[#0B0A09]">
                        {c.unreadCount} جديد
                      </span>
                    )}
                  </div>

                  <div className="mt-2 flex items-center justify-between gap-2">
                    <div className="truncate text-sm font-extrabold">{c.participantName}</div>
                    <span className={`shrink-0 rounded-lg border px-2 py-0.5 text-[10px] font-bold ${intentInfo.cls}`}>
                      {intentInfo.labelAr}
                    </span>
                  </div>
                  <div className="mt-0.5 truncate text-[11px] font-semibold text-[var(--text-secondary)]">{c.subject}</div>
                  <div className="mt-1.5 line-clamp-2 text-[11px] text-[var(--text-muted)]">{c.lastMessagePreview}</div>
                  {(() => {
                    const meta = computeMetaWindowBadge(c, nowMs);
                    if (!meta) return null;
                    return (
                      <div className={`mt-2 inline-flex items-center gap-1 rounded-lg border px-2 py-0.5 text-[10px] font-bold ${meta.cls}`}>
                        <Clock className="h-3 w-3" />
                        <span>{meta.labelAr}</span>
                      </div>
                    );
                  })()}
                </button>
              );
            })}
          </div>

          {/* Center Thread + Right Context Card */}
          <div className="space-y-4 xl:col-span-8">
            {!detail ? (
              <GlassCard className="p-10 text-center text-xs text-[var(--text-muted)]">اختر محادثة لعرض التفاصيل والرد.</GlassCard>
            ) : (
              <div className="grid grid-cols-1 gap-4 lg:grid-cols-12">
                {/* Thread + Reply Composer */}
                <GlassCard strong accentColor={detail.summary.workspaceAccentHex} className="space-y-4 p-5 ps-6 lg:col-span-8">
                  <div className="flex flex-wrap items-start justify-between gap-2 border-b border-[var(--glass-border)] pb-3">
                    <div>
                      <div className="flex flex-wrap items-center gap-2">
                        <span className={`rounded-lg border px-2.5 py-0.5 text-[11px] font-bold ${(INTENT_META[detail.summary.intent] ?? INTENT_META.Unknown).cls}`}>
                          {(INTENT_META[detail.summary.intent] ?? INTENT_META.Unknown).labelAr}
                        </span>
                        <StatusBadge
                          status={detail.summary.status === 'NeedsReply' ? 'Warning' : 'Connected'}
                          label={detail.summary.status === 'NeedsReply' ? 'بانتظار ردك' : detail.summary.status}
                        />
                        {(() => {
                          const meta = computeMetaWindowBadge(detail.summary, nowMs);
                          if (!meta) return null;
                          return (
                            <span className={`inline-flex items-center gap-1 rounded-lg border px-2.5 py-0.5 text-[11px] font-bold ${meta.cls}`}>
                              <Clock className="h-3.5 w-3.5" />
                              <span>{meta.labelAr}</span>
                            </span>
                          );
                        })()}
                      </div>
                      <h3 className="mt-2 text-base font-extrabold">{detail.summary.subject}</h3>
                      <div className="ltr-value text-[11px] text-[var(--text-muted)]">
                        {detail.summary.participantName} · {detail.summary.participantAddress} ({detail.summary.platform})
                      </div>
                    </div>
                  </div>

                  {/* Messages Timeline */}
                  <div className="max-h-[380px] space-y-3 overflow-y-auto pe-1">
                    {detail.messages.map((m) => {
                      const isInbound = m.direction === 'Inbound';
                      return (
                        <div
                          key={m.id}
                          className={`rounded-2xl border p-3.5 text-xs leading-relaxed ${
                            isInbound
                              ? 'border-[var(--ai-cyan)]/35 bg-[var(--ai-cyan)]/10'
                              : 'border-[var(--glass-border)] bg-[var(--glass-surface-subtle)]'
                          }`}
                        >
                          <div className="mb-1.5 flex items-center justify-between text-[10px] text-[var(--text-muted)]">
                            <span className="font-extrabold text-[var(--text-primary)]">
                              {isInbound ? `⬇ وارد من ${m.senderAddress}` : `⬆ صادر من ${m.senderAddress}`}
                            </span>
                            <span className="ltr-value">
                              {new Date(m.sentOrReceivedAt).toLocaleString('en-GB', { hour: '2-digit', minute: '2-digit', day: '2-digit', month: 'short' })}
                            </span>
                          </div>
                          <div className="whitespace-pre-wrap">{m.bodyText}</div>
                        </div>
                      );
                    })}
                  </div>

                  {/* AI Drafted Reply Composer (Owner Approval Mandatory) */}
                  <div className="space-y-2.5 border-t border-[var(--glass-border)] pt-3 text-xs">
                    <div className="flex items-center justify-between">
                      <span className="flex items-center gap-1.5 font-extrabold text-[var(--amber-ink)]">
                        <Sparkles className="h-3.5 w-3.5" />
                        <span>مسودة الرد المقترحة (لا تُرسل تلقائياً أبداً)</span>
                      </span>
                      <span className="flex items-center gap-1 text-[10px] text-emerald-400">
                        <ShieldCheck className="h-3.5 w-3.5" /> محمي بقائمة المنع العالمية
                      </span>
                    </div>
                    <textarea
                      rows={4}
                      value={replyText}
                      onChange={(e) => setReplyText(e.target.value)}
                      placeholder="راجع أو عدّل الرد هنا قبل الإرسال..."
                      className="pharos-input w-full rounded-2xl p-3 leading-relaxed"
                    />
                    {(() => {
                      const meta = computeMetaWindowBadge(detail.summary, nowMs);
                      if (!meta?.expired) return null;
                      return (
                        <div className="flex items-start gap-2 rounded-xl border border-red-500/40 bg-red-500/12 p-3 text-[11px] text-red-300">
                          <ShieldAlert className="mt-0.5 h-4 w-4 shrink-0 text-red-400" />
                          <span>
                            انتهت نافذة الـ 24 ساعة الخاصة بـ Meta ({detail.summary.platform}). يُمنع الإرسال المباشر الآلي لحماية حساب الصفحة من الحظر — يمكنك تسجيل متابعة يدوية أو انتظار رسالة جديدة من العميل لإعادة فتح النافذة.
                          </span>
                        </div>
                      );
                    })()}
                    <div className="flex flex-wrap gap-2">
                      {detail.summary.platform === 'Email' && (
                        <button
                          onClick={() => handleSendReply(false)}
                          disabled={busy || !replyText.trim()}
                          className="flex items-center gap-1.5 rounded-xl bg-emerald-500 px-4 py-2 font-extrabold text-[#11100E] shadow transition hover:brightness-110 disabled:opacity-50"
                        >
                          <Send className="h-3.5 w-3.5" />
                          <span>إرسال الرد بالإيميل الآن</span>
                        </button>
                      )}
                      {(detail.summary.platform === 'Facebook' || detail.summary.platform === 'Instagram') && (
                        <button
                          onClick={() => handleSendReply(false)}
                          disabled={busy || !replyText.trim() || Boolean(computeMetaWindowBadge(detail.summary, nowMs)?.expired)}
                          className="flex items-center gap-1.5 rounded-xl bg-emerald-500 px-4 py-2 font-extrabold text-[#11100E] shadow transition hover:brightness-110 disabled:opacity-45"
                        >
                          <Send className="h-3.5 w-3.5" />
                          <span>إرسال رد {detail.summary.platform} عبر Composio</span>
                        </button>
                      )}
                      <button
                        onClick={() => handleSendReply(true)}
                        disabled={busy || !replyText.trim()}
                        className="glass-pill flex items-center gap-1.5 rounded-xl px-4 py-2 font-bold disabled:opacity-50"
                      >
                        <CheckCircle2 className="h-3.5 w-3.5 text-[var(--amber-ink)]" />
                        <span>تسجيل كـ رد مُرسَل (واتساب/سوشيال يدوي)</span>
                      </button>
                    </div>
                  </div>
                </GlassCard>

                {/* Lead + Presentation Telemetry Sidebar */}
                <GlassCard className="space-y-3.5 p-4 text-xs lg:col-span-4">
                  <div className="flex items-center gap-2 font-extrabold">
                    <UserCheck className="h-4 w-4 text-[var(--amber-ink)]" />
                    <span>سياق العميل والعرض التقديمي</span>
                  </div>

                  {!detail.leadContext ? (
                    <div className="rounded-xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3 text-[11px] text-[var(--text-muted)]">
                      محادثة غير مربوطة بـ Lead مسجل مسبقاً.
                    </div>
                  ) : (
                    <>
                      <div className="rounded-xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3">
                        <div className="text-sm font-extrabold">{detail.leadContext.businessName}</div>
                        <div className="mt-0.5 text-[11px] text-[var(--text-secondary)]">
                          {detail.leadContext.industry} · {detail.leadContext.city}
                        </div>
                        <div className="mt-2 flex items-center justify-between text-[11px]">
                          <span>المرحلة: <strong>{detail.leadContext.stage}</strong></span>
                          {detail.leadContext.currentScore !== null && (
                            <span className="ltr-value rounded-md bg-[var(--pharos-amber-soft)] px-2 py-0.5 font-extrabold text-[var(--amber-ink)]">
                              {detail.leadContext.currentScore}%
                            </span>
                          )}
                        </div>
                      </div>

                      {/* Presentation View Telemetry */}
                      <div className="rounded-xl border border-[var(--ai-cyan)]/35 bg-[var(--ai-cyan)]/10 p-3">
                        <div className="flex items-center gap-1.5 font-extrabold text-[var(--ai-ink)]">
                          <Eye className="h-3.5 w-3.5" />
                          <span>مشاهدات العرض التفاعلي</span>
                        </div>
                        {detail.leadContext.latestPresentationTitle ? (
                          <div className="mt-1.5 space-y-1 text-[11px]">
                            <div className="font-bold">{detail.leadContext.latestPresentationTitle}</div>
                            <div className="flex justify-between text-[var(--text-secondary)]">
                              <span>عدد المشاهدات:</span>
                              <strong className="ltr-value">{detail.leadContext.presentationViewCount}</strong>
                            </div>
                            <div className="flex justify-between text-[var(--text-secondary)]">
                              <span>أقصى شريحة وصل إليها:</span>
                              <strong className="ltr-value">{detail.leadContext.presentationMaxSlideReached} / 8</strong>
                            </div>
                          </div>
                        ) : (
                          <div className="mt-1 text-[11px] text-[var(--text-muted)]">لا يوجد عرض تقديمي مُنشأ لهذا العميل بعد.</div>
                        )}
                      </div>

                      {/* Contacts */}
                      {detail.leadContext.contactSummary.length > 0 && (
                        <div className="space-y-1">
                          <div className="text-[11px] font-bold text-[var(--text-muted)]">بيانات التواصل</div>
                          {detail.leadContext.contactSummary.map((c) => (
                            <div key={c} className="ltr-value truncate rounded-lg bg-[var(--glass-surface-subtle)] px-2.5 py-1.5 text-[11px]">
                              {c}
                            </div>
                          ))}
                        </div>
                      )}

                      {/* Links */}
                      {detail.leadContext.links.length > 0 && (
                        <div className="space-y-1">
                          <div className="text-[11px] font-bold text-[var(--text-muted)]">الروابط المباشرة</div>
                          <div className="flex flex-wrap gap-1.5">
                            {detail.leadContext.links.map((lk) => (
                              <a
                                key={`${lk.key}-${lk.value}`}
                                href={lk.value}
                                target="_blank"
                                rel="noreferrer"
                                className="glass-pill flex items-center gap-1 rounded-lg px-2.5 py-1 text-[10px] font-bold"
                              >
                                <ExternalLink className="h-3 w-3 text-[var(--amber-ink)]" />
                                {lk.key}
                              </a>
                            ))}
                          </div>
                        </div>
                      )}
                    </>
                  )}
                </GlassCard>
              </div>
            )}
          </div>
        </div>
      )}

      {/* Modal: Record / Test Inbound Reply */}
      {showIngest && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/65 p-4 backdrop-blur-sm">
          <GlassCard strong className="w-full max-w-lg space-y-4 p-6">
            <div className="flex items-center justify-between">
              <h3 className="text-base font-extrabold">تسجيل رد وارد (واتساب / إيميل / تجربة AI Triage)</h3>
              <button onClick={() => setShowIngest(false)} className="rounded-lg p-1 hover:bg-[var(--glass-surface-subtle)]">
                <X className="h-4 w-4" />
              </button>
            </div>
            <form onSubmit={handleIngestInbound} className="space-y-3 text-xs">
              <div className="grid grid-cols-2 gap-2.5">
                <div>
                  <label className="mb-1 block font-bold text-[var(--text-secondary)]">المشروع</label>
                  <select value={ingestWs} onChange={(e) => setIngestWs(e.target.value)} className="pharos-input w-full rounded-xl px-3 py-2">
                    {workspaces.map((ws) => (
                      <option key={ws.id} value={ws.slug}>{ws.nameAr}</option>
                    ))}
                  </select>
                </div>
                <div>
                  <label className="mb-1 block font-bold text-[var(--text-secondary)]">المنصة</label>
                  <select value={ingestPlatform} onChange={(e) => setIngestPlatform(e.target.value)} className="pharos-input w-full rounded-xl px-3 py-2">
                    <option value="Email">Email</option>
                    <option value="Facebook">Facebook (نافذة 24 ساعة Meta)</option>
                    <option value="Instagram">Instagram (نافذة 24 ساعة Meta)</option>
                    <option value="WhatsAppAssisted">WhatsApp</option>
                    <option value="LinkedInAssisted">LinkedIn</option>
                  </select>
                </div>
              </div>
              <div className="grid grid-cols-2 gap-2.5">
                <div>
                  <label className="mb-1 block font-bold text-[var(--text-secondary)]">إيميل أو رقم العميل *</label>
                  <input
                    required
                    value={ingestSender}
                    onChange={(e) => setIngestSender(e.target.value)}
                    placeholder="client@company.eg أو +2010..."
                    className="pharos-input ltr-value w-full rounded-xl px-3 py-2"
                  />
                </div>
                <div>
                  <label className="mb-1 block font-bold text-[var(--text-secondary)]">اسم العميل / المعمل / الملعب</label>
                  <input
                    value={ingestName}
                    onChange={(e) => setIngestName(e.target.value)}
                    placeholder="معمل الدلتا للأسنان"
                    className="pharos-input w-full rounded-xl px-3 py-2"
                  />
                </div>
              </div>
              <div>
                <label className="mb-1 block font-bold text-[var(--text-secondary)]">الموضوع</label>
                <input
                  value={ingestSubject}
                  onChange={(e) => setIngestSubject(e.target.value)}
                  className="pharos-input w-full rounded-xl px-3 py-2"
                />
              </div>
              <div>
                <label className="mb-1 block font-bold text-[var(--text-secondary)]">نص رد العميل *</label>
                <textarea
                  required
                  rows={4}
                  value={ingestBody}
                  onChange={(e) => setIngestBody(e.target.value)}
                  placeholder="مثال: مهتمين جداً بتجربة النظام، ممكن نعرف الأسعار ونرتب مكالمة بكرة؟"
                  className="pharos-input w-full rounded-xl p-3"
                />
              </div>
              <div className="flex justify-end gap-2 pt-2">
                <button type="button" onClick={() => setShowIngest(false)} className="glass-pill rounded-xl px-4 py-2 font-bold">
                  إلغاء
                </button>
                <button
                  type="submit"
                  disabled={busy}
                  className="flex items-center gap-1.5 rounded-xl bg-[var(--pharos-amber)] px-4 py-2 font-extrabold text-[#11100E] disabled:opacity-60"
                >
                  {ingestPlatform === 'Email' ? <Mail className="h-3.5 w-3.5" /> : <MessageCircle className="h-3.5 w-3.5" />}
                  <span>حفظ وتشغيل التصنيف الذكي</span>
                </button>
              </div>
            </form>
          </GlassCard>
        </div>
      )}
    </div>
  );
}
