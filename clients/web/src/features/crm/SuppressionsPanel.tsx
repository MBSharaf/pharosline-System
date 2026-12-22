import { useEffect, useState, type FormEvent } from 'react';
import { Ban, ShieldCheck } from 'lucide-react';
import { GlassCard } from '../../components/ui/GlassPrimitives';
import { api, ApiError, type SuppressionItem } from '../../lib/api';

interface SuppressionsPanelProps {
  onChanged: () => void;
}

export function SuppressionsPanel({ onChanged }: SuppressionsPanelProps) {
  const [items, setItems] = useState<SuppressionItem[]>([]);
  const [channel, setChannel] = useState('Phone');
  const [value, setValue] = useState('');
  const [reason, setReason] = useState('طلب عدم التواصل (Opt-out)');
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  async function load() {
    setItems(await api.listSuppressions());
  }

  useEffect(() => {
    load();
  }, []);

  async function handleAdd(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      await api.addSuppression(channel, value, reason);
      setValue('');
      setNotice('تم تشفير القيمة بـ SHA-256 وإضافتها لقائمة المنع العالمية لجميع المشاريع الثلاثة.');
      await load();
      onChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر الإضافة.');
    }
  }

  return (
    <div className="grid grid-cols-1 gap-5 lg:grid-cols-12">
      <GlassCard strong className="lg:col-span-5">
        <div className="mb-4 flex items-center gap-2.5">
          <span className="flex h-9 w-9 items-center justify-center rounded-2xl bg-red-500/15 text-red-400">
            <Ban className="h-4 w-4" />
          </span>
          <div>
            <h2 className="text-base font-extrabold">قائمة المنع العالمية (Do-Not-Contact)</h2>
            <p className="text-[11px] text-[var(--text-muted)]">
              مشتركة بين PHAROSLINE وSuperMalaab وDentTag — تُخزِّن Hash فقط لحماية الخصوصية
            </p>
          </div>
        </div>

        {notice && (
          <div className="mb-3 rounded-xl border border-emerald-500/30 bg-emerald-500/10 p-3 text-xs text-emerald-300">
            {notice}
          </div>
        )}
        {error && (
          <div className="mb-3 rounded-xl border border-red-500/30 bg-red-500/10 p-3 text-xs text-red-300">{error}</div>
        )}

        <form onSubmit={handleAdd} className="space-y-3 text-xs">
          <select value={channel} onChange={(e) => setChannel(e.target.value)} className="pharos-input w-full rounded-xl px-3 py-2.5">
            <option value="Phone">رقم هاتف / موبايل (Phone)</option>
            <option value="WhatsApp">واتساب (WhatsApp)</option>
            <option value="Email">بريد إلكتروني (Email)</option>
          </select>
          <input
            required
            value={value}
            onChange={(e) => setValue(e.target.value)}
            placeholder={channel === 'Email' ? 'example@company.com' : '01017300040'}
            className="pharos-input ltr-value w-full rounded-xl px-3 py-2.5"
          />
          <input
            value={reason}
            onChange={(e) => setReason(e.target.value)}
            placeholder="سبب المنع"
            className="pharos-input w-full rounded-xl px-3 py-2.5"
          />
          <button type="submit" className="w-full rounded-2xl bg-red-500/90 py-3 font-bold text-white">
            حظر التواصل عالمياً عبر التلات مشاريع
          </button>
        </form>
      </GlassCard>

      <GlassCard className="lg:col-span-7">
        <h3 className="mb-3 flex items-center gap-2 text-base font-bold">
          <ShieldCheck className="h-4 w-4 text-emerald-400" />
          السجلات المحظورة ({items.length})
        </h3>
        {items.length === 0 ? (
          <div className="rounded-2xl border border-dashed border-[var(--glass-border)] p-8 text-center text-xs text-[var(--text-muted)]">
            قائمة المنع فارغة حالياً.
          </div>
        ) : (
          <div className="space-y-2 text-xs">
            {items.map((it) => (
              <div key={it.id} className="flex flex-wrap items-center justify-between gap-2 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3">
                <div>
                  <span className="ltr-value rounded bg-[var(--glass-surface-subtle)] px-2 py-0.5 text-[10px] font-bold">{it.channel}</span>
                  <span className="ms-2 font-semibold">{it.reason}</span>
                  <div className="ltr-value mt-1 font-mono text-[10px] text-[var(--text-muted)]">
                    SHA-256: {it.normalizedHash.slice(0, 24)}…
                  </div>
                </div>
                <span className="ltr-value text-[10px] text-[var(--text-muted)]">
                  {new Date(it.createdAt).toLocaleDateString('en-GB')}
                </span>
              </div>
            ))}
          </div>
        )}
      </GlassCard>
    </div>
  );
}
