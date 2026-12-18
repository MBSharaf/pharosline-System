import { useEffect, useState } from 'react';
import { motion } from 'motion/react';
import headImage from '../../assets/fawzy/head.webp';
import leftArmImage from '../../assets/fawzy/left-arm.webp';
import leftLegImage from '../../assets/fawzy/left-leg.webp';
import rightArmImage from '../../assets/fawzy/right-arm.webp';
import rightLegImage from '../../assets/fawzy/right-leg.webp';
import torsoImage from '../../assets/fawzy/torso.webp';

export type FawzyMood =
  | 'idle'
  | 'walking'
  | 'waving'
  | 'listening'
  | 'thinking'
  | 'speaking'
  | 'celebrating'
  | 'alert';

interface FawzyCharacterRigProps {
  mood: FawzyMood;
  facing: 'right' | 'left';
  heightPx: number;
}

/**
 * Articulated Full-Body PHAROSLINE Robot ("فوزي" / Fawzy).
 * ZERO card, ZERO border, ZERO floating glow box — stands naturally on the bottom floor
 * using our 6 segmented high-res PNG body layers (legs, arms, torso, head) + live visor expressions!
 */
export function FawzyCharacterRig({ mood, facing, heightPx }: FawzyCharacterRigProps) {
  const [blinking, setBlinking] = useState(false);
  const [idlePlay, setIdlePlay] = useState<'none' | 'stretch' | 'look' | 'tap'>('none');

  // Natural eye blink every ~3.4 seconds
  useEffect(() => {
    const timer = window.setInterval(() => {
      if (mood === 'idle' || mood === 'walking' || mood === 'listening') {
        setBlinking(true);
        window.setTimeout(() => setBlinking(false), 140);
      }
    }, 3400);
    return () => window.clearInterval(timer);
  }, [mood]);

  // Playful spontaneous idle gestures so Fawzy feels entertaining and alive!
  useEffect(() => {
    if (mood !== 'idle') {
      setIdlePlay('none');
      return;
    }
    const timer = window.setInterval(() => {
      const choices: Array<'stretch' | 'look' | 'tap'> = ['stretch', 'look', 'tap'];
      const pick = choices[Math.floor(Math.random() * choices.length)];
      setIdlePlay(pick);
      window.setTimeout(() => setIdlePlay('none'), 1700);
    }, 6500);
    return () => window.clearInterval(timer);
  }, [mood]);

  const widthPx = Math.round(heightPx * (459 / 560));

  // === Limb Kinematics by Live State ===
  const leftLegAnim =
    mood === 'walking'
      ? { rotate: 0, y: 0 }
      : mood === 'celebrating'
        ? { rotate: [0, -10, 0], y: [0, -5, 0] }
        : idlePlay === 'tap'
          ? { rotate: [0, -8, 0, -8, 0] }
          : { rotate: 0, y: 0 };

  const rightLegAnim =
    mood === 'walking'
      ? { rotate: 0, y: 0 }
      : mood === 'celebrating'
        ? { rotate: [0, 10, 0], y: [0, -5, 0] }
        : { rotate: 0, y: 0 };

  const leftArmAnim =
    mood === 'walking'
      ? { rotate: 0 }
      : mood === 'waving'
        ? { rotate: [0, 14, 0] }
        : mood === 'listening'
          ? { rotate: -34 }
          : mood === 'thinking'
            ? { rotate: 8 }
            : mood === 'speaking'
              ? { rotate: [-10, -28, -6, -24, -10] }
              : mood === 'celebrating'
                ? { rotate: [0, 118, 92, 118, 0] }
                : mood === 'alert'
                  ? { rotate: [0, 26, 0, 26, 0] }
                  : idlePlay === 'stretch'
                    ? { rotate: [0, 42, 0] }
                    : { rotate: [0, 3, 0] };

  const rightArmAnim =
    mood === 'walking'
      ? { rotate: 0 }
      : mood === 'waving'
        ? { rotate: [-108, -78, -112, -80, -106] }
        : mood === 'listening'
          ? { rotate: [0, -12, 0] }
          : mood === 'thinking'
            ? { rotate: [-48, -56, -48] }
            : mood === 'speaking'
              ? { rotate: [-8, -36, -12, -44, -8] }
              : mood === 'celebrating'
                ? { rotate: [0, -118, -92, -118, 0] }
                : mood === 'alert'
                  ? { rotate: [0, -55, -35, -55, 0] }
                  : idlePlay === 'stretch'
                    ? { rotate: [0, -42, 0] }
                    : { rotate: [0, -3, 0] };

  const headAnim =
    mood === 'walking'
      ? { rotate: 0, y: 0 }
      : mood === 'waving'
        ? { rotate: [-9, 4, -7] }
        : mood === 'listening'
          ? { rotate: -6, y: 1 }
          : mood === 'thinking'
            ? { rotate: [8, 12, 8] }
            : mood === 'speaking'
              ? { rotate: [-4, 4, -2, 3, -4], y: [0, -1.5, 0] }
              : mood === 'celebrating'
                ? { rotate: [-8, 8, -8, 0] }
                : mood === 'alert'
                  ? { rotate: [-5, 5, -5, 5, 0] }
                  : idlePlay === 'look'
                    ? { rotate: [0, -11, 11, 0] }
                    : { rotate: 0, y: 0 };

  const bodyBounceAnim =
    mood === 'walking'
      ? { y: 0 }
      : mood === 'celebrating'
        ? { y: [0, -14, 0, -9, 0] }
        : mood === 'speaking'
          ? { y: [0, -1.5, 0] }
          : { y: 0 };

  // Walking is CSS (see index.css): it runs on the graphics chip instead of in script on every frame
  const walkClass = (part: 'leg' | 'arm' | 'head' | 'body', opposite = false) =>
    mood === 'walking' ? `fawzy-walk fawzy-walk-${part} ${opposite ? 'fawzy-walk-opposite' : ''}` : '';
  const loopTransition = (dur: number) => ({ duration: dur, repeat: Infinity, ease: 'easeInOut' as const });

  return (
    <div
      className="relative select-none"
      style={{
        width: widthPx,
        height: heightPx,
        transform: facing === 'left' ? 'scaleX(-1)' : 'scaleX(1)',
        transition: 'transform 220ms ease',
      }}
    >
      {/* Realistic Soft Contact Floor Shadow directly under boots (grounded, NOT floating!) */}
      <motion.div
        aria-hidden="true"
        animate={
          mood === 'celebrating'
            ? { scaleX: [1, 0.72, 1], opacity: [0.46, 0.25, 0.46] }
            : { scaleX: 1, opacity: 0.46 }
        }
        transition={mood === 'celebrating' ? loopTransition(1.1) : { duration: 0.3 }}
        style={{
          position: 'absolute',
          bottom: 0,
          left: '16%',
          right: '16%',
          height: Math.max(7, Math.round(heightPx * 0.085)),
          borderRadius: '9999px',
          background: 'radial-gradient(ellipse at center, rgba(0,0,0,0.58) 0%, rgba(0,0,0,0.22) 52%, transparent 76%)',
          pointerEvents: 'none',
        }}
      />

      {/* Articulated Body Group standing right on the shadow */}
      <motion.div
        animate={bodyBounceAnim}
        transition={mood === 'celebrating' ? { duration: 0.85, repeat: Infinity } : mood === 'speaking' ? { duration: 0.9, repeat: Infinity } : { duration: 0.3 }}
        className={`relative h-full w-full ${walkClass('body')}`}
      >
        {/* Layer 1: Left Leg */}
        <motion.img
          src={leftLegImage}
          alt=""
          draggable={false}
          animate={leftLegAnim}
          transition={{ duration: 0.55 }}
          style={{ transformOrigin: '37.69% 74.29%' }}
          className={`pointer-events-none absolute inset-0 h-full w-full object-contain ${walkClass('leg')}`}
        />

        {/* Layer 2: Right Leg */}
        <motion.img
          src={rightLegImage}
          alt=""
          draggable={false}
          animate={rightLegAnim}
          transition={{ duration: 0.55 }}
          style={{ transformOrigin: '62.31% 74.29%' }}
          className={`pointer-events-none absolute inset-0 h-full w-full object-contain ${walkClass('leg', true)}`}
        />

        {/* Layer 3: Left Arm (tucked behind torso rim) */}
        <motion.img
          src={leftArmImage}
          alt=""
          draggable={false}
          animate={leftArmAnim}
          transition={
            mood === 'speaking' || mood === 'celebrating' || mood === 'alert'
                ? loopTransition(0.95)
                : { duration: 0.45 }
          }
          style={{ transformOrigin: '28.54% 46.79%' }}
          className={`pointer-events-none absolute inset-0 h-full w-full object-contain ${walkClass('arm', true)}`}
        />

        {/* Layer 4: Right Arm (tucked behind torso rim — primary waving/gesturing arm!) */}
        <motion.img
          src={rightArmImage}
          alt=""
          draggable={false}
          animate={rightArmAnim}
          transition={
            mood === 'waving'
                ? loopTransition(0.68)
                : mood === 'speaking' || mood === 'thinking' || mood === 'celebrating' || mood === 'alert'
                  ? loopTransition(0.9)
                  : { duration: 0.45 }
          }
          style={{ transformOrigin: '71.46% 46.79%' }}
          className={`pointer-events-none absolute inset-0 h-full w-full object-contain ${walkClass('arm')}`}
        />

        {/* Layer 5: Torso Shell */}
        <img
          src={torsoImage}
          alt=""
          draggable={false}
          className="pointer-events-none absolute inset-0 h-full w-full object-contain"
        />

        {/* Layer 6: Head + Live Visor Expressions (Blink / Listening / Thinking / Speaking Wave / Alert) */}
        <motion.div
          animate={headAnim}
          transition={
            mood === 'speaking' || mood === 'waving' || mood === 'thinking'
                ? loopTransition(1.0)
                : mood === 'celebrating' || mood === 'alert'
                  ? { duration: 2.6, repeat: Infinity, ease: 'easeInOut' }
                  : { duration: idlePlay === 'look' ? 1.6 : 0.4, ease: 'easeInOut' }
          }
          style={{ transformOrigin: '50% 38.57%' }}
          className={`pointer-events-none absolute inset-0 h-full w-full ${walkClass('head')}`}
        >
          {/* The idle sway is CSS, so a standing Fawzy costs the phone no script time */}
          <div className={`relative h-full w-full ${mood === 'idle' ? 'fawzy-idle-sway' : ''}`}>
          <img
            src={headImage}
            alt="فوزي"
            draggable={false}
            className="h-full w-full object-contain"
          />

          {/* Subtle Visor Overlay strictly inside the robot's black face screen (ZERO outside glow!) */}
          <div
            style={{
              position: 'absolute',
              left: '33%',
              top: '18.5%',
              width: '34%',
              height: '15%',
              borderRadius: '38%',
              overflow: 'hidden',
              display: 'flex',
              flexDirection: 'column',
              alignItems: 'center',
              justifyContent: 'flex-end',
              paddingBottom: '6%',
            }}
          >
            {/* Eyelid Blink Shutter */}
            {blinking && (
              <div
                style={{
                  position: 'absolute',
                  inset: 0,
                  background: '#0d1518',
                  opacity: 0.92,
                }}
              />
            )}

            {/* Live Cyan Sound-Wave Mouth inside visor while Speaking */}
            {mood === 'speaking' && (
              <div className="flex items-end gap-[2px]">
                {[0, 1, 2, 3, 4].map((bar) => (
                  <motion.span
                    key={bar}
                    animate={{ height: ['2px', '7px', '3px', '8px', '2px'] }}
                    transition={{ duration: 0.42, repeat: Infinity, delay: bar * 0.07 }}
                    style={{ width: '2.5px', borderRadius: '2px', backgroundColor: '#22D3EE' }}
                  />
                ))}
              </div>
            )}

            {/* Thinking Dots inside visor */}
            {mood === 'thinking' && (
              <div className="flex items-center gap-[3px]">
                {[0, 1, 2].map((dot) => (
                  <motion.span
                    key={dot}
                    animate={{ opacity: [0.3, 1, 0.3], scale: [0.8, 1.25, 0.8] }}
                    transition={{ duration: 0.75, repeat: Infinity, delay: dot * 0.16 }}
                    style={{ width: '3.5px', height: '3.5px', borderRadius: '9999px', backgroundColor: '#22D3EE' }}
                  />
                ))}
              </div>
            )}

            {/* Subtle Cyan Ear/Visor Pulse while Listening */}
            {mood === 'listening' && (
              <motion.span
                animate={{ scaleX: [0.5, 1.15, 0.5], opacity: [0.5, 1, 0.5] }}
                transition={{ duration: 0.9, repeat: Infinity }}
                style={{ width: '42%', height: '2.5px', borderRadius: '9999px', backgroundColor: '#22D3EE' }}
              />
            )}

            {/* Amber Alert Dot inside visor when Urgent Alert */}
            {mood === 'alert' && (
              <motion.span
                animate={{ opacity: [0.4, 1, 0.4] }}
                transition={{ duration: 0.65, repeat: Infinity }}
                style={{ width: '5px', height: '5px', borderRadius: '9999px', backgroundColor: '#F59E0B' }}
              />
            )}
          </div>
          </div>
        </motion.div>
      </motion.div>
    </div>
  );
}
