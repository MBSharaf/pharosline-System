import { useCallback, useEffect, useLayoutEffect, useRef, type PointerEvent } from 'react';
import { lessMotion } from '../../lib/press';
import { spring } from '../../lib/spring';

const LEAVE_MS = 220;
const LEAVE_FAST_MS = 130;
const START_PX = 8;
const CLOSE_PX = 110;
const CLOSE_SPEED = 0.5;
const FRICTION = 0.15;
/** Just enough to settle without passing its place: a gap under a sheet would show */
const NO_OVERSHOOT = 35;

/** Where the panel goes when it closes. 'center' is a dialog in the middle of a computer screen. */
export type SlideTo = 'left' | 'right' | 'down' | 'center';

interface Drag {
  id: number;
  x: number;
  y: number;
  moving: boolean;
  way: number;
  at: number;
  speed: number;
}

/**
 * A panel that comes in on a spring and leaves the way it came: on its button, on Escape, or thrown with the finger.
 * While `mayThrow` says no, only its own button closes it, and a throw springs back.
 */
export function useSlideAway(to: SlideTo, onClosed: () => void, mayThrow: () => boolean = () => true) {
  const panelRef = useRef<HTMLElement>(null);
  const backdropRef = useRef<HTMLDivElement>(null);
  const drag = useRef<Drag | null>(null);
  const leaving = useRef(false);
  const vertical = to === 'down';
  const sign = to === 'left' ? -1 : 1;
  const away = to === 'center' ? { scale: '0.95', opacity: 0 } : { translate: vertical ? '0 105%' : `${sign * 105}% 0` };
  const home = to === 'center' ? { scale: '1', opacity: 1 } : { translate: '0 0' };

  const latest = useRef({ onClosed, mayThrow });
  latest.current = { onClosed, mayThrow };

  useLayoutEffect(() => {
    const panel = panelRef.current;
    panel?.focus({ preventScroll: true });
    if (lessMotion()) return;
    panel?.animate([away, home] as Keyframe[], spring({ damping: NO_OVERSHOOT }));
    backdropRef.current?.animate([{ opacity: 0 }, { opacity: 1 }], 200);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const close = useCallback(
    (then?: () => void, duration = LEAVE_MS) => {
      if (leaving.current) return;
      leaving.current = true;
      const done = () => {
        latest.current.onClosed();
        then?.();
      };
      const panel = panelRef.current;
      if (!panel || lessMotion()) return done();
      // From wherever it is right now, even if it is still on its way in
      const now = getComputedStyle(panel);
      const from = to === 'center' ? { scale: now.scale, opacity: now.opacity } : { translate: now.translate };
      panel.getAnimations().forEach((animation) => animation.cancel());
      panel.animate([from, away] as Keyframe[], { duration, easing: 'cubic-bezier(0.32, 0.72, 0, 1)', fill: 'forwards' });
      backdropRef.current?.animate([{ opacity: 1 }, { opacity: 0 }], { duration, fill: 'forwards' });
      window.setTimeout(done, duration);
    },
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [to],
  );

  /** Escape and a press outside: they ask first. */
  const dismiss = useCallback(() => {
    if (latest.current.mayThrow()) close();
  }, [close]);

  useEffect(() => {
    const onKey = (event: KeyboardEvent) => event.key === 'Escape' && dismiss();
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, [dismiss]);

  // Chrome takes a fast throw for a scroll and swallows the next tap; while the panel is dragged the finger is ours
  useEffect(() => {
    const panel = panelRef.current;
    const claim = (event: TouchEvent) => {
      if (drag.current?.moving && event.cancelable) event.preventDefault();
    };
    panel?.addEventListener('touchmove', claim, { passive: false });
    return () => panel?.removeEventListener('touchmove', claim);
  }, []);

  const end = (event: PointerEvent) => {
    const start = drag.current;
    drag.current = null;
    const panel = panelRef.current;
    if (!start?.moving || !panel || start.id !== event.pointerId) return;
    const thrown = event.type === 'pointerup' && (start.way > CLOSE_PX || (start.way > 0 && start.speed > CLOSE_SPEED));
    if (thrown && latest.current.mayThrow()) return close(undefined, start.speed > CLOSE_SPEED ? LEAVE_FAST_MS : LEAVE_MS);
    const from = panel.style.translate;
    panel.style.translate = '';
    // Speed is in px per ms toward the edge; the spring wants distances per second toward home
    const speed = start.way === 0 ? 0 : (-start.speed * 1000) / start.way;
    if (!lessMotion()) panel.animate([{ translate: from }, { translate: '0 0' }], spring({ damping: NO_OVERSHOOT, speed: Math.max(-12, Math.min(12, speed)) }));
  };

  const dragProps = {
    onPointerDown: (event: PointerEvent) => {
      if (to === 'center' || drag.current || event.pointerType === 'mouse') return;
      drag.current = { id: event.pointerId, x: event.clientX, y: event.clientY, moving: false, way: 0, at: event.timeStamp, speed: 0 };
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
        event.currentTarget.setPointerCapture(event.pointerId);
      }
      const passed = Math.max(1, event.timeStamp - start.at);
      start.speed = start.speed * 0.4 + ((along - start.way) / passed) * 0.6;
      start.way = along;
      start.at = event.timeStamp;
      // Pulled the wrong way, or not allowed to close, it gives a little instead of stopping dead
      const free = along > 0 && latest.current.mayThrow();
      const px = (free ? along : along * FRICTION) * (vertical ? 1 : sign);
      panel.style.translate = vertical ? `0 ${px}px` : `${px}px 0`;
    },
    onPointerUp: end,
    onPointerCancel: end,
  };

  return { panelRef, backdropRef, close, dismiss, dragProps };
}
