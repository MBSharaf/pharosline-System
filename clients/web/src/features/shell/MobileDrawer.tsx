import { LogOut, X } from 'lucide-react';
import { cn } from '../../components/ui/GlassPrimitives';
import type { OwnerProfile } from '../../lib/api';
import { getWorkspaceTheme } from '../../lib/workspaceTheme';
import { SCREENS, screenBadge, type NavView, type ShellProps } from './navigation';
import { PreferenceSwitches } from './ShellParts';

const itemClass = (active: boolean) =>
  cn(
    'flex min-h-11 w-full items-center gap-3 rounded-full px-4 text-start text-xs font-bold transition',
    active ? 'bg-[var(--solid)] text-[var(--on-solid)]' : 'text-[var(--text-secondary)] active:bg-[var(--glass-surface-subtle)]',
  );

export function MobileDrawer(props: ShellProps & { user: OwnerProfile; onClose: () => void }) {
  const { view, lang, overview, user, onClose } = props;
  const ar = lang === 'ar';
  const go = (target: NavView) => {
    props.onNavigate(target);
    onClose();
  };

  return (
    <div className="fixed inset-0 z-50 flex lg:hidden">
      <div className="fade-in fixed inset-0 bg-black/60" onClick={onClose} />
      <aside className="drawer-in relative z-10 flex h-full w-72 flex-col bg-[var(--shell)] p-4">
        <div className="flex items-center justify-between gap-3 pb-4">
          <button type="button" onClick={() => go({ kind: 'overview' })} className="flex items-center gap-2.5">
            <span className="flex h-10 w-10 items-center justify-center rounded-xl bg-[var(--pharos-cream)] p-1.5">
              <img src="/assets/pharosline-logo.png" alt="" className="h-full w-full object-contain" />
            </span>
            <span className="font-en text-sm font-bold tracking-tight">PHAROSLINE</span>
          </button>
          <button
            type="button"
            onClick={onClose}
            aria-label={ar ? 'إغلاق القائمة الجانبية' : 'Close Navigation'}
            className="flex h-11 w-11 items-center justify-center rounded-full bg-[var(--panel)]"
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        <div className="min-h-0 flex-1 space-y-4 overflow-y-auto">
          <nav aria-label={ar ? 'القيادة المركزية' : 'Command Center'}>
            {SCREENS.map(({ kind, label, icon: Icon }) => {
              const badge = screenBadge(kind, overview);
              return (
                <button
                  key={kind}
                  type="button"
                  onClick={() => go({ kind })}
                  aria-current={view.kind === kind ? 'page' : undefined}
                  className={itemClass(view.kind === kind)}
                >
                  <Icon className="h-4 w-4 shrink-0" />
                  <span className="min-w-0 flex-1 truncate">{label[lang]}</span>
                  {badge > 0 && (
                    <span className="ltr-value rounded-full bg-[var(--pharos-amber)] px-2 py-0.5 text-[10px] text-[#11100E]">{badge}</span>
                  )}
                </button>
              );
            })}
          </nav>
          <nav aria-label={ar ? 'المشاريع المعزولة' : 'Isolated Workspaces'} className="border-t border-[var(--glass-border)] pt-3">
            {(overview?.workspaces ?? []).map((ws) => {
              const active = view.kind === 'workspace' && view.slug === ws.slug;
              return (
                <button
                  key={ws.id}
                  type="button"
                  onClick={() => go({ kind: 'workspace', slug: ws.slug, tab: 'leads' })}
                  aria-current={active ? 'page' : undefined}
                  className={itemClass(active)}
                >
                  <span
                    className="mx-0.5 h-2.5 w-2.5 shrink-0 rounded-full"
                    style={{ backgroundColor: getWorkspaceTheme(ws.slug).accent }}
                  />
                  <span className="min-w-0 flex-1 truncate">{ar ? ws.nameAr : ws.nameEn}</span>
                  <span className="ltr-value text-[11px] opacity-70">{ws.leadsCount}</span>
                </button>
              );
            })}
          </nav>
        </div>

        <div className="space-y-3 border-t border-[var(--glass-border)] pt-3">
          <PreferenceSwitches {...props} />
          <div className="flex items-center gap-2.5 text-xs">
            <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-full bg-[var(--solid)] font-bold text-[var(--on-solid)]">
              {user.displayName.slice(0, 2).toUpperCase()}
            </span>
            <div className="min-w-0 flex-1">
              <div className="truncate font-bold">{user.displayName}</div>
              <div className="ltr-value truncate text-[10px] text-[var(--text-muted)]">{user.email}</div>
            </div>
            <button
              type="button"
              onClick={props.onLogout}
              aria-label={ar ? 'تسجيل الخروج' : 'Sign out'}
              className="flex h-11 w-11 items-center justify-center rounded-full text-[var(--text-muted)]"
            >
              <LogOut className="h-4.5 w-4.5" />
            </button>
          </div>
        </div>
      </aside>
    </div>
  );
}
