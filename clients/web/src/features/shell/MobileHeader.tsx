import { Menu, ShieldAlert } from 'lucide-react';
import { SlidingPill } from '../../components/motion/SlidingPill';
import { cn } from '../../components/ui/GlassPrimitives';
import { SCREENS, WORKSPACE_TABS, workspaceTabs, type ShellProps } from './navigation';
import { LiveDot, MicButton } from './ShellParts';

/** The row scrolls sideways; the open section must not be left off screen. */
const showActive = (chip: HTMLButtonElement | null) => chip?.scrollIntoView({ block: 'nearest', inline: 'center' });

const ROUND = 'flex h-11 w-11 shrink-0 items-center justify-center rounded-full glass-layer';

/** Phones and tablets: menu, title, mic. In a project its sections sit underneath, always in sight. */
export function MobileHeader(props: ShellProps & { onOpenMenu: () => void }) {
  const { view, lang, overview, onNavigate } = props;
  const tab = view.kind === 'workspace' ? WORKSPACE_TABS.find((item) => item.key === view.tab) : undefined;
  const workspace = view.kind === 'workspace' ? overview?.workspaces.find((ws) => ws.slug === view.slug) : undefined;
  const screen = SCREENS.find((item) => item.kind === view.kind);

  return (
    <div className="lg:hidden">
      <div className="flex items-center justify-between gap-3">
        <button type="button" onClick={props.onOpenMenu} aria-label="Open Navigation" className={ROUND}>
          <Menu className="h-5 w-5" />
        </button>

        {tab ? (
          <span className="min-w-0 text-center">
            <span className="flex items-center justify-center gap-2 text-xs text-[var(--text-muted)]">
              <LiveDot connected={props.connected} />
              <span className="truncate">{lang === 'ar' ? workspace?.nameAr : workspace?.nameEn}</span>
            </span>
            <span className="block truncate text-sm font-bold">{tab.label[lang]}</span>
          </span>
        ) : (
          <span className="flex min-w-0 items-center gap-2 text-sm font-bold">
            <LiveDot connected={props.connected} />
            <span className="truncate">{screen?.title[lang]}</span>
          </span>
        )}

        <div className="flex items-center gap-2">
          {overview?.globalSendingPaused && (
            <button
              type="button"
              onClick={props.onToggleKillSwitch}
              aria-label={lang === 'ar' ? 'الطوارئ شغالة: استئناف الإرسال' : 'Paused: resume sending'}
              className="flex h-11 w-11 items-center justify-center rounded-full bg-red-500/15 text-red-400"
            >
              <ShieldAlert className="h-5 w-5" />
            </button>
          )}
          <MicButton listening={props.listening} onToggleMic={props.onToggleMic} className={ROUND} />
        </div>
      </div>

      {view.kind === 'workspace' && (
        <nav aria-label={lang === 'ar' ? 'أقسام المشروع على الموبايل' : 'Project sections'} className="no-scrollbar relative isolate -mx-(--gutter) mt-3 flex gap-1 overflow-x-auto px-(--gutter)">
          <SlidingPill />
          {workspaceTabs(view.slug).map(({ key, label, icon: Icon }) => (
            <button
              key={key}
              type="button"
              ref={view.tab === key ? showActive : undefined}
              onClick={() => onNavigate({ kind: 'workspace', slug: view.slug, tab: key })}
              aria-current={view.tab === key ? 'page' : undefined}
              className={cn(
                'flex min-h-11 shrink-0 items-center gap-2 rounded-full px-4 text-xs font-bold whitespace-nowrap ',
                view.tab === key ? 'text-[var(--on-solid)]' : 'text-[var(--text-secondary)]',
              )}
            >
              <Icon className="h-4 w-4" />
              {label[lang]}
            </button>
          ))}
        </nav>
      )}
    </div>
  );
}
