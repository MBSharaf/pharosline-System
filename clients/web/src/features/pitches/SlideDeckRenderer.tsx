import { Globe, Mail, Phone } from 'lucide-react';
import type { PresentationSlide } from '../../lib/api';

export type DeckTemplateKey = 'bento-modern' | 'editorial-proposal' | 'liquid-glass-dark';

export const DECK_TEMPLATE_OPTIONS: Array<{
  key: DeckTemplateKey;
  labelAr: string;
  descAr: string;
}> = [
  {
    key: 'bento-modern',
    labelAr: 'Bento Modern (قالب 1)',
    descAr: 'خلفية بيضاء نظيفة + بطاقات Bento سوداء وألوان المشروع',
  },
  {
    key: 'editorial-proposal',
    labelAr: 'Editorial Proposal (قالب 2)',
    descAr: 'أسلوب Swiss Agency + أعمدة 01–04 + Mockup هاتف',
  },
  {
    key: 'liquid-glass-dark',
    labelAr: 'Liquid Glass Dark (قالب 3)',
    descAr: 'زجاج فاخر داكن بهوية PHAROSLINE',
  },
];

interface Palette {
  primary: string;
  bright: string;
  deep: string;
  textOnBright: string;
  textOnDeep: string;
}

function getPalette(slug: string, accentHex: string): Palette {
  if (slug === 'supermalaab') {
    return { primary: '#0B6E4F', bright: '#34D399', deep: '#064E3B', textOnBright: '#0B1210', textOnDeep: '#FFFFFF' };
  }
  if (slug === 'denttag') {
    return { primary: '#0F766E', bright: '#2DD4BF', deep: '#115E59', textOnBright: '#081C1B', textOnDeep: '#FFFFFF' };
  }
  return {
    primary: accentHex || '#DD9933',
    bright: '#F5C518',
    deep: '#1F1B14',
    textOnBright: '#11100E',
    textOnDeep: '#FFFFFF',
  };
}

interface SlideDeckRendererProps {
  slide: PresentationSlide;
  totalSlides: number;
  templateKey: string;
  workspaceSlug: string;
  workspaceNameAr: string;
  workspaceNameEn: string;
  accentHex: string;
  targetBusinessName: string;
  targetCity: string;
  brandTaglineAr?: string;
  officialWebsite: string;
  officialEmail: string;
  officialPhone: string;
  language: string;
  compact?: boolean;
}

export function SlideDeckRenderer({
  slide,
  totalSlides,
  templateKey,
  workspaceSlug,
  workspaceNameAr,
  workspaceNameEn,
  accentHex,
  targetBusinessName,
  targetCity,
  brandTaglineAr,
  officialWebsite,
  officialEmail,
  officialPhone,
  language,
  compact = false,
}: SlideDeckRendererProps) {
  const pal = getPalette(workspaceSlug, accentHex);
  const isEn = language === 'en';
  const dir = isEn ? 'ltr' : 'rtl';
  const tpl = (templateKey || 'bento-modern') as DeckTemplateKey;
  const pad = compact ? 'p-5' : 'p-7 sm:p-10';

  // === TEMPLATE 1: BENTO MODERN (Ref Image 1) ===
  if (tpl === 'bento-modern') {
    return (
      <div
        dir={dir}
        className={`flex flex-col justify-between rounded-[2rem] border border-black/10 bg-[#F7F8FA] text-[#111315] shadow-2xl ${pad} ${compact ? 'min-h-[380px]' : 'min-h-[520px]'}`}
      >
        {/* Top Micro Navbar */}
        <div className="flex flex-wrap items-center justify-between gap-2 pb-3 text-[11px] text-neutral-500">
          <div className="flex items-center gap-2 font-black text-[#111315]">
            <img
              src="/assets/pharosline-logo.png"
              alt="Logo"
              className="h-7 w-7 rounded-lg border border-black/10 bg-white p-1 object-contain"
              onError={(e) => {
                (e.currentTarget as HTMLImageElement).style.display = 'none';
              }}
            />
            <span>{workspaceNameAr} · {workspaceNameEn}</span>
          </div>
          <span className="ltr-value rounded-full bg-[#111315] px-3 py-1 text-[10px] font-extrabold text-white">
            {slide.slideNumber} / {totalSlides}
          </span>
        </div>

        {/* Dynamic Bespoke Slide Body */}
        <div className="my-auto space-y-4 py-2">
          {slide.kind === 'Cover' ? (
            <>
              <div
                className="flex flex-col justify-between gap-5 rounded-3xl p-6 text-white md:flex-row md:items-center"
                style={{ background: `radial-gradient(circle at 80% 25%, ${pal.primary}55 0%, #111315 62%)` }}
              >
                <div className="space-y-2.5">
                  <span
                    className="inline-flex rounded-full px-3 py-1 text-[10px] font-black"
                    style={{ backgroundColor: pal.bright, color: pal.textOnBright }}
                  >
                    {workspaceNameEn}
                  </span>
                  <h2 className={`${compact ? 'text-xl' : 'text-3xl'} font-black leading-tight`}>{slide.title}</h2>
                  <p className="text-xs text-white/80 sm:text-sm">{slide.subtitle}</p>
                </div>
                <div className="hidden gap-2 md:flex">
                  <div className="h-32 w-10 rounded-2xl border border-white/15" style={{ background: `linear-gradient(180deg, rgba(255,255,255,0.2), ${pal.bright}44)` }} />
                  <div className="h-32 w-10 rounded-2xl border border-white/15 opacity-75" style={{ background: `linear-gradient(180deg, rgba(255,255,255,0.14), ${pal.bright}33)` }} />
                  <div className="h-32 w-10 rounded-2xl border border-white/15 opacity-50" style={{ background: `linear-gradient(180deg, rgba(255,255,255,0.1), ${pal.bright}22)` }} />
                </div>
              </div>
              <div className="grid grid-cols-1 gap-3 md:grid-cols-3">
                <div className="rounded-2xl p-4" style={{ backgroundColor: pal.bright, color: pal.textOnBright }}>
                  <div className="text-[10px] font-extrabold opacity-75">{isEn ? 'CORE FOCUS' : 'المحور الرئيسي'}</div>
                  <div className="mt-1 text-xs font-black">{slide.bullets[0] ?? brandTaglineAr}</div>
                </div>
                <div className="rounded-2xl border border-black/10 bg-white p-4">
                  <div className="text-[10px] font-bold text-neutral-500">{slide.metricLabel ?? workspaceNameAr}</div>
                  <div className="mt-1 text-base font-black text-[#111315]">{slide.metricValue ?? workspaceNameEn}</div>
                </div>
                <div className="rounded-2xl p-4" style={{ backgroundColor: pal.deep, color: pal.textOnDeep }}>
                  <div className="text-[10px] font-bold opacity-80">{isEn ? 'PREPARED FOR' : 'مُعد خصيصاً لـ'}</div>
                  <div className="mt-1 text-xs font-black">{targetBusinessName}</div>
                  <div className="mt-0.5 text-[10px] opacity-80">{targetCity}</div>
                </div>
              </div>
            </>
          ) : slide.kind === 'Agenda' ? (
            <>
              <div className="grid grid-cols-2 gap-2.5 sm:grid-cols-3">
                {slide.bullets.slice(0, 6).map((b, i) => (
                  <div
                    key={i}
                    className="flex min-h-[82px] flex-col justify-between rounded-2xl p-3.5"
                    style={
                      i === 2
                        ? { backgroundColor: pal.bright, color: pal.textOnBright }
                        : i === 3
                          ? { backgroundColor: pal.deep, color: pal.textOnDeep }
                          : { backgroundColor: '#ECEEF2', color: '#111315' }
                    }
                  >
                    <span className="ltr-value text-[10px] font-black opacity-60">0{i + 1}</span>
                    <div className="text-xs font-extrabold leading-snug">{b}</div>
                  </div>
                ))}
              </div>
              <div className="flex flex-wrap items-end justify-between gap-2 pt-2">
                <h2 className={`${compact ? 'text-xl' : 'text-3xl'} font-black`}>{slide.title}</h2>
                <p className="max-w-md text-xs text-neutral-500">{slide.subtitle}</p>
              </div>
            </>
          ) : slide.kind === 'ProductModules' || slide.kind === 'Pricing' ? (
            <div className="grid grid-cols-1 items-center gap-5 lg:grid-cols-12">
              <div className="space-y-2.5 lg:col-span-5">
                <span className="inline-flex rounded-full px-3 py-1 text-[10px] font-black text-white" style={{ backgroundColor: pal.deep }}>
                  {slide.metricLabel ?? slide.kind}
                </span>
                <h2 className={`${compact ? 'text-xl' : 'text-2xl'} font-black leading-snug`}>{slide.title}</h2>
                <p className="text-xs text-neutral-600">{slide.subtitle}</p>
                {slide.metricValue && (
                  <div className="rounded-2xl border border-black/10 bg-white p-3.5">
                    <div className="text-[10px] font-bold text-neutral-500">{slide.metricLabel}</div>
                    <div className="mt-1 text-lg font-black" style={{ color: pal.primary }}>{slide.metricValue}</div>
                  </div>
                )}
              </div>
              <div className="space-y-2.5 lg:col-span-7">
                {slide.bullets.map((b, i) => (
                  <div
                    key={i}
                    className="flex items-center justify-between gap-3 rounded-2xl px-4 py-3 text-xs font-extrabold"
                    style={
                      i === 0
                        ? { backgroundColor: pal.bright, color: pal.textOnBright }
                        : i === 1
                          ? { backgroundColor: pal.deep, color: pal.textOnDeep }
                          : i === 2
                            ? { backgroundColor: '#111315', color: '#FFFFFF' }
                            : { backgroundColor: '#ECEEF2', color: '#111315' }
                    }
                  >
                    <span>{b}</span>
                    <span className="ltr-value shrink-0 opacity-70">0{i + 1}</span>
                  </div>
                ))}
              </div>
            </div>
          ) : (
            <div className="grid grid-cols-1 gap-4 lg:grid-cols-12">
              <div className="flex flex-col justify-between rounded-3xl bg-[#111315] p-5 text-white lg:col-span-5">
                <span className="w-fit rounded-full px-3 py-1 text-[10px] font-black" style={{ backgroundColor: pal.bright, color: pal.textOnBright }}>
                  {slide.metricLabel ?? slide.kind}
                </span>
                <div className="my-4">
                  <h2 className="text-xl font-black leading-snug">{slide.title}</h2>
                  <p className="mt-2 text-xs text-white/75">{slide.subtitle}</p>
                </div>
                <div className="text-base font-black" style={{ color: pal.bright }}>
                  {slide.metricValue ?? officialPhone}
                </div>
              </div>
              <div className="space-y-2.5 lg:col-span-7">
                {slide.bullets.map((b, i) => (
                  <div
                    key={i}
                    className="rounded-2xl p-3.5 text-xs font-extrabold leading-relaxed"
                    style={
                      i === 0
                        ? { backgroundColor: pal.bright, color: pal.textOnBright }
                        : i === 2
                          ? { backgroundColor: pal.deep, color: pal.textOnDeep }
                          : { backgroundColor: '#FFFFFF', color: '#111315', border: '1px solid #E5E7EB' }
                    }
                  >
                    {b}
                  </div>
                ))}
              </div>
            </div>
          )}
        </div>

        {/* Footer */}
        <div className="flex flex-wrap items-center justify-between gap-2 border-t border-black/10 pt-3 text-[10px] text-neutral-500">
          <span>{workspaceNameAr} × {targetBusinessName}</span>
          <div className="ltr-value flex flex-wrap items-center gap-3">
            <span className="flex items-center gap-1"><Globe className="h-3 w-3" /> {officialWebsite}</span>
            <span className="flex items-center gap-1"><Mail className="h-3 w-3" /> {officialEmail}</span>
            <span className="flex items-center gap-1"><Phone className="h-3 w-3" /> {officialPhone}</span>
          </div>
        </div>
      </div>
    );
  }

  // === TEMPLATE 2: EDITORIAL PROPOSAL (Ref Image 2) ===
  if (tpl === 'editorial-proposal') {
    return (
      <div
        dir={dir}
        className={`flex flex-col justify-between rounded-[2rem] border border-black/15 bg-white text-[#0D0D0D] shadow-2xl ${pad} ${compact ? 'min-h-[380px]' : 'min-h-[520px]'}`}
      >
        <div className="flex items-center justify-between border-b border-neutral-200 pb-3 text-[11px] text-neutral-500">
          <div className="flex items-center gap-2 font-black text-[#0D0D0D]">
            <img
              src="/assets/pharosline-logo.png"
              alt="Logo"
              className="h-6 w-6 rounded-md border border-black/10 p-0.5 object-contain"
              onError={(e) => {
                (e.currentTarget as HTMLImageElement).style.display = 'none';
              }}
            />
            <span>{workspaceNameEn}</span>
          </div>
          <span>{targetBusinessName} · {targetCity}</span>
          <span className="ltr-value font-black text-[#0D0D0D]">{slide.slideNumber} / {totalSlides}</span>
        </div>

        <div className="my-auto space-y-4 py-3">
          {slide.kind === 'Cover' ? (
            <>
              <div className="grid grid-cols-1 items-center gap-4 md:grid-cols-12">
                <div className="space-y-2 md:col-span-5">
                  <p className="text-xs text-neutral-600">{slide.subtitle}</p>
                  <div className="flex gap-5 pt-1">
                    <div>
                      <div className="text-lg font-black">{slide.metricValue ?? workspaceNameEn}</div>
                      <div className="text-[10px] text-neutral-500">{slide.metricLabel}</div>
                    </div>
                    <div>
                      <div className="ltr-value text-lg font-black">{totalSlides}</div>
                      <div className="text-[10px] text-neutral-500">{isEn ? 'Slides' : 'شرائح'}</div>
                    </div>
                  </div>
                </div>
                <h2 className={`${compact ? 'text-2xl' : 'text-4xl'} font-black leading-tight md:col-span-7`}>{slide.title}</h2>
              </div>
              <div
                className="flex items-end justify-between rounded-3xl p-6 text-white"
                style={{ background: `radial-gradient(circle at 20% 80%, ${pal.primary}45 0%, #0D0D0D 62%)` }}
              >
                <div className="max-w-xl">
                  <span className="inline-block rounded-full px-3 py-1 text-[10px] font-black" style={{ backgroundColor: pal.bright, color: pal.textOnBright }}>
                    {workspaceNameAr}
                  </span>
                  <div className="mt-2.5 text-sm font-extrabold sm:text-base">{slide.bullets[0] ?? brandTaglineAr}</div>
                </div>
                <span className="text-4xl font-black leading-none" style={{ color: pal.bright }}>*</span>
              </div>
            </>
          ) : slide.kind === 'Agenda' ? (
            <div className="grid grid-cols-2 gap-3 md:grid-cols-4">
              {[0, 1, 2, 3].map((i) => (
                <div
                  key={i}
                  className="flex min-h-[210px] flex-col justify-between rounded-3xl p-4"
                  style={
                    i === 0
                      ? { backgroundColor: pal.bright, color: pal.textOnBright }
                      : i === 2
                        ? { backgroundColor: '#0D0D0D', color: '#FFFFFF' }
                        : { backgroundColor: '#EFEFEF', color: '#0D0D0D' }
                  }
                >
                  <div className="text-xs font-extrabold leading-relaxed">{slide.bullets[i] ?? `0${i + 1}`}</div>
                  <div className="ltr-value text-3xl font-black opacity-90">0{i + 1}</div>
                </div>
              ))}
            </div>
          ) : slide.kind === 'ProductModules' ? (
            <div className="grid grid-cols-1 items-center gap-5 lg:grid-cols-12">
              <div className="space-y-2.5 lg:col-span-7">
                {slide.bullets.map((b, i) => (
                  <div
                    key={i}
                    className="rounded-2xl px-4 py-3 text-xs font-extrabold leading-relaxed"
                    style={
                      i === 0
                        ? { backgroundColor: '#0D0D0D', color: '#FFFFFF' }
                        : i === 1
                          ? { backgroundColor: pal.bright, color: pal.textOnBright }
                          : { backgroundColor: '#EFEFEF', color: '#0D0D0D' }
                    }
                  >
                    <span className="ltr-value me-2 opacity-60">0{i + 1}</span>
                    {b}
                  </div>
                ))}
              </div>
              <div className="space-y-2 lg:col-span-5">
                <span className="inline-block rounded-full px-3 py-1 text-[10px] font-black" style={{ backgroundColor: pal.bright, color: pal.textOnBright }}>
                  {slide.metricLabel}
                </span>
                <h2 className="text-2xl font-black leading-tight">{slide.title}</h2>
                <p className="text-xs text-neutral-600">{slide.subtitle}</p>
              </div>
            </div>
          ) : slide.kind === 'NextStep' ? (
            <div className="grid grid-cols-1 items-center gap-6 lg:grid-cols-12">
              <div className="space-y-3 lg:col-span-7">
                <h2 className="text-2xl font-black leading-tight sm:text-3xl">{slide.title}</h2>
                <p className="text-xs text-neutral-600">{slide.subtitle}</p>
                <div className="space-y-2 pt-1">
                  {slide.bullets.map((b, i) => (
                    <div key={i} className="rounded-2xl bg-[#EFEFEF] px-4 py-3 text-xs font-bold">
                      {b}
                    </div>
                  ))}
                </div>
              </div>
              <div className="flex justify-center lg:col-span-5">
                <div className="flex w-56 flex-col justify-between rounded-[2rem] border-4 border-neutral-800 bg-[#0D0D0D] p-5 text-white shadow-xl">
                  <div className="flex items-center justify-between">
                    <span className="text-[10px] font-bold opacity-70">{workspaceNameEn}</span>
                    <span className="text-xl font-black" style={{ color: pal.bright }}>*</span>
                  </div>
                  <div className="my-5 rounded-2xl p-4" style={{ backgroundColor: pal.bright, color: pal.textOnBright }}>
                    <div className="text-[10px] font-extrabold opacity-80">{isEn ? 'DIRECT CONTACT' : 'تواصل مباشر'}</div>
                    <div className="ltr-value mt-1 text-lg font-black">{officialPhone}</div>
                  </div>
                  <div className="ltr-value space-y-0.5 text-[10px] text-white/75">
                    <div>{officialWebsite}</div>
                    <div>{officialEmail}</div>
                  </div>
                </div>
              </div>
            </div>
          ) : (
            <>
              <div className="flex items-end justify-between gap-3">
                <div>
                  <h2 className="text-2xl font-black leading-tight">{slide.title}</h2>
                  <p className="mt-1 text-xs text-neutral-600">{slide.subtitle}</p>
                </div>
                <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl bg-[#0D0D0D] text-xl font-black" style={{ color: pal.bright }}>
                  *
                </span>
              </div>
              <div className="grid grid-cols-1 gap-2.5 md:grid-cols-2">
                {slide.bullets.map((b, i) => (
                  <div
                    key={i}
                    className="flex flex-col justify-between rounded-2xl p-4 text-xs font-extrabold leading-relaxed"
                    style={
                      i === 0
                        ? { backgroundColor: pal.bright, color: pal.textOnBright }
                        : i === 1
                          ? { backgroundColor: '#0D0D0D', color: '#FFFFFF' }
                          : { backgroundColor: '#EFEFEF', color: '#0D0D0D' }
                    }
                  >
                    <span className="ltr-value mb-2 text-[10px] opacity-60">0{i + 1}</span>
                    <span>{b}</span>
                  </div>
                ))}
              </div>
            </>
          )}
        </div>

        <div className="flex flex-wrap items-center justify-between gap-2 border-t border-neutral-200 pt-3 text-[10px] text-neutral-500">
          <span>{workspaceNameAr} × {targetBusinessName}</span>
          <span className="ltr-value">{officialWebsite} · {officialEmail} · {officialPhone}</span>
        </div>
      </div>
    );
  }

  // === TEMPLATE 3: LIQUID GLASS DARK ===
  return (
    <div
      dir={dir}
      className={`flex flex-col justify-between rounded-[2rem] border border-white/15 text-[#F6F1E7] shadow-2xl ${pad} ${compact ? 'min-h-[380px]' : 'min-h-[520px]'}`}
      style={{
        background: `radial-gradient(circle at 88% 12%, ${pal.primary}38 0%, transparent 48%), linear-gradient(145deg, #141210 0%, #090807 100%)`,
      }}
    >
      <div className="flex items-center justify-between border-b border-white/15 pb-3 text-xs">
        <span className="font-extrabold" style={{ color: pal.bright }}>
          {workspaceNameAr} · {targetBusinessName}
        </span>
        <span className="ltr-value rounded-full bg-white/10 px-2.5 py-0.5 text-[10px] font-bold">
          {slide.slideNumber} / {totalSlides} · {slide.kind}
        </span>
      </div>

      <div className="my-auto grid grid-cols-1 gap-5 py-4 lg:grid-cols-12">
        <div className="space-y-3 lg:col-span-8">
          <h2 className={`${compact ? 'text-xl' : 'text-3xl'} font-black leading-snug text-[#FFF9EE]`}>{slide.title}</h2>
          <p className="text-xs text-white/75 sm:text-sm">{slide.subtitle}</p>
          <ul className="space-y-2 pt-2 text-xs sm:text-sm">
            {slide.bullets.map((b, i) => (
              <li key={i} className="rounded-xl border-s-2 bg-white/5 px-3.5 py-2.5 text-white/95" style={{ borderColor: pal.bright }}>
                {b}
              </li>
            ))}
          </ul>
        </div>
        {slide.metricValue && (
          <div
            className="flex flex-col justify-center rounded-2xl border p-5 lg:col-span-4"
            style={{ borderColor: `${pal.bright}66`, backgroundColor: `${pal.primary}24` }}
          >
            <div className="text-xs text-white/75">{slide.metricLabel}</div>
            <div className="mt-2 text-xl font-black" style={{ color: pal.bright }}>{slide.metricValue}</div>
          </div>
        )}
      </div>

      <div className="flex flex-wrap items-center justify-between gap-2 border-t border-white/10 pt-3 text-[10px] text-white/60">
        <span>{workspaceNameAr} × {targetBusinessName}</span>
        <span className="ltr-value">{officialWebsite} · {officialEmail} · {officialPhone}</span>
      </div>
    </div>
  );
}
