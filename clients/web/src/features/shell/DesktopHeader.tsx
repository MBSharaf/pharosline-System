import { Activity, Bell, ChevronDown, LogOut, Settings, ShieldAlert, Ban } from 'lucide-react';
import { SlidingPill } from '../../components/motion/SlidingPill';
import { cn } from '../../components/ui/GlassPrimitives';
import { Popover } from '../../components/ui/Popover';
import type { LiveOpsAlert, OwnerProfile } from '../../lib/api';
import { getWorkspaceTheme } from '../../lib/workspaceTheme';
import { SCREENS, screenBadge, workspaceTabs, type ShellProps } from './navigation';
import { ScreenSearch } from './ScreenSearch';
import { LiveDot, MicButton, PreferenceSwitches } from './ShellParts';

const ROUND = 'relative flex h-11 w-11 shrink-0 items-center justify-center rounded-full bg-[var(--panel)] transition hover:opacity-80';
const MENU_ITEM =
  'flex w-full items-center gap-3 rounded-2xl px-3 py-2.5 text-start text-xs font-bold transition hover:bg-[var(--glass-surface-subtle)]';
const ALERTS_SHOWN = 5;

const linkClass = (active: boolean) =>
  cn(
    'relative flex h-11 items-center gap-1 text-sm whitespace-nowrap transition',
    active
      ? 'font-bold'
      : 'text-[var(--text-secondary)] hover:text-[var(--text-primary)]',
  );

function Count({ value }: { value: number }) {
  if (value === 0) return null;
  return <span className="ltr-value rounded-full bg-[var(--pharos-amber)] px-1.5 text-xs font-bold text-[#11100E]">{value}</span>;
}

type DesktopHeaderProps = ShellProps & { user: OwnerProfile; liveAlerts: LiveOpsAlert[] };

export function DesktopHeader(props: DesktopHeaderProps) {
  const { view, lang, overview, onNavigate } = props;
  const ar = lang === 'ar';
  return (
    <div className="hidden space-y-4 lg:block">
      <div className="flex items-center justify-between gap-4">
        <button type="button" onClick={() => onNavigate({ kind: 'overview' })} className="flex shrink-0 items-center gap-2">
          <span className="flex h-10 w-10 items-center justify-center rounded-xl bg-[var(--pharos-cream)] p-1.5">
            <img src="/assets/pharosline-logo.png" alt="" className="h-full w-full object-contain" />
          </span>
          <span className="font-en text-sm font-bold tracking-tight">PHAROSLINE</span>
          <LiveDot connected={props.connected} />
        </button>

        <nav aria-label={ar ? 'القيادة المركزية' : 'Command Center'} className="relative isolate z-50 flex items-center gap-4 xl:gap-6">
          <SlidingPill line />
          {SCREENS.filter((screen) => screen.primary).map((screen) => (
            <button
              key={screen.kind}
              type="button"
              onClick={() => onNavigate({ kind: screen.kind })}
              aria-current={view.kind === screen.kind ? 'page' : undefined}
              className={linkClass(view.kind === screen.kind)}
            >
              {screen.title[lang]}
              <Count value={screenBadge(screen.kind, overview)} />
            </button>
          ))}
          <span data-active={view.kind === 'workspace'}>
            <ProjectsMenu {...props} />
          </span>
        </nav>

        <div className="flex shrink-0 items-center gap-2">
          {overview?.globalSendingPaused && (
            <button
              type="button"
              onClick={props.onToggleKillSwitch}
              className="flex h-11 items-center gap-2 rounded-full bg-red-500/15 px-4 text-xs font-bold text-red-400"
            >
              <ShieldAlert className="h-4 w-4" />
              {ar ? 'طوارئ نشط' : 'Paused'}
            </button>
          )}
          <ScreenSearch lang={lang} overview={overview} onNavigate={onNavigate} />
          <MicButton listening={props.listening} onToggleMic={props.onToggleMic} className={ROUND} />
          <button
            type="button"
            onClick={() => onNavigate({ kind: 'settings' })}
            aria-label={ar ? 'الإعدادات والخزنة' : 'Settings & Vault'}
            title={ar ? 'الإعدادات والخزنة' : 'Settings & Vault'}
            className={ROUND}
          >
            <Settings className="h-4.5 w-4.5" />
          </button>
          <AlertsMenu lang={lang} liveAlerts={props.liveAlerts} />
          <AccountMenu {...props} />
        </div>
      </div>
      {view.kind === 'workspace' && <WorkspaceTabs {...props} slug={view.slug} tab={view.tab} />}
    </div>
  );
}

function ProjectsMenu({ view, lang, overview, onNavigate }: ShellProps) {
  const label = lang === 'ar' ? 'المشاريع' : 'Projects';
  return (
    <Popover
      label={label}
      triggerClassName={linkClass(view.kind === 'workspace')}
      trigger={(open) => (
        <>
          {label}
          <ChevronDown className={cn('h-3.5 w-3.5 transition-transform', open && 'rotate-180')} />
        </>
      )}
    >
      {(close) =>
        (overview?.workspaces ?? []).map((ws) => (
          <button
            key={ws.id}
            type="button"
            onClick={() => {
              onNavigate({ kind: 'workspace', slug: ws.slug, tab: 'leads' });
              close();
            }}
            className={MENU_ITEM}
          >
            <span className="h-2.5 w-2.5 shrink-0 rounded-full" style={{ backgroundColor: getWorkspaceTheme(ws.slug).accent }} />
            <span className="min-w-0 flex-1 truncate">{lang === 'ar' ? ws.nameAr : ws.nameEn}</span>
            <span className="ltr-value text-[var(--text-muted)]">{ws.leadsCount}</span>
          </button>
        ))
      }
    </Popover>
  );
}

function AlertsMenu({ lang, liveAlerts }: { lang: ShellProps['lang']; liveAlerts: LiveOpsAlert[] }) {
  const label = lang === 'ar' ? 'التنبيهات اللحظية' : 'Live alerts';
  return (
    <Popover
      label={label}
      triggerClassName={ROUND}
      trigger={() => (
        <>
          <Bell className="h-4.5 w-4.5" />
          {liveAlerts.length > 0 && <span className="absolute top-2.5 end-2.5 h-2 w-2 rounded-full bg-[var(--pharos-amber)]" />}
        </>
      )}
    >
      {() => (
        <div className="space-y-1 p-2 text-xs">
          <p className="pb-1 font-bold">{label}</p>
          {liveAlerts.slice(0, ALERTS_SHOWN).map((alert) => (
            <p key={`${alert.occurredAt}-${alert.type}`} className="rounded-2xl bg-[var(--glass-surface-subtle)] px-3 py-2 leading-relaxed">
              {alert.messageAr}
            </p>
          ))}
          {liveAlerts.length === 0 && <p className="text-[var(--text-muted)]">{lang === 'ar' ? 'مفيش تنبيهات جديدة.' : 'Nothing new.'}</p>}
        </div>
      )}
    </Popover>
  );
}

function AccountMenu(props: DesktopHeaderProps) {
  const { user, lang, overview, onNavigate } = props;
  const ar = lang === 'ar';
  const paused = overview?.globalSendingPaused ?? false;
  const stopLabel = ar ? 'زر الطوارئ العام' : 'Emergency stop';
  const resumeLabel = ar ? 'استئناف الإرسال' : 'Resume sending';
  return (
    <Popover
      label={ar ? 'حسابي' : 'My account'}
      triggerClassName="flex h-11 w-11 shrink-0 items-center justify-center rounded-full bg-[var(--solid)] text-xs font-bold text-[var(--on-solid)] transition hover:opacity-90"
      trigger={() => user.displayName.slice(0, 2).toUpperCase()}
    >
      {(close) => (
        <>
          <div className="px-3 pt-2 pb-3 text-xs">
            <div className="truncate font-bold">{user.displayName}</div>
            <div className="ltr-value truncate text-xs text-[var(--text-muted)]">{user.email}</div>
          </div>
          <PreferenceSwitches {...props} />
          <div className="mt-2 space-y-0.5 border-t border-[var(--glass-border)] pt-2">
            <button
              type="button"
              onClick={() => {
                onNavigate({ kind: 'fairouz' });
                close();
              }}
              className={MENU_ITEM}
            >
              <Activity className="h-4 w-4" /> {ar ? 'مراقبة وامتحان فيروز' : 'Fairouz Monitor'}
            </button>
            <button
              type="button"
              onClick={() => {
                onNavigate({ kind: 'suppressions' });
                close();
              }}
              className={MENU_ITEM}
            >
              <Ban className="h-4 w-4" /> {ar ? 'قائمة المنع (PDPL)' : 'Suppressions'}
            </button>
            <button
              type="button"
              onClick={() => {
                props.onToggleKillSwitch();
                close();
              }}
              className={cn(MENU_ITEM, 'text-red-400')}
            >
              <ShieldAlert className="h-4 w-4" /> {paused ? resumeLabel : stopLabel}
            </button>
            <button type="button" onClick={props.onLogout} className={MENU_ITEM}>
              <LogOut className="h-4 w-4" /> {ar ? 'تسجيل الخروج' : 'Sign out'}
            </button>
          </div>
        </>
      )}
    </Popover>
  );
}

function WorkspaceTabs({ slug, tab, lang, overview, onNavigate }: ShellProps & { slug: string; tab: string }) {
  const ws = overview?.workspaces.find((item) => item.slug === slug);
  const theme = getWorkspaceTheme(slug);
  return (
    <nav aria-label={lang === 'ar' ? 'أقسام المشروع' : 'Project sections'} className="relative isolate flex flex-wrap items-center gap-1">
      <SlidingPill />
      <span className="me-2 flex items-center gap-2 text-sm font-bold">
        <span className="h-2.5 w-2.5 rounded-full" style={{ backgroundColor: theme.accent }} />
        {lang === 'ar' ? ws?.nameAr : ws?.nameEn}
      </span>
      {workspaceTabs(slug).map(({ key, label, icon: Icon }) => (
        <button
          key={key}
          type="button"
          onClick={() => onNavigate({ kind: 'workspace', slug, tab: key })}
          aria-current={tab === key ? 'page' : undefined}
          className={cn(
            'flex h-9 items-center gap-2 rounded-full px-4 text-xs font-bold transition',
            tab === key
              ? 'text-[var(--on-solid)]'
              : 'text-[var(--text-secondary)] hover:bg-[var(--glass-surface-subtle)]',
          )}
        >
          <Icon className="hidden h-3.5 w-3.5 xl:block" />
          {label[lang]}
        </button>
      ))}
    </nav>
  );
}
