const STIFFNESS = 300;
const STEP_S = 1 / 60;
const LONGEST_S = 1.2;
const STILL = 0.002;

/**
 * A real spring, sampled into a CSS easing: its length comes out of the physics, not out of a number we picked.
 * `speed` is how fast the thing already moves toward its place, in whole distances per second, so a panel let go
 * in the middle of a swipe carries on at the finger's speed.
 */
export function spring({ damping = 30, speed = 0 }: { damping?: number; speed?: number } = {}) {
  const points = [0];
  let position = 0;
  let velocity = speed;
  let time = 0;
  while (time < LONGEST_S && (Math.abs(1 - position) > STILL || Math.abs(velocity) > STILL * 10)) {
    velocity += (STIFFNESS * (1 - position) - damping * velocity) * STEP_S;
    position += velocity * STEP_S;
    time += STEP_S;
    points.push(Number(position.toFixed(4)));
  }
  points[points.length - 1] = 1;
  return { duration: time * 1000, easing: `linear(${points.join(',')})` };
}
