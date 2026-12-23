import { useCallback, useEffect, useRef, useState } from 'react';
import { api } from '../../lib/api';

function containsWakeWord(raw: string): boolean {
  const norm = raw
    .toLowerCase()
    .replace(/[أإآ]/g, 'ا')
    .replace(/ى/g, 'ي')
    .replace(/ة/g, 'ه');
  return (
    norm.includes('يا فوزي') ||
    norm.includes('فوزي') ||
    norm.includes('يا فوز') ||
    norm.includes('فوز') ||
    norm.includes('fawzy') ||
    norm.includes('fawzi') ||
    norm.includes('fozy') ||
    norm.includes('fuzzy')
  );
}

/**
 * Splits Fawzy's reply into short natural spoken sentences (<= 145 chars)
 * so Sentence #1 synthesizes & plays IMMEDIATELY while Sentence #2 pre-fetches in parallel!
 */
function splitIntoSpokenSentences(text: string): string[] {
  const clean = text.replace(/[*_`#•]+/g, ' ').replace(/\s+/g, ' ').trim();
  if (!clean) return [];
  const rawParts = clean.split(/(?<=[.!?؟!\n،؛])\s+/);
  const out: string[] = [];
  let buf = '';

  for (const part of rawParts) {
    const p = part.trim();
    if (!p) continue;
    if (buf.length > 0 && buf.length + p.length + 1 > 145) {
      out.push(buf.trim());
      buf = p;
    } else {
      buf = buf ? `${buf} ${p}` : p;
    }
  }
  if (buf.trim()) out.push(buf.trim());
  return out.slice(0, 8);
}

interface UseFawzyVoiceOptions {
  voiceLang: 'ar-EG' | 'en-US';
  onUtterance: (transcript: string, detectedLang: 'ar-EG' | 'en-US') => void;
  onWakeDetected?: () => void;
}

/**
 * 100% ZERO-CHROME Universal Voice Engine (Works on EVERY browser: Chrome, Edge, Brave, Firefox, Safari, Mobile!):
 * - Input (STT): Standard Web Audio AnalyserNode VAD (local 0-cost silence detection) + MediaRecorder -> Groq Whisper Large v3 Turbo (~250ms, $0!).
 * - Output (TTS): Pipelined sentence-by-sentence MP3 streaming from `/api/fawzy/tts` (Warm Egyptian `ar-EG-ShakirNeural` + Hamsa/ElevenLabs/Azure + 0.65s fast fallback).
 * - ZERO `webkitSpeechRecognition` and ZERO Windows `window.speechSynthesis`!
 */
export function useFawzyVoice({ voiceLang, onUtterance, onWakeDetected }: UseFawzyVoiceOptions) {
  const speechSupported =
    typeof navigator !== 'undefined' &&
    Boolean(navigator.mediaDevices?.getUserMedia) &&
    typeof MediaRecorder !== 'undefined';

  const [alwaysListening, setAlwaysListening] = useState<boolean>(false);
  const [micActive, setMicActive] = useState<boolean>(false);
  const [isAwake, setIsAwake] = useState<boolean>(false);
  const [isSpeaking, setIsSpeaking] = useState<boolean>(false);
  const [isSynthesizing, setIsSynthesizing] = useState<boolean>(false);
  const [interimTranscript, setInterimTranscript] = useState<string>('');
  const [micError, setMicError] = useState<string | null>(null);

  const streamRef = useRef<MediaStream | null>(null);
  const audioCtxRef = useRef<AudioContext | null>(null);
  const analyserRef = useRef<AnalyserNode | null>(null);
  const vadIntervalRef = useRef<number | null>(null);
  const recorderRef = useRef<MediaRecorder | null>(null);
  const recordedChunksRef = useRef<Blob[]>([]);

  const shouldListenRef = useRef<boolean>(false);
  const isSpeakingRef = useRef<boolean>(false);
  const isTranscribingRef = useRef<boolean>(false);
  const speechActiveRef = useRef<boolean>(false);
  const speechStartedAtRef = useRef<number>(0);
  const lastVoiceAtRef = useRef<number>(0);
  const awakeUntilRef = useRef<number>(0);
  const speakSessionIdRef = useRef<number>(0);

  const audioElRef = useRef<HTMLAudioElement | null>(null);
  const activeUrlRef = useRef<string | null>(null);

  const voiceLangRef = useRef(voiceLang);
  voiceLangRef.current = voiceLang;
  const onUtteranceRef = useRef(onUtterance);
  const onWakeRef = useRef(onWakeDetected);
  onUtteranceRef.current = onUtterance;
  onWakeRef.current = onWakeDetected;

  const stopRecordingAndTranscribe = useCallback(() => {
    const rec = recorderRef.current;
    speechActiveRef.current = false;
    if (!rec || rec.state === 'inactive') return;
    try {
      rec.stop();
    } catch {
      // ignore
    }
  }, []);

  const startClipRecorder = useCallback(() => {
    const stream = streamRef.current;
    if (!stream || isSpeakingRef.current || isTranscribingRef.current) return;
    if (recorderRef.current && recorderRef.current.state !== 'inactive') return;

    const mimeType = MediaRecorder.isTypeSupported('audio/webm;codecs=opus')
      ? 'audio/webm;codecs=opus'
      : MediaRecorder.isTypeSupported('audio/webm')
        ? 'audio/webm'
        : MediaRecorder.isTypeSupported('audio/ogg;codecs=opus')
          ? 'audio/ogg;codecs=opus'
          : '';

    const rec = mimeType ? new MediaRecorder(stream, { mimeType }) : new MediaRecorder(stream);
    recordedChunksRef.current = [];

    rec.ondataavailable = (ev) => {
      if (ev.data && ev.data.size > 0) recordedChunksRef.current.push(ev.data);
    };

    rec.onstop = async () => {
      const chunks = recordedChunksRef.current;
      recordedChunksRef.current = [];
      recorderRef.current = null;

      if (!shouldListenRef.current || isSpeakingRef.current || chunks.length === 0) {
        setInterimTranscript('');
        return;
      }

      const blob = new Blob(chunks, { type: rec.mimeType || 'audio/webm' });
      if (blob.size < 1200) {
        setInterimTranscript('');
        return;
      }

      isTranscribingRef.current = true;
      setInterimTranscript('جاري فهم كلامك...');
      try {
        const stt = await api.transcribeFawzyAudio(blob, voiceLangRef.current);
        if (!stt.succeeded) {
          if (stt.error) setMicError(stt.error);
          setInterimTranscript('');
          return;
        }

        const text = stt.transcript.trim();
        if (!text) {
          setInterimTranscript('');
          return;
        }

        setMicError(null);
        const now = Date.now();
        const hasWake = containsWakeWord(text);
        const currentlyAwake = now < awakeUntilRef.current;

        if (hasWake || currentlyAwake) {
          setInterimTranscript(text);
          awakeUntilRef.current = now + 120_000;
          setIsAwake(true);
          if (hasWake) onWakeRef.current?.();

          const detected: 'ar-EG' | 'en-US' = /[\u0600-\u06FF]/.test(text) ? 'ar-EG' : 'en-US';
          onUtteranceRef.current(text, detected);
          window.setTimeout(() => setInterimTranscript(''), 1800);
        } else {
          // Heard background speech without "يا فوزي" while in standby -> stay silent!
          setInterimTranscript('');
        }
      } finally {
        isTranscribingRef.current = false;
      }
    };

    recorderRef.current = rec;
    speechStartedAtRef.current = Date.now();
    lastVoiceAtRef.current = Date.now();
    speechActiveRef.current = true;
    setInterimTranscript('🎙️ سامعك بتتكلم...');
    rec.start(200);
  }, []);

  const disableAlwaysListening = useCallback(() => {
    shouldListenRef.current = false;
    setAlwaysListening(false);
    setMicActive(false);
    setIsAwake(false);
    setInterimTranscript('');

    if (vadIntervalRef.current !== null) {
      window.clearInterval(vadIntervalRef.current);
      vadIntervalRef.current = null;
    }
    try {
      if (recorderRef.current && recorderRef.current.state !== 'inactive') {
        recorderRef.current.stop();
      }
    } catch {
      // ignore
    }
    recorderRef.current = null;
    try {
      audioCtxRef.current?.close();
    } catch {
      // ignore
    }
    audioCtxRef.current = null;
    analyserRef.current = null;

    if (streamRef.current) {
      streamRef.current.getTracks().forEach((t) => t.stop());
      streamRef.current = null;
    }
  }, []);

  const enableAlwaysListening = useCallback(
    async (startAwakeNow = true) => {
      if (!speechSupported) {
        setMicError('المتصفح لا يدعم الوصول للميكروفون.');
        return;
      }

      try {
        const stream = await navigator.mediaDevices.getUserMedia({
          audio: {
            echoCancellation: true,
            noiseSuppression: true,
            autoGainControl: true,
          },
        });

        streamRef.current = stream;
        const audioCtx = new AudioContext();
        const source = audioCtx.createMediaStreamSource(stream);
        const analyser = audioCtx.createAnalyser();
        analyser.fftSize = 1024;
        source.connect(analyser);

        audioCtxRef.current = audioCtx;
        analyserRef.current = analyser;
        shouldListenRef.current = true;
        setAlwaysListening(true);
        setMicActive(true);
        setMicError(null);

        if (startAwakeNow) {
          awakeUntilRef.current = Date.now() + 120_000;
          setIsAwake(true);
        }

        const pcm = new Float32Array(analyser.fftSize);
        if (vadIntervalRef.current !== null) window.clearInterval(vadIntervalRef.current);

        // Local 60ms Web Audio RMS Voice Activity Detector (0 API calls while silent!)
        vadIntervalRef.current = window.setInterval(() => {
          if (!shouldListenRef.current || isSpeakingRef.current || isTranscribingRef.current) return;
          const an = analyserRef.current;
          if (!an) return;

          an.getFloatTimeDomainData(pcm);
          let sumSq = 0;
          for (let i = 0; i < pcm.length; i++) sumSq += pcm[i] * pcm[i];
          const rms = Math.sqrt(sumSq / pcm.length);

          const now = Date.now();
          const voiceThreshold = 0.022;

          if (rms >= voiceThreshold) {
            lastVoiceAtRef.current = now;
            if (!speechActiveRef.current) {
              startClipRecorder();
            }
          }

          if (speechActiveRef.current) {
            const silentMs = now - lastVoiceAtRef.current;
            const totalMs = now - speechStartedAtRef.current;
            // Commit clip cleanly after a 0.65s pause or 10s continuous speech
            if ((silentMs >= 650 && totalMs >= 420) || totalMs >= 10_000) {
              stopRecordingAndTranscribe();
            }
          }
        }, 65);
      } catch {
        setMicError('يرجى السماح بصلاحية الميكروفون في المتصفح للتحدث مع فوزي.');
        disableAlwaysListening();
      }
    },
    [speechSupported, startClipRecorder, stopRecordingAndTranscribe, disableAlwaysListening]
  );

  const stopSpeaking = useCallback(() => {
    speakSessionIdRef.current++;
    if (audioElRef.current) {
      audioElRef.current.pause();
      audioElRef.current.src = '';
      audioElRef.current = null;
    }
    if (activeUrlRef.current) {
      URL.revokeObjectURL(activeUrlRef.current);
      activeUrlRef.current = null;
    }
    isSpeakingRef.current = false;
    setIsSpeaking(false);
    setIsSynthesizing(false);
  }, []);

  /**
   * Pipelined Sentence-by-Sentence Playback:
   * Fetches Sentence #1 & starts playing immediately while pre-fetching Sentence #2 in parallel!
   */
  const speak = useCallback(
    async (text: string, lang: string = 'ar-EG') => {
      const sentences = splitIntoSpokenSentences(text);
      if (sentences.length === 0) return;

      stopSpeaking();
      const mySession = speakSessionIdRef.current;

      // Pause recording cleanly so Fawzy never records his own voice
      isSpeakingRef.current = true;
      if (speechActiveRef.current) {
        speechActiveRef.current = false;
        try {
          recorderRef.current?.stop();
        } catch {
          // ignore
        }
      }

      setIsSpeaking(true);
      setIsSynthesizing(true);

      const playBlob = (blob: Blob) =>
        new Promise<void>((resolve) => {
          if (speakSessionIdRef.current !== mySession) {
            resolve();
            return;
          }
          const url = URL.createObjectURL(blob);
          activeUrlRef.current = url;
          const audio = new Audio(url);
          audioElRef.current = audio;

          const done = () => {
            if (activeUrlRef.current === url) {
              URL.revokeObjectURL(url);
              activeUrlRef.current = null;
            }
            if (audioElRef.current === audio) audioElRef.current = null;
            resolve();
          };
          audio.onended = done;
          audio.onerror = done;
          audio.play().catch(done);
        });

      try {
        // Start fetching Sentence #1 right away
        let nextPromise: Promise<Blob | null> | null = api.synthesizeFawzySpeech(sentences[0], lang);

        for (let i = 0; i < sentences.length; i++) {
          if (speakSessionIdRef.current !== mySession) break;

          const currentBlob = await nextPromise;
          if (speakSessionIdRef.current !== mySession) break;

          // Pre-fetch next sentence IN PARALLEL while current sentence plays!
          nextPromise =
            i + 1 < sentences.length ? api.synthesizeFawzySpeech(sentences[i + 1], lang) : null;

          if (i === 0) setIsSynthesizing(false);
          if (currentBlob && currentBlob.size > 200) {
            await playBlob(currentBlob);
          }
        }
      } finally {
        if (speakSessionIdRef.current === mySession) {
          isSpeakingRef.current = false;
          setIsSpeaking(false);
          setIsSynthesizing(false);
          if (shouldListenRef.current) {
            awakeUntilRef.current = Date.now() + 120_000;
            setIsAwake(true);
          }
        }
      }
    },
    [stopSpeaking]
  );

  // Sync awake indicator expiration cleanly
  useEffect(() => {
    const id = window.setInterval(() => {
      if (isAwake && !isSpeakingRef.current && Date.now() > awakeUntilRef.current) {
        setIsAwake(false);
      }
    }, 2000);
    return () => window.clearInterval(id);
  }, [isAwake]);

  useEffect(() => {
    return () => {
      disableAlwaysListening();
      stopSpeaking();
    };
  }, [disableAlwaysListening, stopSpeaking]);

  return {
    speechSupported,
    alwaysListening,
    micActive,
    isAwake,
    isSpeaking,
    isSynthesizing,
    interimTranscript,
    micError,
    enableAlwaysListening,
    disableAlwaysListening,
    speak,
    stopSpeaking,
  };
}
