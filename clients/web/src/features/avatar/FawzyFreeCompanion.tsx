import { useCallback, useEffect, useRef, useState } from 'react';
import { motion, AnimatePresence } from 'motion/react';
import {
  BookOpen,
  Brain,
  Check,
  FileUp,
  MessageSquare,
  Mic,
  MicOff,
  Phone,
  PhoneOff,
  Play,
  RefreshCw,
  Send,
  ShieldCheck,
  Sparkles,
  Trash2,
  Volume2,
  VolumeX,
  X,
} from 'lucide-react';
import {
  api,
  ApiError,
  type FawzyActionCardItem,
  type FawzyBootstrap,
  type FawzyKnowledgeDocItem,
  type FawzyMemoryItem,
  type FawzyMessageItem,
} from '../../lib/api';
import { FawzyCharacterRig, type FawzyMood } from './FawzyCharacterRig';
import { FawzyStage } from './FawzyStage';
import { useFairouzCall } from './useFairouzCall';
import { useFawzyVoice } from './useFawzyVoice';

interface FawzyFreeCompanionProps {
  externalOpenSignal?: number;
  externalSpeakBriefSignal?: number;
  externalToggleMicSignal?: number;
  /** A message Claude (Duet, Claude Code) sent through the system: Fawzy says it aloud. */
  agentMessage?: { text: string; at: string } | null;
  onVoiceStateChange?: (state: { alwaysListening: boolean; micActive: boolean; isAwake: boolean; isSpeaking: boolean; interim: string }) => void;
  onNavigateView: (target: string) => void;
  onDataChanged: () => void;
}

type ConsoleTab = 'chat' | 'rag' | 'memory';

export function FawzyFreeCompanion({
  externalOpenSignal = 0,
  externalSpeakBriefSignal = 0,
  externalToggleMicSignal = 0,
  agentMessage = null,
  onVoiceStateChange,
  onNavigateView,
  onDataChanged,
}: FawzyFreeCompanionProps) {
  // === Viewport & Free Floor Walking State (Laptop & Mobile — Strictly LTR coordinates!) ===
  const [vw, setVw] = useState<number>(() => (typeof window !== 'undefined' ? window.innerWidth : 1280));
  const isMobile = vw < 768;
  const fawzyHeight = isMobile ? 130 : 280;
  const fawzyWidth = Math.round(fawzyHeight * (459 / 560));

  // Start standing visibly on the bottom-left floor (well inside viewport on BOTH desktop & mobile!)
  const [posX, setPosX] = useState<number>(() => {
    const w = typeof window !== 'undefined' ? window.innerWidth : 1280;
    return w < 768 ? 24 : Math.min(180, Math.max(32, Math.round(w * 0.12)));
  });
  const [walkDuration, setWalkDuration] = useState<number>(0);
  const [facing, setFacing] = useState<'right' | 'left'>('right');
  const [isWalking, setIsWalking] = useState(false);
  const [transientMood, setTransientMood] = useState<FawzyMood | null>(null);
  const [hovered, setHovered] = useState(false);
  const [speechBubble, setSpeechBubble] = useState<string | null>(null);

  // Drag handling so Founder can move Fawzy freely across the floor
  const dragRef = useRef<{ active: boolean; startX: number; origPosX: number; moved: boolean }>({
    active: false,
    startX: 0,
    origPosX: 0,
    moved: false,
  });
  const bubbleTimerRef = useRef<number | null>(null);
  const walkEndTimerRef = useRef<number | null>(null);

  // === Fawzy Executive State ===
  const [consoleOpen, setConsoleOpen] = useState(false);
  // On a phone Fawzy opens as a full-screen character; the chat and files are one tap further
  const [stageMode, setStageMode] = useState(true);
  const stageOpen = consoleOpen && isMobile && stageMode;
  const openFawzy = useCallback(() => {
    setStageMode(true);
    setConsoleOpen(true);
  }, []);
  const [tab, setTab] = useState<ConsoleTab>('chat');
  const [voiceLang, setVoiceLang] = useState<'ar-EG' | 'en-US'>('ar-EG');
  const [autoSpeakReplies, setAutoSpeakReplies] = useState(true);

  const [bootstrap, setBootstrap] = useState<FawzyBootstrap | null>(null);
  const [messages, setMessages] = useState<FawzyMessageItem[]>([]);
  const [actionCards, setActionCards] = useState<FawzyActionCardItem[]>([]);
  const [docs, setDocs] = useState<FawzyKnowledgeDocItem[]>([]);
  const [memories, setMemories] = useState<FawzyMemoryItem[]>([]);

  const [inputText, setInputText] = useState('');
  const [thinking, setThinking] = useState(false);
  const [busyTab, setBusyTab] = useState(false);
  const [statusNotice, setStatusNotice] = useState<string | null>(null);
  const [statusError, setStatusError] = useState<string | null>(null);

  // Upload Knowledge Doc form
  const [docFileName, setDocFileName] = useState('');
  const [docTitle, setDocTitle] = useState('');
  const [docWs, setDocWs] = useState('');
  const [docContent, setDocContent] = useState('');

  // New Memory form
  const [memCategory, setMemCategory] = useState('OwnerPreference');
  const [memKey, setMemKey] = useState('');
  const [memContent, setMemContent] = useState('');

  const chatEndRef = useRef<HTMLDivElement>(null);
  const conversationIdRef = useRef<string | null>(null);

  const showBubble = useCallback((text: string, durationMs = 9000) => {
    setSpeechBubble(text);
    if (bubbleTimerRef.current !== null) window.clearTimeout(bubbleTimerRef.current);
    bubbleTimerRef.current = window.setTimeout(() => setSpeechBubble(null), durationMs);
  }, []);

  const flashMood = useCallback((m: FawzyMood, ms = 2400) => {
    setTransientMood(m);
    window.setTimeout(() => setTransientMood((cur) => (cur === m ? null : cur)), ms);
  }, []);

  const loadBootstrap = useCallback(async () => {
    try {
      const data = await api.getFawzyBootstrap();
      setBootstrap(data);
      conversationIdRef.current = data.conversationId;
      setMessages(data.recentMessages);
      setActionCards(data.pendingActionCards);
    } catch {
      // non-blocking
    }
  }, []);

  const loadRagAndMemories = useCallback(async () => {
    try {
      const [dList, mList] = await Promise.all([api.listFawzyKnowledge(), api.listFawzyMemories()]);
      setDocs(dList);
      setMemories(mList);
    } catch {
      // non-blocking
    }
  }, []);

  useEffect(() => {
    loadBootstrap();
    // Friendly welcome wave on initial load so Fawzy greets you visually on the floor!
    flashMood('waving', 2200);
  }, [loadBootstrap, flashMood]);

  // Silently pre-warm ONLY the short wake-greeting sentence so "يا فيروز" replies in <20ms without blocking!
  useEffect(() => {
    if (!bootstrap) return;
    api.synthesizeFawzySpeech('أيوة يا ريس أنا معاك!', 'ar-EG').catch(() => {});
  }, [bootstrap?.conversationId]);

  useEffect(() => {
    if (consoleOpen) {
      loadRagAndMemories();
    }
  }, [consoleOpen, loadRagAndMemories]);

  // Responsive viewport tracking (Laptop & Mobile)
  useEffect(() => {
    const onResize = () => {
      const w = window.innerWidth;
      setVw(w);
      setPosX((cur) => Math.min(Math.max(12, cur), Math.max(12, w - (w < 768 ? 119 : 242))));
    };
    window.addEventListener('resize', onResize);
    return () => window.removeEventListener('resize', onResize);
  }, []);

  // === Voice Hook (Always-Listening Wake Word "يا فيروز" + Neural Egyptian Speech) ===
  const sendToFawzyRef = useRef<(text: string, mode: 'Voice' | 'Text', langOverride?: string) => Promise<void>>(
    async () => {}
  );

  const voice = useFawzyVoice({
    voiceLang,
    onWakeDetected: () => {
      setIsWalking(false);
      flashMood('waving', 2200);
      showBubble('أنا معاك يا ريس! سامعاك…', 4000);
    },
    onUtterance: (transcript, detectedLang) => {
      sendToFawzyRef.current(transcript, 'Voice', detectedLang);
    },
  });

  const call = useFairouzCall({
    onNavigate: (screen) => {
      setConsoleOpen(false); // the screen he asked for must not be behind her; the call goes on
      onNavigateView(screen);
    },
    onActionCard: (card) => {
      setActionCards((prev) => (prev.some((c) => c.id === card.id) ? prev : [card, ...prev]));
      setTab('chat');
      setStageMode(false);
      setConsoleOpen(true);
    },
    onTurnSaved: (saved) => setMessages((prev) => [...prev, ...saved]),
  });

  const toggleCall = useCallback(async () => {
    if (call.active) {
      call.hangUp();
      return;
    }
    voice.stopSpeaking();
    voice.disableAlwaysListening();
    // No key or no free minutes left: she still listens and answers, one turn at a time
    if (!(await call.start())) voice.enableAlwaysListening(true);
  }, [call, voice]);

  const sendToFawzy = useCallback(
    async (text: string, mode: 'Voice' | 'Text', langOverride?: string) => {
      const trimmed = text.trim();
      if (!trimmed || thinking) return;

      setThinking(true);
      setIsWalking(false);
      setStatusError(null);
      setStatusNotice(null);

      try {
        const res = await api.chatWithFawzy({
          conversationId: conversationIdRef.current,
          message: trimmed,
          inputMode: mode,
          preferredLanguage: langOverride ?? (voiceLang === 'en-US' ? 'en' : null),
        });

        conversationIdRef.current = res.conversationId;
        setMessages((prev) => [...prev, res.ownerMessage, res.fawzyReply]);

        if (res.createdActionCard) {
          setActionCards((prev) => [res.createdActionCard!, ...prev]);
          setStageMode(false);
          setConsoleOpen(true);
          setTab('chat');
        }

        if (res.newlyLearnedMemories.length > 0) {
          setMemories((prev) => [...res.newlyLearnedMemories, ...prev]);
          setStatusNotice(`فيروز حفظت ${res.newlyLearnedMemories.length} معلومة جديدة في ذاكرتها!`);
        }

        if (res.navigateTarget) {
          onNavigateView(res.navigateTarget);
        }

        const mappedMood: FawzyMood =
          res.mood === 'Waving'
            ? 'waving'
            : res.mood === 'Celebrating'
              ? 'celebrating'
              : res.mood === 'Alert'
                ? 'alert'
                : 'speaking';
        flashMood(mappedMood, 2600);

        // Show floating bubble when console is closed
        if (!consoleOpen) {
          const clip = res.fawzyReply.content.length > 150
            ? res.fawzyReply.content.slice(0, 150) + '…'
            : res.fawzyReply.content;
          showBubble(clip, 10000);
        }

        if (autoSpeakReplies || mode === 'Voice') {
          await voice.speak(res.fawzyReply.content, res.fawzyReply.language);
        }
      } catch (err) {
        const msg = err instanceof ApiError ? err.message : 'تعذر التواصل مع فيروز حالياً.';
        setStatusError(msg);
        if (!consoleOpen) showBubble(msg, 5000);
      } finally {
        setThinking(false);
      }
    },
    [thinking, voiceLang, autoSpeakReplies, consoleOpen, flashMood, showBubble, onNavigateView, voice]
  );

  sendToFawzyRef.current = sendToFawzy;

  // External triggers from Overview executive buttons
  useEffect(() => {
    if (externalOpenSignal > 0) {
      openFawzy();
      flashMood('waving', 1800);
    }
  }, [externalOpenSignal, flashMood, openFawzy]);

  useEffect(() => {
    if (externalSpeakBriefSignal > 0 && bootstrap && !call.active) {
      flashMood('waving', 1800);
      showBubble(bootstrap.spokenMorningBriefAr.slice(0, 165) + '…', 14000);
      voice.speak(bootstrap.spokenMorningBriefAr, 'ar-EG');
    }
  }, [externalSpeakBriefSignal]);

  useEffect(() => {
    if (!agentMessage) return;
    flashMood('waving', 1800);
    showBubble(agentMessage.text, 14000);
    if (!call.active) voice.speak(agentMessage.text, 'ar-EG');
    // Bring the saved message into the open chat as well; the spoken copy is enough if this fails
    const refreshChat = async () => {
      try {
        setMessages((await api.getFawzyBootstrap()).recentMessages);
      } catch {
        // the next time the chat opens it loads the message anyway
      }
    };
    void refreshChat();
  }, [agentMessage]);

  useEffect(() => {
    if (externalToggleMicSignal > 0) {
      if (!call.active && isMobile) openFawzy();
      void toggleCall();
    }
  }, [externalToggleMicSignal]);

  // Bubble voice status up to Topbar & Overview Command Card
  useEffect(() => {
    onVoiceStateChange?.({
      alwaysListening: voice.alwaysListening || call.active,
      micActive: voice.micActive || call.active,
      isAwake: voice.isAwake || call.active,
      isSpeaking: voice.isSpeaking || call.speaking,
      interim: voice.interimTranscript,
    });
  }, [voice.alwaysListening, voice.micActive, voice.isAwake, voice.isSpeaking, voice.interimTranscript, call.active, call.speaking, onVoiceStateChange]);

  // Auto-scroll chat history
  useEffect(() => {
    if (consoleOpen && tab === 'chat') {
      chatEndRef.current?.scrollIntoView({ behavior: 'smooth' });
    }
  }, [messages, actionCards, consoleOpen, tab]);

  useEffect(
    () => () => {
      if (walkEndTimerRef.current !== null) window.clearTimeout(walkEndTimerRef.current);
    },
    []
  );

  // === Autonomous Free Floor Roaming (Laptop & Mobile) ===
  useEffect(() => {
    const patrol = window.setInterval(() => {
      if (consoleOpen || thinking || call.active || voice.isSpeaking || voice.isAwake || dragRef.current.active || hovered) {
        return;
      }

      const minX = 16;
      const maxX = Math.max(minX + 40, vw - fawzyWidth - 16);
      const targetX = Math.round(minX + Math.random() * (maxX - minX));
      const distance = Math.abs(targetX - posX);
      if (distance < 48) {
        // Occasionally wave playfully in place!
        if (Math.random() > 0.5) flashMood('waving', 1700);
        return;
      }

      const dur = Math.min(5.2, Math.max(1.6, distance / (isMobile ? 72 : 95)));
      setFacing(targetX > posX ? 'right' : 'left');
      setWalkDuration(dur);
      setIsWalking(true);
      setPosX(targetX);

      if (walkEndTimerRef.current !== null) window.clearTimeout(walkEndTimerRef.current);
      walkEndTimerRef.current = window.setTimeout(() => {
        setIsWalking(false);
        if (Math.random() > 0.65) flashMood('waving', 1500);
      }, dur * 1000);
    }, 9000);

    // The walk-end timer must survive this cleanup: starting a walk changes posX, which re-runs the effect
    return () => window.clearInterval(patrol);
  }, [consoleOpen, thinking, call.active, voice.isSpeaking, voice.isAwake, hovered, vw, fawzyWidth, posX, isMobile, flashMood]);

  // === Dragging along the floor ===
  function handlePointerDown(e: React.PointerEvent) {
    dragRef.current = { active: true, startX: e.clientX, origPosX: posX, moved: false };
    (e.currentTarget as HTMLElement).setPointerCapture(e.pointerId);
    setWalkDuration(0);
    setIsWalking(false);
  }

  function handlePointerMove(e: React.PointerEvent) {
    if (!dragRef.current.active) return;
    const dx = e.clientX - dragRef.current.startX;
    if (Math.abs(dx) > 6) dragRef.current.moved = true;
    const clamped = Math.min(Math.max(12, dragRef.current.origPosX + dx), Math.max(12, vw - fawzyWidth - 12));
    setFacing(dx >= 0 ? 'right' : 'left');
    setPosX(clamped);
  }

  function handlePointerUp(e: React.PointerEvent) {
    if (!dragRef.current.active) return;
    dragRef.current.active = false;
    try {
      (e.currentTarget as HTMLElement).releasePointerCapture(e.pointerId);
    } catch {
      // ignore
    }
  }

  // Opening waits for the click: on touch screens an earlier open would pass this same tap to the button that appears under it
  function handleBodyClick() {
    if (dragRef.current.moved) return;
    openFawzy();
    flashMood('waving', 1600);
  }

  // === Action Card & RAG & Memory Handlers ===
  async function handleConfirmCard(cardId: string) {
    setBusyTab(true);
    setStatusError(null);
    try {
      const res = await api.confirmFawzyAction(cardId);
      setActionCards((prev) => prev.filter((c) => c.id !== cardId));
      setStatusNotice(res.executionResultAr ?? 'تم تنفيذ الأمر بنجاح!');
      flashMood('celebrating', 2600);
      await loadBootstrap();
      onDataChanged();
      if (autoSpeakReplies && res.executionResultAr) {
        voice.speak(`تمام يا ريس! ${res.executionResultAr}`, 'ar-EG');
      }
    } catch (err) {
      setStatusError(err instanceof ApiError ? err.message : 'تعذر تنفيذ كارت الموافقة.');
    } finally {
      setBusyTab(false);
    }
  }

  async function handleCancelCard(cardId: string) {
    setBusyTab(true);
    try {
      await api.cancelFawzyAction(cardId);
      setActionCards((prev) => prev.filter((c) => c.id !== cardId));
    } finally {
      setBusyTab(false);
    }
  }

  async function handleReindexKnowledge() {
    setBusyTab(true);
    setStatusError(null);
    try {
      const res = await api.reindexFawzyKnowledge();
      setStatusNotice(`تم تدريب فيروز بنجاح على ${res.totalDocuments} ملف (${res.totalChunks} فقرة معرفة) — حُدّث ${res.documentsUpdated} ملف!`);
      flashMood('celebrating', 2200);
      await Promise.all([loadRagAndMemories(), loadBootstrap()]);
    } catch (err) {
      setStatusError(err instanceof ApiError ? err.message : 'تعذر إعادة تدريب الملفات.');
    } finally {
      setBusyTab(false);
    }
  }

  async function handleUploadDoc(e: React.FormEvent) {
    e.preventDefault();
    if (!docFileName.trim() || !docContent.trim()) return;
    setBusyTab(true);
    setStatusError(null);
    try {
      await api.uploadFawzyKnowledge({
        fileName: docFileName.trim(),
        title: docTitle.trim() || docFileName.trim(),
        workspaceSlug: docWs || null,
        content: docContent.trim(),
      });
      setDocFileName('');
      setDocTitle('');
      setDocContent('');
      setStatusNotice('تم حفظ الملف وتدريب فيروز عليه فوراً بنجاح!');
      flashMood('celebrating', 2200);
      await Promise.all([loadRagAndMemories(), loadBootstrap()]);
    } catch (err) {
      setStatusError(err instanceof ApiError ? err.message : 'تعذر رفع وتدريب الملف.');
    } finally {
      setBusyTab(false);
    }
  }

  function handleFilePicker(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;
    setDocFileName(file.name);
    setDocTitle(file.name.replace(/\.(md|txt)$/i, ''));
    const reader = new FileReader();
    reader.onload = () => setDocContent(String(reader.result ?? ''));
    reader.readAsText(file);
  }

  async function handleSaveMemory(e: React.FormEvent) {
    e.preventDefault();
    if (!memKey.trim() || !memContent.trim()) return;
    setBusyTab(true);
    setStatusError(null);
    try {
      await api.upsertFawzyMemory({
        category: memCategory,
        key: memKey.trim(),
        content: memContent.trim(),
        importance: 5,
        isPinned: true,
      });
      setMemKey('');
      setMemContent('');
      setStatusNotice('تم حفظ المعلومة في ذاكرة فيروز طويلة الأمد!');
      flashMood('celebrating', 2000);
      await Promise.all([loadRagAndMemories(), loadBootstrap()]);
    } catch (err) {
      setStatusError(err instanceof ApiError ? err.message : 'تعذر حفظ الذاكرة.');
    } finally {
      setBusyTab(false);
    }
  }

  // Derive live visual mood for Fawzy's articulated body
  const effectiveMood: FawzyMood = thinking || call.thinking || call.status === 'connecting'
    ? 'thinking'
    : voice.isSpeaking || call.speaking
      ? 'speaking'
      : transientMood
        ? transientMood
        : voice.isAwake || call.active
          ? 'listening'
          : isWalking
            ? 'walking'
            : actionCards.length > 0
              ? 'alert'
              : 'idle';

  return (
    <>
      {/* 1. FREE-ROAMING GROUND-STANDING FAWZY (dir="ltr" so x:posX is ALWAYS strictly inside the screen!) */}
      {!stageOpen && <div dir="ltr" className="pointer-events-none fixed inset-x-0 bottom-0 z-40 max-lg:bottom-(--dock-height)">
        <motion.div
          initial={{ x: posX }}
          animate={{ x: posX }}
          transition={walkDuration > 0 ? { duration: walkDuration, ease: 'linear' } : { duration: 0 }}
          onMouseEnter={() => setHovered(true)}
          onMouseLeave={() => setHovered(false)}
          style={{ width: fawzyWidth, left: 0 }}
          className="pointer-events-auto relative flex flex-col items-center"
        >
          {/* Floating Speech Bubble ONLY when actively speaking / listening while minimized */}
          <AnimatePresence>
            {!consoleOpen && (call.active || speechBubble || voice.interimTranscript || voice.isSynthesizing) && (
              <motion.div
                dir="rtl"
                initial={{ opacity: 0, y: 8, scale: 0.94 }}
                animate={{ opacity: 1, y: 0, scale: 1 }}
                exit={{ opacity: 0, y: 6, scale: 0.94 }}
                className="glass-panel-strong mb-1.5 w-60 max-w-[78vw] rounded-2xl px-3 py-2 text-[11px] leading-relaxed shadow-xl sm:w-72"
              >
                <div className="mb-0.5 flex items-center justify-between text-[10px] font-extrabold text-[var(--ai-ink)]">
                  <span>فيروز · النائبة التنفيذية</span>
                  <button
                    onClick={() => setSpeechBubble(null)}
                    className="rounded p-0.5 text-[var(--text-muted)] hover:text-[var(--text-primary)]"
                  >
                    <X className="h-3 w-3" />
                  </button>
                </div>
                <div className="text-[var(--text-primary)]">
                  {call.active
                    ? call.caption || (call.status === 'live' ? 'سامعاك يا ريس…' : 'بتتصل…')
                    : voice.interimTranscript
                    ? `🎙️ سامعاك: "${voice.interimTranscript}"`
                    : voice.isSynthesizing
                      ? '🔊 فيروز بتجهّز صوتها...'
                      : speechBubble}
                </div>
              </motion.div>
            )}
          </AnimatePresence>

          {/* Minimalist Hover-Only Quick Bar (HIDDEN at rest so NOTHING clutters around Fawzy!) */}
          <AnimatePresence>
            {(hovered || call.active || voice.alwaysListening || voice.isSpeaking || actionCards.length > 0) && !consoleOpen && (
              <motion.div
                initial={{ opacity: 0, y: 4 }}
                animate={{ opacity: 1, y: 0 }}
                exit={{ opacity: 0, y: 4 }}
                className="mb-1 flex items-center gap-1 rounded-full bg-black/70 px-1.5 py-1 shadow-lg backdrop-blur-md"
              >
                <button
                  onClick={(e) => {
                    e.stopPropagation();
                    void toggleCall();
                  }}
                  title={call.active ? 'اقفل المكالمة' : 'اتصل بفيروز'}
                  aria-label={call.active ? 'اقفل المكالمة' : 'اتصل بفيروز'}
                  className={`flex h-6 w-6 items-center justify-center rounded-full transition ${
                    call.active ? 'bg-red-500 text-white' : 'bg-emerald-500 text-[#0B0A09]'
                  }`}
                >
                  {call.active ? <PhoneOff className="h-3.5 w-3.5" /> : <Phone className="h-3.5 w-3.5" />}
                </button>
                <button
                  onClick={(e) => {
                    e.stopPropagation();
                    if (voice.alwaysListening) voice.disableAlwaysListening();
                    else voice.enableAlwaysListening(false);
                  }}
                  title={voice.alwaysListening ? 'إيقاف الاستماع الدائم (يا فيروز)' : 'تفعيل وضع الاستماع الدائم (قولي يا فيروز)'}
                  className={`flex h-6 w-6 items-center justify-center rounded-full transition ${
                    voice.alwaysListening
                      ? 'bg-[var(--ai-cyan)] text-[#0B0A09]'
                      : 'text-white/80 hover:bg-white/15'
                  }`}
                >
                  {voice.alwaysListening ? <Mic className="h-3.5 w-3.5" /> : <MicOff className="h-3.5 w-3.5" />}
                </button>
                <button
                  onClick={(e) => {
                    e.stopPropagation();
                    if (voice.isSpeaking) {
                      voice.stopSpeaking();
                    } else if (bootstrap) {
                      flashMood('waving', 1800);
                      showBubble(bootstrap.spokenMorningBriefAr.slice(0, 160) + '…', 11000);
                      voice.speak(bootstrap.spokenMorningBriefAr, 'ar-EG');
                    }
                  }}
                  title="اقرأ التقرير الصباحي بصوتك"
                  className="flex h-6 w-6 items-center justify-center rounded-full text-[var(--pharos-amber-bright)] transition hover:bg-white/15"
                >
                  {voice.isSpeaking ? <VolumeX className="h-3.5 w-3.5" /> : <Volume2 className="h-3.5 w-3.5" />}
                </button>
                <button
                  onClick={(e) => {
                    e.stopPropagation();
                    openFawzy();
                  }}
                  title="افتح لوحة فيروز (محادثة · RAG · ذاكرة)"
                  className="relative flex h-6 w-6 items-center justify-center rounded-full text-white/85 transition hover:bg-white/15"
                >
                  <MessageSquare className="h-3.5 w-3.5" />
                  {actionCards.length > 0 && (
                    <span className="absolute -top-0.5 -end-0.5 h-2.5 w-2.5 rounded-full bg-amber-400" />
                  )}
                </button>
              </motion.div>
            )}
          </AnimatePresence>

          {/* Pure Standing Articulated Robot (Click to chat, Drag to move, Double-click to jump!) */}
          <div
            onPointerDown={handlePointerDown}
            onPointerMove={handlePointerMove}
            onPointerUp={handlePointerUp}
            onClick={handleBodyClick}
            onDoubleClick={(e) => {
              e.stopPropagation();
              flashMood('celebrating', 1800);
              showBubble('يا ريس! فيروز تحت أمرك في أي وقت 🎉', 3500);
            }}
            title="فيروز — اضغط للتحدث أو اسحبني في أي مكان على الشاشة"
            className="cursor-grab active:cursor-grabbing"
          >
            <FawzyCharacterRig mood={effectiveMood} facing={facing} heightPx={fawzyHeight} />
          </div>
        </motion.div>
      </div>}

      <AnimatePresence>
        {stageOpen && (
          <FawzyStage
            mood={effectiveMood}
            callStatus={call.status}
            caption={
              call.caption ||
              voice.interimTranscript ||
              (thinking
                ? 'ثانية واحدة، بشوفهالك…'
                : messages.filter((m) => m.role !== 'Owner').at(-1)?.content ?? 'أيوة يا ريس، أنا معاك!')
            }
            error={call.error ?? voice.micError ?? statusError}
            pendingCount={actionCards.length}
            onCall={() => void toggleCall()}
            onBrief={() => {
              if (call.active) call.say('قوليلي ملخص النهاردة');
              else if (voice.isSpeaking) voice.stopSpeaking();
              else if (bootstrap) voice.speak(bootstrap.spokenMorningBriefAr, 'ar-EG');
            }}
            onChat={() => {
              setTab('chat');
              setStageMode(false);
            }}
            onClose={() => {
              call.hangUp();
              setConsoleOpen(false);
            }}
          />
        )}
      </AnimatePresence>

      {/* 2. CLAUDE DUET-STYLE FAWZY EXECUTIVE CONSOLE DRAWER */}
      <AnimatePresence>
        {consoleOpen && !stageOpen && (
          <div className="fixed inset-0 z-50 flex justify-end bg-black/55 backdrop-blur-sm">
            <motion.div
              initial={{ x: '100%' }}
              animate={{ x: 0 }}
              exit={{ x: '100%' }}
              transition={{ type: 'spring', stiffness: 320, damping: 32 }}
              className="glass-panel-strong flex h-full w-full max-w-xl flex-col pt-(--safe-top) pb-(--safe-bottom) shadow-2xl"
            >
              {/* Executive Header */}
              <div className="border-b border-[var(--glass-border)] p-4">
                <div className="flex items-start justify-between gap-3">
                  <div className="flex items-center gap-3">
                    <div className="shrink-0">
                      <FawzyCharacterRig mood={effectiveMood} facing="right" heightPx={58} />
                    </div>
                    <div>
                      <div className="flex flex-wrap items-center gap-2">
                        <h3 className="text-base font-extrabold">فيروز (Fairouz)</h3>
                        <span className="rounded-full bg-[var(--ai-cyan)]/15 px-2.5 py-0.5 text-[10px] font-extrabold text-[var(--ai-ink)]">
                          النائبة التنفيذية · رئيسة الوكلاء
                        </span>
                      </div>
                      <p className="mt-0.5 text-[11px] text-[var(--text-secondary)]">
                        {bootstrap
                          ? `${bootstrap.knowledgeDocsCount} ملف RAG (${bootstrap.knowledgeChunksCount} فقرة) · ${bootstrap.memoryCount} ذاكرة طويلة · SQL مباشر`
                          : 'جاري تحميل ذاكرة فيروز...'}
                      </p>
                    </div>
                  </div>

                  <button
                    onClick={() => setConsoleOpen(false)}
                    className="glass-pill rounded-xl p-2 text-[var(--text-secondary)] hover:text-[var(--text-primary)]"
                  >
                    <X className="h-4 w-4" />
                  </button>
                </div>

                {/* Voice Always-Listening + Spoken Morning Brief Bar */}
                <div className="mt-3 flex flex-wrap items-center gap-2 text-xs">
                  <button
                    onClick={() => void toggleCall()}
                    className={`flex items-center gap-1.5 rounded-xl px-3 py-1.5 font-extrabold shadow transition ${
                      call.active ? 'bg-red-500 text-white' : 'bg-emerald-500 text-[#0B0A09]'
                    }`}
                  >
                    {call.active ? <PhoneOff className="h-3.5 w-3.5" /> : <Phone className="h-3.5 w-3.5" />}
                    <span>{call.active ? 'اقفل المكالمة' : 'اتصل بفيروز'}</span>
                  </button>
                  <button
                    onClick={() => {
                      if (voice.alwaysListening) voice.disableAlwaysListening();
                      else voice.enableAlwaysListening(true);
                    }}
                    className={`flex items-center gap-1.5 rounded-xl px-3 py-1.5 font-extrabold transition ${
                      voice.alwaysListening
                        ? 'bg-[var(--ai-cyan)] text-[#0B0A09] shadow'
                        : 'glass-pill text-[var(--text-primary)]'
                    }`}
                  >
                    {voice.alwaysListening ? <Mic className="h-3.5 w-3.5" /> : <MicOff className="h-3.5 w-3.5" />}
                    <span>
                      {voice.alwaysListening
                        ? voice.isAwake
                          ? 'فيروز سامعاك دلوقتي...'
                          : 'وضع الاستماع نشط — قول «يا فيروز»'
                        : 'تفعيل الاستماع الدائم «يا فيروز»'}
                    </span>
                  </button>

                  <button
                    onClick={() => {
                      if (voice.isSpeaking) voice.stopSpeaking();
                      else if (bootstrap) voice.speak(bootstrap.spokenMorningBriefAr, 'ar-EG');
                    }}
                    className="flex items-center gap-1.5 rounded-xl bg-[var(--pharos-amber)] px-3 py-1.5 font-extrabold text-[#11100E]"
                  >
                    {voice.isSpeaking ? <VolumeX className="h-3.5 w-3.5" /> : <Play className="h-3.5 w-3.5" />}
                    <span>{voice.isSpeaking ? 'إيقاف الصوت' : 'التقرير الصباحي بصوت فيروز'}</span>
                  </button>

                  <button
                    onClick={() => setVoiceLang((l) => (l === 'ar-EG' ? 'en-US' : 'ar-EG'))}
                    className="glass-pill ltr-value rounded-xl px-2.5 py-1.5 text-[11px] font-extrabold"
                  >
                    {voiceLang === 'ar-EG' ? '🇪🇬 مصري' : '🇬🇧 EN'}
                  </button>

                  <button
                    onClick={() => setAutoSpeakReplies((v) => !v)}
                    className="glass-pill rounded-xl p-1.5"
                    title={autoSpeakReplies ? 'الرد الصوتي مفعّل' : 'الرد الصوتي مكتوم'}
                  >
                    {autoSpeakReplies ? <Volume2 className="h-3.5 w-3.5 text-emerald-400" /> : <VolumeX className="h-3.5 w-3.5 text-[var(--text-muted)]" />}
                  </button>
                </div>

                {(call.error ?? voice.micError) && (
                  <div className="mt-2 rounded-xl border border-amber-500/35 bg-amber-500/12 px-3 py-1.5 text-[11px] font-bold text-amber-300">
                    {call.error ?? voice.micError}
                  </div>
                )}

                {/* Console Tabs */}
                <div className="mt-3 flex gap-1.5 text-xs">
                  {[
                    { id: 'chat' as const, label: `المحادثة والأوامر (${actionCards.length})`, icon: MessageSquare },
                    { id: 'rag' as const, label: `ملفات التدريب RAG (${docs.length || bootstrap?.knowledgeDocsCount || 0})`, icon: BookOpen },
                    { id: 'memory' as const, label: `الذاكرة الطويلة (${memories.length || bootstrap?.memoryCount || 0})`, icon: Brain },
                  ].map((t) => {
                    const Icon = t.icon;
                    return (
                      <button
                        key={t.id}
                        onClick={() => setTab(t.id)}
                        className={`flex flex-1 items-center justify-center gap-1.5 rounded-xl px-2.5 py-2 text-[11px] font-extrabold transition ${
                          tab === t.id
                            ? 'bg-[var(--pharos-amber)] text-[#11100E]'
                            : 'glass-pill text-[var(--text-secondary)]'
                        }`}
                      >
                        <Icon className="h-3.5 w-3.5" />
                        <span className="truncate">{t.label}</span>
                      </button>
                    );
                  })}
                </div>
              </div>

              {/* Status Alerts */}
              {statusNotice && (
                <div className="mx-4 mt-3 rounded-xl border border-emerald-500/35 bg-emerald-500/12 px-3 py-2 text-[11px] font-bold text-emerald-400">
                  {statusNotice}
                </div>
              )}
              {statusError && (
                <div className="mx-4 mt-3 rounded-xl border border-red-500/35 bg-red-500/12 px-3 py-2 text-[11px] font-bold text-red-400">
                  {statusError}
                </div>
              )}

              {/* TAB 1: DUET CHAT + ACTION APPROVAL CARDS */}
              {tab === 'chat' && (
                <>
                  {/* Approval cards stay in view above the chat, which scrolls to its end */}
                  {actionCards.length > 0 && (
                    <div className="max-h-[45%] shrink-0 space-y-3 overflow-y-auto border-b border-[var(--glass-border)] p-4 text-xs">
                    {actionCards.map((card) => (
                      <div
                        key={card.id}
                        className="rounded-2xl border border-amber-500/50 bg-amber-500/12 p-3.5 shadow-md"
                      >
                        <div className="flex items-center gap-1.5 text-[11px] font-extrabold text-amber-300">
                          <ShieldCheck className="h-4 w-4" />
                          <span>كارت موافقة آمن (Action Card — لا يُنفذ بالصوت وحده)</span>
                        </div>
                        <div className="mt-1.5 text-sm font-extrabold">{card.titleAr}</div>
                        <p className="mt-0.5 text-[11px] text-[var(--text-secondary)]">{card.descriptionAr}</p>
                        <div className="mt-3 flex gap-2">
                          <button
                            disabled={busyTab}
                            onClick={() => handleConfirmCard(card.id)}
                            className="flex items-center gap-1 rounded-xl bg-emerald-500 px-3.5 py-1.5 text-xs font-extrabold text-[#11100E] hover:brightness-110 disabled:opacity-50"
                          >
                            <Check className="h-3.5 w-3.5" /> تأكيد التنفيذ
                          </button>
                          <button
                            disabled={busyTab}
                            onClick={() => handleCancelCard(card.id)}
                            className="glass-pill rounded-xl px-3.5 py-1.5 text-xs font-bold"
                          >
                            إلغاء
                          </button>
                        </div>
                      </div>
                    ))}
                    </div>
                  )}
                  <div className="flex-1 space-y-3 overflow-y-auto p-4 text-xs">
                    {/* Persistent Conversation History */}
                    {messages.map((m) => {
                      const isOwner = m.role === 'Owner';
                      return (
                        <div
                          key={m.id}
                          className={`rounded-2xl border p-3.5 leading-relaxed ${
                            isOwner
                              ? 'ms-8 border-[var(--pharos-amber)]/35 bg-[var(--pharos-amber-soft)]'
                              : 'me-6 border-[var(--glass-border)] bg-[var(--glass-surface-subtle)]'
                          }`}
                        >
                          <div className="mb-1 flex items-center justify-between text-[10px] text-[var(--text-muted)]">
                            <span className="font-extrabold text-[var(--text-primary)]">
                              {isOwner ? `أنت (${m.inputMode === 'Voice' ? '🎙️ صوت' : 'كتابة'})` : '🤖 فيروز'}
                            </span>
                            <div className="flex items-center gap-2">
                              {!isOwner && (
                                <button
                                  onClick={() => voice.speak(m.content, m.language)}
                                  className="text-[var(--ai-ink)] hover:underline"
                                  title="استمع للرد"
                                >
                                  <Volume2 className="h-3.5 w-3.5" />
                                </button>
                              )}
                              <span className="ltr-value">
                                {new Date(m.createdAt).toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' })}
                              </span>
                            </div>
                          </div>
                          <div className="whitespace-pre-wrap">{m.content}</div>
                          {!isOwner && m.citedSources.length > 0 && (
                            <div className="mt-2 flex flex-wrap gap-1">
                              {m.citedSources.slice(0, 4).map((src) => (
                                <span
                                  key={src}
                                  className="ltr-value rounded-md bg-[var(--glass-surface-subtle)] px-1.5 py-0.5 text-[9px] text-[var(--text-muted)]"
                                >
                                  {src}
                                </span>
                              ))}
                            </div>
                          )}
                        </div>
                      );
                    })}

                    {thinking && (
                      <div className="me-6 rounded-2xl border border-[var(--ai-cyan)]/35 bg-[var(--ai-cyan)]/10 p-3 text-[11px] font-bold text-[var(--ai-ink)]">
                        فيروز بتراجع قاعدة البيانات وملفات الشركة (RAG)...
                      </div>
                    )}

                    {voice.interimTranscript && (
                      <div className="ms-8 rounded-2xl border border-dashed border-[var(--ai-cyan)]/50 bg-[var(--ai-cyan)]/10 p-2.5 text-[11px] text-[var(--ai-ink)]">
                        🎙️ سامعاك بتقول: «{voice.interimTranscript}»
                      </div>
                    )}
                    {call.active && call.caption && (
                      <div className="rounded-2xl border border-dashed border-[var(--ai-cyan)]/50 bg-[var(--ai-cyan)]/10 p-2.5 text-[11px] text-[var(--ai-ink)]">
                        {call.caption}
                      </div>
                    )}
                    <div ref={chatEndRef} />
                  </div>

                  {/* Quick Executive Prompts + Composer */}
                  <div className="space-y-2 border-t border-[var(--glass-border)] p-3.5">
                    <div className="flex flex-wrap gap-1.5">
                      {[
                        'قولي التقرير الصباحي وكم ليد النهاردة',
                        'نكلم مين من الـ Leads دلوقتي؟',
                        'دورك إيه يا فيروز؟',
                        'شغّلي الوكلاء',
                      ].map((q) => (
                        <button
                          key={q}
                          disabled={thinking}
                          onClick={() => sendToFawzy(q, 'Text')}
                          className="glass-pill rounded-full px-2.5 py-1 text-[10px] font-bold hover:border-[var(--pharos-amber)]/60"
                        >
                          {q}
                        </button>
                      ))}
                    </div>
                    <form
                      onSubmit={(e) => {
                        e.preventDefault();
                        const txt = inputText;
                        setInputText('');
                        sendToFawzy(txt, 'Text');
                      }}
                      className="flex gap-2"
                    >
                      <input
                        value={inputText}
                        onChange={(e) => setInputText(e.target.value)}
                        placeholder={voiceLang === 'en-US' ? 'Ask Fairouz anything about your leads, files, or projects...' : 'اسأل فيروز بالعربي أو الإنجليزي عن أي عميل أو مشروع أو ملف...'}
                        className="pharos-input flex-1 rounded-xl px-3.5 py-2 text-xs"
                      />
                      <button
                        type="submit"
                        disabled={thinking || !inputText.trim()}
                        className="flex items-center gap-1 rounded-xl bg-[var(--pharos-amber)] px-4 py-2 text-xs font-extrabold text-[#11100E] disabled:opacity-50"
                      >
                        <Send className="h-3.5 w-3.5" />
                      </button>
                    </form>
                  </div>
                </>
              )}

              {/* TAB 2: RAG KNOWLEDGE BASE & SELF-TRAINING ON COMPANY FILES */}
              {tab === 'rag' && (
                <div className="flex-1 space-y-4 overflow-y-auto p-4 text-xs">
                  <div className="flex flex-wrap items-center justify-between gap-2 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3.5">
                    <div>
                      <div className="font-extrabold">تدريب فيروز على كل ملفات الشركة (RAG · Markdown · SQL)</div>
                      <div className="text-[11px] text-[var(--text-muted)]">
                        فيروز مابتجيبش أي معلومة من خارج هذه الملفات وقاعدة البيانات.
                      </div>
                    </div>
                    <button
                      disabled={busyTab}
                      onClick={handleReindexKnowledge}
                      className="flex items-center gap-1.5 rounded-xl bg-[var(--ai-cyan)] px-3.5 py-2 font-extrabold text-[#0B0A09] disabled:opacity-50"
                    >
                      <RefreshCw className={`h-3.5 w-3.5 ${busyTab ? 'animate-spin' : ''}`} />
                      <span>إعادة تدريب فيروز الآن</span>
                    </button>
                  </div>

                  {/* Upload New .md / .txt Training File */}
                  <form
                    onSubmit={handleUploadDoc}
                    className="space-y-2.5 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3.5"
                  >
                    <div className="flex items-center justify-between">
                      <span className="flex items-center gap-1.5 font-extrabold text-[var(--amber-ink)]">
                        <FileUp className="h-4 w-4" />
                        <span>أضف ملف شركة جديد (.md / .txt) لتدريب فيروز</span>
                      </span>
                      <label className="glass-pill cursor-pointer rounded-lg px-2.5 py-1 text-[10px] font-bold">
                        اختر ملف من الجهاز
                        <input type="file" accept=".md,.txt" onChange={handleFilePicker} className="hidden" />
                      </label>
                    </div>
                    <div className="grid grid-cols-2 gap-2">
                      <input
                        required
                        value={docFileName}
                        onChange={(e) => setDocFileName(e.target.value)}
                        placeholder="اسم الملف (مثال: sales-playbook.md)"
                        className="pharos-input ltr-value rounded-xl px-3 py-1.5"
                      />
                      <select
                        value={docWs}
                        onChange={(e) => setDocWs(e.target.value)}
                        className="pharos-input rounded-xl px-2.5 py-1.5"
                      >
                        <option value="">عام لكل الشركة</option>
                        <option value="pharosline">PHAROSLINE Agency</option>
                        <option value="supermalaab">SuperMalaab</option>
                        <option value="denttag">DentTag</option>
                        <option value="yallabroker">YallaBroker</option>
                      </select>
                    </div>
                    <input
                      value={docTitle}
                      onChange={(e) => setDocTitle(e.target.value)}
                      placeholder="عنوان الملف الوصفي"
                      className="pharos-input w-full rounded-xl px-3 py-1.5"
                    />
                    <textarea
                      required
                      rows={4}
                      value={docContent}
                      onChange={(e) => setDocContent(e.target.value)}
                      placeholder="اكتب أو الصق محتوى الملف (سياسة الأسعار، سابقة أعمال جديدة، أسلوب البيع، إلخ)..."
                      className="pharos-input w-full rounded-xl p-2.5"
                    />
                    <button
                      type="submit"
                      disabled={busyTab}
                      className="rounded-xl bg-[var(--pharos-amber)] px-4 py-2 font-extrabold text-[#11100E] disabled:opacity-50"
                    >
                      حفظ وتدريب فيروز فوراً
                    </button>
                  </form>

                  {/* Indexed Files List */}
                  <div className="space-y-1.5">
                    <div className="font-extrabold text-[var(--text-secondary)]">الملفات المتدربة عليها فيروز حالياً ({docs.length})</div>
                    {docs.map((d) => (
                      <div
                        key={d.id}
                        className="flex items-center justify-between gap-2 rounded-xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] px-3 py-2"
                      >
                        <div className="min-w-0">
                          <div className="truncate font-bold">{d.title}</div>
                          <div className="ltr-value truncate text-[10px] text-[var(--text-muted)]">
                            {d.fileName} · {d.chunkCount} chunks · {d.sourceType}
                          </div>
                        </div>
                        {d.sourceType === 'UploadedFile' && (
                          <button
                            onClick={async () => {
                              await api.deleteFawzyKnowledge(d.id);
                              await loadRagAndMemories();
                            }}
                            className="rounded-lg p-1.5 text-[var(--text-muted)] hover:bg-red-500/15 hover:text-red-400"
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                          </button>
                        )}
                      </div>
                    ))}
                  </div>
                </div>
              )}

              {/* TAB 3: LONG-TERM PERSISTENT MEMORY */}
              {tab === 'memory' && (
                <div className="flex-1 space-y-4 overflow-y-auto p-4 text-xs">
                  {bootstrap?.rollingSummary && (
                    <div className="rounded-2xl border border-[var(--ai-cyan)]/35 bg-[var(--ai-cyan)]/10 p-3.5">
                      <div className="mb-1 flex items-center gap-1.5 font-extrabold text-[var(--ai-ink)]">
                        <Sparkles className="h-3.5 w-3.5" />
                        <span>ملخص ذاكرة المحادثات المستمرة (Rolling Memory)</span>
                      </div>
                      <div className="whitespace-pre-line text-[11px] leading-relaxed text-[var(--text-secondary)]">
                        {bootstrap.rollingSummary}
                      </div>
                    </div>
                  )}

                  {/* Add Direct Personality / Rule Memory */}
                  <form
                    onSubmit={handleSaveMemory}
                    className="space-y-2 rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3.5"
                  >
                    <div className="font-extrabold text-[var(--amber-ink)]">علّم فيروز قاعدة دائمة أو معلومة عن شخصيتك</div>
                    <div className="grid grid-cols-2 gap-2">
                      <select
                        value={memCategory}
                        onChange={(e) => setMemCategory(e.target.value)}
                        className="pharos-input rounded-xl px-2.5 py-1.5"
                      >
                        <option value="OwnerPersonality">شخصية المؤسس</option>
                        <option value="OwnerPreference">تفضيل وأسلوب تواصل</option>
                        <option value="CompanyRule">قاعدة شركة صارمة</option>
                        <option value="ProjectStrategy">استراتيجية مشروع</option>
                        <option value="LeadInsight">ملاحظة عملاء ومبيعات</option>
                      </select>
                      <input
                        required
                        value={memKey}
                        onChange={(e) => setMemKey(e.target.value)}
                        placeholder="معرّف قصير (مثال: sales.tone)"
                        className="pharos-input ltr-value rounded-xl px-3 py-1.5"
                      />
                    </div>
                    <textarea
                      required
                      rows={2}
                      value={memContent}
                      onChange={(e) => setMemContent(e.target.value)}
                      placeholder="مثال: أنا بحب التقرير يكون مختصر ويركز أولاً على معامل DentTag اللي عندها رقم واتساب..."
                      className="pharos-input w-full rounded-xl p-2.5"
                    />
                    <button
                      type="submit"
                      disabled={busyTab}
                      className="rounded-xl bg-[var(--pharos-amber)] px-4 py-2 font-extrabold text-[#11100E] disabled:opacity-50"
                    >
                      حفظ في الذاكرة طويلة الأمد
                    </button>
                  </form>

                  {/* Stored Long-Term Memories */}
                  <div className="space-y-1.5">
                    <div className="font-extrabold text-[var(--text-secondary)]">الذكريات الدائمة المحفوظة ({memories.length})</div>
                    {memories.map((mem) => (
                      <div
                        key={mem.id}
                        className="flex items-start justify-between gap-2 rounded-xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3"
                      >
                        <div className="min-w-0">
                          <div className="flex flex-wrap items-center gap-1.5">
                            <span className="ltr-value rounded bg-[var(--pharos-amber-soft)] px-1.5 py-0.5 text-[9px] font-extrabold text-[var(--amber-ink)]">
                              {mem.category}
                            </span>
                            <span className="ltr-value text-[10px] text-[var(--text-muted)]">{mem.key}</span>
                          </div>
                          <div className="mt-1 leading-relaxed">{mem.content}</div>
                        </div>
                        {mem.source !== 'system-seed' && (
                          <button
                            onClick={async () => {
                              await api.deleteFawzyMemory(mem.id);
                              await loadRagAndMemories();
                            }}
                            className="shrink-0 rounded-lg p-1 text-[var(--text-muted)] hover:bg-red-500/15 hover:text-red-400"
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                          </button>
                        )}
                      </div>
                    ))}
                  </div>
                </div>
              )}
            </motion.div>
          </div>
        )}
      </AnimatePresence>
    </>
  );
}
