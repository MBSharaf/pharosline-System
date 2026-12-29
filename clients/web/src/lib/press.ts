const PLAY_MS = 700;
const RIPPLE_MS = 520;
const RIPPLE = 'radial-gradient(circle at var(--rx) var(--ry), color-mix(in srgb, currentColor 22%, transparent) var(--ripple), transparent calc(var(--ripple) + 1%))';

export const lessMotion = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;

/**
 * One listener for every button in the app: a ripple from the finger, and the icon's own move on phones, where
 * nothing can hover. It only paints on the button, so React's elements stay untouched.
 */
export function installPressFeedback() {
  document.addEventListener('pointerdown', (event) => {
    const button = (event.target as Element | null)?.closest?.('button');
    if (!button || button.disabled || lessMotion()) return;

    if (event.pointerType !== 'mouse') {
      button.dataset.play = '';
      window.setTimeout(() => delete button.dataset.play, PLAY_MS);
    }

    const box = button.getBoundingClientRect();
    button.style.setProperty('--rx', `${event.clientX - box.left}px`);
    button.style.setProperty('--ry', `${event.clientY - box.top}px`);
    button.animate(
      [
        { '--ripple': '0%', backgroundImage: RIPPLE },
        { '--ripple': '140%', backgroundImage: RIPPLE },
      ] as unknown as Keyframe[],
      { duration: RIPPLE_MS, easing: 'cubic-bezier(0.23, 1, 0.32, 1)' },
    );
  });

  // The soft light on cards follows the mouse
  document.addEventListener(
    'pointermove',
    (event) => {
      if (event.pointerType !== 'mouse') return;
      const card = (event.target as Element | null)?.closest?.<HTMLElement>('.glass-panel, .glass-hero-card');
      if (!card) return;
      const box = card.getBoundingClientRect();
      card.style.setProperty('--mx', `${event.clientX - box.left}px`);
      card.style.setProperty('--my', `${event.clientY - box.top}px`);
    },
    { passive: true },
  );
}
