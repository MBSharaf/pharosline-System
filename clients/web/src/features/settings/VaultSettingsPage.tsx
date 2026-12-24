import { useEffect, useState, type FormEvent } from 'react';
import { KeyRound, RefreshCw, Shield, ShieldCheck, Trash2, CheckCircle2 } from 'lucide-react';
import { GlassCard, StatusBadge } from '../../components/ui/GlassPrimitives';
import { PhoneAndClaudePanel } from './PhoneAndClaudePanel';
import { api, ApiError, type CredentialItem, type OwnerProfile, type WorkspaceSummary } from '../../lib/api';

interface VaultSettingsPageProps {
  user: OwnerProfile;
  workspaces: WorkspaceSummary[];
  onProfileUpdated: (user: OwnerProfile) => void;
  onVaultChanged: () => void;
}

const PROVIDERS = [
  { key: 'OllamaLocal', label: 'Ollama المحلي ($0 — بدون مفتاح)', requiresWorkspace: false, placeholder: 'http://127.0.0.1:11434/api/tags' },
  { key: 'GeminiFree', label: 'Google Gemini API — Free Tier ($0)', requiresWorkspace: false, placeholder: '' },
  { key: 'GroqFree', label: 'Groq API — Free Tier ($0)', requiresWorkspace: false, placeholder: '' },
  { key: 'SerperFree', label: 'Serper.dev Google Maps & Search — 2,500 مجاناً ($0)', requiresWorkspace: false, placeholder: '' },
  { key: 'TavilyFree', label: 'Tavily Search API — 1,000 بحث شهرياً مجاناً ($0)', requiresWorkspace: false, placeholder: '' },
  { key: 'OpenRouterFree', label: 'OpenRouter (:free Models — $0)', requiresWorkspace: false, placeholder: '' },
  { key: 'GitHubModelsFree', label: 'GitHub Models Free ($0)', requiresWorkspace: false, placeholder: '' },
  { key: 'Composio', label: 'Composio Hobby ($0 — مفتاح مستقل لكل مشروع)', requiresWorkspace: true, placeholder: '' },
  { key: 'GmailSmtp', label: 'Gmail App Password / SMTP ($0 — لكل مشروع)', requiresWorkspace: true, placeholder: 'pharosline.agency@gmail.com' },
  { key: 'GoogleSheet', label: 'شيت Google للتيم (قراءة بس — $0)', requiresWorkspace: true, placeholder: '' },
  { key: 'Sellbird', label: 'Sellbird / Harvey Adapter (ethanplusai/sellbird — $0)', requiresWorkspace: false, placeholder: 'مسار تشغيل sellbird المحلي أو الرابط' },
  { key: 'Scriber', label: 'Scriber Adapter ($0)', requiresWorkspace: false, placeholder: 'مسار أو رابط الأداة' },
  { key: 'SpeechFree', label: 'صوت فيروز السريع (Hamsa مصري <200ms / ElevenLabs Free / Azure F0 — $0)', requiresWorkspace: false, placeholder: 'https://api.tryhamsa.com/v1/realtime/tts أو elevenlabs أو eastus' },
  { key: 'ClaudeApi', label: 'Claude API (اختياري)', requiresWorkspace: false, placeholder: '' },
];

export function VaultSettingsPage({ user, workspaces, onProfileUpdated, onVaultChanged }: VaultSettingsPageProps) {
  const [credentials, setCredentials] = useState<CredentialItem[]>([]);
  const [provider, setProvider] = useState('OllamaLocal');
  const [workspaceId, setWorkspaceId] = useState<string>('');
  const [label, setLabel] = useState('');
  const [secretValue, setSecretValue] = useState('');
  const [endpointUrl, setEndpointUrl] = useState('http://127.0.0.1:11434/api/tags');
  const [testingId, setTestingId] = useState<string | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  // 2FA TOTP State
  const [totpSetup, setTotpSetup] = useState<{ manualSecret: string; otpAuthUri: string } | null>(null);
  const [totpCode, setTotpCode] = useState('');
  const [disablePassword, setDisablePassword] = useState('');

  async function loadVault() {
    const items = await api.listCredentials();
    setCredentials(items);
  }

  useEffect(() => {
    loadVault();
  }, []);

  const selectedProviderMeta = PROVIDERS.find((p) => p.key === provider)!;

  async function handleSaveCredential(e: FormEvent) {
    e.preventDefault();
    setMessage(null);
    setError(null);
    try {
      const targetWs = selectedProviderMeta.requiresWorkspace
        ? workspaceId || workspaces[0]?.id || null
        : workspaceId || null;

      await api.saveCredential({
        workspaceId: targetWs,
        provider,
        label: label || selectedProviderMeta.label,
        secretValue,
        endpointUrl: endpointUrl || null,
        metadataJson: null,
      });
      setSecretValue('');
      setLabel('');
      setMessage('تم تشفير المفتاح وحفظه بأمان في الخزنة (تظهر آخر 4 أحرف فقط).');
      await loadVault();
      onVaultChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'فشل حفظ المفتاح.');
    }
  }

  async function handleTest(id: string) {
    setTestingId(id);
    setError(null);
    try {
      const updated = await api.testCredential(id);
      setMessage(`نتيجة الاختبار (${updated.provider}): ${updated.lastTestMessage}`);
      await loadVault();
      onVaultChanged();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'فشل الاختبار.');
    } finally {
      setTestingId(null);
    }
  }

  async function handleDelete(id: string) {
    await api.deleteCredential(id);
    await loadVault();
    onVaultChanged();
  }

  async function handleStartTotp() {
    setError(null);
    const data = await api.beginTotpSetup();
    setTotpSetup(data);
  }

  async function handleConfirmTotp(e: FormEvent) {
    e.preventDefault();
    setError(null);
    try {
      await api.confirmTotpSetup(totpCode);
      setTotpSetup(null);
      setTotpCode('');
      onProfileUpdated({ ...user, totpEnabled: true });
      setMessage('تم تفعيل التحقق بخطوتين (TOTP 2FA) بنجاح!');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'رمز غير صحيح.');
    }
  }

  async function handleDisableTotp(e: FormEvent) {
    e.preventDefault();
    setError(null);
    try {
      await api.disableTotp(disablePassword);
      setDisablePassword('');
      onProfileUpdated({ ...user, totpEnabled: false });
      setMessage('تم تعطيل التحقق بخطوتين.');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'كلمة المرور غير صحيحة.');
    }
  }

  return (
    <div className="space-y-6">
      {message && (
        <div className="rounded-2xl border border-emerald-500/30 bg-emerald-500/10 px-4 py-3 text-xs font-semibold text-emerald-300">
          {message}
        </div>
      )}
      {error && (
        <div className="rounded-2xl border border-red-500/30 bg-red-500/10 px-4 py-3 text-xs font-semibold text-red-300">
          {error}
        </div>
      )}

      <PhoneAndClaudePanel />

      <div className="grid grid-cols-1 gap-5 lg:grid-cols-12">
        {/* Add / Rotate Credential Form */}
        <GlassCard strong className="lg:col-span-5">
          <div className="mb-4 flex items-center gap-2.5">
            <span className="flex h-9 w-9 items-center justify-center rounded-2xl bg-[var(--pharos-amber-soft)] text-[var(--amber-ink)]">
              <KeyRound className="h-4 w-4" />
            </span>
            <div>
              <h2 className="text-base font-extrabold">خزنة المفاتيح المشفّرة (Zero-Cost Vault)</h2>
              <p className="text-[11px] text-[var(--text-muted)]">تُشفَّر بمفاتيح ASP.NET Data Protection خارج قاعدة البيانات</p>
            </div>
          </div>

          <form onSubmit={handleSaveCredential} className="space-y-3 text-xs">
            <div>
              <label className="mb-1 block text-[var(--text-secondary)]">المزود (كل الخيارات الأساسية مجانية $0)</label>
              <select
                value={provider}
                onChange={(e) => {
                  const val = e.target.value;
                  setProvider(val);
                  const meta = PROVIDERS.find((p) => p.key === val);
                  setEndpointUrl(meta?.placeholder ?? '');
                  if (meta?.requiresWorkspace && !workspaceId && workspaces[0]) {
                    setWorkspaceId(workspaces[0].id);
                  }
                }}
                className="pharos-input w-full rounded-xl px-3 py-2.5"
              >
                {PROVIDERS.map((p) => (
                  <option key={p.key} value={p.key}>
                    {p.label}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label className="mb-1 block text-[var(--text-secondary)]">
                نطاق العزل {selectedProviderMeta.requiresWorkspace ? '(إلزامي لمساحة محددة)' : '(عام أو لمساحة محددة)'}
              </label>
              <select
                value={workspaceId}
                onChange={(e) => setWorkspaceId(e.target.value)}
                required={selectedProviderMeta.requiresWorkspace}
                className="pharos-input w-full rounded-xl px-3 py-2.5"
              >
                {!selectedProviderMeta.requiresWorkspace && <option value="">عام (Global)</option>}
                {workspaces.map((ws) => (
                  <option key={ws.id} value={ws.id}>
                    {ws.nameAr} ({ws.slug})
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label className="mb-1 block text-[var(--text-secondary)]">اسم وصفي</label>
              <input
                value={label}
                onChange={(e) => setLabel(e.target.value)}
                placeholder="مثلاً: مفتاح Composio الخاص بـ DentTag"
                className="pharos-input w-full rounded-xl px-3 py-2.5"
              />
            </div>

            <div>
              <label className="mb-1 block text-[var(--text-secondary)]">المفتاح السري / Token / App Password</label>
              <input
                type="password"
                value={secretValue}
                required={provider !== 'OllamaLocal'}
                onChange={(e) => setSecretValue(e.target.value)}
                placeholder={provider === 'OllamaLocal' ? 'اختياري لـ Ollama المحلي' : 'أدخل المفتاح هنا...'}
                className="pharos-input ltr-value w-full rounded-xl px-3 py-2.5"
              />
            </div>

            <div>
              <label className="mb-1 block text-[var(--text-secondary)]">الرابط / البريد / المسار المحلي (اختياري)</label>
              <input
                value={endpointUrl}
                onChange={(e) => setEndpointUrl(e.target.value)}
                placeholder={selectedProviderMeta.placeholder || 'https://...'}
                className="pharos-input ltr-value w-full rounded-xl px-3 py-2.5"
              />
            </div>

            <button
              type="submit"
              className="w-full rounded-2xl bg-[var(--pharos-amber)] py-3 text-xs font-bold text-[#121110] shadow transition hover:brightness-110"
            >
              تشفير وحفظ في الخزنة
            </button>
          </form>
        </GlassCard>

        {/* Saved Credentials List */}
        <GlassCard className="lg:col-span-7">
          <h3 className="mb-4 text-base font-bold">المفاتيح المحفوظة ({credentials.length})</h3>
          {credentials.length === 0 ? (
            <div className="rounded-2xl border border-dashed border-[var(--glass-border)] p-8 text-center text-xs text-[var(--text-muted)]">
              لم تضف أي مفاتيح بعد. أضف Ollama المحلي أو Gemini/Groq Free أو مفتاح Composio لكل مساحة، وجرّب زر الاختبار المباشر.
            </div>
          ) : (
            <div className="space-y-3">
              {credentials.map((c) => (
                <div
                  key={c.id}
                  className="flex flex-col justify-between gap-3 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-4 text-xs sm:flex-row sm:items-center"
                >
                  <div>
                    <div className="flex flex-wrap items-center gap-2">
                      <span className="font-bold">{c.label}</span>
                      <span className="ltr-value rounded-md bg-[var(--glass-surface-subtle)] px-2 py-0.5 text-[10px] text-[var(--amber-ink)]">
                        {c.provider}
                      </span>
                      <span className="ltr-value rounded-md border border-[var(--glass-border)] px-2 py-0.5 text-[10px]">
                        {c.workspaceSlug ? `ws:${c.workspaceSlug}` : 'global'}
                      </span>
                    </div>
                    <div className="ltr-value mt-1.5 text-[11px] text-[var(--text-muted)]">
                      Key: ••••••••{c.lastFour} {c.endpointUrl ? `· ${c.endpointUrl}` : ''}
                    </div>
                    {c.lastTestMessage && (
                      <div className="mt-1 text-[11px] text-[var(--text-secondary)]">{c.lastTestMessage}</div>
                    )}
                  </div>

                  <div className="flex shrink-0 items-center gap-2">
                    <StatusBadge status={c.status} />
                    <button
                      onClick={() => handleTest(c.id)}
                      disabled={testingId === c.id}
                      className="flex items-center gap-1 rounded-xl border border-[var(--glass-border)] px-3 py-1.5 font-semibold hover:border-[var(--pharos-amber)]/50"
                    >
                      <RefreshCw className={`h-3.5 w-3.5 ${testingId === c.id ? 'animate-spin' : ''}`} />
                      اختبار
                    </button>
                    <button
                      onClick={() => handleDelete(c.id)}
                      className="rounded-xl border border-red-500/30 p-1.5 text-red-400 hover:bg-red-500/10"
                      title="حذف المفتاح"
                    >
                      <Trash2 className="h-3.5 w-3.5" />
                    </button>
                  </div>
                </div>
              ))}
            </div>
          )}
        </GlassCard>
      </div>

      {/* 2FA TOTP Security Card */}
      <GlassCard>
        <div className="flex flex-col justify-between gap-4 sm:flex-row sm:items-center">
          <div className="flex items-center gap-3">
            <span className="flex h-10 w-10 items-center justify-center rounded-2xl bg-emerald-500/15 text-emerald-400">
              {user.totpEnabled ? <ShieldCheck className="h-5 w-5" /> : <Shield className="h-5 w-5" />}
            </span>
            <div>
              <h3 className="text-base font-bold">التحقق بخطوتين (Authenticator App TOTP 2FA)</h3>
              <p className="text-xs text-[var(--text-secondary)]">
                حماية إضافية لحساب المالك وجميع مفاتيح الـ APIs ولوحة Hangfire.
              </p>
            </div>
          </div>
          <StatusBadge status={user.totpEnabled ? 'Connected' : 'Warning'} label={user.totpEnabled ? 'مفعّل' : 'غير مفعّل'} />
        </div>

        {!user.totpEnabled ? (
          <div className="mt-4">
            {!totpSetup ? (
              <button
                onClick={handleStartTotp}
                className="rounded-2xl bg-[var(--pharos-amber)] px-4 py-2.5 text-xs font-bold text-[#121110]"
              >
                بدء تفعيل TOTP 2FA
              </button>
            ) : (
              <form onSubmit={handleConfirmTotp} className="mt-3 space-y-3 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-4 text-xs">
                <div>أضف المفتاح اليدوي التالي في Google Authenticator أو Authy ثم أدخل الرمز المكون من 6 أرقام:</div>
                <div className="ltr-value select-all rounded-xl bg-[var(--glass-surface-subtle)] p-3 font-mono text-sm font-bold text-[var(--amber-ink)]">
                  {totpSetup.manualSecret}
                </div>
                <div className="flex flex-wrap items-center gap-2">
                  <input
                    required
                    maxLength={6}
                    value={totpCode}
                    onChange={(e) => setTotpCode(e.target.value)}
                    placeholder="أدخل رمز 6 أرقام"
                    className="pharos-input ltr-value w-44 rounded-xl px-3 py-2 text-center font-bold tracking-widest"
                  />
                  <button
                    type="submit"
                    className="flex items-center gap-1.5 rounded-xl bg-emerald-500 px-4 py-2 font-bold text-[#121110]"
                  >
                    <CheckCircle2 className="h-4 w-4" />
                    تأكيد وتفعيل
                  </button>
                </div>
              </form>
            )}
          </div>
        ) : (
          <form onSubmit={handleDisableTotp} className="mt-4 flex flex-wrap items-center gap-2 text-xs">
            <input
              type="password"
              required
              value={disablePassword}
              onChange={(e) => setDisablePassword(e.target.value)}
              placeholder="كلمة المرور لتعطيل 2FA"
              className="pharos-input ltr-value w-56 rounded-xl px-3 py-2"
            />
            <button type="submit" className="rounded-xl border border-red-500/40 bg-red-500/10 px-4 py-2 font-bold text-red-300">
              تعطيل التحقق بخطوتين
            </button>
          </form>
        )}
      </GlassCard>
    </div>
  );
}
