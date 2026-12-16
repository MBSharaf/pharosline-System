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
  Radio,
  ShieldAlert,
  SlidersHorizontal,
  Sun,
  Users,
  X,
} from 'lucide-react';
import { api, type AuthBootstrap, type ExecutiveOverview, type LiveOpsAlert, type OwnerProfile } from './lib/api';
import { useLiveHub } from './lib/realtime';
import { AuthGate } from './features/auth/AuthGate';
import { ExecutiveOverviewPage } from './features/overview/ExecutiveOverviewPage';
import { WorkspaceDetailPage, type WsTab } from './features/workspaces/WorkspaceDetailPage';
import { VaultSettingsPage } from './features/settings/VaultSettingsPage';
import { SuppressionsPanel } from './features/crm/SuppressionsPanel';
import { GlassCard } from './components/ui/GlassPrimitives';

type NavView =
  | { kind: 'overview' }
  | { kind: 'pending' }
  | { kind: 'marketing-hub' }
  | { kind: 'suppressions' }
  | { kind: 'settings' }
  | { kind: 'workspace'; slug: string; tab: WsTab };

export function App() {
  const [bootstrap, setBootstrap] = useState<AuthBootstrap | null>(null);
  const [overview, setOverview] = useState<ExecutiveOverview | null>(null);
  const [view, setView] = useState<NavView>({ kind: 'overview' });
  const [theme, setTheme] = useState<'dark' | 'light'>('dark');
  const [lang, setLang] = useState<'ar' | 'en'>('ar');
  const [mobileNavOpen, setMobileNavOpen] = useState(false);
  const [liveAlerts, setLiveAlerts] = useState<LiveOpsAlert[]>([]);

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
  const realtimeStatus = useLiveHub(Boolean(bootstrap?.isAuthenticated), activeSlug, (alert) => {
    setLiveAlerts((prev) => [alert, ...prev].slice(0, 12));
    loadOverview();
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
      <div className="space-y-6">
        {/* Brand Logo Header */}
        <div className="flex items-center gap-3 px-1">
          <div className="flex h-11 w-11 shrink-0 items-center justify-center rounded-2xl border border-[var(--glass-border)] bg-[var(--pharos-cream)] p-2 shadow">
            <img src="/assets/pharosline-logo.png" alt="PHAROSLINE" className="h-full w-full object-contain" />
          </div>
          <div className="min-w-0">
            <div className="font-en truncate text-base font-extrabold tracking-tight">PHAROSLINE</div>
            <div className="text-[11px] text-[var(--text-muted)]">Agency OS · $0 Stack</div>
          </div>
        </div>

        {/* Global Navigation */}
        <nav className="space-y-1">
          <div className="px-2 pb-1 text-[10px] font-bold uppercase tracking-wider text-[var(--text-muted)]">
            {lang === 'ar' ? 'القيادة المركزية' : 'Global Command'}
          </div>
          {[
            { id: 'overview', labelAr: 'الرئيسية', labelEn: 'Executive Overview', icon: LayoutDashboard, nav: { kind: 'overview' } as NavView },
            { id: 'pending', labelAr: 'بانتظار قرارك (≤50%)', labelEn: 'Pending Decisions', icon: Bell, nav: { kind: 'pending' } as NavView },
            { id: 'marketing-hub', labelAr: 'Marketing Hub الموحد', labelEn: 'Marketing Hub', icon: Compass, nav: { kind: 'marketing-hub' } as NavView },
            { id: 'suppressions', labelAr: 'قائمة المنع (PDPL)', labelEn: 'Global Suppressions', icon: Ban, nav: { kind: 'suppressions' } as NavView },
            { id: 'settings', labelAr: 'الإعدادات والخزنة (APIs)', labelEn: 'Settings & Vault', icon: KeyRound, nav: { kind: 'settings' } as NavView },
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
                className={`flex w-full items-center gap-3 rounded-2xl px-3.5 py-2.5 text-xs font-bold transition ${
                  active
                    ? 'bg-[var(--pharos-amber)] text-[#121110] shadow'
                    : 'text-[var(--text-secondary)] hover:bg-[var(--glass-surface-subtle)] hover:text-[var(--text-primary)]'
                }`}
              >
                <Icon className="h-4 w-4 shrink-0" />
                <span className="truncate">{lang === 'ar' ? item.labelAr : item.labelEn}</span>
              </button>
            );
          })}
        </nav>

        {/* Isolated Workspaces with Direct Module Sub-Nav */}
        <nav className="space-y-2">
          <div className="px-2 pb-1 text-[10px] font-bold uppercase tracking-wider text-[var(--text-muted)]">
            {lang === 'ar' ? 'المساحات المعزولة (3)' : 'Isolated Workspaces'}
          </div>
          {(overview?.workspaces ?? []).map((ws) => {
            const active = view.kind === 'workspace' && view.slug === ws.slug;
            return (
              <div key={ws.id} className="space-y-1">
                <button
                  onClick={() => {
                    setView({ kind: 'workspace', slug: ws.slug, tab: 'leads' });
                    setMobileNavOpen(false);
                  }}
                  className={`flex w-full items-center justify-between rounded-2xl border px-3.5 py-2.5 text-xs font-bold transition ${
                    active
                      ? 'border-transparent text-[#121110] shadow'
                      : 'border-transparent text-[var(--text-secondary)] hover:border-[var(--glass-border)] hover:bg-[var(--glass-surface-subtle)] hover:text-[var(--text-primary)]'
                  }`}
                  style={active ? { backgroundColor: ws.accentHex } : undefined}
                >
                  <div className="flex items-center gap-2.5 truncate">
                    <span
                      className="h-2.5 w-2.5 shrink-0 rounded-full"
                      style={{ backgroundColor: active ? '#121110' : ws.accentHex }}
                    />
                    <span className="truncate">{lang === 'ar' ? ws.nameAr : ws.nameEn}</span>
                  </div>
                  {ws.sendingPaused && <ShieldAlert className="h-3.5 w-3.5 text-red-400" />}
                </button>

                {active && (
                  <div className="ms-3 space-y-0.5 border-s border-[var(--glass-border)] ps-2.5">
                    {(
                      [
                        ['leads', 'الـ Leads', Users],
                        ['deals', 'الصفقات (Kanban)', Briefcase],
                        ['connections', 'الحسابات والسوشيال', Link2],
                        ['settings', 'الإعدادات وPDPL', SlidersHorizontal],
                      ] as Array<[WsTab, string, typeof Users]>
                    ).map(([tabKey, label, Icon]) => {
                      const tabActive = view.kind === 'workspace' && view.tab === tabKey;
                      return (
                        <button
                          key={tabKey}
                          onClick={() => {
                            setView({ kind: 'workspace', slug: ws.slug, tab: tabKey });
                            setMobileNavOpen(false);
                          }}
                          className={`flex w-full items-center gap-2 rounded-xl px-2.5 py-1.5 text-[11px] font-semibold transition ${
                            tabActive
                              ? 'bg-[var(--glass-surface-subtle)] text-[var(--text-primary)]'
                              : 'text-[var(--text-muted)] hover:text-[var(--text-primary)]'
                          }`}
                        >
                          <Icon className="h-3.5 w-3.5" style={tabActive ? { color: ws.accentHex } : undefined} />
                          <span>{label}</span>
                        </button>
                      );
                    })}
                  </div>
                )}
              </div>
            );
          })}
        </nav>
      </div>

      {/* Footer Owner Card */}
      <div className="space-y-2 border-t border-[var(--glass-border)] pt-4">
        <div className="rounded-2xl bg-[var(--glass-surface-subtle)] p-3 text-xs">
          <div className="font-bold">{user.displayName}</div>
          <div className="ltr-value truncate text-[11px] text-[var(--text-muted)]">{user.email}</div>
        </div>
        <button
          onClick={handleLogout}
          className="flex w-full items-center justify-center gap-2 rounded-2xl border border-[var(--glass-border)] py-2 text-xs font-semibold text-[var(--text-secondary)] hover:border-red-500/40 hover:text-red-400"
        >
          <LogOut className="h-3.5 w-3.5" />
          <span>{lang === 'ar' ? 'تسجيل الخروج' : 'Sign out'}</span>
        </button>
      </div>
    </div>
  );

  return (
    <div className="pharos-canvas min-h-screen">
      <div className="mx-auto flex max-w-[1600px] gap-4 p-3 sm:p-5">
        {/* Desktop Floating Glass Sidebar (Ref-4 Inspired) */}
        <aside className="glass-panel-strong sticky top-5 hidden h-[calc(100vh-2.5rem)] w-68 shrink-0 rounded-[2rem] lg:block">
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

        {/* Main Content Column */}
        <div className="min-w-0 flex-1 space-y-5">
          {/* Floating Glass Topbar */}
          <header className="glass-panel flex flex-wrap items-center justify-between gap-3 rounded-3xl px-4 py-3">
            <div className="flex items-center gap-2.5">
              <button
                onClick={() => setMobileNavOpen(true)}
                className="glass-pill rounded-xl p-2 lg:hidden"
                aria-label="Open Navigation"
              >
                <Menu className="h-5 w-5" />
              </button>
              <div
                className={`flex items-center gap-2 rounded-full border px-3 py-1 text-xs font-bold ${
                  realtimeStatus === 'connected'
                    ? 'ai-pulse-ring border-[var(--ai-cyan)]/40 bg-[var(--ai-cyan)]/10 text-[var(--ai-cyan)]'
                    : 'border-[var(--glass-border)] text-[var(--text-muted)]'
                }`}
              >
                <Radio className="h-3.5 w-3.5" />
                <span>
                  {realtimeStatus === 'connected'
                    ? 'SignalR متصل لحظياً'
                    : realtimeStatus === 'reconnecting'
                      ? 'إعادة اتصال...'
                      : 'غير متصل'}
                </span>
              </div>
            </div>

            <div className="flex items-center gap-2">
              {overview?.globalSendingPaused && (
                <button
                  onClick={handleToggleGlobalKillSwitch}
                  className="flex items-center gap-1.5 rounded-full border border-red-500/50 bg-red-500/20 px-3 py-1 text-xs font-bold text-red-300"
                >
                  <ShieldAlert className="h-3.5 w-3.5" />
                  <span>إيقاف طوارئ عام نشط</span>
                </button>
              )}
              <button
                onClick={toggleLang}
                className="glass-pill flex items-center gap-1.5 rounded-xl px-3 py-2 text-xs font-bold"
                title="تبديل اللغة والاتجاه"
              >
                <Globe className="h-3.5 w-3.5 text-[var(--pharos-amber)]" />
                <span className="ltr-value">{lang === 'ar' ? 'EN' : 'عربي'}</span>
              </button>
              <button
                onClick={toggleTheme}
                className="glass-pill rounded-xl p-2"
                title="تبديل المظهر الداكن / الفاتح"
                aria-label="Toggle Theme"
              >
                {theme === 'dark' ? (
                  <Sun className="h-4 w-4 text-[var(--pharos-amber)]" />
                ) : (
                  <Moon className="h-4 w-4 text-[var(--text-primary)]" />
                )}
              </button>
            </div>
          </header>

          {/* Active Route Content */}
          <main>
            {view.kind === 'overview' && overview && (
              <ExecutiveOverviewPage
                overview={overview}
                liveAlerts={liveAlerts}
                onSelectWorkspace={(slug, tab) => setView({ kind: 'workspace', slug, tab: tab ?? 'leads' })}
                onOpenVault={() => setView({ kind: 'settings' })}
                onToggleGlobalKillSwitch={handleToggleGlobalKillSwitch}
              />
            )}

            {view.kind === 'workspace' && (
              <WorkspaceDetailPage
                slug={view.slug}
                initialTab={view.tab}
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

            {view.kind === 'pending' && (
              <GlassCard strong className="p-8 text-center">
                <Bell className="mx-auto h-10 w-10 text-[var(--pharos-amber)]" />
                <h2 className="mt-3 text-xl font-extrabold">قائمة «بانتظار قرار المالك» (≤ 50%)</h2>
                <p className="mx-auto mt-2 max-w-lg text-sm text-[var(--text-secondary)]">
                  ستُفعَّل هذه الشاشة مع محرك التقييم (0–100%) في المرحلة 2.3، لعرض كل الـ Leads ذات التقييم 50% فأقل بروابطها المباشرة لاتخاذ قرار (قبول / رفض / أرشفة).
                </p>
              </GlassCard>
            )}

            {view.kind === 'marketing-hub' && (
              <GlassCard strong className="p-8 text-center">
                <Compass className="mx-auto h-10 w-10 text-[var(--pharos-amber)]" />
                <h2 className="mt-3 text-xl font-extrabold">Marketing Hub الموحد</h2>
                <p className="mx-auto mt-2 max-w-lg text-sm text-[var(--text-secondary)]">
                  يجمع خطط التسويق وحملات المواسم (مثل رمضان 2027) من التابات المنفصلة للمشاريع الثلاثة في رؤية استراتيجية واحدة دون تسريب بيانات Leads (المرحلة 2.9).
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
