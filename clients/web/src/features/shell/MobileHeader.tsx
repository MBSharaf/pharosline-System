import { useState, type CSSProperties } from 'react';
import { ChevronDown, Menu, ShieldAlert } from 'lucide-react';
import { FoldPanel } from '../../components/ui/FoldPanel';
import { cn } from '../../components/ui/GlassPrimitives';
import { SCREENS, WORKSPACE_TABS, workspaceTabs, type ShellProps } from './navigation';
import { LiveDot, MicButton } from './ShellParts';

const ROUND = 'flex h-11 w-11 shrink-0 items-center justify-center rounded-full bg-[var(--panel)] transition active:scale-95';

/** Phones and tablets: menu, title, mic. In a project the title also opens the list of its sections. */
export function MobileHeader(props: ShellProps & { onOpenMenu: () => void }) {
  const { view, lang, overview, onNavigate } = props;
  const [tabsOpen, setTabsOpen] = useState(false);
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
          <button
            type="button"
            onClick={() => setTabsOpen((open) => !open)}
            aria-expanded={tabsOpen}
            aria-controls="mobile-workspace-tabs"
            className="flex h-11 min-w-0 items-center gap-2 px-3 transition active:scale-95"
          >
            <span className="min-w-0 text-center">
              <span className="flex items-center justify-center gap-1.5 text-[10px] text-[var(--text-muted)]">
                <LiveDot connected={props.connected} />
                <span className="truncate">{lang === 'ar' ? workspace?.nameAr : workspace?.nameEn}</span>
              </span>
              <span className="block truncate text-sm font-bold">{tab.label[lang]}</span>
            </span>
            <ChevronDown className={cn('h-4 w-4 shrink-0 transition-transform duration-300', tabsOpen && 'rotate-180')} />
          </button>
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
        <FoldPanel id="mobile-workspace-tabs" open={tabsOpen}>
          <div className="grid grid-cols-3 gap-2 pt-3 pb-1">
            {workspaceTabs(view.slug).map(({ key, label, icon: Icon }, index) => (
              <button
                key={key}
                type="button"
                onClick={() => {
                  onNavigate({ kind: 'workspace', slug: view.slug, tab: key });
                  setTabsOpen(false);
                }}
                aria-current={view.tab === key ? 'page' : undefined}
                className={cn(
                  'fold-item flex min-h-18 flex-col items-center justify-center gap-1.5 rounded-2xl px-1 text-center text-[11px] leading-tight font-bold transition active:scale-95',
                  view.tab === key ? 'bg-[var(--solid)] text-[var(--on-solid)]' : 'bg-[var(--panel)] text-[var(--text-secondary)]',
                )}
                style={{ '--i': index } as CSSProperties}
              >
                <Icon className="h-5 w-5" />
                {label[lang]}
              </button>
            ))}
          </div>
        </FoldPanel>
      )}
    </div>
  );
}
