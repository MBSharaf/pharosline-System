import { useRef, useState } from 'react';
import { Search } from 'lucide-react';
import { SCREENS, workspaceTabs, type NavView, type ShellProps } from './navigation';

const MAX_RESULTS = 7;

interface Destination {
  key: string;
  name: string;
  /** Both languages, so either one finds it. */
  haystack: string;
  view: NavView;
}

/** Jumps to any screen or project section by typing part of its name. */
export function ScreenSearch({ lang, overview, onNavigate }: Pick<ShellProps, 'lang' | 'overview' | 'onNavigate'>) {
  const [query, setQuery] = useState('');
  const inputRef = useRef<HTMLInputElement>(null);
  const words = query.trim().toLowerCase().split(/\s+/).filter(Boolean);

  const screens: Destination[] = SCREENS.map((s) => ({
    key: s.kind,
    name: s.label[lang],
    haystack: `${s.label.ar} ${s.label.en} ${s.title.ar} ${s.title.en}`.toLowerCase(),
    view: { kind: s.kind },
  }));
  const sections: Destination[] = (overview?.workspaces ?? []).flatMap((ws) =>
    workspaceTabs(ws.slug).map((tab) => ({
      key: `${ws.slug}-${tab.key}`,
      name: `${lang === 'ar' ? ws.nameAr : ws.nameEn} · ${tab.label[lang]}`,
      haystack: `${ws.nameAr} ${ws.nameEn} ${ws.slug} ${tab.label.ar} ${tab.label.en}`.toLowerCase(),
      view: { kind: 'workspace' as const, slug: ws.slug, tab: tab.key },
    })),
  );
  const results =
    words.length === 0 ? [] : [...screens, ...sections].filter((d) => words.every((w) => d.haystack.includes(w))).slice(0, MAX_RESULTS);

  const go = (destination: Destination) => {
    onNavigate(destination.view);
    setQuery('');
    inputRef.current?.blur();
  };

  return (
    <form
      role="search"
      className="relative hidden xl:block"
      onSubmit={(event) => {
        event.preventDefault();
        if (results[0]) go(results[0]);
      }}
      onKeyDown={(event) => event.key === 'Escape' && setQuery('')}
      onBlur={(event) => !event.currentTarget.contains(event.relatedTarget) && setQuery('')}
    >
      <input
        ref={inputRef}
        value={query}
        onChange={(event) => setQuery(event.target.value)}
        aria-label={lang === 'ar' ? 'ابحث عن شاشة أو قسم' : 'Find a screen or section'}
        placeholder={lang === 'ar' ? 'ابحث عن شاشة أو قسم...' : 'Find a screen...'}
        className="h-11 w-56 rounded-full bg-[var(--panel)] ps-5 pe-11 text-xs text-[var(--text-primary)] placeholder:text-[var(--text-muted)] 2xl:w-72"
      />
      <Search aria-hidden="true" className="pointer-events-none absolute top-3.5 end-4 h-4 w-4 text-[var(--text-secondary)]" />
      {words.length > 0 && (
        <div className="popover rise-in absolute inset-x-0 top-full z-50 mt-2 rounded-3xl p-2">
          {results.map((destination) => (
            <button
              key={destination.key}
              type="button"
              onClick={() => go(destination)}
              className="block w-full truncate rounded-2xl px-3 py-2.5 text-start text-xs font-bold transition hover:bg-[var(--glass-surface-subtle)]"
            >
              {destination.name}
            </button>
          ))}
          {results.length === 0 && (
            <p className="px-3 py-2.5 text-xs text-[var(--text-muted)]">
              {lang === 'ar' ? 'مفيش شاشة بالاسم ده' : 'No screen by that name'}
            </p>
          )}
        </div>
      )}
    </form>
  );
}
