import type { CSSProperties } from 'react';
import { LogOut, X } from 'lucide-react';
import { SlidingPill } from '../../components/motion/SlidingPill';
import { useSlideAway } from '../../components/motion/useSlideAway';
import { cn } from '../../components/ui/GlassPrimitives';
import type { OwnerProfile } from '../../lib/api';
import { getWorkspaceTheme } from '../../lib/workspaceTheme';
import { SCREENS, screenBadge, type NavView, type ShellProps } from './navigation';
import { PreferenceSwitches } from './ShellParts';

const itemClass = (active: boolean) =>
  cn(
    'stagger-row flex min-h-12 w-full items-center gap-3 rounded-full px-4 text-start text-sm font-bold',
    active ? 'text-[var(--on-solid)]' : 'text-[var(--text-secondary)]',
  );
const order = (index: number) => ({ '--i': index }) as CSSProperties;

/** A floating side menu: its rows come in one after another, one pill slides between them, and a swipe sends it back. */
export function MobileDrawer(props: ShellProps & { user: OwnerProfile; onClose: () => void }) {
  const { view, lang, overview, user, onClose } = props;
  const ar = lang === 'ar';
  const { panelRef, backdropRef, close, dismiss, dragProps } = useSlideAway(ar ? 'right' : 'left', onClose);
  // The screen changes at once, behind the menu while it leaves
  const go = (target: NavView) => {
    props.onNavigate(target);
    close();
  };

  return (
    <div className="fixed inset-0 z-50 flex p-2 pt-[calc(0.5rem+var(--safe-top))] lg:hidden">
      <div ref={backdropRef} className="fixed inset-0 bg-black/60" onClick={dismiss} />
      <aside
        ref={panelRef}
        tabIndex={-1}
        role="dialog"
        aria-modal="true"
        aria-label={ar ? 'القائمة' : 'Menu'}
        {...dragProps}
        className="glass-shell relative z-10 flex h-full w-80 max-w-[calc(100vw-4rem)] touch-pan-y flex-col rounded-[2rem] p-4 pb-[calc(1rem+var(--safe-bottom))] outline-none"
      >
        <div className="flex items-center justify-between gap-3 pb-4">
          <button type="button" onClick={() => go({ kind: 'overview' })} className="flex items-center gap-2">
            <span className="flex h-10 w-10 items-center justify-center rounded-xl bg-[var(--pharos-cream)] p-1.5">
              <img src="/assets/pharosline-logo.png" alt="" className="h-full w-full object-contain" />
            </span>
            <span className="font-en text-sm font-bold tracking-tight">PHAROSLINE</span>
          </button>
          <button
            type="button"
            onClick={() => close()}
            aria-label={ar ? 'إغلاق القائمة الجانبية' : 'Close Navigation'}
            className="glass-layer flex h-11 w-11 items-center justify-center rounded-full"
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        <div className="no-scrollbar relative isolate min-h-0 flex-1 overflow-y-auto overscroll-contain">
          <SlidingPill />
          <nav aria-label={ar ? 'القيادة المركزية' : 'Command Center'}>
            {SCREENS.map(({ kind, label, icon: Icon }, index) => {
              const badge = screenBadge(kind, overview);
              return (
                <button
                  key={kind}
                  type="button"
                  onClick={() => go({ kind })}
                  aria-current={view.kind === kind ? 'page' : undefined}
                  style={order(index)}
                  className={itemClass(view.kind === kind)}
                >
                  <Icon className="h-5 w-5 shrink-0" />
                  <span className="min-w-0 flex-1 truncate">{label[lang]}</span>
                  {badge > 0 && <span className="ltr-value badge-in rounded-full bg-[var(--pharos-amber)] px-2 text-xs text-[#11100E]">{badge}</span>}
                </button>
              );
            })}
          </nav>
          <nav aria-label={ar ? 'المشاريع المعزولة' : 'Isolated Workspaces'} className="mt-2 border-t border-[var(--glass-border)] pt-2">
            {(overview?.workspaces ?? []).map((ws, index) => {
              const active = view.kind === 'workspace' && view.slug === ws.slug;
              const theme = getWorkspaceTheme(ws.slug);
              return (
                <button
                  key={ws.id}
                  type="button"
                  onClick={() => go({ kind: 'workspace', slug: ws.slug, tab: 'leads' })}
                  aria-current={active ? 'page' : undefined}
                  style={order(SCREENS.length + index)}
                  className={itemClass(active)}
                >
                  <span
                    className="font-en flex h-6 w-6 shrink-0 items-center justify-center rounded-full text-xs"
                    style={{ backgroundColor: theme.accent, color: theme.accentText }}
                  >
                    {ws.nameEn.slice(0, 1)}
                  </span>
                  <span className="min-w-0 flex-1 truncate">{ar ? ws.nameAr : ws.nameEn}</span>
                  <span className="ltr-value text-xs opacity-80">{ws.leadsCount}</span>
                </button>
              );
            })}
          </nav>
        </div>

        <div className="space-y-4 border-t border-[var(--glass-border)] pt-4">
          <PreferenceSwitches {...props} />
          <div className="flex items-center gap-3 text-xs">
            <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-full bg-[var(--solid)] font-bold text-[var(--on-solid)]">
              {user.displayName.slice(0, 2).toUpperCase()}
            </span>
            <div className="min-w-0 flex-1">
              <div className="truncate font-bold">{user.displayName}</div>
              <div className="ltr-value truncate text-[var(--text-muted)]">{user.email}</div>
            </div>
            <button
              type="button"
              onClick={props.onLogout}
              aria-label={ar ? 'تسجيل الخروج' : 'Sign out'}
              className="flex h-11 w-11 items-center justify-center rounded-full text-[var(--text-muted)]"
            >
              <LogOut className="h-5 w-5" />
            </button>
          </div>
        </div>
      </aside>
    </div>
  );
}
