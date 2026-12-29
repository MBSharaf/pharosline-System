import type { CSSProperties } from 'react';
import { cn } from '../ui/GlassPrimitives';

type Shape = 'home' | 'page' | 'list' | 'cards' | 'board';

const Bone = ({ className }: { className: string }) => <span className={cn('bone block', className)} />;

function Card({ index, tall }: { index: number; tall?: boolean }) {
  return (
    <div className="stagger-row rounded-3xl border border-[var(--glass-border)] p-4" style={{ '--i': index } as CSSProperties}>
      <Bone className="h-5 w-1/2 rounded-full" />
      <Bone className="mt-4 h-3 w-full rounded-full" />
      <Bone className="mt-2 h-3 w-4/5 rounded-full" />
      {tall && <Bone className="mt-4 h-24 w-full rounded-2xl" />}
    </div>
  );
}

function Row({ index }: { index: number }) {
  return (
    <div className="stagger-row flex items-center gap-4 py-4" style={{ '--i': index } as CSSProperties}>
      <Bone className="h-12 w-12 shrink-0 rounded-full" />
      <span className="flex-1">
        <Bone className="h-4 w-2/5 rounded-full" />
        <Bone className="mt-2 h-3 w-3/5 rounded-full" />
      </span>
      <Bone className="h-6 w-16 rounded-full" />
    </div>
  );
}

const times = (count: number) => Array.from({ length: count }, (_, index) => index);

/** The shape of what is coming, so nothing jumps when the data lands. It waits a moment: a fast answer shows no skeleton at all. */
export function Skeleton({ shape, className }: { shape: Shape; className?: string }) {
  return (
    <div role="status" className={cn('skeleton', className)}>
      <span className="sr-only">جاري التحميل</span>
      <div aria-hidden="true">
        {shape === 'home' && (
          <>
            <Bone className="h-8 w-32 rounded-full" />
            <Bone className="mt-4 h-20 w-28 rounded-3xl" />
            <Bone className="mt-6 h-12 w-40 rounded-full" />
            <Bone className="mt-4 mb-6 h-20 w-full rounded-3xl" />
            <div className="grid gap-6 lg:grid-cols-2">{times(4).map((i) => <Card key={i} index={i} tall />)}</div>
          </>
        )}
        {shape === 'page' && (
          <>
            <Bone className="mb-4 h-32 w-full rounded-3xl" />
            <div className="mb-4 grid grid-cols-2 gap-4 xl:grid-cols-4">{times(4).map((i) => <Card key={i} index={i} />)}</div>
            {times(3).map((i) => <Row key={i} index={i + 4} />)}
          </>
        )}
        {shape === 'list' && <div className="divide-y divide-[var(--glass-border)]">{times(5).map((i) => <Row key={i} index={i} />)}</div>}
        {shape === 'cards' && <div className="grid gap-4 lg:grid-cols-2">{times(4).map((i) => <Card key={i} index={i} tall />)}</div>}
        {shape === 'board' && (
          <div className="flex gap-3 overflow-hidden">
            {times(4).map((i) => <div key={i} className="min-w-[260px] flex-1"><Card index={i} tall /></div>)}
          </div>
        )}
      </div>
    </div>
  );
}
