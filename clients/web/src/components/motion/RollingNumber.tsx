import type { CSSProperties } from 'react';

/** Only bare numbers: a sentence with Arabic words in it must keep its own direction. */
const BARE_NUMBER = /^[+-]?\d[\d.,\s%]*$/;
const DIGITS = Array.from({ length: 10 }, (_, digit) => digit);

/** Digits roll to their new value like a counter; anything that is not a digit stays still. */
export function RollingNumber({ value }: { value: string | number }) {
  const text = String(value);
  if (!BARE_NUMBER.test(text)) return <>{text}</>;
  return (
    <span className="relative inline-block">
      <span className="sr-only">{text}</span>
      <span aria-hidden="true" className="roll">
        {[...text].map((char, index) => {
          const place = text.length - index;
          if (!/\d/.test(char)) return <span key={place} className="whitespace-pre">{char}</span>;
          return (
            <span key={place} className="roll-digit" style={{ '--digit': char, '--place': index } as CSSProperties}>
              <span className="roll-strip">
                {DIGITS.map((digit) => (
                  <span key={digit}>{digit}</span>
                ))}
              </span>
            </span>
          );
        })}
      </span>
    </span>
  );
}
