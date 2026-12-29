import { useCallback, useEffect, useRef, type PointerEvent } from 'react';
import { lessMotion } from '../../lib/press';

const LEAVE_MS = 220;
const START_PX = 8;
const CLOSE_PX = 90;
const CLOSE_SPEED = 0.45;
const FRICTION = 0.15;

export type SlideTo = 'left' | 'right' | 'down';

/** A panel that leaves the way it came: on its button, on Escape, or thrown with the finger. */
export function useSlideAway(to: SlideTo, onClosed: () => void) {
  const panelRef = useRef<HTMLElement>(null);
  const backdropRef = useRef<HTMLDivElement>(null);
  const drag = useRef<{ id: number; x: number; y: number; at: number; moving: boolean; way: number } | null>(null);
  const leaving = useRef(false);
  const vertical = to === 'down';
  const sign = to === 'left' ? -1 : 1;

  const moveTo = (px: number) => (vertical ? `0 ${px}px` : `${px}px 0`);

  const close = useCallback(
    (then?: () => void) => {
      if (leaving.current) return;
      leaving.current = true;
      const done = () => {
        onClosed();
        then?.();
      };
      const panel = panelRef.current;
      if (!panel || lessMotion()) return done();
      const away = vertical ? '0 110%' : `${sign * 110}% 0`;
      panel.animate([{ translate: panel.style.translate || '0 0' }, { translate: away }], { duration: LEAVE_MS, easing: 'cubic-bezier(0.32, 0.72, 0, 1)', fill: 'forwards' });
      backdropRef.current?.animate([{ opacity: 1 }, { opacity: 0 }], { duration: LEAVE_MS, fill: 'forwards' });
      window.setTimeout(done, LEAVE_MS);
    },
    [onClosed, sign, vertical],
  );

  useEffect(() => panelRef.current?.focus({ preventScroll: true }), []);

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => event.key === 'Escape' && close();
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, [close]);

  const end = (event: PointerEvent) => {
    const start = drag.current;
    drag.current = null;
    const panel = panelRef.current;
    if (!start?.moving || !panel || start.id !== event.pointerId) return;
    if (start.way > CLOSE_PX || start.way / (event.timeStamp - start.at) > CLOSE_SPEED) return close();
    panel.animate([{ translate: panel.style.translate }, { translate: '0 0' }], { duration: 320, easing: 'cubic-bezier(0.23, 1, 0.32, 1)' });
    panel.style.translate = '';
  };

  const dragProps = {
    onPointerDown: (event: PointerEvent) => {
      if (drag.current || event.pointerType === 'mouse') return;
      drag.current = { id: event.pointerId, x: event.clientX, y: event.clientY, at: event.timeStamp, moving: false, way: 0 };
    },
    onPointerMove: (event: PointerEvent) => {
      const start = drag.current;
      const panel = panelRef.current;
      if (!start || !panel || start.id !== event.pointerId) return;
      const along = vertical ? event.clientY - start.y : (event.clientX - start.x) * sign;
      const across = vertical ? event.clientX - start.x : event.clientY - start.y;
      if (!start.moving) {
        if (Math.abs(along) < START_PX || Math.abs(along) < Math.abs(across)) return;
        start.moving = true;
        panel.setPointerCapture(event.pointerId);
      }
      start.way = along;
      // Pulled the wrong way it gives a little instead of stopping dead
      panel.style.translate = moveTo((along > 0 ? along : along * FRICTION) * (vertical ? 1 : sign));
    },
    onPointerUp: end,
    onPointerCancel: end,
  };

  return { panelRef, backdropRef, close, dragProps };
}
