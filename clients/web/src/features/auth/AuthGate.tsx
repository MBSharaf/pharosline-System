import { useState, type FormEvent } from 'react';
import { motion } from 'motion/react';
import { Lock, ShieldCheck, Sparkles, KeyRound, AlertTriangle } from 'lucide-react';
import { api, ApiError, type AuthBootstrap, type OwnerProfile } from '../../lib/api';

interface AuthGateProps {
  bootstrap: AuthBootstrap;
  onAuthenticated: (profile: OwnerProfile) => void;
  onPendingTotp: () => void;
}

export function AuthGate({ bootstrap, onAuthenticated, onPendingTotp }: AuthGateProps) {
  const [email, setEmail] = useState('pharosline.agency@gmail.com');
  const [displayName, setDisplayName] = useState('مؤسس PHAROSLINE');
  const [password, setPassword] = useState('');
  const [totpCode, setTotpCode] = useState('');
  const [setupToken, setSetupToken] = useState('');
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function handleSetup(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setLoading(true);
    try {
      const profile = await api.setupOwner({ email, displayName, password, setupToken: setupToken || undefined });
      onAuthenticated(profile);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر إعداد الحساب.');
    } finally {
      setLoading(false);
    }
  }

  async function handleLogin(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setLoading(true);
    try {
      const res = await api.login({ email, password });
      if (res.requiresTotp) {
        onPendingTotp();
      } else if (res.user) {
        onAuthenticated(res.user);
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'فشل تسجيل الدخول.');
    } finally {
      setLoading(false);
    }
  }

  async function handleTotp(e: FormEvent) {
    e.preventDefault();
    setError(null);
    setLoading(true);
    try {
      const res = await api.verifyTotpLogin(totpCode);
      onAuthenticated(res.user);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'رمز التحقق غير صحيح.');
    } finally {
      setLoading(false);
    }
  }

  return (
    <div className="pharos-canvas flex min-h-screen items-center justify-center p-4">
      <motion.div
        initial={{ opacity: 0, scale: 0.97, y: 12 }}
        animate={{ opacity: 1, scale: 1, y: 0 }}
        transition={{ duration: 0.35, ease: [0.22, 1, 0.36, 1] }}
        className="glass-panel-strong relative w-full max-w-md overflow-hidden rounded-[2rem] p-7 sm:p-9"
      >
        <div
          aria-hidden="true"
          className="pointer-events-none absolute -top-20 -end-20 h-44 w-44 rounded-full opacity-25 blur-3xl"
          style={{ background: 'var(--pharos-amber)' }}
        />

        <div className="mb-7 flex flex-col items-center text-center">
          <div className="mb-4 flex h-16 w-16 items-center justify-center rounded-2xl border border-[var(--glass-border)] bg-[var(--pharos-cream)] p-2.5 shadow-lg">
            <img src="/assets/pharosline-logo.png" alt="PHAROSLINE" className="h-full w-full object-contain" />
          </div>
          <h1 className="font-en text-2xl font-bold tracking-tight">PHAROSLINE Dashboards</h1>
          <p className="mt-1.5 text-sm text-[var(--text-secondary)]">
            {bootstrap.needsInitialSetup
              ? 'إعداد حساب المالك لأول مرة — نظام تشغيل الوكالة الذكي ($0 Stack)'
              : bootstrap.pendingTotp
                ? 'أدخل رمز التحقق بخطوتين (6 أرقام من تطبيق المصادقة)'
                : 'تسجيل الدخول الآمن لمركز قيادة الوكالة'}
          </p>
        </div>

        {error && (
          <div className="mb-5 flex items-start gap-2.5 rounded-2xl border border-red-500/30 bg-red-500/10 p-3.5 text-sm text-red-300">
            <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-red-400" />
            <span>{error}</span>
          </div>
        )}

        {bootstrap.pendingTotp ? (
          <form onSubmit={handleTotp} className="space-y-4">
            <div>
              <label className="mb-1.5 block text-xs font-semibold text-[var(--text-secondary)]">
                رمز التحقق (TOTP 6 Digits)
              </label>
              <input
                type="text"
                inputMode="numeric"
                maxLength={6}
                required
                value={totpCode}
                onChange={(e) => setTotpCode(e.target.value)}
                placeholder="123456"
                className="pharos-input ltr-value w-full rounded-2xl px-4 py-3 text-center text-xl font-bold tracking-[0.4em]"
              />
            </div>
            <button
              type="submit"
              disabled={loading}
              className="flex w-full items-center justify-center gap-2 rounded-2xl bg-[var(--pharos-amber)] px-5 py-3.5 text-sm font-bold text-[#121110] shadow-lg transition hover:brightness-110 disabled:opacity-60"
            >
              <ShieldCheck className="h-4 w-4" />
              {loading ? 'جاري التحقق...' : 'تأكيد الدخول الآمن'}
            </button>
          </form>
        ) : bootstrap.needsInitialSetup ? (
          <form onSubmit={handleSetup} className="space-y-4">
            {bootstrap.setupTokenRequired && (
              <div>
                <label htmlFor="setup-token" className="mb-1.5 block text-xs font-semibold text-[var(--text-secondary)]">
                  كود الإعداد (من إعدادات السيرفر)
                </label>
                <input
                  id="setup-token"
                  type="password"
                  required
                  autoComplete="off"
                  value={setupToken}
                  onChange={(e) => setSetupToken(e.target.value)}
                  className="pharos-input ltr-value w-full rounded-2xl px-4 py-3 text-sm"
                />
              </div>
            )}
            <div>
              <label className="mb-1.5 block text-xs font-semibold text-[var(--text-secondary)]">الاسم الظاهر</label>
              <input
                type="text"
                required
                value={displayName}
                onChange={(e) => setDisplayName(e.target.value)}
                className="pharos-input w-full rounded-2xl px-4 py-3 text-sm"
              />
            </div>
            <div>
              <label className="mb-1.5 block text-xs font-semibold text-[var(--text-secondary)]">الإيميل الرسمي</label>
              <input
                type="email"
                required
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                className="pharos-input ltr-value w-full rounded-2xl px-4 py-3 text-sm"
              />
            </div>
            <div>
              <label className="mb-1.5 block text-xs font-semibold text-[var(--text-secondary)]">
                كلمة مرور قوية (10 أحرف فأكثر)
              </label>
              <input
                type="password"
                required
                minLength={10}
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                placeholder="••••••••••••"
                className="pharos-input ltr-value w-full rounded-2xl px-4 py-3 text-sm"
              />
            </div>
            <button
              type="submit"
              disabled={loading}
              className="flex w-full items-center justify-center gap-2 rounded-2xl bg-[var(--pharos-amber)] px-5 py-3.5 text-sm font-bold text-[#121110] shadow-lg transition hover:brightness-110 disabled:opacity-60"
            >
              <Sparkles className="h-4 w-4" />
              {loading ? 'جاري التهيئة...' : 'إنشاء حساب المالك وتشغيل النظام'}
            </button>
          </form>
        ) : (
          <form onSubmit={handleLogin} className="space-y-4">
            <div>
              <label className="mb-1.5 block text-xs font-semibold text-[var(--text-secondary)]">البريد الإلكتروني</label>
              <input
                type="email"
                required
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                className="pharos-input ltr-value w-full rounded-2xl px-4 py-3 text-sm"
              />
            </div>
            <div>
              <label className="mb-1.5 block text-xs font-semibold text-[var(--text-secondary)]">كلمة المرور</label>
              <input
                type="password"
                required
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                placeholder="••••••••••••"
                className="pharos-input ltr-value w-full rounded-2xl px-4 py-3 text-sm"
              />
            </div>
            <button
              type="submit"
              disabled={loading}
              className="flex w-full items-center justify-center gap-2 rounded-2xl bg-[var(--pharos-amber)] px-5 py-3.5 text-sm font-bold text-[#121110] shadow-lg transition hover:brightness-110 disabled:opacity-60"
            >
              <Lock className="h-4 w-4" />
              {loading ? 'جاري الدخول...' : 'دخول إلى لوحة القيادة'}
            </button>
          </form>
        )}

        <div className="mt-6 flex items-center justify-center gap-2 border-t border-[var(--glass-border)] pt-4 text-[11px] text-[var(--text-muted)]">
          <KeyRound className="h-3.5 w-3.5 text-[var(--pharos-amber)]" />
          <span>HttpOnly Cookie · CSRF · TOTP 2FA · Data Protection Vault</span>
        </div>
      </motion.div>
    </div>
  );
}
