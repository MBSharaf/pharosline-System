import { lazy, Suspense, useCallback, useEffect, useState, type CSSProperties } from 'react';
import {
  Ban,
  Bell,
  Briefcase,
  ChevronDown,
  Compass,
  Film,
  Globe,
  Inbox,
  KeyRound,
  LayoutDashboard,
  Link2,
  LogOut,
  Megaphone,
  Menu,
  Mic,
  MicOff,
  Moon,
  Package,
  Presentation,
  Radar,
  Radio,
  ShieldAlert,
  SlidersHorizontal,
  Sparkles,
  Sun,
  Users,
  X,
} from 'lucide-react';
import {
  api,
  type AuthBootstrap,
  type ContentStageUpdatedEvent,
  type ExecutiveOverview,
  type InboxMessageReceivedEvent,
  type LiveOpsAlert,
  type OwnerProfile,
  type PipelineEventItem,
} from './lib/api';
import { useLiveHub } from './lib/realtime';
import { firstOverview, prefetchHome, rememberSession } from './lib/homePrefetch';
import { getWorkspaceTheme } from './lib/workspaceTheme';
import { FoldPanel } from './components/ui/FoldPanel';
import { AuthGate } from './features/auth/AuthGate';
import type { WsTab } from './features/workspaces/WorkspaceDetailPage';

// Every screen is its own download, so opening the app fetches only the screen on show
const screens = {
  ExecutiveOverviewPage: () => import('./features/overview/ExecutiveOverviewPage'),
  WorkspaceDetailPage: () => import('./features/workspaces/WorkspaceDetailPage'),
  VaultSettingsPage: () => import('./features/settings/VaultSettingsPage'),
  SuppressionsPanel: () => import('./features/crm/SuppressionsPanel'),
  AgentPipelinePage: () => import('./features/pipeline/AgentPipelinePage'),
  PendingDecisionsPage: () => import('./features/pipeline/PendingDecisionsPage'),
  PitchesApprovalPage: () => import('./features/pitches/PitchesApprovalPage'),
  UnifiedInboxPage: () => import('./features/inbox/UnifiedInboxPage'),
  MarketingHubPage: () => import('./features/marketing/MarketingHubPage'),
  FawzyFreeCompanion: () => import('./features/avatar/FawzyFreeCompanion'),
};

const ExecutiveOverviewPage = lazy(async () => ({ default: (await screens.ExecutiveOverviewPage()).ExecutiveOverviewPage }));
const WorkspaceDetailPage = lazy(async () => ({ default: (await screens.WorkspaceDetailPage()).WorkspaceDetailPage }));
const VaultSettingsPage = lazy(async () => ({ default: (await screens.VaultSettingsPage()).VaultSettingsPage }));
const SuppressionsPanel = lazy(async () => ({ default: (await screens.SuppressionsPanel()).SuppressionsPanel }));
const AgentPipelinePage = lazy(async () => ({ default: (await screens.AgentPipelinePage()).AgentPipelinePage }));
const PendingDecisionsPage = lazy(async () => ({ default: (await screens.PendingDecisionsPage()).PendingDecisionsPage }));
const PitchesApprovalPage = lazy(async () => ({ default: (await screens.PitchesApprovalPage()).PitchesApprovalPage }));
const PublicPresentationPage = lazy(async () => ({ default: (await import('./features/pitches/PublicPresentationPage')).PublicPresentationPage }));
const UnifiedInboxPage = lazy(async () => ({ default: (await screens.UnifiedInboxPage()).UnifiedInboxPage }));
const PublicUnsubscribePage = lazy(async () => ({ default: (await import('./features/outreach/PublicUnsubscribePage')).PublicUnsubscribePage }));
const MarketingHubPage = lazy(async () => ({ default: (await screens.MarketingHubPage()).MarketingHubPage }));
const FawzyFreeCompanion = lazy(async () => ({ default: (await screens.FawzyFreeCompanion()).FawzyFreeCompanion }));

const SCREEN_TITLES: Record<Exclude<NavView['kind'], 'workspace'>, { ar: string; en: string }> = {
  overview: { ar: 'الرئيسية', en: 'Home' },
  pipeline: { ar: 'خط الوكلاء الحي', en: 'Live Pipeline' },
  pitches: { ar: 'العروض والإرسال', en: 'Pitches' },
  inbox: { ar: 'صندوق الرسائل', en: 'Inbox' },
  pending: { ar: 'بانتظار قرارك', en: 'Pending' },
  'marketing-hub': { ar: 'Marketing Hub', en: 'Marketing Hub' },
  suppressions: { ar: 'قائمة المنع', en: 'Suppressions' },
  settings: { ar: 'الإعدادات والخزنة', en: 'Settings' },
};

const WARM_UP_DELAY_MS = 2500;

function ScreenLoading() {
  return (
    <div role="status" className="flex min-h-[40vh] items-center justify-center text-sm text-[var(--text-secondary)]">
      جاري التحميل...
    </div>
  );
}

type NavView =
  | { kind: 'overview' }
  | { kind: 'pipeline' }
  | { kind: 'pitches' }
  | { kind: 'inbox' }
  | { kind: 'pending' }
  | { kind: 'marketing-hub' }
  | { kind: 'suppressions' }
  | { kind: 'settings' }
  | { kind: 'workspace'; slug: string; tab: WsTab };

const WORKSPACE_PILL_TABS: Array<{ key: WsTab; labelAr: string; labelEn: string; icon: typeof Users }> = [
  { key: 'leads', labelAr: 'الـ Leads', labelEn: 'Leads', icon: Users },
  { key: 'pitches', labelAr: 'العروض التقديمية', labelEn: 'Pitches', icon: Presentation },
  { key: 'deals', labelAr: 'الصفقات', labelEn: 'Deals', icon: Briefcase },
  { key: 'content', labelAr: 'استوديو المحتوى', labelEn: 'Content Studio', icon: Film },
  { key: 'marketing', labelAr: 'التسويق الذكي', labelEn: 'Marketing', icon: Megaphone },
  { key: 'connections', labelAr: 'السوشيال والحسابات', labelEn: 'Social & Accounts', icon: Link2 },
  { key: 'catalog', labelAr: 'الخدمات', labelEn: 'Catalog', icon: Package },
  { key: 'overview', labelAr: 'ICP والمصادر', labelEn: 'ICP', icon: Sparkles },
  { key: 'settings', labelAr: 'الإعدادات', labelEn: 'Settings', icon: SlidersHorizontal },
];

export function App() {
  // Public unauthenticated route for branded interactive presentations: /p/{token}
  const publicDeckMatch = window.location.pathname.match(/^\/p\/([A-Za-z0-9_-]{8,128})\/?$/);
  if (publicDeckMatch) {
    return (
      <Suspense fallback={<ScreenLoading />}>
        <PublicPresentationPage token={publicDeckMatch[1]} />
      </Suspense>
    );
  }

  // Public unauthenticated RFC 8058 One-Click Unsubscribe confirmation page: /u/{token}
  const publicUnsubMatch = window.location.pathname.match(/^\/u\/([A-Za-z0-9_-]{8,128})\/?$/);
  if (publicUnsubMatch) {
    return (
      <Suspense fallback={<ScreenLoading />}>
        <PublicUnsubscribePage token={publicUnsubMatch[1]} />
      </Suspense>
    );
  }

  return <OwnerAppShell />;
}

function OwnerAppShell() {
  const [bootstrap, setBootstrap] = useState<AuthBootstrap | null>(null);
  const [overview, setOverview] = useState<ExecutiveOverview | null>(null);
  const [view, setView] = useState<NavView>({ kind: 'overview' });
  const [theme, setTheme] = useState<'dark' | 'light'>('dark');
  const [lang, setLang] = useState<'ar' | 'en'>('ar');
  const [mobileNavOpen, setMobileNavOpen] = useState(false);
  const [mobileTabsOpen, setMobileTabsOpen] = useState(false);
  const [liveAlerts, setLiveAlerts] = useState<LiveOpsAlert[]>([]);
  const [pipelineEvents, setPipelineEvents] = useState<PipelineEventItem[]>([]);
  const [lastInboxEvent, setLastInboxEvent] = useState<InboxMessageReceivedEvent | null>(null);
  const [lastContentStageEvent, setLastContentStageEvent] = useState<ContentStageUpdatedEvent | null>(null);
  const [reconnectCounter, setReconnectCounter] = useState(0);
  const [fawzyOpenSignal, setFawzyOpenSignal] = useState(0);
  const [fawzyBriefSignal, setFawzyBriefSignal] = useState(0);
  const [agentMessage, setAgentMessage] = useState<{ text: string; at: string } | null>(null);
  const [fawzyMicSignal, setFawzyMicSignal] = useState(0);
  const [fawzyVoiceState, setFawzyVoiceState] = useState({
    alwaysListening: false,
    micActive: false,
    isAwake: false,
    isSpeaking: false,
    interim: '',
  });

  useEffect(() => {
    document.documentElement.classList.toggle('dark', theme === 'dark');
  }, [theme]);

  useEffect(() => {
    document.documentElement.dir = lang === 'ar' ? 'rtl' : 'ltr';
    document.documentElement.lang = lang;
  }, [lang]);

  const loadBootstrap = useCallback(async () => {
    const data = await api.bootstrap();
    setBootstrap(data);
    rememberSession(data.isAuthenticated);
    if (data.user) {
      setTheme(data.user.preferredTheme);
      setLang(data.user.preferredLanguage);
    }
  }, []);

  const loadOverview = useCallback(async () => {
    const data = await firstOverview();
    setOverview(data);
  }, []);

  useEffect(() => {
    prefetchHome();
    loadBootstrap();
  }, [loadBootstrap]);

  useEffect(() => {
    if (bootstrap?.isAuthenticated) {
      void screens.ExecutiveOverviewPage();
      loadOverview();
    }
  }, [bootstrap?.isAuthenticated, loadOverview]);

  // Once the home screen is up, fetch the other screens quietly so moving between them is instant
  const homeReady = overview !== null;
  useEffect(() => {
    if (!homeReady) return;
    const timer = window.setTimeout(() => void Promise.allSettled(Object.values(screens).map((load) => load())), WARM_UP_DELAY_MS);
    return () => window.clearTimeout(timer);
  }, [homeReady]);

  const activeSlug = view.kind === 'workspace' ? view.slug : null;
  const realtimeStatus = useLiveHub({
    isAuthenticated: Boolean(bootstrap?.isAuthenticated),
    activeWorkspaceSlug: activeSlug,
    onAlert: (alert) => {
      setLiveAlerts((prev) => [alert, ...prev].slice(0, 12));
      if (alert.type === 'AgentMessage') setAgentMessage({ text: alert.messageAr, at: alert.occurredAt });
      loadOverview();
    },
    onPipelineEvent: (evt) => {
      setPipelineEvents((prev) => [evt, ...prev].slice(0, 100));
    },
    onInboxEvent: (evt) => {
      setLastInboxEvent(evt);
      setLiveAlerts((prev) =>
        [
          {
            severity: 'info' as const,
            type: 'inbox.message.received',
            messageAr: `رد جديد من ${evt.participantName} (${evt.intent}): ${evt.preview}`,
            workspaceId: evt.workspaceId,
            occurredAt: evt.occurredAt,
          },
          ...prev,
        ].slice(0, 12)
      );
      loadOverview();
    },
    onContentStageEvent: (evt) => {
      setLastContentStageEvent(evt);
    },
    onReconnected: () => {
      setReconnectCounter((c) => c + 1);
    },
  });

  // A tapped notification opens the app at the right place, whether it was closed or already open
  const isAuthenticated = Boolean(bootstrap?.isAuthenticated);
  useEffect(() => {
    if (!isAuthenticated) return;
    const openFrom = (search: string) => {
      const target = new URLSearchParams(search).get('open');
      if (target === 'inbox') setView({ kind: 'inbox' });
      else if (target === 'fawzy') setFawzyOpenSignal((s) => s + 1);
      else if (target === 'brief') setView({ kind: 'overview' });
    };
    if (window.location.search.includes('open=')) {
      openFrom(window.location.search);
      window.history.replaceState(null, '', window.location.pathname);
    }
    const onMessage = (event: MessageEvent) => {
      if (event.data?.type === 'open') openFrom(event.data.search);
    };
    navigator.serviceWorker?.addEventListener('message', onMessage);
    return () => navigator.serviceWorker?.removeEventListener('message', onMessage);
  }, [isAuthenticated]);

  if (!bootstrap) {
    return (
      <div className="pharos-canvas flex min-h-screen items-center justify-center text-sm text-[var(--text-secondary)]">
        جاري تشغيل PHAROSLINE Dashboards...
      </div>
    );
  }

  if (!bootstrap.isAuthenticated || !bootstrap.user) {
    return (
      <AuthGate
        bootstrap={bootstrap}
        onPendingTotp={() => setBootstrap({ ...bootstrap, pendingTotp: true })}
        onAuthenticated={(profile: OwnerProfile) => {
          setTheme(profile.preferredTheme);
          setLang(profile.preferredLanguage);
          rememberSession(true);
          setBootstrap({ needsInitialSetup: false, isAuthenticated: true, pendingTotp: false, user: profile });
        }}
      />
    );
  }

  const user = bootstrap.user;
  const isDark = theme === 'dark';
  const activeWsTheme = view.kind === 'workspace' ? getWorkspaceTheme(view.slug) : null;

  async function toggleTheme() {
    const next = theme === 'dark' ? 'light' : 'dark';
    setTheme(next);
    await api.updatePreferences(lang, next).catch(() => {});
  }

  async function toggleLang() {
    const next = lang === 'ar' ? 'en' : 'ar';
    setLang(next);
    await api.updatePreferences(next, theme).catch(() => {});
  }

  async function handleLogout() {
    await api.logout();
    rememberSession(false);
    setOverview(null);
    setBootstrap({ needsInitialSetup: false, isAuthenticated: false, pendingTotp: false, user: null });
  }

  async function handleToggleGlobalKillSwitch() {
    if (!overview) return;
    await api.setGlobalKillSwitch(!overview.globalSendingPaused, 'Owner topbar toggle');
    await loadOverview();
  }

  const currentTab = view.kind === 'workspace' ? WORKSPACE_PILL_TABS.find((t) => t.key === view.tab) : undefined;
  const currentWorkspace = view.kind === 'workspace' ? overview?.workspaces.find((ws) => ws.slug === view.slug) : undefined;
  const liveDot = (
    <span
      role="img"
      aria-label={realtimeStatus === 'connected' ? 'متصل لحظياً' : 'غير متصل'}
      className={`h-2 w-2 shrink-0 rounded-full ${
        realtimeStatus === 'connected' ? 'bg-[var(--ai-cyan)] shadow-[0_0_8px_var(--ai-cyan)]' : 'bg-[var(--text-muted)]'
      }`}
    />
  );
  const segmentClass = (active: boolean) =>
    `flex flex-1 items-center justify-center gap-1.5 rounded-xl py-2 text-xs font-bold transition ${
      active ? 'bg-[var(--pharos-amber)] text-[#11100E] shadow-sm' : 'text-[var(--text-secondary)]'
    }`;

  const sidebarContent = (
    <div className="flex h-full flex-col justify-between p-4">
      <div className="space-y-5 overflow-y-auto">
        {/* Brand Emblem */}
        <button
          onClick={() => {
            setView({ kind: 'overview' });
            setMobileNavOpen(false);
          }}
          className="flex w-full items-center gap-3 rounded-2xl px-1.5 py-1 text-start transition hover:opacity-90"
        >
          <div className="flex h-11 w-11 shrink-0 items-center justify-center rounded-2xl border border-[var(--glass-border-strong)] bg-[var(--pharos-cream)] p-2 shadow-md">
            <img src="/assets/pharosline-logo.png" alt="PHAROSLINE" className="h-full w-full object-contain" />
          </div>
          <div className="min-w-0">
            <div className="font-en truncate text-base font-extrabold tracking-tight">PHAROSLINE</div>
            <div className="text-[11px] font-semibold text-[var(--pharos-amber)]">Agency OS · $0 Stack</div>
          </div>
        </button>

        {/* Global Command Links */}
        <nav aria-label={lang === 'ar' ? 'القيادة المركزية' : 'Command Center'} className="space-y-1">
          <div className="px-2 pb-1 text-[10px] font-bold uppercase tracking-wider text-[var(--text-muted)]">
            {lang === 'ar' ? 'القيادة المركزية' : 'Command Center'}
          </div>
          {[
            { id: 'overview', labelAr: 'الرئيسية التنفيذية', labelEn: 'Executive Overview', icon: LayoutDashboard, nav: { kind: 'overview' } as NavView, badge: 0 },
            { id: 'pipeline', labelAr: 'خط الوكلاء الحي (Run Leads)', labelEn: 'Live Agent Pipeline', icon: Radar, nav: { kind: 'pipeline' } as NavView, badge: 0 },
            { id: 'pitches', labelAr: 'العروض والإرسال (PDF)', labelEn: 'Pitches & Outreach', icon: Presentation, nav: { kind: 'pitches' } as NavView, badge: 0 },
            { id: 'inbox', labelAr: 'صندوق الرسائل (Inbox)', labelEn: 'Unified Inbox', icon: Inbox, nav: { kind: 'inbox' } as NavView, badge: overview?.unreadInboxCount ?? 0 },
            { id: 'pending', labelAr: 'بانتظار قرارك (≤50%)', labelEn: 'Pending Decisions', icon: Bell, nav: { kind: 'pending' } as NavView, badge: overview?.pendingOwnerDecisionsCount ?? 0 },
            { id: 'marketing-hub', labelAr: 'Marketing Hub', labelEn: 'Marketing Hub', icon: Compass, nav: { kind: 'marketing-hub' } as NavView, badge: 0 },
            { id: 'suppressions', labelAr: 'قائمة المنع (PDPL)', labelEn: 'Suppressions', icon: Ban, nav: { kind: 'suppressions' } as NavView, badge: 0 },
            { id: 'settings', labelAr: 'الإعدادات والخزنة', labelEn: 'Settings & Vault', icon: KeyRound, nav: { kind: 'settings' } as NavView, badge: 0 },
          ].map((item) => {
            const Icon = item.icon;
            const active = view.kind === item.nav.kind;
            return (
              <button
                key={item.id}
                onClick={() => {
                  setView(item.nav);
                  setMobileNavOpen(false);
                }}
                className={`flex w-full items-center justify-between gap-2 rounded-2xl px-3.5 py-2.5 text-xs font-bold transition ${
                  active
                    ? 'bg-[var(--pharos-amber)] text-[#11100E] shadow-md'
                    : 'text-[var(--text-secondary)] hover:bg-[var(--glass-surface-subtle)] hover:text-[var(--text-primary)]'
                }`}
              >
                <div className="flex min-w-0 items-center gap-3">
                  <Icon className="h-4 w-4 shrink-0" />
                  <span className="truncate">{lang === 'ar' ? item.labelAr : item.labelEn}</span>
                </div>
                {item.badge > 0 && (
                  <span
                    className={`ltr-value rounded-full px-2 py-0.5 text-[10px] font-extrabold ${
                      active ? 'bg-black/20 text-[#11100E]' : 'bg-amber-500/20 text-amber-400'
                    }`}
                  >
                    {item.badge}
                  </span>
                )}
              </button>
            );
          })}
        </nav>

        {/* 3 Isolated Workspaces */}
        <nav aria-label={lang === 'ar' ? 'المشاريع المعزولة' : 'Isolated Workspaces'} className="space-y-1.5">
          <div className="px-2 pb-1 text-[10px] font-bold uppercase tracking-wider text-[var(--text-muted)]">
            {lang === 'ar' ? 'المشاريع المعزولة (3)' : 'Isolated Workspaces'}
          </div>
          {(overview?.workspaces ?? []).map((ws) => {
            const wsTheme = getWorkspaceTheme(ws.slug);
            const active = view.kind === 'workspace' && view.slug === ws.slug;
            return (
              <button
                key={ws.id}
                onClick={() => {
                  setView({ kind: 'workspace', slug: ws.slug, tab: 'leads' });
                  setMobileNavOpen(false);
                }}
                className={`flex w-full items-center justify-between rounded-2xl border px-3.5 py-2.5 text-xs font-bold transition ${
                  active
                    ? 'border-transparent shadow-md'
                    : 'border-transparent text-[var(--text-secondary)] hover:border-[var(--glass-border)] hover:bg-[var(--glass-surface-subtle)] hover:text-[var(--text-primary)]'
                }`}
                style={
                  active
                    ? { backgroundColor: wsTheme.accent, color: wsTheme.accentText, boxShadow: wsTheme.shadowGlow }
                    : undefined
                }
              >
                <div className="flex items-center gap-2.5 truncate">
                  <span
                    className="h-2.5 w-2.5 shrink-0 rounded-full"
                    style={{ backgroundColor: active ? wsTheme.accentText : wsTheme.accent }}
                  />
                  <span className="truncate">{lang === 'ar' ? ws.nameAr : ws.nameEn}</span>
                </div>
                <span
                  className="ltr-value rounded-full px-2 py-0.5 text-[10px] font-extrabold"
                  style={
                    active
                      ? { backgroundColor: 'rgba(0,0,0,0.18)', color: wsTheme.accentText }
                      : { backgroundColor: 'var(--glass-surface-subtle)', color: 'var(--text-muted)' }
                  }
                >
                  {ws.leadsCount}
                </span>
              </button>
            );
          })}
        </nav>
      </div>

      {/* Footer Owner Profile (clean brand badge — Fawzy roams freely on the screen!) */}
      <div className="space-y-2.5 border-t border-[var(--glass-border)] pt-4">
        {/* On phones and tablets the appearance and language switches live here instead of in the header */}
        <div className="space-y-2 lg:hidden">
          <div role="group" aria-label={lang === 'ar' ? 'المظهر' : 'Appearance'} className="nav-pill-track flex gap-1 rounded-2xl p-1">
            <button onClick={() => !isDark && toggleTheme()} aria-pressed={isDark} className={segmentClass(isDark)}>
              <Moon className="h-3.5 w-3.5" /> {lang === 'ar' ? 'داكن' : 'Dark'}
            </button>
            <button onClick={() => isDark && toggleTheme()} aria-pressed={!isDark} className={segmentClass(!isDark)}>
              <Sun className="h-3.5 w-3.5" /> {lang === 'ar' ? 'فاتح' : 'Light'}
            </button>
          </div>
          <div role="group" aria-label={lang === 'ar' ? 'اللغة' : 'Language'} className="nav-pill-track flex gap-1 rounded-2xl p-1">
            <button onClick={() => lang !== 'ar' && toggleLang()} aria-pressed={lang === 'ar'} className={segmentClass(lang === 'ar')}>
              عربي
            </button>
            <button onClick={() => lang !== 'en' && toggleLang()} aria-pressed={lang === 'en'} className={segmentClass(lang === 'en')}>
              English
            </button>
          </div>
        </div>
        <div className="glass-pill flex items-center gap-2.5 rounded-2xl p-2.5">
          <div className="flex h-9 w-9 shrink-0 items-center justify-center rounded-xl bg-[var(--pharos-amber-soft)] text-xs font-extrabold text-[var(--pharos-amber)]">
            {user.displayName.slice(0, 2).toUpperCase()}
          </div>
          <div className="min-w-0 flex-1 text-xs">
            <div className="truncate font-bold">{user.displayName}</div>
            <div className="ltr-value truncate text-[10px] text-[var(--text-muted)]">{user.email}</div>
          </div>
          <button
            onClick={handleLogout}
            title={lang === 'ar' ? 'تسجيل الخروج' : 'Sign out'}
            aria-label={lang === 'ar' ? 'تسجيل الخروج' : 'Sign out'}
            className="rounded-xl p-1.5 text-[var(--text-muted)] transition hover:bg-red-500/15 hover:text-red-400"
          >
            <LogOut className="h-4 w-4" />
          </button>
        </div>
      </div>
    </div>
  );

  return (
    <div className="pharos-canvas min-h-screen p-2.5 sm:p-5">
      <a href="#main-content" className="skip-to-main">
        {lang === 'ar' ? 'تخطي إلى المحتوى الرئيسي' : 'Skip to main content'}
      </a>
      {/* Outer Translucent Apple Glass Shell (Ref-2 & Ref-3 Inspired) */}
      <div className="glass-shell mx-auto flex min-h-[calc(100vh-2.5rem)] max-w-[1620px] gap-4 rounded-[2.2rem] p-3 sm:p-4">
        {/* Floating Glass Sidebar */}
        <aside className="glass-panel-strong sticky top-4 hidden h-[calc(100vh-4.5rem)] w-64 shrink-0 rounded-[1.8rem] lg:block">
          {sidebarContent}
        </aside>

        {/* Mobile Drawer */}
        {mobileNavOpen && (
          <div className="fixed inset-0 z-50 flex lg:hidden">
            <div className="fade-in fixed inset-0 bg-black/60 backdrop-blur-sm" onClick={() => setMobileNavOpen(false)} />
            <aside className="drawer-in glass-panel-strong relative z-10 h-full w-72">
              <button
                onClick={() => setMobileNavOpen(false)}
                aria-label={lang === 'ar' ? 'إغلاق القائمة الجانبية' : 'Close Navigation'}
                className="glass-pill absolute top-4 end-4 z-20 rounded-xl p-1.5 text-[var(--text-secondary)] hover:text-[var(--text-primary)]"
              >
                <X className="h-5 w-5" />
              </button>
              {sidebarContent}
            </aside>
          </div>
        )}

        {/* Main Workspace Stage */}
        <div className="min-w-0 flex-1 space-y-5">
          {/* Sleek Floating Topbar with Segmented Center Nav Pill (Ref-3 Signature) */}
          <header className="app-header glass-panel flex flex-wrap items-center justify-between gap-x-3 rounded-[1.6rem] px-2.5 py-2 md:gap-y-3 md:px-4 md:py-2.5">
            <div className="flex items-center gap-2.5">
              <button
                onClick={() => setMobileNavOpen(true)}
                className="glass-pill flex h-11 w-11 items-center justify-center rounded-2xl transition active:scale-95 lg:hidden"
                aria-label="Open Navigation"
              >
                <Menu className="h-5 w-5" />
              </button>

              <div
                className={`hidden items-center gap-1.5 rounded-full border px-3 py-1.5 text-[11px] font-bold md:flex ${
                  realtimeStatus === 'connected'
                    ? 'ai-pulse-ring border-[var(--ai-cyan)]/45 bg-[var(--ai-cyan)]/12 text-[var(--ai-cyan)]'
                    : 'border-[var(--glass-border)] text-[var(--text-muted)]'
                }`}
              >
                <Radio className="h-3.5 w-3.5" />
                <span className="hidden sm:inline">
                  {realtimeStatus === 'connected' ? 'SignalR متصل' : 'غير متصل'}
                </span>
              </div>

              <button
                onClick={() => setFawzyMicSignal((n) => n + 1)}
                className={`hidden items-center gap-1.5 rounded-full border px-3 py-1.5 text-[11px] font-extrabold transition md:flex ${
                  fawzyVoiceState.alwaysListening
                    ? 'ai-pulse-ring border-[var(--ai-cyan)]/60 bg-[var(--ai-cyan)] text-[#0B0A09] shadow'
                    : 'glass-pill border-[var(--glass-border)] text-[var(--text-primary)] hover:border-[var(--ai-cyan)]/50'
                }`}
                title="تفعيل أو إيقاف الاستماع الدائم لكلمة يا فوزي"
              >
                {fawzyVoiceState.alwaysListening ? <Mic className="h-3.5 w-3.5" /> : <MicOff className="h-3.5 w-3.5 text-[var(--pharos-amber)]" />}
                <span>
                  {fawzyVoiceState.alwaysListening
                    ? fawzyVoiceState.interim
                      ? `🎙️ ${fawzyVoiceState.interim.slice(0, 22)}…`
                      : fawzyVoiceState.micActive
                        ? 'فوزي سامعك… قول «يا فوزي»'
                        : 'فوزي متصل بالمايك'
                    : '🎙️ شغّل «يا فوزي»'}
                </span>
              </button>
            </div>

            {/* Phone title: in a project it is also the menu of that project's sections */}
            <div className="flex min-w-0 flex-1 justify-center md:hidden">
              {currentTab && activeWsTheme ? (
                <button
                  onClick={() => setMobileTabsOpen((open) => !open)}
                  aria-expanded={mobileTabsOpen}
                  aria-controls="mobile-workspace-tabs"
                  className="flex h-11 min-w-0 items-center gap-2 rounded-2xl px-3 transition active:scale-95"
                >
                  <span className="min-w-0 text-center">
                    <span className="flex items-center justify-center gap-1.5 text-[10px] font-bold text-[var(--text-muted)]">
                      {liveDot}
                      <span className="truncate">{lang === 'ar' ? currentWorkspace?.nameAr : currentWorkspace?.nameEn}</span>
                    </span>
                    <span className="block truncate text-sm font-extrabold">{lang === 'ar' ? currentTab.labelAr : currentTab.labelEn}</span>
                  </span>
                  <ChevronDown
                    className={`h-4 w-4 shrink-0 transition-transform duration-300 ${mobileTabsOpen ? 'rotate-180' : ''}`}
                  />
                </button>
              ) : (
                view.kind !== 'workspace' && (
                  <span className="flex h-11 min-w-0 items-center gap-2 text-sm font-extrabold">
                    {liveDot}
                    <span className="truncate">{SCREEN_TITLES[view.kind][lang]}</span>
                  </span>
                )
              )}
            </div>

            {/* Center Floating Segmented Pill Switcher (Workspace Tabs OR Global Quick Nav) */}
            {view.kind === 'workspace' && activeWsTheme ? (
              <div className="nav-pill-track hidden flex-wrap items-center gap-1 rounded-3xl p-1 md:flex">
                {WORKSPACE_PILL_TABS.map((t) => {
                  const Icon = t.icon;
                  const active = view.tab === t.key;
                  return (
                    <button
                      key={t.key}
                      onClick={() => setView({ kind: 'workspace', slug: view.slug, tab: t.key })}
                      className={`flex items-center gap-1.5 rounded-full px-3 py-1.5 text-xs font-bold transition ${
                        active ? 'shadow-sm' : 'text-[var(--text-secondary)] hover:text-[var(--text-primary)]'
                      }`}
                      style={active ? { backgroundColor: activeWsTheme.accent, color: activeWsTheme.accentText } : undefined}
                    >
                      <Icon className="h-3.5 w-3.5" />
                      <span>{lang === 'ar' ? t.labelAr : t.labelEn}</span>
                    </button>
                  );
                })}
              </div>
            ) : (
              <div className="nav-pill-track hidden items-center gap-1 rounded-full p-1 md:flex">
                {[
                  { label: lang === 'ar' ? 'الرئيسية' : 'Overview', nav: { kind: 'overview' } as NavView },
                  { label: lang === 'ar' ? 'الوكلاء الحي' : 'Live Pipeline', nav: { kind: 'pipeline' } as NavView },
                  { label: lang === 'ar' ? 'العروض والإرسال' : 'Pitches', nav: { kind: 'pitches' } as NavView },
                  { label: lang === 'ar' ? 'صندوق الرسائل' : 'Inbox', nav: { kind: 'inbox' } as NavView },
                  { label: 'PHAROSLINE', nav: { kind: 'workspace', slug: 'pharosline', tab: 'leads' } as NavView },
                  { label: 'SuperMalaab', nav: { kind: 'workspace', slug: 'supermalaab', tab: 'leads' } as NavView },
                  { label: 'DentTag', nav: { kind: 'workspace', slug: 'denttag', tab: 'leads' } as NavView },
                ].map((pill) => {
                  const active = view.kind === pill.nav.kind && pill.nav.kind !== 'workspace';
                  return (
                    <button
                      key={pill.label}
                      onClick={() => setView(pill.nav)}
                      className={`rounded-full px-3.5 py-1.5 text-xs font-bold transition ${
                        active
                          ? 'bg-[var(--pharos-amber)] text-[#11100E] shadow-sm'
                          : 'text-[var(--text-secondary)] hover:text-[var(--text-primary)]'
                      }`}
                    >
                      {pill.label}
                    </button>
                  );
                })}
              </div>
            )}

            <div className="flex items-center gap-2">
              {overview?.globalSendingPaused && (
                <button
                  onClick={handleToggleGlobalKillSwitch}
                  className="flex items-center gap-1 rounded-full border border-red-500/50 bg-red-500/20 px-3 py-1.5 text-xs font-bold text-red-400"
                >
                  <ShieldAlert className="h-3.5 w-3.5" />
                  <span className="hidden md:inline">طوارئ نشط</span>
                </button>
              )}
              <button
                onClick={toggleLang}
                className="glass-pill hidden items-center gap-1.5 rounded-full px-3 py-1.5 text-xs font-bold lg:flex"
                title="تبديل اللغة"
              >
                <Globe className="h-3.5 w-3.5 text-[var(--pharos-amber)]" />
                <span className="ltr-value">{lang === 'ar' ? 'EN' : 'عربي'}</span>
              </button>
              <button
                onClick={toggleTheme}
                className="glass-pill hidden rounded-full p-2 lg:block"
                title="تبديل المظهر الداكن / الفاتح"
                aria-label="Toggle Theme"
              >
                {isDark ? (
                  <Sun className="h-4 w-4 text-[var(--pharos-amber)]" />
                ) : (
                  <Moon className="h-4 w-4 text-[var(--text-primary)]" />
                )}
              </button>
              <button
                onClick={() => setFawzyMicSignal((n) => n + 1)}
                aria-label={fawzyVoiceState.alwaysListening ? 'إيقاف الاستماع لفوزي' : 'شغّل «يا فوزي»'}
                aria-pressed={fawzyVoiceState.alwaysListening}
                className={`flex h-11 w-11 items-center justify-center rounded-2xl transition active:scale-95 md:hidden ${
                  fawzyVoiceState.alwaysListening ? 'ai-pulse-ring bg-[var(--ai-cyan)] text-[#0B0A09]' : 'glass-pill text-[var(--pharos-amber)]'
                }`}
              >
                {fawzyVoiceState.alwaysListening ? <Mic className="h-5 w-5" /> : <MicOff className="h-5 w-5" />}
              </button>
            </div>

            {view.kind === 'workspace' && activeWsTheme && (
              <FoldPanel id="mobile-workspace-tabs" open={mobileTabsOpen} className="basis-full md:hidden">
                <div className="grid grid-cols-3 gap-2 pt-2.5 pb-1">
                  {WORKSPACE_PILL_TABS.map((t, index) => {
                    const Icon = t.icon;
                    const active = view.tab === t.key;
                    return (
                      <button
                        key={t.key}
                        onClick={() => {
                          setView({ kind: 'workspace', slug: view.slug, tab: t.key });
                          setMobileTabsOpen(false);
                        }}
                        aria-current={active ? 'page' : undefined}
                        className={`fold-item flex min-h-18 flex-col items-center justify-center gap-1.5 rounded-2xl px-1 text-center text-[11px] leading-tight font-bold transition active:scale-95 ${
                          active ? 'shadow-md' : 'bg-[var(--glass-surface-subtle)] text-[var(--text-secondary)]'
                        }`}
                        style={
                          {
                            '--i': index,
                            ...(active && { backgroundColor: activeWsTheme.accent, color: activeWsTheme.accentText }),
                          } as CSSProperties
                        }
                      >
                        <Icon className="h-5 w-5" />
                        {lang === 'ar' ? t.labelAr : t.labelEn}
                      </button>
                    );
                  })}
                </div>
              </FoldPanel>
            )}
          </header>

          {/* Active Page */}
          <main id="main-content" tabIndex={-1} className="pb-4">
            <Suspense fallback={<ScreenLoading />}>
            {view.kind === 'overview' && overview && (
              <ExecutiveOverviewPage
                overview={overview}
                liveAlerts={liveAlerts}
                isDark={isDark}
                onSelectWorkspace={(slug, tab) => setView({ kind: 'workspace', slug, tab: tab ?? 'leads' })}
                onOpenPipeline={() => setView({ kind: 'pipeline' })}
                onOpenInbox={() => setView({ kind: 'inbox' })}
                onOpenVault={() => setView({ kind: 'settings' })}
                onOpenFawzy={() => setFawzyOpenSignal((n) => n + 1)}
                onSpeakMorningBrief={() => setFawzyBriefSignal((n) => n + 1)}
                onToggleFawzyMic={() => setFawzyMicSignal((n) => n + 1)}
                fawzyListening={fawzyVoiceState.alwaysListening}
                onToggleGlobalKillSwitch={handleToggleGlobalKillSwitch}
              />
            )}

            {view.kind === 'inbox' && overview && (
              <UnifiedInboxPage
                workspaces={overview.workspaces}
                lastInboxEvent={lastInboxEvent}
                onDataChanged={loadOverview}
              />
            )}

            {view.kind === 'pipeline' && overview && (
              <AgentPipelinePage
                workspaces={overview.workspaces}
                incomingEvents={pipelineEvents}
                reconnectCounter={reconnectCounter}
                onDataChanged={loadOverview}
                onOpenPendingDecisions={() => setView({ kind: 'pending' })}
                onOpenPitches={() => setView({ kind: 'pitches' })}
              />
            )}

            {view.kind === 'pitches' && overview && (
              <PitchesApprovalPage
                workspaces={overview.workspaces}
                onDataChanged={loadOverview}
              />
            )}

            {view.kind === 'workspace' && (
              <WorkspaceDetailPage
                slug={view.slug}
                activeTab={view.tab}
                isDark={isDark}
                lastContentStageEvent={lastContentStageEvent}
                onTabChange={(tab) => setView({ kind: 'workspace', slug: view.slug, tab })}
                onChanged={loadOverview}
              />
            )}

            {view.kind === 'suppressions' && <SuppressionsPanel onChanged={loadOverview} />}

            {view.kind === 'settings' && overview && (
              <VaultSettingsPage
                user={user}
                workspaces={overview.workspaces}
                onProfileUpdated={(updated) => setBootstrap({ ...bootstrap, user: updated })}
                onVaultChanged={loadOverview}
              />
            )}

            {view.kind === 'pending' && overview && (
              <PendingDecisionsPage workspaces={overview.workspaces} onDecided={loadOverview} />
            )}

            {view.kind === 'marketing-hub' && (
              <MarketingHubPage
                onOpenWorkspaceMarketing={(slug) => setView({ kind: 'workspace', slug, tab: 'marketing' })}
              />
            )}
            </Suspense>
          </main>
        </div>
      </div>

      {/* Free-Roaming Articulated Fawzy Executive Deputy on Screen Floor (Laptop & Mobile) */}
      {/* Hidden, not removed, while the side menu is open: listening must go on */}
      <div className={mobileNavOpen ? 'max-lg:hidden' : undefined}>
      {homeReady && (
        <Suspense fallback={null}>
          <FawzyFreeCompanion
            externalOpenSignal={fawzyOpenSignal}
            externalSpeakBriefSignal={fawzyBriefSignal}
            agentMessage={agentMessage}
            externalToggleMicSignal={fawzyMicSignal}
            onVoiceStateChange={setFawzyVoiceState}
            onNavigateView={(target) => {
              if (target === 'inbox') setView({ kind: 'inbox' });
              else if (target === 'pitches') setView({ kind: 'pitches' });
              else if (target === 'pipeline') setView({ kind: 'pipeline' });
              else if (target === 'settings') setView({ kind: 'settings' });
              else if (target === 'pending') setView({ kind: 'pending' });
            }}
            onDataChanged={loadOverview}
          />
        </Suspense>
      )}
      </div>
    </div>
  );
}
export default App;
