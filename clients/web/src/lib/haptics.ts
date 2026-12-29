const PATTERNS = {
  /** Moving between places */
  tap: 8,
  /** The server confirmed what the owner did */
  success: [12, 70, 22],
  /** It did not work, or it was undone */
  error: [40, 60, 40],
  /** A held button has filled */
  hold: 30,
} as const;

/** Android phones only: Safari on iPhone does not let a web app move the motor, and there the call does nothing. */
export function haptic(kind: keyof typeof PATTERNS) {
  navigator.vibrate?.(PATTERNS[kind] as number | number[]);
}
