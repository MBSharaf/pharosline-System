import { useCallback, useEffect, useState } from 'react';
import { BellRing, Check, Copy, KeyRound, Smartphone, Trash2 } from 'lucide-react';
import { api, ApiError, type AgentAccess, type OwnerDeviceItem } from '../../lib/api';

const COPIED_NOTICE_MS = 1800;
const BASE64_GROUP = 4;

const SYSTEMS = [
  { name: 'iPhone', marks: ['iPhone', 'iPad', 'iPod'] },
  { name: 'Android', marks: ['Android'] },
  { name: 'Windows', marks: ['Windows'] },
];

const isStandalone = () =>
  window.matchMedia('(display-mode: standalone)').matches || (navigator as { standalone?: boolean }).standalone === true;

const systemName = () =>
  SYSTEMS.find((system) => system.marks.some((mark) => navigator.userAgent.includes(mark)))?.name ?? 'جهاز';

const isIos = () => systemName() === 'iPhone';

const deviceLabel = () => `${systemName()}${isStandalone() ? ' (التطبيق)' : ' (المتصفح)'}`;

function toBytes(base64url: string) {
  const paddedLength = Math.ceil(base64url.length / BASE64_GROUP) * BASE64_GROUP;
  const base64 = base64url.replaceAll('-', '+').replaceAll('_', '/').padEnd(paddedLength, '=');
  return Uint8Array.from(atob(base64), (c) => c.charCodeAt(0));
}

const toBase64Url = (buffer: ArrayBuffer | null) =>
  btoa(String.fromCharCode(...new Uint8Array(buffer ?? new ArrayBuffer(0))))
    .replaceAll('+', '-')
    .replaceAll('/', '_')
    .replaceAll('=', '');

function accessSummary(status: AgentAccess['status']) {
  if (!status.enabled) return 'الوصول مقفول لحد ما تعمل مفتاح.';
  if (!status.lastUsedAt) return 'المفتاح شغال ولسه ما اتستخدمش.';
  return `آخر استخدام: ${new Date(status.lastUsedAt).toLocaleString('ar-EG')}`;
}

const cardClass = 'glass-panel space-y-4 rounded-3xl p-5 sm:p-6';
const primaryButton =
  'min-h-11 rounded-2xl bg-[var(--pharos-amber)] px-5 py-2.5 text-sm font-bold text-[#11100E] transition hover:brightness-110 disabled:opacity-60';
const quietButton =
  'min-h-11 rounded-2xl border border-[var(--glass-border)] px-4 py-2.5 text-sm font-semibold transition hover:bg-[var(--glass-surface-subtle)] disabled:opacity-60';

export function PhoneAndClaudePanel() {
  const [publicKey, setPublicKey] = useState('');
  const [devices, setDevices] = useState<OwnerDeviceItem[]>([]);
  const [agent, setAgent] = useState<AgentAccess | null>(null);
  const [newKey, setNewKey] = useState<string | null>(null);
  const [copied, setCopied] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<{ ok: boolean; text: string } | null>(null);

  const load = useCallback(async () => {
    const [deviceData, agentData] = await Promise.all([api.listDevices(), api.getAgentAccess()]);
    setPublicKey(deviceData.publicKey);
    setDevices(deviceData.devices);
    setAgent(agentData);
  }, []);

  useEffect(() => {
    const loadFirst = async () => {
      try {
        await load();
      } catch {
        setNotice({ ok: false, text: 'تعذّر تحميل إعدادات الموبايل وClaude. حدّث الصفحة.' });
      }
    };
    void loadFirst();
  }, [load]);

  async function run(action: () => Promise<string>) {
    setBusy(true);
    setNotice(null);
    try {
      setNotice({ ok: true, text: await action() });
      await load();
    } catch (err) {
      setNotice({ ok: false, text: err instanceof ApiError || err instanceof Error ? err.message : 'حصل خطأ.' });
    } finally {
      setBusy(false);
    }
  }

  const enableNotifications = () =>
    run(async () => {
      if (!('PushManager' in window) || !('serviceWorker' in navigator))
        throw new Error(
          isIos()
            ? 'على الآيفون لازم الأول: زر المشاركة ← إضافة إلى الشاشة الرئيسية، وبعدها افتح التطبيق من هناك وجرّب تاني.'
            : 'المتصفح ده مابيدعمش الإشعارات. افتح النظام من Chrome.'
        );
      if ((await Notification.requestPermission()) !== 'granted')
        throw new Error('الإشعارات مقفولة للموقع ده. افتحها من إعدادات المتصفح وجرّب تاني.');

      const registration = await navigator.serviceWorker.ready;
      const subscription =
        (await registration.pushManager.getSubscription()) ??
        (await registration.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: toBytes(publicKey) }));
      await api.registerDevice({
        endpoint: subscription.endpoint,
        p256dh: toBase64Url(subscription.getKey('p256dh')),
        auth: toBase64Url(subscription.getKey('auth')),
        label: deviceLabel(),
      });
      await api.testDevices();
      return 'الإشعارات اتفعّلت على الجهاز ده. هيوصلك إشعار تجربة حالاً.';
    });

  async function copy(name: string, value: string) {
    await navigator.clipboard.writeText(value);
    setCopied(name);
    window.setTimeout(() => setCopied(null), COPIED_NOTICE_MS);
  }

  const command = agent
    ? `claude mcp add --scope user --transport http pharosline ${agent.url} --header "Authorization: Bearer ${newKey ?? 'YOUR_KEY'}"`
    : '';

  const copyRow = (name: string, label: string, value: string) => (
    <div>
      <div className="mb-1 text-xs text-[var(--text-secondary)]">{label}</div>
      <div className="flex items-center gap-2">
        <code className="pharos-input ltr-value block min-w-0 flex-1 overflow-x-auto whitespace-nowrap rounded-xl px-3 py-2.5 text-xs">{value}</code>
        <button type="button" onClick={() => copy(name, value)} className={quietButton} aria-label={`نسخ ${label}`}>
          {copied === name ? <Check className="h-4 w-4 text-emerald-400" /> : <Copy className="h-4 w-4" />}
        </button>
      </div>
    </div>
  );

  return (
    <div className="grid gap-5 lg:grid-cols-2">
      {notice && (
        <div
          role="status"
          className={`rounded-2xl border p-3.5 text-sm lg:col-span-2 ${
            notice.ok ? 'border-emerald-500/30 bg-emerald-500/10' : 'border-red-500/30 bg-red-500/10'
          }`}
        >
          {notice.text}
        </div>
      )}

      <section className={cardClass}>
        <h2 className="flex items-center gap-2.5 text-base font-bold">
          <Smartphone className="h-5 w-5 text-[var(--pharos-amber)]" /> الموبايل والإشعارات
        </h2>
        {!isStandalone() && (
          <p className="text-sm leading-7 text-[var(--text-secondary)]">
            {isIos()
              ? 'ثبّت التطبيق: زر المشاركة في Safari، ثم «إضافة إلى الشاشة الرئيسية»، وافتحه من هناك.'
              : 'ثبّت التطبيق: قائمة Chrome (⋮)، ثم «تثبيت التطبيق» أو «إضافة إلى الشاشة الرئيسية».'}
          </p>
        )}
        <div className="flex flex-wrap gap-2.5">
          <button type="button" disabled={busy || !publicKey} onClick={enableNotifications} className={primaryButton}>
            <span className="flex items-center gap-2">
              <BellRing className="h-4 w-4" /> تفعيل الإشعارات هنا
            </span>
          </button>
          {devices.length > 0 && (
            <button
              type="button"
              disabled={busy}
              onClick={() => run(async () => (await api.testDevices(), 'اتبعت إشعار تجربة لكل الأجهزة.'))}
              className={quietButton}
            >
              إشعار تجربة
            </button>
          )}
        </div>
        <ul className="space-y-2">
          {devices.map((device) => (
            <li key={device.id} className="flex items-center justify-between gap-3 rounded-2xl bg-[var(--glass-surface-subtle)] px-4 py-2 text-sm">
              <span>{device.label}</span>
              <button
                type="button"
                disabled={busy}
                onClick={() => run(async () => (await api.removeDevice(device.id), 'اتشال الجهاز من الإشعارات.'))}
                className="flex h-11 w-11 items-center justify-center rounded-xl text-[var(--text-muted)] hover:text-red-400"
                aria-label={`إزالة ${device.label}`}
              >
                <Trash2 className="h-4 w-4" />
              </button>
            </li>
          ))}
        </ul>
      </section>

      <section className={cardClass}>
        <h2 className="flex items-center gap-2.5 text-base font-bold">
          <KeyRound className="h-5 w-5 text-[var(--pharos-amber)]" /> ربط Claude
        </h2>
        <p className="text-sm leading-7 text-[var(--text-secondary)]">
          Claude يقدر يقرا الأرقام والعملاء والرسائل، ويكلمك بصوت فوزي، ويقترح عليك. مايقدرش يبعت لعميل أو ينشر أو يغيّر إعدادات، ومابيشوفش أسماء
          الأشخاص ولا أرقامهم.
        </p>
        <div className="flex flex-wrap gap-2.5">
          <button
            type="button"
            disabled={busy}
            onClick={() => run(async () => (setNewKey((await api.rotateAgentKey()).key), 'انسخ المفتاح دلوقتي، مش هيظهر تاني. أي مفتاح قديم اتلغى.'))}
            className={primaryButton}
          >
            {agent?.status.enabled ? 'مفتاح جديد' : 'إنشاء مفتاح'}
          </button>
          {agent?.status.enabled && (
            <button
              type="button"
              disabled={busy}
              onClick={() => run(async () => (await api.revokeAgentKey(), setNewKey(null), 'اتقفل وصول Claude للنظام.'))}
              className={quietButton}
            >
              إلغاء الوصول
            </button>
          )}
        </div>
        {agent && (
          <div className="space-y-3">
            {copyRow('url', 'العنوان (Claude ← Settings ← Connectors ← Add custom connector)', agent.url)}
            {newKey && copyRow('key', 'المفتاح (نوع الدخول: API key بصيغة Authorization: Bearer)', newKey)}
            {newKey && copyRow('command', 'أمر Claude Code', command)}
            <p className="text-xs text-[var(--text-muted)]">{accessSummary(agent.status)}</p>
          </div>
        )}
      </section>
    </div>
  );
}
