import { useEffect, useState } from 'react';
import { Archive, Check, ExternalLink, Globe, Mail, MessageCircle, Phone, Sparkles, UserCheck, X } from 'lucide-react';
import { Skeleton } from '../../components/motion/Skeleton';
import { GlassCard, StatusBadge } from '../../components/ui/GlassPrimitives';
import { api, ApiError, type PendingOwnerLead, type WorkspaceSummary } from '../../lib/api';

interface PendingDecisionsPageProps {
  workspaces: WorkspaceSummary[];
  onDecided: () => void;
}

export function PendingDecisionsPage({ workspaces, onDecided }: PendingDecisionsPageProps) {
  const [filterSlug, setFilterSlug] = useState('all');
  const [items, setItems] = useState<PendingOwnerLead[]>([]);
  const [selectedIds, setSelectedIds] = useState<Record<string, string[]>>({});
  const [rejectReasons, setRejectReasons] = useState<Record<string, string>>({});
  const [loading, setLoading] = useState(true);
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  async function load() {
    setLoading(true);
    try {
      setItems(await api.listPendingDecisions(filterSlug));
    } finally {
      setLoading(false);
    }
  }

  useEffect(() => {
    load();
  }, [filterSlug]);

  async function handleSingleDecision(item: PendingOwnerLead, decision: 'Approved' | 'Rejected' | 'Archived') {
    const at = items.indexOf(item);
    setError(null);
    // The card leaves at once; if the server says no, it comes back to its place
    setItems((all) => all.filter((other) => other.leadId !== item.leadId));
    try {
      await api.decidePendingLead(item.workspaceSlug, item.leadId, decision, rejectReasons[item.leadId]);
    } catch (err) {
      setItems((all) => [...all.slice(0, at), item, ...all.slice(at)]);
      setError(`القرار على «${item.businessName}» ما اتسجلش: ${err instanceof ApiError ? err.message : 'الاتصال وقع. جرّب تاني.'}`);
      return;
    }
    setNotice(
      decision === 'Approved'
        ? `تم قبول «${item.businessName}» ونقله إلى مرحلة Pitching.`
        : decision === 'Rejected'
          ? `تم رفض «${item.businessName}».`
          : `تمت أرشفة «${item.businessName}».`
    );
    await load();
    onDecided();
  }

  function toggleSelect(slug: string, leadId: string) {
    setSelectedIds((prev) => {
      const cur = prev[slug] ?? [];
      const exists = cur.includes(leadId);
      return { ...prev, [slug]: exists ? cur.filter((x) => x !== leadId) : [...cur, leadId] };
    });
  }

  async function handleBulk(decision: 'Approved' | 'Rejected' | 'Archived') {
    let total = 0;
    for (const [slug, ids] of Object.entries(selectedIds)) {
      if (ids.length === 0) continue;
      const res = await api.decidePendingBulk(slug, ids, decision, 'قرار جماعي من المالك');
      total += res.processedCount;
    }
    setSelectedIds({});
    setNotice(`تم تنفيذ القرار الجماعي (${decision}) على ${total} عميل بنجاح.`);
    await load();
    onDecided();
  }

  const totalSelected = Object.values(selectedIds).reduce((sum, arr) => sum + arr.length, 0);

  return (
    <div className="space-y-4">
      <GlassCard strong className="p-4">
        <div className="flex flex-col justify-between gap-4 sm:flex-row sm:items-center">
          <div>
            <div className="flex items-center gap-2 text-xs font-bold text-[var(--amber-ink)]">
              <UserCheck className="h-4 w-4" />
              <span>قائمة بانتظار قرار المالك (التقييم 50% فأقل)</span>
            </div>
            <h2 className="mt-1 text-xl font-extrabold">مراجعة الـ Leads منخفضة التقييم ({items.length})</h2>
            <p className="mt-1 text-xs text-[var(--text-secondary)]">
              كل عميل هنا حصل على 50% فأقل — راجع تفاصيله وروابطه المباشرة ثم قرر بنفسك (قبول للـ Pitching / رفض / أرشفة).
            </p>
          </div>

          <div className="flex flex-wrap gap-2">
            <button
              onClick={() => setFilterSlug('all')}
              className={`rounded-xl px-3 py-1.5 text-xs font-bold ${filterSlug === 'all' ? 'bg-[var(--pharos-amber)] text-[#11100E]' : 'glass-pill'}`}
            >
              الكل
            </button>
            {workspaces.map((ws) => (
              <button
                key={ws.id}
                onClick={() => setFilterSlug(ws.slug)}
                className={`rounded-xl px-3 py-1.5 text-xs font-bold ${filterSlug === ws.slug ? 'bg-[var(--pharos-amber)] text-[#11100E]' : 'glass-pill'}`}
              >
                {ws.nameEn}
              </button>
            ))}
          </div>
        </div>

        {totalSelected > 0 && (
          <div className="mt-4 flex flex-wrap items-center justify-between gap-2 rounded-2xl border border-[var(--pharos-amber)]/35 bg-[var(--pharos-amber-soft)] px-4 py-2.5 text-xs">
            <span className="font-bold">تم تحديد {totalSelected} عميل لقرار جماعي:</span>
            <div className="flex gap-2">
              <button onClick={() => handleBulk('Approved')} className="rounded-xl bg-emerald-500 px-3 py-1.5 font-bold text-[#11100E]">
                قبول المحدد
              </button>
              <button onClick={() => handleBulk('Rejected')} className="rounded-xl bg-red-500/80 px-3 py-1.5 font-bold text-white">
                رفض المحدد
              </button>
              <button onClick={() => handleBulk('Archived')} className="glass-pill rounded-xl px-3 py-1.5 font-bold">
                أرشفة المحدد
              </button>
            </div>
          </div>
        )}
      </GlassCard>

      {error && (
        <div role="alert" className="rounded-2xl border border-red-500/35 bg-red-500/10 px-4 py-3 text-xs font-bold text-red-400">
          {error}
        </div>
      )}
      {notice && (
        <div className="rounded-2xl border border-emerald-500/35 bg-emerald-500/12 px-4 py-3 text-xs font-bold text-emerald-400">
          {notice}
        </div>
      )}

      {loading && items.length === 0 ? (
        <Skeleton shape="cards" />
      ) : items.length === 0 ? (
        <GlassCard className="p-10 text-center">
          <Sparkles className="mx-auto h-10 w-10 text-[var(--amber-ink)]" />
          <h3 className="mt-3 text-xl font-extrabold">لا توجد Leads معلّقة لقرارك حالياً</h3>
          <p className="mt-1 text-xs text-[var(--text-secondary)]">
            عند تشغيل الوكلاء (`Run Leads`)، أي شركة تقييمها 50% فأقل ستظهر هنا تلقائياً مع كل روابطها وأسباب التقييم.
          </p>
        </GlassCard>
      ) : (
        <div className="grid grid-cols-1 gap-4 lg:grid-cols-2">
          {items.map((item) => {
            const isChecked = (selectedIds[item.workspaceSlug] ?? []).includes(item.leadId);
            return (
              <GlassCard key={item.leadId} accentColor={item.workspaceAccentHex} className="space-y-4 p-4 ps-6 text-xs">
                <div className="flex items-start justify-between gap-3">
                  <div className="flex items-start gap-2">
                    <input
                      type="checkbox"
                      checked={isChecked}
                      onChange={() => toggleSelect(item.workspaceSlug, item.leadId)}
                      className="mt-1 h-4 w-4 accent-[var(--pharos-amber)]"
                    />
                    <div>
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="ltr-value rounded-md bg-[var(--glass-surface-subtle)] px-2 py-0.5 text-xs font-bold">
                          {item.workspaceNameAr}
                        </span>
                        <StatusBadge status="Warning" label={`تقييم ${item.score}%`} />
                      </div>
                      <h3 className="mt-2 text-xl font-extrabold">{item.businessName}</h3>
                      <div className="text-xs text-[var(--text-secondary)]">
                        {item.industry} · {item.city}
                      </div>
                    </div>
                  </div>
                </div>

                {item.rationale && (
                  <div className="rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3">
                    <div className="font-bold text-[var(--amber-ink)]">
                      الخدمة المقترحة: {item.recommendedOfferName ?? '—'}
                    </div>
                    <p className="mt-1 text-xs text-[var(--text-secondary)]">{item.rationale}</p>
                  </div>
                )}

                {/* Score Criteria Chips */}
                <div className="flex flex-wrap gap-2">
                  {item.scoreBreakdown.map((sb) => (
                    <span key={sb.criterion} className="ltr-value rounded-lg border border-[var(--glass-border)] px-2 py-1 text-xs">
                      {sb.criterion}: <strong>{sb.rawScore}/5</strong>
                    </span>
                  ))}
                </div>

                {/* Clickable Contacts & Social Links */}
                <div className="flex flex-wrap gap-2">
                  {item.primaryEmail && (
                    <a
                      href={`mailto:${item.primaryEmail}`}
                      className="glass-pill flex items-center gap-1 rounded-xl px-2.5 py-1.5 text-xs font-bold"
                    >
                      <Mail className="h-3 w-3 text-[var(--amber-ink)]" />
                      <span className="ltr-value">{item.primaryEmail}</span>
                    </a>
                  )}
                  {item.primaryPhone && (
                    <>
                      <a
                        href={`tel:${item.primaryPhone}`}
                        className="glass-pill flex items-center gap-1 rounded-xl px-2.5 py-1.5 text-xs font-bold"
                      >
                        <Phone className="h-3 w-3 text-[var(--amber-ink)]" />
                        <span className="ltr-value">{item.primaryPhone}</span>
                      </a>
                      <a
                        href={`https://wa.me/${item.primaryPhone.replace(/[^\d]/g, '')}`}
                        target="_blank"
                        rel="noreferrer"
                        className="flex items-center gap-1 rounded-xl bg-emerald-500/15 px-2.5 py-1.5 text-xs font-bold text-emerald-400"
                      >
                        <MessageCircle className="h-3 w-3" />
                        واتساب
                      </a>
                    </>
                  )}
                  {item.links.map((lk) => (
                    <a
                      key={lk.id}
                      href={lk.url}
                      target="_blank"
                      rel="noreferrer"
                      className="glass-pill flex items-center gap-1 rounded-xl px-2.5 py-1.5 text-xs font-semibold"
                    >
                      <Globe className="h-3 w-3 text-[var(--amber-ink)]" />
                      {lk.label}
                      <ExternalLink className="h-2.5 w-2.5" />
                    </a>
                  ))}
                </div>

                {/* Decision Bar */}
                <div className="space-y-2 border-t border-[var(--glass-border)] pt-3">
                  <input
                    value={rejectReasons[item.leadId] ?? ''}
                    onChange={(e) => setRejectReasons((p) => ({ ...p, [item.leadId]: e.target.value }))}
                    placeholder="سبب الرفض أو ملاحظة (اختياري)..."
                    className="pharos-input w-full rounded-xl px-3 py-1.5 text-xs"
                  />
                  <div className="flex gap-2">
                    <button
                      onClick={() => handleSingleDecision(item, 'Approved')}
                      className="flex flex-1 items-center justify-center gap-1 rounded-xl bg-emerald-500 py-2 font-extrabold text-[#11100E]"
                    >
                      <Check className="h-3.5 w-3.5" />
                      قبول (Pitching)
                    </button>
                    <button
                      onClick={() => handleSingleDecision(item, 'Rejected')}
                      className="flex flex-1 items-center justify-center gap-1 rounded-xl border border-red-500/40 bg-red-500/15 py-2 font-bold text-red-400"
                    >
                      <X className="h-3.5 w-3.5" />
                      رفض
                    </button>
                    <button
                      onClick={() => handleSingleDecision(item, 'Archived')}
                      className="glass-pill flex items-center justify-center gap-1 rounded-xl px-3 py-2 font-bold"
                    >
                      <Archive className="h-3.5 w-3.5" />
                      أرشفة
                    </button>
                  </div>
                </div>
              </GlassCard>
            );
          })}
        </div>
      )}
    </div>
  );
}
