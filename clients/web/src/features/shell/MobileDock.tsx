import { useEffect, useRef, useState, type CSSProperties } from 'react';
import { createPortal } from 'react-dom';
import { Bell, ChevronLeft, Inbox, LayoutDashboard, Layers, Presentation } from 'lucide-react';
import { useSlideAway } from '../../components/motion/useSlideAway';
import { cn } from '../../components/ui/GlassPrimitives';
import { haptic } from '../../lib/haptics';
import { lessMotion } from '../../lib/press';
import { getWorkspaceTheme } from '../../lib/workspaceTheme';
import { screenBadge, type NavView, type ShellProps } from './navigation';

const TABS = [
  { key: 'overview', label: { ar: 'الرئيسية', en: 'Home' }, icon: LayoutDashboard },
  { key: 'workspace', label: { ar: 'المشاريع', en: 'Projects' }, icon: Layers },
  { key: 'pitches', label: { ar: 'العروض', en: 'Pitches' }, icon: Presentation },
  { key: 'inbox', label: { ar: 'الرسائل', en: 'Inbox' }, icon: Inbox },
  { key: 'pending', label: { ar: 'القرارات', en: 'Decisions' }, icon: Bell },
] as const;

/** Phones and tablets: the five everyday places under the thumb. The open one stretches to show its name. */
export function MobileDock(props: ShellProps) {
  const { view, lang, overview, onNavigate } = props;
  const [choosing, setChoosing] = useState(false);
  const pillRef = useRef<HTMLSpanElement>(null);
  const active = TABS.findIndex((tab) => tab.key === view.kind);
  // On a screen that is not in the bar the pill fades where it was
  const shown = useRef(0);
  const from = shown.current;
  if (active >= 0) shown.current = active;

  useEffect(() => {
    if (active < 0 || active === from || lessMotion()) return;
    const pull = Math.min(3, Math.abs(active - from));
    pillRef.current?.animate([{ scale: '1 1' }, { scale: `${1 + pull * 0.09} ${1 - pull * 0.07}`, offset: 0.3 }, { scale: '1 1' }], { duration: 440, easing: 'ease-out' });
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [active]);

  const open = (key: (typeof TABS)[number]['key']) => {
    haptic('tap');
    if (key === 'workspace') setChoosing(true);
    else onNavigate({ kind: key });
  };

  return (
    <>
      <nav aria-label={lang === 'ar' ? 'التنقل السريع' : 'Quick navigation'} className="dock lg:hidden">
        <div
          className="dock-row"
          style={
            {
              '--count': TABS.length,
              '--active': shown.current,
              gridTemplateColumns: TABS.map((_, index) => (index === active ? '2.1fr' : '1fr')).join(' '),
            } as CSSProperties
          }
        >
          <span ref={pillRef} aria-hidden="true" className="dock-pill" style={{ opacity: active < 0 ? 0 : 1 }} />
          {TABS.map(({ key, label, icon: Icon }, index) => {
            const badge = key === 'workspace' || key === 'overview' || key === 'pitches' ? 0 : screenBadge(key, overview);
            return (
              <button
                key={key}
                type="button"
                onClick={() => open(key)}
                aria-label={label[lang]}
                aria-current={index === active ? 'page' : undefined}
                aria-haspopup={key === 'workspace' ? 'dialog' : undefined}
                className="dock-item"
              >
                <span className="relative">
                  <Icon className="h-5 w-5" strokeWidth={index === active ? 2.4 : 2} />
                  {badge > 0 && (
                    <span key={badge} className="ltr-value badge-in absolute -top-2 -end-2 flex h-4 min-w-4 items-center justify-center rounded-full bg-[var(--pharos-amber)] px-1 text-[10px] font-bold text-[#11100E]">
                      {badge > 99 ? '99+' : badge}
                    </span>
                  )}
                </span>
                <span className="dock-label text-xs font-bold">
                  <span>
                    <span className="ps-2">{label[lang]}</span>
                  </span>
                </span>
              </button>
            );
          })}
        </div>
      </nav>
      {/* On the page itself, so it covers Fairouz too */}
      {choosing && createPortal(<ProjectSheet {...props} onClose={() => setChoosing(false)} />, document.body)}
    </>
  );
}

function ProjectSheet({ view, lang, overview, onNavigate, onClose }: ShellProps & { onClose: () => void }) {
  const { panelRef, backdropRef, close, dismiss, dragProps } = useSlideAway('down', onClose);
  const title = lang === 'ar' ? 'افتح مشروع' : 'Open a project';
  const go = (target: NavView) => {
    onNavigate(target);
    close();
  };
  return (
    <div className="fixed inset-0 z-50 flex items-end lg:hidden">
      <div ref={backdropRef} className="absolute inset-0 bg-black/60" onClick={dismiss} />
      <section
        ref={panelRef}
        tabIndex={-1}
        role="dialog"
        aria-modal="true"
        aria-label={title}
        {...dragProps}
        className="sheet relative mx-auto w-full max-w-lg touch-none rounded-t-[2rem] bg-[var(--shell)] px-4 pb-[calc(1.5rem+var(--safe-bottom))] outline-none"
      >
        <span aria-hidden="true" className="mx-auto mt-3 block h-1 w-10 rounded-full bg-[var(--glass-border-strong)]" />
        <h2 className="py-4 text-xl">{title}</h2>
        <div className="space-y-2">
          {(overview?.workspaces ?? []).map((ws, index) => {
            const theme = getWorkspaceTheme(ws.slug);
            const isOpen = view.kind === 'workspace' && view.slug === ws.slug;
            return (
              <button
                key={ws.id}
                type="button"
                onClick={() => go({ kind: 'workspace', slug: ws.slug, tab: 'leads' })}
                style={{ '--i': index } as CSSProperties}
                className={cn(
                  'stagger-row flex min-h-16 w-full items-center gap-4 rounded-full border bg-[var(--panel)] p-2 pe-4 text-start',
                  isOpen ? 'border-[var(--pharos-amber)]' : 'border-[var(--glass-border)]',
                )}
              >
                <span
                  className="font-en flex h-12 w-12 shrink-0 items-center justify-center rounded-full text-xl font-bold"
                  style={{ backgroundColor: theme.accent, color: theme.accentText }}
                >
                  {ws.nameEn.slice(0, 1)}
                </span>
                <span className="min-w-0 flex-1">
                  <span className="block truncate text-sm font-bold">{lang === 'ar' ? ws.nameAr : ws.nameEn}</span>
                  <span className="block text-xs text-[var(--text-secondary)]">
                    {lang === 'ar' ? `${ws.leadsCount} عميل · ${ws.openDealsCount} صفقة` : `${ws.leadsCount} leads · ${ws.openDealsCount} deals`}
                  </span>
                </span>
                <ChevronLeft className="h-5 w-5 shrink-0 text-[var(--text-muted)] ltr:rotate-180" />
              </button>
            );
          })}
        </div>
      </section>
    </div>
  );
}
