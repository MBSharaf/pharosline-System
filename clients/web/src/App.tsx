import { useCallback, useEffect, useState } from 'react';
import {
  Ban,
  Bell,
  Briefcase,
  Compass,
  Globe,
  KeyRound,
  LayoutDashboard,
  Link2,
  LogOut,
  Menu,
  Moon,
  Package,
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
  type ExecutiveOverview,
  type LiveOpsAlert,
  type OwnerProfile,
  type PipelineEventItem,
} from './lib/api';
import { useLiveHub } from './lib/realtime';
import { getWorkspaceTheme } from './lib/workspaceTheme';
import { AuthGate } from './features/auth/AuthGate';
import { ExecutiveOverviewPage } from './features/overview/ExecutiveOverviewPage';
import { WorkspaceDetailPage, type WsTab } from './features/workspaces/WorkspaceDetailPage';
import { VaultSettingsPage } from './features/settings/VaultSettingsPage';
import { SuppressionsPanel } from './features/crm/SuppressionsPanel';
import { AgentPipelinePage } from './features/pipeline/AgentPipelinePage';
import { PendingDecisionsPage } from './features/pipeline/PendingDecisionsPage';
import { GlassCard } from './components/ui/GlassPrimitives';

type NavView =
  | { kind: 'overview' }
  | { kind: 'pipeline' }
  | { kind: 'pending' }
  | { kind: 'marketing-hub' }
  | { kind: 'suppressions' }
  | { kind: 'settings' }
  | { kind: 'workspace'; slug: string; tab: WsTab };

const WORKSPACE_PILL_TABS: Array<{ key: WsTab; labelAr: string; labelEn: string; icon: typeof Users }> = [
  { key: 'leads', labelAr: 'الـ Leads', labelEn: 'Leads', icon: Users },
  { key: 'deals', labelAr: 'الصفقات', labelEn: 'Deals', icon: Briefcase },
  { key: 'connections', labelAr: 'السوشيال والحسابات', labelEn: 'Social & Accounts', icon: Link2 },
  { key: 'catalog', labelAr: 'الخدمات', labelEn: 'Catalog', icon: Package },
  { key: 'overview', labelAr: 'ICP والمصادر', labelEn: 'ICP', icon: Sparkles },
  { key: 'settings', labelAr: 'الإعدادات', labelEn: 'Settings', icon: SlidersHorizontal },
];

export function App() {
  const [bootstrap, setBootstrap] = useState<AuthBootstrap | null>(null);
  const [overview, setOverview] = useState<ExecutiveOverview | null>(null);
  const [view, setView] = useState<NavView>({ kind: 'overview' });
  const [theme, setTheme] = useState<'dark' | 'light'>('dark');
  const [lang, setLang] = useState<'ar' | 'en'>('ar');
  const [mobileNavOpen, setMobileNavOpen] = useState(false);
  const [liveAlerts, setLiveAlerts] = useState<LiveOpsAlert[]>([]);
  const [pipelineEvents, setPipelineEvents] = useState<PipelineEventItem[]>([]);
  const [reconnectCounter, setReconnectCounter] = useState(0);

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
    if (data.user) {
      setTheme(data.user.preferredTheme);
      setLang(data.user.preferredLanguage);
    }
  }, []);

  const loadOverview = useCallback(async () => {
    const data = await api.getOverview();
    setOverview(data);
  }, []);

  useEffect(() => {
    loadBootstrap();
  }, [loadBootstrap]);

  useEffect(() => {
    if (bootstrap?.isAuthenticated) {
      loadOverview();
    }
  }, [bootstrap?.isAuthenticated, loadOverview]);

  const activeSlug = view.kind === 'workspace' ? view.slug : null;
  const realtimeStatus = useLiveHub({
    isAuthenticated: Boolean(bootstrap?.isAuthenticated),
    activeWorkspaceSlug: activeSlug,
    onAlert: (alert) => {
      setLiveAlerts((prev) => [alert, ...prev].slice(0, 12));
      loadOverview();
    },
    onPipelineEvent: (evt) => {
      setPipelineEvents((prev) => [evt, ...prev].slice(0, 100));
    },
    onReconnected: () => {
      setReconnectCounter((c) => c + 1);
    },
  });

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
    setOverview(null);
    setBootstrap({ needsInitialSetup: false, isAuthenticated: false, pendingTotp: false, user: null });
  }

  async function handleToggleGlobalKillSwitch() {
    if (!overview) return;
    await api.setGlobalKillSwitch(!overview.globalSendingPaused, 'Owner topbar toggle');
    await loadOverview();
  }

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
        <nav className="space-y-1">
          <div className="px-2 pb-1 text-[10px] font-bold uppercase tracking-wider text-[var(--text-muted)]">
            {lang === 'ar' ? 'القيادة المركزية' : 'Command Center'}
          </div>
          {[
            { id: 'overview', labelAr: 'الرئيسية التنفيذية', labelEn: 'Executive Overview', icon: LayoutDashboard, nav: { kind: 'overview' } as NavView, badge: 0 },
            { id: 'pipeline', labelAr: 'خط الوكلاء الحي (Run Leads)', labelEn: 'Live Agent Pipeline', icon: Radar, nav: { kind: 'pipeline' } as NavView, badge: 0 },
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
        <nav className="space-y-1.5">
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

      {/* Footer AI Avatar Mini Status + Owner */}
      <div className="space-y-2.5 border-t border-[var(--glass-border)] pt-4">
        <div className="glass-pill flex items-center gap-2.5 rounded-2xl p-2.5">
          <img
            src="/assets/pharos-avatar-clean.png"
            alt="AI Avatar"
            className="h-10 w-10 shrink-0 rounded-xl object-contain"
          />
          <div className="min-w-0 flex-1 text-xs">
            <div className="truncate font-bold">{user.displayName}</div>
            <div className="ltr-value truncate text-[10px] text-[var(--text-muted)]">{user.email}</div>
          </div>
          <button
            onClick={handleLogout}
            title={lang === 'ar' ? 'تسجيل الخروج' : 'Sign out'}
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
      {/* Outer Translucent Apple Glass Shell (Ref-2 & Ref-3 Inspired) */}
      <div className="glass-shell mx-auto flex min-h-[calc(100vh-2.5rem)] max-w-[1620px] gap-4 rounded-[2.2rem] p-3 sm:p-4">
        {/* Floating Glass Sidebar */}
        <aside className="glass-panel-strong sticky top-4 hidden h-[calc(100vh-4.5rem)] w-64 shrink-0 rounded-[1.8rem] lg:block">
          {sidebarContent}
        </aside>

        {/* Mobile Drawer */}
        {mobileNavOpen && (
          <div className="fixed inset-0 z-50 flex lg:hidden">
            <div className="fixed inset-0 bg-black/60 backdrop-blur-sm" onClick={() => setMobileNavOpen(false)} />
            <aside className="glass-panel-strong relative z-10 h-full w-72">
              <button
                onClick={() => setMobileNavOpen(false)}
                className="absolute top-4 end-4 rounded-xl p-1.5 text-[var(--text-secondary)]"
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
          <header className="glass-panel flex flex-wrap items-center justify-between gap-3 rounded-[1.6rem] px-4 py-2.5">
            <div className="flex items-center gap-2.5">
              <button
                onClick={() => setMobileNavOpen(true)}
                className="glass-pill rounded-xl p-2 lg:hidden"
                aria-label="Open Navigation"
              >
                <Menu className="h-5 w-5" />
              </button>

              <div
                className={`flex items-center gap-1.5 rounded-full border px-3 py-1.5 text-[11px] font-bold ${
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
            </div>

            {/* Center Floating Segmented Pill Switcher (Workspace Tabs OR Global Quick Nav) */}
            {view.kind === 'workspace' && activeWsTheme ? (
              <div className="nav-pill-track flex flex-wrap items-center gap-1 rounded-full p-1">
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
                  { label: lang === 'ar' ? 'الوكلاء الحي (Pipeline)' : 'Live Pipeline', nav: { kind: 'pipeline' } as NavView },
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
                className="glass-pill flex items-center gap-1.5 rounded-full px-3 py-1.5 text-xs font-bold"
                title="تبديل اللغة"
              >
                <Globe className="h-3.5 w-3.5 text-[var(--pharos-amber)]" />
                <span className="ltr-value">{lang === 'ar' ? 'EN' : 'عربي'}</span>
              </button>
              <button
                onClick={toggleTheme}
                className="glass-pill rounded-full p-2"
                title="تبديل المظهر الداكن / الفاتح"
                aria-label="Toggle Theme"
              >
                {isDark ? (
                  <Sun className="h-4 w-4 text-[var(--pharos-amber)]" />
                ) : (
                  <Moon className="h-4 w-4 text-[var(--text-primary)]" />
                )}
              </button>
            </div>
          </header>

          {/* Active Page */}
          <main className="pb-4">
            {view.kind === 'overview' && overview && (
              <ExecutiveOverviewPage
                overview={overview}
                liveAlerts={liveAlerts}
                isDark={isDark}
                onSelectWorkspace={(slug, tab) => setView({ kind: 'workspace', slug, tab: tab ?? 'leads' })}
                onOpenPipeline={() => setView({ kind: 'pipeline' })}
                onOpenVault={() => setView({ kind: 'settings' })}
                onToggleGlobalKillSwitch={handleToggleGlobalKillSwitch}
              />
            )}

            {view.kind === 'pipeline' && overview && (
              <AgentPipelinePage
                workspaces={overview.workspaces}
                incomingEvents={pipelineEvents}
                reconnectCounter={reconnectCounter}
                onDataChanged={loadOverview}
                onOpenPendingDecisions={() => setView({ kind: 'pending' })}
              />
            )}

            {view.kind === 'workspace' && (
              <WorkspaceDetailPage
                slug={view.slug}
                activeTab={view.tab}
                isDark={isDark}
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
              <GlassCard strong className="p-10 text-center">
                <Compass className="mx-auto h-10 w-10 text-[var(--pharos-amber)]" />
                <h2 className="mt-3 text-xl font-extrabold">Marketing Hub الموحد</h2>
                <p className="mx-auto mt-2 max-w-lg text-sm text-[var(--text-secondary)]">
                  يجمع خطط التسويق وحملات المواسم (مثل رمضان 2027) من التابات الثلاثة في رؤية واحدة (المرحلة 2.9).
                </p>
              </GlassCard>
            )}
          </main>
        </div>
      </div>
    </div>
  );
}
export default App;
