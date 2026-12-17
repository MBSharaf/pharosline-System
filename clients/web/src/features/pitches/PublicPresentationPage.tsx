import { useEffect, useRef, useState } from 'react';
import { motion, AnimatePresence } from 'motion/react';
import {
  ChevronLeft,
  ChevronRight,
  Maximize2,
  Printer,
  ShieldAlert,
} from 'lucide-react';
import { api, ApiError, type PublicPresentation } from '../../lib/api';
import { SlideDeckRenderer } from './SlideDeckRenderer';

interface PublicPresentationPageProps {
  token: string;
}

export function PublicPresentationPage({ token }: PublicPresentationPageProps) {
  const [deck, setDeck] = useState<PublicPresentation | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [slideIndex, setSlideIndex] = useState(0);
  const openedAtRef = useRef(Date.now());
  const maxSlideRef = useRef(1);

  useEffect(() => {
    let active = true;
    api
      .getPublicPresentation(token)
      .then((data) => {
        if (!active) return;
        setDeck(data);
        document.title = data.title;
        document.documentElement.dir = data.language === 'en' ? 'ltr' : 'rtl';
        document.documentElement.lang = data.language;
        api.sendPresentationTelemetry(token, 1, 1);
      })
      .catch((err) => {
        if (!active) return;
        setError(
          err instanceof ApiError && err.status === 410
            ? 'انتهت صلاحية رابط العرض التقديمي (30 يوماً). تواصل مع فريق PHAROSLINE للحصول على رابط محدث.'
            : 'رابط العرض التقديمي غير صالح أو لم يعد متاحاً.'
        );
      });
    return () => {
      active = false;
    };
  }, [token]);

  useEffect(() => {
    if (!deck) return;
    const currentSlideNum = slideIndex + 1;
    if (currentSlideNum > maxSlideRef.current) maxSlideRef.current = currentSlideNum;
    const elapsedSec = Math.max(1, Math.round((Date.now() - openedAtRef.current) / 1000));
    api.sendPresentationTelemetry(token, maxSlideRef.current, elapsedSec);
  }, [slideIndex, deck, token]);

  useEffect(() => {
    if (!deck) return;
    function onBeforeUnload() {
      const elapsedSec = Math.max(1, Math.round((Date.now() - openedAtRef.current) / 1000));
      api.sendPresentationTelemetry(token, maxSlideRef.current, elapsedSec);
    }
    function onKey(e: KeyboardEvent) {
      const isRtl = deck!.language !== 'en';
      if (e.key === 'ArrowRight' || (e.key === ' ' && !isRtl)) {
        e.preventDefault();
        setSlideIndex((i) => (isRtl ? Math.max(0, i - 1) : Math.min(deck!.slides.length - 1, i + 1)));
      } else if (e.key === 'ArrowLeft' || (e.key === ' ' && isRtl)) {
        e.preventDefault();
        setSlideIndex((i) => (isRtl ? Math.min(deck!.slides.length - 1, i + 1) : Math.max(0, i - 1)));
      } else if (e.key.toLowerCase() === 'f') {
        document.documentElement.requestFullscreen?.().catch(() => {});
      }
    }
    window.addEventListener('beforeunload', onBeforeUnload);
    window.addEventListener('keydown', onKey);
    return () => {
      window.removeEventListener('beforeunload', onBeforeUnload);
      window.removeEventListener('keydown', onKey);
    };
  }, [deck]);

  if (error) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-[#0B0A09] p-6 text-center text-[#F6F1E7]">
        <div className="max-w-md space-y-4 rounded-3xl border border-white/15 bg-white/5 p-8 backdrop-blur-xl">
          <ShieldAlert className="mx-auto h-12 w-12 text-[#DD9933]" />
          <h1 className="text-xl font-extrabold">العرض التقديمي غير متاح</h1>
          <p className="text-sm text-white/70">{error}</p>
          <a
            href="https://pharosline.com"
            className="inline-block rounded-2xl bg-[#DD9933] px-5 py-2.5 text-xs font-extrabold text-[#11100E]"
          >
            زيارة pharosline.com
          </a>
        </div>
      </div>
    );
  }

  if (!deck) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-[#0B0A09] text-sm text-white/75">
        جاري تحميل العرض التقديمي...
      </div>
    );
  }

  const accent = deck.themeAccentHex || '#DD9933';
  const slide = deck.slides[Math.min(slideIndex, deck.slides.length - 1)];
  const isEn = deck.language === 'en';
  const isLightDeck = deck.templateKey !== 'liquid-glass-dark';

  return (
    <div
      dir={isEn ? 'ltr' : 'rtl'}
      className={`min-h-screen ${isLightDeck ? 'bg-[#E9ECEF] text-[#111315]' : 'bg-[#0A0908] text-[#F6F1E7]'}`}
    >
      <style>{`
        @media print {
          @page { size: A4 landscape; margin: 0; }
          .no-print { display: none !important; }
          .print-all-slides { display: block !important; }
          .print-slide { page-break-after: always; break-after: page; }
          .print-slide:last-child { page-break-after: auto; break-after: auto; }
        }
      `}</style>

      <div className="no-print mx-auto flex min-h-screen max-w-6xl flex-col justify-between p-4 sm:p-7">
        {/* Controls Header */}
        <header className="flex flex-wrap items-center justify-between gap-3">
          <div className="text-xs font-bold opacity-75">
            {deck.title}
          </div>
          <div className="flex items-center gap-2">
            <button
              onClick={() => window.print()}
              className={`flex items-center gap-1.5 rounded-xl border px-3.5 py-2 text-xs font-bold ${
                isLightDeck ? 'border-black/15 bg-white text-[#111315] shadow-sm' : 'border-white/20 bg-white/10 text-white'
              }`}
            >
              <Printer className="h-3.5 w-3.5" style={{ color: accent }} />
              <span>{isEn ? 'Print / Save PDF' : 'طباعة / حفظ PDF'}</span>
            </button>
            <button
              onClick={() => document.documentElement.requestFullscreen?.().catch(() => {})}
              className={`rounded-xl border p-2 ${
                isLightDeck ? 'border-black/15 bg-white text-[#111315] shadow-sm' : 'border-white/20 bg-white/10 text-white'
              }`}
              title="Fullscreen (F)"
            >
              <Maximize2 className="h-4 w-4" />
            </button>
          </div>
        </header>

        {/* Active Bespoke Slide */}
        <main className="my-5 flex-1">
          <AnimatePresence mode="wait">
            <motion.div
              key={slide.slideNumber}
              initial={{ opacity: 0, y: 14, scale: 0.99 }}
              animate={{ opacity: 1, y: 0, scale: 1 }}
              exit={{ opacity: 0, y: -12, scale: 0.99 }}
              transition={{ duration: 0.25 }}
            >
              <SlideDeckRenderer
                slide={slide}
                totalSlides={deck.slides.length}
                templateKey={deck.templateKey}
                workspaceSlug={deck.workspaceSlug}
                workspaceNameAr={deck.workspaceNameAr}
                workspaceNameEn={deck.workspaceNameEn}
                accentHex={accent}
                targetBusinessName={deck.targetBusinessName}
                targetCity={deck.targetCity}
                brandTaglineAr={deck.brandTaglineAr}
                officialWebsite={deck.officialWebsite}
                officialEmail={deck.officialEmail}
                officialPhone={deck.officialPhone}
                language={deck.language}
              />
            </motion.div>
          </AnimatePresence>
        </main>

        {/* Slide Navigation Bar */}
        <footer
          className={`flex flex-wrap items-center justify-between gap-3 rounded-2xl border px-5 py-3 ${
            isLightDeck ? 'border-black/10 bg-white shadow-sm' : 'border-white/15 bg-white/5 backdrop-blur-xl'
          }`}
        >
          <button
            onClick={() => setSlideIndex((i) => Math.max(0, i - 1))}
            disabled={slideIndex === 0}
            className={`flex items-center gap-1.5 rounded-xl border px-4 py-2 text-xs font-bold disabled:opacity-35 ${
              isLightDeck ? 'border-black/15 bg-neutral-100' : 'border-white/20 bg-white/10'
            }`}
          >
            {isEn ? <ChevronLeft className="h-4 w-4" /> : <ChevronRight className="h-4 w-4" />}
            <span>{isEn ? 'Previous' : 'السابق'}</span>
          </button>

          <div className="flex items-center gap-2">
            {deck.slides.map((s, idx) => (
              <button
                key={s.slideNumber}
                onClick={() => setSlideIndex(idx)}
                className="h-2.5 rounded-full transition-all"
                style={{
                  width: idx === slideIndex ? 30 : 10,
                  backgroundColor: idx === slideIndex ? accent : isLightDeck ? 'rgba(0,0,0,0.18)' : 'rgba(255,255,255,0.22)',
                }}
                aria-label={`Slide ${s.slideNumber}`}
              />
            ))}
          </div>

          <button
            onClick={() => setSlideIndex((i) => Math.min(deck.slides.length - 1, i + 1))}
            disabled={slideIndex >= deck.slides.length - 1}
            className="flex items-center gap-1.5 rounded-xl px-4 py-2 text-xs font-extrabold text-white disabled:opacity-35"
            style={{ backgroundColor: accent }}
          >
            <span>{isEn ? 'Next' : 'التالي'}</span>
            {isEn ? <ChevronRight className="h-4 w-4" /> : <ChevronLeft className="h-4 w-4" />}
          </button>
        </footer>
      </div>

      {/* Print All Slides */}
      <div className="print-all-slides hidden space-y-6 p-4">
        {deck.slides.map((s) => (
          <div key={s.slideNumber} className="print-slide">
            <SlideDeckRenderer
              slide={s}
              totalSlides={deck.slides.length}
              templateKey={deck.templateKey}
              workspaceSlug={deck.workspaceSlug}
              workspaceNameAr={deck.workspaceNameAr}
              workspaceNameEn={deck.workspaceNameEn}
              accentHex={accent}
              targetBusinessName={deck.targetBusinessName}
              targetCity={deck.targetCity}
              brandTaglineAr={deck.brandTaglineAr}
              officialWebsite={deck.officialWebsite}
              officialEmail={deck.officialEmail}
              officialPhone={deck.officialPhone}
              language={deck.language}
            />
          </div>
        ))}
      </div>
    </div>
  );
}
