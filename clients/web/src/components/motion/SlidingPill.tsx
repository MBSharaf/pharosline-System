import { useLayoutEffect, useRef } from 'react';
import { lessMotion } from '../../lib/press';
import { cn } from '../ui/GlassPrimitives';

const ACTIVE = '[aria-current="page"], [aria-pressed="true"], [data-active="true"]';
const FAST_JUMP_PX = 260;

/**
 * Put it first inside a `relative isolate` row of tabs. It finds the open tab by itself and slides there;
 * the further it has to go, the more it stretches on the way.
 */
export function SlidingPill({ line = false }: { line?: boolean }) {
  const ref = useRef<HTMLSpanElement>(null);
  const last = useRef<{ x: number; y: number } | null>(null);

  const place = () => {
    const pill = ref.current;
    const row = pill?.parentElement;
    if (!pill || !row) return;
    const tab = row.querySelector<HTMLElement>(ACTIVE);
    pill.style.opacity = tab ? '1' : '0';
    if (!tab) return;
    // Layout sizes, not getBoundingClientRect sizes: the tab may be scaled down by the press right now
    let x = 0;
    let y = 0;
    for (let el: HTMLElement | null = tab; el && el !== row; el = el.offsetParent as HTMLElement | null) {
      x += el.offsetLeft;
      y += el.offsetTop;
    }
    const before = last.current;
    if (before && before.x === x && before.y === y && pill.offsetWidth === tab.offsetWidth) return;
    pill.style.translate = `${x}px ${line ? y + tab.offsetHeight : y}px`;
    pill.style.width = `${tab.offsetWidth}px`;
    pill.style.height = `${tab.offsetHeight}px`;
    last.current = { x, y };
    if (!before) {
      // The first placement must not slide in from the corner
      requestAnimationFrame(() => pill.setAttribute('data-ready', ''));
      return;
    }
    if (line || lessMotion()) return;
    const pull = Math.min(1, Math.hypot(x - before.x, y - before.y) / FAST_JUMP_PX);
    const sideways = Math.abs(x - before.x) >= Math.abs(y - before.y);
    const stretched = sideways ? `${1 + pull * 0.22} ${1 - pull * 0.2}` : `${1 - pull * 0.06} ${1 + pull * 0.3}`;
    pill.animate([{ scale: '1 1' }, { scale: stretched, offset: 0.3 }, { scale: '1 1' }], { duration: 420, easing: 'ease-out' });
  };

  useLayoutEffect(place);
  useLayoutEffect(() => {
    const row = ref.current?.parentElement;
    if (!row) return;
    const observer = new ResizeObserver(place);
    observer.observe(row);
    // The font arriving changes the width of the names, not of the row
    void document.fonts?.ready.then(place);
    return () => observer.disconnect();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  return <span ref={ref} aria-hidden="true" className={cn('slide-pill', line && 'slide-line')} />;
}
