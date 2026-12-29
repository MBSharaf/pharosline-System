import { useEffect, useState, type FormEvent } from 'react';
import { AlertCircle, ArrowLeft, CheckCircle2, Clock, MessageSquarePlus, Trophy, X, XCircle } from 'lucide-react';
import { Sheet } from '../../components/motion/Sheet';
import { Skeleton } from '../../components/motion/Skeleton';
import { GlassCard, StatusBadge } from '../../components/ui/GlassPrimitives';
import { api, ApiError, type DealDetail, type DealSummary } from '../../lib/api';

interface DealsKanbanPanelProps {
  slug: string;
  accent: string;
  accentText: string;
  onDataChanged: () => void;
}

const STAGES: Array<{ key: string; labelAr: string; next?: string }> = [
  { key: 'New', labelAr: 'جديد (New)', next: 'Qualified' },
  { key: 'Qualified', labelAr: 'مؤهل (Qualified)', next: 'Contacted' },
  { key: 'Contacted', labelAr: 'تم التواصل', next: 'Replied' },
  { key: 'Replied', labelAr: 'رد العميل', next: 'Negotiation' },
  { key: 'Negotiation', labelAr: 'تفاوض (Negotiation)' },
  { key: 'ClosedWon', labelAr: 'صفقة رابحة (Won)' },
  { key: 'ClosedLost', labelAr: 'خاسرة (Lost)' },
];

export function DealsKanbanPanel({ slug, accent, accentText, onDataChanged }: DealsKanbanPanelProps) {
  const [deals, setDeals] = useState<DealSummary[]>([]);
  const [loading, setLoading] = useState(true);
  const [selectedDeal, setSelectedDeal] = useState<DealDetail | null>(null);
  const [closeModalDeal, setCloseModalDeal] = useState<{ deal: DealSummary; won: boolean } | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  // Close form
  const [closeIndustry, setCloseIndustry] = useState('');
  const [closeApproach, setCloseApproach] = useState('');
  const [closeBudget, setCloseBudget] = useState('');
  const [closeValue, setCloseValue] = useState('0');
  const [lossReason, setLossReason] = useState('');

  // Activity form
  const [actType, setActType] = useState('Call');
  const [actSummary, setActSummary] = useState('');

  async function loadDeals() {
    setLoading(true);
    try {
      setDeals(await api.listDeals(slug));
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر تحميل الصفقات.');
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    loadDeals();
  }, [slug]);

  async function handleMove(deal: DealSummary, nextStage: string) {
    const put = (stage: string) => setDeals((all) => all.map((item) => (item.id === deal.id ? { ...item, stage } : item)));
    setError(null);
    // The card moves at once; if the server says no, it goes back where it was
    put(nextStage);
    try {
      await api.moveDealStage(slug, deal.id, nextStage);
      await loadDeals();
      onDataChanged();
    } catch (err) {
      put(deal.stage);
      setError(err instanceof ApiError ? err.message : 'تعذر نقل المرحلة.');
    }
  }

  async function handleCloseSubmit(e: FormEvent) {
    e.preventDefault();
    if (!closeModalDeal) return;
    setError(null);
    try {
      await api.closeDeal(slug, closeModalDeal.deal.id, {
        won: closeModalDeal.won,
        industry: closeIndustry,
        persuasionApproach: closeApproach,
        budgetRange: closeBudget,
        finalValue: Number(closeValue) || 0,
        lossReason: closeModalDeal.won ? null : lossReason,
      });
      setCloseModalDeal(null);
      setNotice(
        closeModalDeal.won
          ? 'مبروك! تم إغلاق الصفقة بنجاح وحفظ بياناتها في ذاكرة التعلم الذاتي (ICP Learning).'
          : 'تم تسجيل إغلاق الصفقة وسبب الخسارة لتحسين الاستهداف مستقبلاً.'
      );
      await loadDeals();
      onDataChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر إغلاق الصفقة.');
    }
  }

  async function handleAddActivity(e: FormEvent) {
    e.preventDefault();
    if (!selectedDeal) return;
    await api.addDealActivity(slug, selectedDeal.summary.id, actType, actSummary);
    setActSummary('');
    setSelectedDeal(await api.getDealDetail(slug, selectedDeal.summary.id));
  }

  const openDeals = deals.filter((d) => d.stage !== 'ClosedWon' && d.stage !== 'ClosedLost');
  const openValue = openDeals.reduce((sum, d) => sum + d.value, 0);
  const wonValue = deals.filter((d) => d.stage === 'ClosedWon').reduce((sum, d) => sum + d.value, 0);
  const overdueCount = openDeals.filter((d) => d.isOverdue).length;

  return (
    <div className="space-y-4">
      <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
        <GlassCard className="p-4">
          <div className="text-xs text-[var(--text-secondary)]">قيمة الصفقات المفتوحة</div>
          <div className="ltr-value mt-1 text-4xl font-extrabold" style={{ color: accent }}>
            {openValue.toLocaleString('en-US')} EGP
          </div>
        </GlassCard>
        <GlassCard className="p-4">
          <div className="text-xs text-[var(--text-secondary)]">الصفقات المغلقة بنجاح (Closed Won)</div>
          <div className="ltr-value mt-1 text-4xl font-extrabold text-emerald-400">{wonValue.toLocaleString('en-US')} EGP</div>
        </GlassCard>
        <GlassCard className="p-4">
          <div className="text-xs text-[var(--text-secondary)]">متابعات متأخرة</div>
          <div className={`ltr-value mt-1 text-4xl font-extrabold ${overdueCount > 0 ? 'text-red-400' : 'text-emerald-400'}`}>
            {overdueCount}
          </div>
        </GlassCard>
      </div>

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

      {loading && deals.length === 0 ? (
        <Skeleton shape="board" />
      ) : (
        <div className="flex gap-3 overflow-x-auto pb-3">
          {STAGES.map((col) => {
            const colDeals = deals.filter((d) => d.stage === col.key);
            return (
              <div key={col.key} className="glass-panel min-w-[260px] flex-1 rounded-3xl p-4">
                <div className="mb-3 flex items-center justify-between border-b border-[var(--glass-border)] pb-2">
                  <span className="text-xs font-extrabold">{col.labelAr}</span>
                  <span className="ltr-value rounded-full bg-[var(--glass-surface-subtle)] px-2 py-0.5 text-xs font-bold">
                    {colDeals.length}
                  </span>
                </div>

                <div className="space-y-2">
                  {colDeals.length === 0 ? (
                    <div className="rounded-2xl border border-dashed border-[var(--glass-border)] py-6 text-center text-xs text-[var(--text-muted)]">
                      فارغة
                    </div>
                  ) : (
                    colDeals.map((d) => (
                      <div
                        key={d.id}
                        className="rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3 text-xs"
                      >
                        <button
                          onClick={async () => setSelectedDeal(await api.getDealDetail(slug, d.id))}
                          className="text-start font-bold hover:underline"
                        >
                          {d.title}
                        </button>
                        <div className="mt-1 text-xs text-[var(--text-secondary)]">{d.leadBusinessName}</div>
                        <div className="ltr-value mt-2 font-extrabold" style={{ color: accent }}>
                          {d.value.toLocaleString('en-US')} {d.currencyCode}
                        </div>

                        {d.nextAction && (
                          <div className={`mt-2 flex items-center gap-1 text-xs ${d.isOverdue ? 'text-red-400' : 'text-[var(--text-muted)]'}`}>
                            {d.isOverdue ? <AlertCircle className="h-3 w-3" /> : <Clock className="h-3 w-3" />}
                            <span>{d.nextAction}</span>
                          </div>
                        )}

                        {d.stage !== 'ClosedWon' && d.stage !== 'ClosedLost' && (
                          <div className="mt-3 flex flex-wrap gap-2 border-t border-[var(--glass-border)] pt-2">
                            {col.next && (
                              <button
                                onClick={() => handleMove(d, col.next!)}
                                className="glass-pill flex items-center gap-1 rounded-lg px-2 py-1 text-xs font-bold"
                              >
                                <ArrowLeft className="h-3 w-3" />
                                المرحلة التالية
                              </button>
                            )}
                            <button
                              onClick={() => {
                                setCloseValue(String(d.value));
                                setCloseModalDeal({ deal: d, won: true });
                              }}
                              className="flex items-center gap-1 rounded-lg bg-emerald-500/20 px-2 py-1 text-xs font-bold text-emerald-300"
                            >
                              <Trophy className="h-3 w-3" />
                              Won
                            </button>
                            <button
                              onClick={() => {
                                setCloseValue('0');
                                setCloseModalDeal({ deal: d, won: false });
                              }}
                              className="flex items-center gap-1 rounded-lg bg-red-500/15 px-2 py-1 text-xs font-bold text-red-300"
                            >
                              <XCircle className="h-3 w-3" />
                              Lost
                            </button>
                          </div>
                        )}
                      </div>
                    ))
                  )}
                </div>
              </div>
            );
          })}
        </div>
      )}

      {/* Close Deal Modal */}
      {closeModalDeal && (
        <Sheet label="إغلاق الصفقة" className="max-w-md" onClose={() => setCloseModalDeal(null)}>
          {(close) => (
          <>
            <div className="mb-4 flex items-center justify-between">
              <h3 className="text-xl font-extrabold">
                {closeModalDeal.won ? 'إغلاق صفقة رابحة (Closed Won)' : 'تسجيل خسارة صفقة (Closed Lost)'}
              </h3>
              <button onClick={close} className="glass-pill rounded-xl p-1.5">
                <X className="h-4 w-4" />
              </button>
            </div>
            <form onSubmit={handleCloseSubmit} className="space-y-3 text-xs">
              <input required value={closeIndustry} onChange={(e) => setCloseIndustry(e.target.value)} placeholder="القطاع (مثال: معامل أسنان، مطاعم) *" className="pharos-input w-full rounded-xl px-3 py-2.5" />
              {closeModalDeal.won ? (
                <>
                  <input required value={closeApproach} onChange={(e) => setCloseApproach(e.target.value)} placeholder="أسلوب الإقناع الذي نجح مع العميل *" className="pharos-input w-full rounded-xl px-3 py-2.5" />
                  <input value={closeBudget} onChange={(e) => setCloseBudget(e.target.value)} placeholder="نطاق الميزانية (مثال: 18–25 ألف ج)" className="pharos-input w-full rounded-xl px-3 py-2.5" />
                  <input type="number" value={closeValue} onChange={(e) => setCloseValue(e.target.value)} placeholder="القيمة النهائية (EGP)" className="pharos-input ltr-value w-full rounded-xl px-3 py-2.5" />
                </>
              ) : (
                <textarea required rows={3} value={lossReason} onChange={(e) => setLossReason(e.target.value)} placeholder="سبب الخسارة الدقيق *" className="pharos-input w-full rounded-xl p-3" />
              )}
              <button
                type="submit"
                className={`w-full rounded-2xl py-3 font-bold text-[#121110] ${closeModalDeal.won ? 'bg-emerald-400' : 'bg-red-400'}`}
              >
                تأكيد الإغلاق وحفظ بيانات التعلم
              </button>
            </form>
          </>
          )}
        </Sheet>
      )}

      {/* Deal Detail & Activities Drawer */}
      {selectedDeal && (
        <Sheet side label={selectedDeal.summary.title} className="text-xs" onClose={() => setSelectedDeal(null)}>
          {(close) => (
          <>
            <div className="flex items-start justify-between border-b border-[var(--glass-border)] pb-4">
              <div>
                <h3 className="text-xl font-extrabold">{selectedDeal.summary.title}</h3>
                <p className="mt-1 text-[var(--text-secondary)]">
                  {selectedDeal.summary.leadBusinessName} · <span className="ltr-value">{selectedDeal.summary.value.toLocaleString('en-US')} {selectedDeal.summary.currencyCode}</span>
                </p>
              </div>
              <button onClick={close} className="glass-pill rounded-xl p-1.5">
                <X className="h-4 w-4" />
              </button>
            </div>

            {selectedDeal.outcome && (
              <div className="mt-4 rounded-2xl border border-emerald-500/30 bg-emerald-500/10 p-4">
                <div className="flex items-center gap-2 font-bold">
                  <CheckCircle2 className="h-4 w-4 text-emerald-400" />
                  <span>نتيجة الإغلاق: {selectedDeal.outcome.result}</span>
                </div>
                <div className="mt-2 text-[var(--text-secondary)]">
                  القطاع: {selectedDeal.outcome.industry} · {selectedDeal.outcome.persuasionApproach || selectedDeal.outcome.lossReason}
                </div>
              </div>
            )}

            <form onSubmit={handleAddActivity} className="mt-4 space-y-2">
              <div className="font-bold">تسجيل تواصل أو ملاحظة جديدة</div>
              <div className="flex gap-2">
                <select value={actType} onChange={(e) => setActType(e.target.value)} className="pharos-input rounded-xl px-2.5 py-2">
                  <option value="Call">مكالمة</option>
                  <option value="WhatsApp">واتساب</option>
                  <option value="Meeting">اجتماع</option>
                  <option value="Email">إيميل</option>
                  <option value="Note">ملاحظة</option>
                </select>
                <input
                  required
                  value={actSummary}
                  onChange={(e) => setActSummary(e.target.value)}
                  placeholder="ماذا حدث مع العميل؟"
                  className="pharos-input flex-1 rounded-xl px-3 py-2"
                />
                <button type="submit" className="rounded-xl px-3 py-2 font-bold" style={{ backgroundColor: accent, color: accentText }}>
                  <MessageSquarePlus className="h-4 w-4" />
                </button>
              </div>
            </form>

            <div className="mt-4 space-y-2">
              <div className="font-bold">سجل الأنشطة ({selectedDeal.activities.length})</div>
              {selectedDeal.activities.map((a) => (
                <div key={a.id} className="rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3">
                  <div className="flex items-center justify-between">
                    <StatusBadge status="Ready" label={a.activityType} />
                    <span className="ltr-value text-xs text-[var(--text-muted)]">
                      {new Date(a.occurredAt).toLocaleString('en-GB', { hour12: false })}
                    </span>
                  </div>
                  <p className="mt-2 text-[var(--text-secondary)]">{a.summary}</p>
                </div>
              ))}
            </div>
          </>
          )}
        </Sheet>
      )}
    </div>
  );
}
