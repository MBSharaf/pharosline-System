import { useCallback, useEffect, useRef, useState } from 'react';
import { ChevronDown, CircleCheck, CirclePause, CirclePlay, ExternalLink, RefreshCw, Search, TriangleAlert } from 'lucide-react';
import { RollingNumber } from '../../components/motion/RollingNumber';
import { Skeleton } from '../../components/motion/Skeleton';
import { GlassCard } from '../../components/ui/GlassPrimitives';
import { api, ApiError, type CampaignLead, type EmailCampaign } from '../../lib/api';

const STATUS: Record<CampaignLead['status'], { label: string; tone: string }> = {
  Waiting: { label: 'لسه ما اتبعتش', tone: 'text-[var(--text-secondary)]' },
  Sending: { label: 'مش مؤكد إنها اتبعتت', tone: 'text-red-400' },
  Sent: { label: 'اتبعتت', tone: 'text-[var(--ai-ink)]' },
  FollowedUp: { label: 'اتبعتت المتابعة', tone: 'text-[var(--ai-ink)]' },
  Replied: { label: 'رد علينا', tone: 'text-emerald-400' },
  Bounced: { label: 'رجعت من غير ما توصل', tone: 'text-red-400' },
  Stopped: { label: 'طلب نوقف', tone: 'text-[var(--amber-ink)]' },
  Failed: { label: 'فشل الإرسال', tone: 'text-red-400' },
};
const FILTERS: { key: string; label: string; match: (l: CampaignLead) => boolean }[] = [
  { key: 'all', label: 'الكل', match: () => true },
  { key: 'review', label: 'مستني مراجعة', match: (l) => !l.isApproved && l.status === 'Waiting' },
  { key: 'ready', label: 'جاهز للإرسال', match: (l) => l.isApproved && l.status === 'Waiting' && l.email !== '' },
  { key: 'sent', label: 'اتبعتله', match: (l) => l.sentAt !== null },
  { key: 'replied', label: 'رد علينا', match: (l) => l.repliedAt !== null },
  { key: 'problem', label: 'محتاج تبص عليه', match: (l) => ['Failed', 'Sending', 'Bounced'].includes(l.status) || l.changedAfterApproval },
  { key: 'noemail', label: 'من غير إيميل', match: (l) => l.email === '' },
];
const RULES = [
  'بيتبعت بس لأصحاب القرار اللي حالتهم في الشيت «تمت المراجعة».',
  'لو حد عدّل الرسالة أو الإيميل بعد المراجعة، بتقف لحد ما تتراجع تاني.',
  '5 رسايل في اليوم بس. المتابعات محسوبة منهم.',
  'اللي ما يردش في 4 أيام بتروحله متابعة واحدة بس. اللي يرد أو يطلب نوقف ما بيتبعتلوش تاني.',
  'الإرسال من الأحد للخميس، من 10 الصبح لـ 5 العصر بتوقيت القاهرة، ورسالة واحدة كل 10 دقايق.',
  'بيشتغل من السيرفر، حتى لو اللابتوب مقفول.',
];

const when = (iso: string) => new Date(iso).toLocaleString('ar-EG-u-nu-latn', { weekday: 'short', day: 'numeric', month: 'short', hour: 'numeric', minute: '2-digit' });

function Tile({ value, label }: { value: string; label: string }) {
  return (
    <div className="glass-panel min-w-0 rounded-3xl p-4">
      <div className="figure text-xl"><RollingNumber value={value} /></div>
      <div className="mt-1 text-xs text-[var(--text-secondary)]">{label}</div>
    </div>
  );
}

function reviewText(lead: CampaignLead) {
  if (lead.changedAfterApproval) return { label: 'اتعدلت بعد المراجعة', tone: 'text-red-400' };
  if (lead.isApproved) return { label: 'تمت المراجعة', tone: 'text-emerald-400' };
  return { label: lead.review || 'لم تتم المراجعة', tone: 'text-[var(--amber-ink)]' };
}

function Person({ lead, busy, onRetry }: { lead: CampaignLead; busy: boolean; onRetry: (id: string) => void }) {
  const review = reviewText(lead);
  const status = STATUS[lead.status];
  return (
    <li>
      <details className="group py-3">
        <summary className="grid cursor-pointer list-none grid-cols-[1fr_auto] items-center gap-x-3 gap-y-1 text-sm sm:grid-cols-[4.5rem_minmax(0,1.2fr)_minmax(0,1.3fr)_9.5rem_9rem_auto]">
          <bdi className="figure hidden text-xs text-[var(--text-secondary)] sm:block">{lead.code}</bdi>
          <span className="min-w-0">
            <span className="block truncate font-bold">{lead.personName}</span>
            <span className="block truncate text-xs text-[var(--text-secondary)]">{lead.company}</span>
          </span>
          <bdi className="col-start-1 truncate text-end text-xs text-[var(--text-secondary)] sm:col-auto">{lead.email || 'من غير إيميل'}</bdi>
          <span className={`col-start-1 text-xs font-bold sm:col-auto ${review.tone}`}>{review.label}</span>
          <span className={`col-start-1 text-xs font-bold sm:col-auto ${status.tone}`}>{status.label}</span>
          <ChevronDown className="col-start-2 row-start-1 h-4 w-4 shrink-0 transition group-open:rotate-180 sm:col-auto sm:row-auto" />
        </summary>
        <div className="mt-3 grid gap-4 text-sm lg:grid-cols-[minmax(0,1fr)_16rem]">
          <div className="min-w-0 space-y-3">
            <div className="glass-panel rounded-2xl p-4">
              <h4 className="font-bold">{lead.subject}</h4>
              <p className="mt-2 text-sm leading-7 break-words whitespace-pre-wrap">{lead.body}</p>
            </div>
            <div className="glass-panel rounded-2xl p-4">
              <h4 className="text-xs font-bold text-[var(--text-secondary)]">المتابعة بعد 4 أيام</h4>
              <p className="mt-2 text-sm leading-7 break-words whitespace-pre-wrap">{lead.followUp || 'مفيش رسالة متابعة في الشيت، فمش هتتبعتله متابعة.'}</p>
            </div>
          </div>
          <dl className="space-y-2 text-xs text-[var(--text-secondary)]">
            <div>الكود: <bdi>{lead.code}</bdi></div>
            {lead.jobTitle && <div>الوظيفة: <bdi>{lead.jobTitle}</bdi></div>}
            <div>البلد: {lead.country}</div>
            {lead.emailStatus && <div>حالة الإيميل: {lead.emailStatus}</div>}
            {lead.phone && <div>تليفون الشركة: <bdi>{lead.phone}</bdi></div>}
            {lead.sentAt && <div>اتبعتت: {when(lead.sentAt)}</div>}
            {lead.followUpDueAt && lead.followUp && <div>ميعاد المتابعة: {when(lead.followUpDueAt)}</div>}
            {lead.followUpSentAt && <div>المتابعة اتبعتت: {when(lead.followUpSentAt)}</div>}
            {lead.repliedAt && <div>رد: {when(lead.repliedAt)}</div>}
            {lead.lastError && <div className="font-bold text-red-400">{lead.lastError}</div>}
            {[lead.linkedIn && { url: lead.linkedIn, name: 'LinkedIn' }, lead.website && { url: lead.website, name: 'موقع الشركة' }].map(
              (link) =>
                link && (
                  <a key={link.name} href={link.url} target="_blank" rel="noreferrer" className="flex min-h-9 items-center gap-2 font-bold text-[var(--ai-ink)]">
                    <ExternalLink className="h-3.5 w-3.5" /> {link.name}
                  </a>
                ),
            )}
            {(lead.status === 'Failed' || lead.status === 'Sending') && (
              <div>
                <p>بص في «المرسل» في الجيميل الأول. لو الرسالة مش هناك، جرّب تاني.</p>
                <button type="button" disabled={busy} onClick={() => onRetry(lead.id)} className="glass-pill mt-2 min-h-11 rounded-full px-4 text-xs font-bold">
                  ابعتها تاني
                </button>
              </div>
            )}
          </dl>
        </div>
      </details>
    </li>
  );
}

export function EmailCampaignPage({ slug }: { slug: string }) {
  const [data, setData] = useState<EmailCampaign | null>(null);
  const [busy, setBusy] = useState(false);
  const [confirming, setConfirming] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [country, setCountry] = useState('الكل');
  const [filter, setFilter] = useState('all');
  const [query, setQuery] = useState('');
  const onPage = useRef(true);

  const run = useCallback(async (work: () => Promise<EmailCampaign>) => {
    try {
      const next = await work();
      if (!onPage.current) return;
      setData(next);
      setError(null);
    } catch (err) {
      if (onPage.current) setError(err instanceof ApiError ? err.message : 'مقدرتش أجيب البيانات، جرّب تاني.');
    }
  }, []);

  useEffect(() => {
    onPage.current = true;
    void run(() => api.getEmailCampaign(slug));
    // The server reads the sheet every 5 minutes
    const timer = setInterval(() => {
      if (!document.hidden) void run(() => api.getEmailCampaign(slug));
    }, 60_000);
    return () => {
      onPage.current = false;
      clearInterval(timer);
    };
  }, [run, slug]);

  async function act(work: () => Promise<EmailCampaign>) {
    setBusy(true);
    await run(work);
    setBusy(false);
    setConfirming(false);
  }

  if (!data)
    return (
      error ? (
        <p role="alert" className="py-16 text-center text-sm text-[var(--text-secondary)]">{error}</p>
      ) : (
        <Skeleton shape="page" />
      )
    );

  const n = data.numbers;
  const words = query.trim().toLowerCase();
  const rule = FILTERS.find((f) => f.key === filter)!;
  const inCountry = data.leads.filter((l) => country === 'الكل' || l.country === country);
  const shown = inCountry.filter((l) => rule.match(l) && (words === '' || `${l.code} ${l.personName} ${l.company} ${l.email}`.toLowerCase().includes(words)));
  const countries = ['الكل', ...new Set(data.leads.map((l) => l.country))];
  const ready = data.blockers.length === 0;

  return (
    <div className="space-y-4">
      <GlassCard strong>
        <div className="flex flex-wrap items-start justify-between gap-4">
          <div className="min-w-0">
            <h1 className="flex items-center gap-2 text-xl">
              {data.isRunning ? <CirclePlay className="h-5 w-5 text-emerald-400" /> : <CirclePause className="h-5 w-5 text-[var(--amber-ink)]" />}
              {data.isRunning ? 'الإرسال شغال' : 'الإرسال مقفول'}
            </h1>
            <p className="mt-1 text-sm text-[var(--text-secondary)]">
              {data.isRunning ? 'السيرفر بيبعت لوحده في مواعيد الشغل.' : (data.stopReason ?? 'مفيش ولا رسالة هتتبعت لحد ما تشغّله بنفسك.')}
            </p>
          </div>
          <div className="flex flex-wrap gap-2">
            <button type="button" disabled={busy} onClick={() => void act(() => api.syncEmailCampaign(slug))} className="glass-pill inline-flex min-h-11 items-center gap-2 rounded-full px-4 text-xs font-bold disabled:opacity-60">
              <RefreshCw className={`h-4 w-4 ${busy ? 'animate-spin' : ''}`} /> اقرا الشيت دلوقتي
            </button>
            {data.isRunning ? (
              <button type="button" disabled={busy} onClick={() => void act(() => api.stopEmailCampaign(slug))} className="min-h-11 rounded-full bg-red-500 px-4 text-xs font-bold text-white disabled:opacity-60">
                وقّف الإرسال
              </button>
            ) : (
              <button type="button" disabled={busy || !ready} onClick={() => setConfirming(true)} className="min-h-11 rounded-full bg-[var(--solid)] px-4 text-xs font-bold text-[var(--on-solid)] disabled:opacity-50">
                شغّل الإرسال
              </button>
            )}
          </div>
        </div>

        {confirming && !data.isRunning && (
          <div role="alertdialog" aria-label="تأكيد تشغيل الإرسال" className="mt-4 rounded-2xl border border-[var(--glass-border)] p-4 text-sm">
            <p className="font-bold">السيرفر هيبدأ يبعت {n.readyToSend} رسالة متراجعة، {n.dailyLimit} في اليوم، من غير ما يسألك تاني. أشغّله؟</p>
            <div className="mt-3 flex gap-2">
              <button type="button" disabled={busy} onClick={() => void act(() => api.startEmailCampaign(slug))} className="min-h-11 rounded-full bg-[var(--solid)] px-4 text-xs font-bold text-[var(--on-solid)]">
                أيوه، ابدأ الإرسال
              </button>
              <button type="button" onClick={() => setConfirming(false)} className="glass-pill min-h-11 rounded-full px-4 text-xs font-bold">
                لأ
              </button>
            </div>
          </div>
        )}

        {data.blockers.length > 0 && (
          <div className="mt-4 rounded-2xl border border-[var(--glass-border)] p-4">
            <h2 className="flex items-center gap-2 text-sm font-bold">
              <TriangleAlert className="h-4 w-4 text-[var(--amber-ink)]" /> {data.isRunning ? 'الإرسال مستني الحاجات دي' : 'ناقص قبل التشغيل'}
            </h2>
            <ul className="mt-2 list-disc space-y-1 ps-5 text-sm text-[var(--text-secondary)]">
              {data.blockers.map((b) => (
                <li key={b.code}>{b.textAr}</li>
              ))}
            </ul>
          </div>
        )}
        {error && (
          <p role="alert" className="mt-4 rounded-2xl border border-red-500/35 bg-red-500/10 px-4 py-3 text-xs font-bold text-red-400">
            {error}
          </p>
        )}
      </GlassCard>

      <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
        <Tile value={`${n.sentToday} من ${n.dailyLimit}`} label="اتبعت النهاردة" />
        <Tile value={data.lastSentCode ?? '—'} label="آخر واحد وقف عنده" />
        <Tile value={data.next[0]?.code ?? '—'} label={data.next[0] ? `الجاي: ${data.next[0].company}` : 'مفيش حد في الدور'} />
        <Tile value={String(n.readyToSend)} label="متراجع وجاهز للإرسال" />
        <Tile value={String(n.sent)} label="رسالة اتبعتت من البداية" />
        <Tile value={String(n.followUpsSent)} label="متابعة اتبعتت" />
        <Tile value={String(n.replied)} label="رد وصل" />
        <Tile value={String(n.notReviewed)} label="لسه ما اتراجعش" />
      </div>

      <div className="grid gap-4 lg:grid-cols-2">
        <GlassCard>
          <h2 className="text-xl">تقرير فيروز</h2>
          <p className="mt-3 text-sm leading-7 whitespace-pre-line">{data.reportAr}</p>
          <p className="mt-3 text-xs text-[var(--text-secondary)]">بيوصلك إشعار بيه كل يوم 8:05 الصبح.</p>
        </GlassCard>
        <GlassCard>
          <h2 className="text-xl">التعليمات اللي السيستم ماشي عليها</h2>
          <ul className="mt-3 space-y-2 text-sm">
            {RULES.map((text) => (
              <li key={text} className="flex gap-2">
                <CircleCheck className="mt-0.5 h-4 w-4 shrink-0 text-emerald-400" /> {text}
              </li>
            ))}
          </ul>
        </GlassCard>
      </div>

      <GlassCard>
        <div className="flex flex-wrap items-end justify-between gap-3">
          <div>
            <h2 className="text-xl">
              {n.total} شخص في {n.companies} شركة
            </h2>
            <p className="mt-1 text-xs text-[var(--text-secondary)]">
              {data.sheetSource === null
                ? 'الشيت لسه ما اتقراش.'
                : data.sheetSource === 'file'
                  ? 'دي نسخة من الشيت، ومش بتتحدث لحد ما توصله بمفتاح Google.'
                  : `الشيت اتقرا ${when(data.lastSyncAt!)}.`}
              {data.lastChangeAt && ` آخر تغيير ${when(data.lastChangeAt)}: ${data.lastChangeSummary}.`}
            </p>
            {data.lastSyncError && <p className="mt-1 text-xs font-bold text-red-400">{data.lastSyncError}</p>}
          </div>
          <label className="flex min-h-11 w-full items-center gap-2 rounded-full bg-[var(--panel-tint)] px-4 sm:w-72">
            <Search className="h-4 w-4 shrink-0" />
            <span className="sr-only">دوّر على شخص</span>
            <input value={query} onChange={(e) => setQuery(e.target.value)} placeholder="اسم، شركة، إيميل، أو كود" className="min-w-0 flex-1 bg-transparent text-sm outline-none" />
          </label>
        </div>

        <div className="mt-4 flex flex-wrap gap-2" role="group" aria-label="البلد">
          {countries.map((c) => (
            <button key={c} type="button" aria-pressed={country === c} onClick={() => setCountry(c)} className={`min-h-10 rounded-full px-4 text-xs font-bold ${country === c ? 'bg-[var(--solid)] text-[var(--on-solid)]' : 'glass-pill'}`}>
              {c} {c === 'الكل' ? data.leads.length : data.leads.filter((l) => l.country === c).length}
            </button>
          ))}
        </div>
        <div className="mt-2 flex flex-wrap gap-2" role="group" aria-label="الحالة">
          {FILTERS.map((f) => (
            <button key={f.key} type="button" aria-pressed={filter === f.key} onClick={() => setFilter(f.key)} className={`min-h-10 rounded-full px-4 text-xs font-bold ${filter === f.key ? 'bg-[var(--solid)] text-[var(--on-solid)]' : 'text-[var(--text-secondary)] hover:bg-[var(--glass-surface-subtle)]'}`}>
              {f.label} {inCountry.filter(f.match).length}
            </button>
          ))}
        </div>

        {shown.length === 0 ? (
          <p className="py-10 text-center text-sm text-[var(--text-secondary)]">{data.leads.length === 0 ? 'لسه مفيش ليدز. وصّل الشيت الأول.' : 'مفيش حد بالاختيارات دي.'}</p>
        ) : (
          <ul className="mt-3 divide-y divide-[var(--glass-border)]">
            {shown.map((lead) => (
              <Person key={lead.id} lead={lead} busy={busy} onRetry={(id) => void act(() => api.retryCampaignLead(slug, id))} />
            ))}
          </ul>
        )}
      </GlassCard>
    </div>
  );
}
