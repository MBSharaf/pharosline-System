import { lazy, Suspense, useCallback, useEffect, useRef, useState, type CSSProperties } from 'react';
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
import { Skeleton } from './components/motion/Skeleton';
import { Waiting } from './components/motion/Waiting';
import { AuthGate } from './features/auth/AuthGate';
import { DesktopHeader } from './features/shell/DesktopHeader';
import { MobileDock } from './features/shell/MobileDock';
import { MobileDrawer } from './features/shell/MobileDrawer';
import { MobileHeader } from './features/shell/MobileHeader';
import { lessMotion } from './lib/press';
import { getWorkspaceTheme } from './lib/workspaceTheme';
import type { NavView, ShellProps } from './features/shell/navigation';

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
  FairouzMonitorPage: () => import('./features/avatar/FairouzMonitorPage'),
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
const FairouzMonitorPage = lazy(async () => ({ default: (await screens.FairouzMonitorPage()).FairouzMonitorPage }));
const FawzyFreeCompanion = lazy(async () => ({ default: (await screens.FawzyFreeCompanion()).FawzyFreeCompanion }));

const WARM_UP_DELAY_MS = 2500;

function ScreenLoading() {
  return <Skeleton shape="page" />;
}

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
    // The phone's status bar continues the color at the top of the page
    document.querySelector('meta[name="theme-color"]')?.setAttribute('content', theme === 'dark' ? '#161412' : '#f1eee8');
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
      else if (target === 'campaign') setView({ kind: 'workspace', slug: 'yallabroker', tab: 'emails' });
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

  // Opening a place moves the page up a little. Nothing is rebuilt, so forms and lists keep their state
  const mainRef = useRef<HTMLElement>(null);
  const place = view.kind === 'workspace' ? `${view.slug}/${view.tab}` : view.kind;
  useEffect(() => {
    window.scrollTo(0, 0);
    if (lessMotion()) return;
    mainRef.current?.animate([{ opacity: 0, transform: 'translateY(12px)' }, { opacity: 1, transform: 'none' }], { duration: 260, easing: 'cubic-bezier(0.23, 1, 0.32, 1)' });
  }, [place]);

  if (!bootstrap) {
    return (
      <div className="pharos-canvas flex min-h-screen items-center justify-center text-sm text-[var(--text-secondary)]">
        <Waiting label="جاري تشغيل PHAROSLINE Dashboards..." />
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

  const shell: ShellProps = {
    view,
    lang,
    isDark,
    overview,
    connected: realtimeStatus === 'connected',
    listening: fawzyVoiceState.alwaysListening,
    onNavigate: setView,
    onToggleMic: () => setFawzyMicSignal((n) => n + 1),
    onToggleTheme: toggleTheme,
    onToggleLang: toggleLang,
    onToggleKillSwitch: handleToggleGlobalKillSwitch,
    onLogout: handleLogout,
  };

  return (
    <div className="pharos-canvas min-h-screen lg:p-6">
      <a href="#main-content" className="skip-to-main">
        {lang === 'ar' ? 'تخطي إلى المحتوى الرئيسي' : 'Skip to main content'}
      </a>
      {mobileNavOpen && <MobileDrawer {...shell} user={user} onClose={() => setMobileNavOpen(false)} />}

      <div style={{ '--accent': view.kind === 'workspace' ? getWorkspaceTheme(view.slug).accent : '#DD9933' } as CSSProperties}
        className="glass-shell mx-auto min-h-dvh max-w-[1560px] px-(--gutter) pb-[calc(var(--dock-height)+1.5rem)] lg:pb-7 lg:min-h-[calc(100vh-3rem)] lg:rounded-[2rem] lg:p-7">
        <header data-over-scene={view.kind === 'overview' ? '' : undefined} className="app-header -mx-(--gutter) px-(--gutter) pt-[calc(0.75rem+var(--safe-top))] pb-3 lg:mx-0 lg:mb-6 lg:p-0">
          <MobileHeader {...shell} onOpenMenu={() => setMobileNavOpen(true)} />
          <DesktopHeader {...shell} user={user} liveAlerts={liveAlerts} />
        </header>

          {/* Active Page */}
          <main ref={mainRef} id="main-content" tabIndex={-1} className="pb-4 outline-none">
            <Suspense fallback={<ScreenLoading />}>
            {!overview && view.kind !== 'workspace' && <Skeleton shape={view.kind === 'overview' ? 'home' : 'page'} />}
            {view.kind === 'overview' && overview && (
              <ExecutiveOverviewPage
                overview={overview}
                onSelectWorkspace={(slug, tab) => setView({ kind: 'workspace', slug, tab: tab ?? 'leads' })}
                onOpenPipeline={() => setView({ kind: 'pipeline' })}
                onOpenInbox={() => setView({ kind: 'inbox' })}
                onOpenPending={() => setView({ kind: 'pending' })}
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
                lastContentStageEvent={lastContentStageEvent}
                onTabChange={(tab) => setView({ kind: 'workspace', slug: view.slug, tab })}
                onChanged={loadOverview}
              />
            )}

            {view.kind === 'fairouz' && <FairouzMonitorPage />}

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
        <MobileDock {...shell} />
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
