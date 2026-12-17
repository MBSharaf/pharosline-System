import { useEffect, useState } from 'react';
import { CheckCircle2, ShieldAlert } from 'lucide-react';
import { api, ApiError, type PublicUnsubscribeResult } from '../../lib/api';

export function PublicUnsubscribePage({ token }: { token: string }) {
  const [result, setResult] = useState<PublicUnsubscribeResult | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    api
      .unsubscribePublic(token)
      .then((res) => setResult(res))
      .catch((err) => setError(err instanceof ApiError ? err.message : 'رابط إلغاء الاشتراك غير صالح أو مستخدم سابقاً.'))
      .finally(() => setLoading(false));
  }, [token]);

  return (
    <div dir="rtl" className="pharos-canvas flex min-h-screen items-center justify-center p-4">
      <div className="glass-panel-strong w-full max-w-md rounded-[2rem] p-8 text-center shadow-2xl">
        <div className="mx-auto mb-4 flex h-14 w-14 items-center justify-center rounded-2xl bg-[var(--pharos-cream)] p-2.5 shadow">
          <img src="/assets/pharosline-logo.png" alt="PHAROSLINE" className="h-full w-full object-contain" />
        </div>

        {loading ? (
          <div className="text-sm font-bold text-[var(--text-secondary)]">جاري تنفيذ طلب إلغاء الاشتراك الفوري...</div>
        ) : result ? (
          <div className="space-y-3">
            <CheckCircle2 className="mx-auto h-10 w-10 text-emerald-400" />
            <h1 className="text-xl font-extrabold">تم إلغاء الاشتراك بنجاح</h1>
            <p className="text-xs leading-relaxed text-[var(--text-secondary)]">{result.messageAr}</p>
            <p className="ltr-value text-[11px] text-[var(--text-muted)]">
              RFC 8058 One-Click Opt-Out Applied Globally Across All PHAROSLINE Projects.
            </p>
          </div>
        ) : (
          <div className="space-y-3">
            <ShieldAlert className="mx-auto h-10 w-10 text-amber-400" />
            <h1 className="text-lg font-extrabold">تعذّر التحقق من الرابط</h1>
            <p className="text-xs text-[var(--text-secondary)]">{error}</p>
          </div>
        )}
      </div>
    </div>
  );
}
