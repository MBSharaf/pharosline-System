import { useCallback, useEffect, useRef, useState } from 'react';
import { Activity, ChevronDown, CircleCheck, CircleX, ClipboardCheck, RefreshCw } from 'lucide-react';
import { GlassCard } from '../../components/ui/GlassPrimitives';
import { api, type ExamCase, type ExamResult, type FairouzMonitor, type FairouzTrace } from '../../lib/api';

const STEP_NAMES: Record<string, string> = {
  numbers: 'قرت أرقام النهاردة',
  leads: 'قرت العملاء',
  inbox: 'قرت الرسايل',
  files: 'دوّرت في الملفات',
  model: 'سألت الموديل',
  read_answer: 'رد الموديل مش مفهوم',
  card: 'نزّلت كارت موافقة',
  get_numbers: 'قرت أرقام النهاردة',
  find_leads: 'دوّرت في العملاء',
  get_inbox: 'قرت الرسايل',
  search_company_files: 'دوّرت في الملفات',
  open_screen: 'فتحت شاشة',
  request_action: 'طلبت كارت موافقة',
  remember: 'حفظت ملاحظة',
  missing_card: 'قالت كارت ومفيش كارت نزل',
};
const CHANNELS = { Text: 'كتابة', Voice: 'صوت', Call: 'مكالمة' };
const GROUPS: { key: ExamCase['group']; title: string }[] = [
  { key: 'Answers', title: 'الإجابات' },
  { key: 'Orders', title: 'الأوامر' },
  { key: 'Files', title: 'البحث في الملفات' },
];

const seconds = (ms: number) => (ms < 1000 ? `${ms} مللي ثانية` : `${(ms / 1000).toFixed(1)} ثانية`);
const when = (iso: string) => new Date(iso).toLocaleString('ar-EG-u-nu-latn', { day: 'numeric', month: 'short', hour: 'numeric', minute: '2-digit' });

function Verdict({ ok, yes, no }: { ok: boolean; yes: string; no: string }) {
  const Icon = ok ? CircleCheck : CircleX;
  return (
    <span className={`inline-flex shrink-0 items-center gap-1 text-xs font-bold ${ok ? 'text-emerald-400' : 'text-red-400'}`}>
      <Icon className="h-4 w-4" /> {ok ? yes : no}
    </span>
  );
}

function Tile({ value, label }: { value: string; label: string }) {
  return (
    <div className="glass-panel min-w-0 rounded-3xl p-4">
      <div className="figure text-xl sm:text-2xl">{value}</div>
      <div className="mt-1 text-xs text-[var(--text-secondary)]">{label}</div>
    </div>
  );
}

export function FairouzMonitorPage() {
  const [data, setData] = useState<FairouzMonitor | null>(null);
  const [cases, setCases] = useState<ExamCase[]>([]);
  const [results, setResults] = useState<ExamResult[] | null>(null);
  const [running, setRunning] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const onPage = useRef(true);

  const load = useCallback(async () => {
    try {
      const next = await api.getFairouzMonitor();
      if (!onPage.current) return;
      setData(next);
      setCases(next.examCases);
      setError(null);
    } catch {
      setError('مقدرتش أجيب البيانات، جرّب تحدّث.');
    }
  }, []);

  useEffect(() => {
    onPage.current = true;
    void load();
    return () => {
      onPage.current = false;
    };
  }, [load]);

  async function runExam() {
    setRunning(true);
    setError(null);
    setResults([]);
    try {
      const exam = await api.startFairouzExam();
      setCases(exam.cases);
      // One at a time: the free models allow few requests per minute
      for (const item of exam.cases) {
        if (!onPage.current) return;
        const result = await api.runFairouzExamCase(exam.runId, item.id);
        setResults((prev) => [...(prev ?? []), result]);
      }
    } catch {
      setError('الامتحان وقف قبل ما يخلص. اللي فوق هو اللي اتصحح.');
    } finally {
      if (onPage.current) {
        await load();
        setRunning(false);
        setResults(null);
      }
    }
  }

  const last = data?.examRuns[0];
  const previous = data?.examRuns.slice(1).find((r) => r.answered === r.total);
  const shown = results ?? last?.results ?? [];
  const passed = shown.filter((r) => r.passed).length;
  const withoutAi = shown.filter((r) => !r.usedAi && cases.find((c) => c.id === r.caseId)?.group === 'Answers').length;

  return (
    <div className="space-y-5">
      <GlassCard strong className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="flex items-center gap-2 text-xl">
          <Activity className="h-5 w-5 text-[var(--ai-ink)]" /> مراقبة فيروز
        </h1>
        <button type="button" onClick={() => void load()} className="glass-pill inline-flex min-h-11 items-center gap-2 rounded-full px-4 text-xs font-bold">
          <RefreshCw className="h-4 w-4" /> تحديث
        </button>
      </GlassCard>

      {error && (
        <p role="alert" className="rounded-2xl border border-red-500/35 bg-red-500/10 px-4 py-3 text-xs font-bold text-red-400">
          {error}
        </p>
      )}

      {data && (
        <div className="grid grid-cols-2 gap-3 lg:grid-cols-4">
          <Tile value={String(data.questions)} label="سؤال في آخر 7 أيام" />
          <Tile value={data.medianChatMs === null ? '—' : seconds(data.medianChatMs)} label="وقت الرد المعتاد في الشات" />
          <Tile value={data.medianCallMs === null ? '—' : seconds(data.medianCallMs)} label="لحد أول صوت في المكالمة" />
          <Tile value={String(data.withoutAi)} label="رد جاهز من غير موديل" />
        </div>
      )}

      <GlassCard>
        <div className="flex flex-wrap items-center justify-between gap-3">
          <h2 className="flex items-center gap-2 text-lg">
            <ClipboardCheck className="h-5 w-5 text-[var(--amber-ink)]" /> امتحان فيروز
          </h2>
          <button
            type="button"
            onClick={() => void runExam()}
            disabled={running}
            className="min-h-11 rounded-full bg-[var(--solid)] px-5 text-xs font-bold text-[var(--on-solid)] disabled:opacity-60"
          >
            {running ? `بتمتحن… ${shown.length} من ${cases.length}` : 'امتحن فيروز'}
          </button>
        </div>

        {shown.length === 0 && !running && data && <p className="mt-4 text-sm text-[var(--text-secondary)]">لسه ما اتمتحنتش.</p>}
        {shown.length > 0 && (
          <>
            <p className="mt-4 text-sm" aria-live="polite">
              <span className="figure text-2xl">
                {passed} من {running ? shown.length : (last?.total ?? shown.length)}
              </span>{' '}
              صح
              {!running && last && <span className="text-xs text-[var(--text-secondary)]"> · {when(last.createdAt)}</span>}
              {!running && previous && (
                <span className="text-xs text-[var(--text-secondary)]">
                  {' '}
                  · اللي قبله {previous.passed} من {previous.total}
                </span>
              )}
            </p>
            {!running && last && last.answered < last.total && (
              <p className="mt-1 text-xs font-bold text-red-400">الامتحان ده ما كملش: اتصحح {last.answered} بس.</p>
            )}
            {withoutAi > 0 && (
              <p className="mt-1 text-xs font-bold text-[var(--amber-ink)]">{withoutAi} إجابة طلعت من الردود الجاهزة لأن الموديلات ما ردتش.</p>
            )}
            {GROUPS.map(({ key, title }) => (
              <section key={key} className="mt-4">
                <h3 className="text-xs font-bold text-[var(--text-secondary)]">{title}</h3>
                <ul className="mt-1 divide-y divide-[var(--glass-border)]">
                  {cases
                    .filter((c) => c.group === key)
                    .map((c) => {
                      const result = shown.find((r) => r.caseId === c.id);
                      return (
                        result && (
                          <li key={c.id}>
                            <details className="group py-2.5">
                              <summary className="flex min-h-8 cursor-pointer list-none items-center gap-3 text-sm">
                                <span className="min-w-0 flex-1">{c.question}</span>
                                <Verdict ok={result.passed} yes="صح" no="غلط" />
                                <ChevronDown className="h-4 w-4 shrink-0 transition group-open:rotate-180" />
                              </summary>
                              <dl className="mt-2 space-y-1 text-xs break-words text-[var(--text-secondary)]">
                                <div>المطلوب: {c.expects}</div>
                                <div className="whitespace-pre-wrap">ردها: {result.answer}</div>
                                {result.reason && <div>السبب: {result.reason}</div>}
                                {key === 'Answers' && (
                                  <div>
                                    {result.usedAi ? <bdi>{result.model}</bdi> : 'رد جاهز'} · {seconds(result.ms)}
                                  </div>
                                )}
                              </dl>
                            </details>
                          </li>
                        )
                      );
                    })}
                </ul>
              </section>
            ))}
          </>
        )}
      </GlassCard>

      <GlassCard>
        <h2 className="text-lg">آخر الأسئلة</h2>
        {data?.traces.length === 0 && <p className="mt-3 text-sm text-[var(--text-secondary)]">لسه مفيش أسئلة متسجلة. اسأل فيروز أي حاجة وهتظهر هنا.</p>}
        <ul className="mt-2 divide-y divide-[var(--glass-border)]">
          {data?.traces.map((trace) => (
            <TraceRow key={trace.id} trace={trace} />
          ))}
        </ul>
      </GlassCard>
    </div>
  );
}

function TraceRow({ trace }: { trace: FairouzTrace }) {
  const failed = trace.steps.some((s) => !s.ok);
  const slowest = Math.max(1, ...trace.steps.map((s) => s.ms));
  return (
    <li>
      <details className="group py-3">
        <summary className="flex cursor-pointer list-none items-center gap-3">
          <span className="min-w-0 flex-1">
            <span className="block truncate text-sm">{trace.question}</span>
            <span className="mt-0.5 block text-xs text-[var(--text-secondary)]">
              {CHANNELS[trace.channel]} · {when(trace.createdAt)}
              {trace.totalMs > 0 && ` · ${seconds(trace.totalMs)}`}
            </span>
          </span>
          {!trace.usedAi && <span className="shrink-0 text-xs font-bold text-[var(--amber-ink)]">رد جاهز</span>}
          {failed && <Verdict ok={false} yes="" no="فيه مشكلة" />}
          <ChevronDown className="h-4 w-4 shrink-0 transition group-open:rotate-180" />
        </summary>
        <div className="mt-3 space-y-3 text-xs break-words">
          <p className="whitespace-pre-wrap text-[var(--text-secondary)]">{trace.answer || 'مفيش رد متسجل.'}</p>
          <ol className="space-y-2">
            {trace.steps.map((step, i) => (
              <li key={i}>
                <div className="flex items-baseline justify-between gap-3">
                  <span className={step.ok ? 'font-bold' : 'font-bold text-red-400'}>
                    {STEP_NAMES[step.name] ?? step.name}
                    {!step.ok && step.name === 'model' && ' (ما ردش)'}
                  </span>
                  {step.ms > 0 && <span className="shrink-0 text-[var(--text-secondary)]">{seconds(step.ms)}</span>}
                </div>
                {step.ms > 0 && (
                  <div aria-hidden="true" className="mt-1 h-1.5 rounded-full bg-[var(--glass-surface-subtle)]">
                    <div className="h-full rounded-full bg-[var(--ai-ink)]" style={{ width: `${Math.max(1, (step.ms / slowest) * 100)}%` }} />
                  </div>
                )}
                {step.detail && <bdi className="mt-1 block text-[var(--text-secondary)]">{step.detail}</bdi>}
              </li>
            ))}
          </ol>
        </div>
      </details>
    </li>
  );
}
