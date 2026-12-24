import { useCallback, useEffect, useRef, useState } from 'react';
import { api, ApiError, type CallTurnTool, type FawzyActionCardItem, type FawzyMessageItem } from '../../lib/api';

type CallStatus = 'idle' | 'connecting' | 'live' | 'reconnecting';

interface FunctionCall {
  id: string;
  name: string;
  args?: Record<string, unknown>;
}

/** The parts of Google's live messages that we use. */
interface LiveMessage {
  setupComplete?: object;
  goAway?: object;
  sessionResumptionUpdate?: { newHandle?: string; resumable?: boolean };
  toolCall?: { functionCalls?: FunctionCall[] };
  serverContent?: {
    modelTurn?: { parts?: { inlineData?: { data: string } }[] };
    inputTranscription?: { text?: string };
    outputTranscription?: { text?: string };
    interrupted?: boolean;
    turnComplete?: boolean;
  };
}

interface UseFairouzCallOptions {
  onNavigate: (screen: string) => void;
  onActionCard: (card: FawzyActionCardItem) => void;
  onTurnSaved: (messages: FawzyMessageItem[]) => void;
}

/** Nobody has spoken for this long: the call ends, so a forgotten phone does not keep the microphone open. */
const SILENCE_LIMIT_MS = 3 * 60_000;
const VOICE_RATE = 24_000;
const CARD_REMINDER =
  '(تنبيه من السيستم: مفيش كارت نزل على الشاشة في الطلب ده. لو صاحب الشركة طلب تنفيذ حاجة، نادي request_action دلوقتي وبعدها قوليله باختصار إن الكارت نزل. لو ماطلبش، قوليله إن مفيش كارت مستني.)';

/** One question and its answer, with what the monitor page shows about them. */
const newTurn = () => ({ owner: '', reply: '', heardAt: 0, soundAt: 0, tools: [] as CallTurnTool[] });

function toBase64(buffer: ArrayBuffer): string {
  return btoa(String.fromCharCode(...new Uint8Array(buffer)));
}

function toSamples(base64: string): Float32Array<ArrayBuffer> {
  const bytes = Uint8Array.from(atob(base64), (c) => c.charCodeAt(0));
  const pcm = new Int16Array(bytes.buffer, 0, bytes.length >> 1);
  return Float32Array.from(pcm, (v) => v / 32768);
}

/**
 * A live call with Fairouz. The browser talks to the voice model with a one-use pass from our server, so she answers in
 * well under a second and stops as soon as the owner speaks over her. Her lookups go through our server.
 */
export function useFairouzCall(options: UseFairouzCallOptions) {
  const [status, setStatus] = useState<CallStatus>('idle');
  const [speaking, setSpeaking] = useState(false);
  const [thinking, setThinking] = useState(false);
  const [caption, setCaption] = useState('');
  const [error, setError] = useState<string | null>(null);

  const optionsRef = useRef(options);
  optionsRef.current = options;

  const wantedRef = useRef(false);
  const socketRef = useRef<WebSocket | null>(null);
  const readyRef = useRef(false);
  const audioRef = useRef<AudioContext | null>(null);
  const micRef = useRef<MediaStream | null>(null);
  const wakeLockRef = useRef<WakeLockSentinel | null>(null);
  const playingRef = useRef(new Set<AudioBufferSourceNode>());
  const playheadRef = useRef(0);
  const handleRef = useRef<string | null>(null);
  const retriesRef = useRef(0);
  const lastVoiceRef = useRef(0);
  const turnRef = useRef(newTurn());
  const cardMadeRef = useRef(false);

  const send = useCallback((message: object) => {
    const socket = socketRef.current;
    if (readyRef.current && socket?.readyState === WebSocket.OPEN) socket.send(JSON.stringify(message));
  }, []);

  const saveTurn = useCallback(() => {
    const { owner, reply, heardAt, soundAt, tools } = turnRef.current;
    turnRef.current = newTurn();
    if (!owner.trim() && !reply.trim()) return;
    api
      .saveCallTurn({
        ownerText: owner.trim(),
        replyText: reply.trim(),
        firstSoundMs: heardAt && soundAt > heardAt ? soundAt - heardAt : null,
        tools,
      })
      .then((saved) => optionsRef.current.onTurnSaved(saved))
      .catch(() => {}); // the call matters more than its transcript
  }, []);

  const silence = useCallback(() => {
    for (const source of playingRef.current) {
      source.onended = null;
      source.stop();
    }
    playingRef.current.clear();
    playheadRef.current = 0;
    setSpeaking(false);
  }, []);

  const play = useCallback((base64: string) => {
    const audio = audioRef.current;
    if (!audio) return;
    const samples = toSamples(base64);
    if (samples.length === 0) return;
    const buffer = audio.createBuffer(1, samples.length, VOICE_RATE);
    buffer.copyToChannel(samples, 0);
    const source = audio.createBufferSource();
    source.buffer = buffer;
    source.connect(audio.destination);
    // A small lead at the start of a sentence hides uneven arrival over a phone network
    const at = Math.max(playheadRef.current, audio.currentTime + (playingRef.current.size === 0 ? 0.06 : 0));
    source.start(at);
    playheadRef.current = at + buffer.duration;
    playingRef.current.add(source);
    setSpeaking(true);
    source.onended = () => {
      playingRef.current.delete(source);
      if (playingRef.current.size === 0) {
        setSpeaking(false);
        lastVoiceRef.current = Date.now();
      }
    };
  }, []);

  const hangUp = useCallback(() => {
    wantedRef.current = false;
    readyRef.current = false;
    saveTurn();
    silence();
    const socket = socketRef.current;
    socketRef.current = null;
    socket?.close();
    micRef.current?.getTracks().forEach((track) => track.stop());
    micRef.current = null;
    void audioRef.current?.close();
    audioRef.current = null;
    void wakeLockRef.current?.release();
    wakeLockRef.current = null;
    handleRef.current = null;
    setStatus('idle');
    setThinking(false);
    setCaption('');
  }, [saveTurn, silence]);

  const runTools = useCallback(
    async (calls: FunctionCall[]) => {
      setThinking(true);
      const functionResponses = await Promise.all(
        calls.map(async ({ id, name, args = {} }) => {
          const began = Date.now();
          const { tools } = turnRef.current;
          const note = (ok: boolean) => tools.push({ name, ms: Date.now() - began, ok });
          try {
            if (name === 'open_screen') {
              optionsRef.current.onNavigate(String(args.screen ?? ''));
              note(true);
              return { id, name, response: { result: { opened: true } } };
            }
            const answer = await api.runCallTool(name, args);
            note(true);
            if (name === 'request_action') cardMadeRef.current = true;
            if (answer.actionCard) optionsRef.current.onActionCard(answer.actionCard);
            return { id, name, response: { result: answer.result } };
          } catch {
            note(false);
            return { id, name, response: { error: 'السيستم مش بيرد دلوقتي' } };
          }
        }),
      );
      setThinking(false);
      send({ toolResponse: { functionResponses } });
    },
    [send],
  );

  const connect = useCallback(async () => {
    const resuming = handleRef.current;
    const ticket = await api.startCall(resuming);
    if (!wantedRef.current) return;

    const socket = new WebSocket(ticket.url);
    socketRef.current = socket;
    socket.onopen = () => socket.send(JSON.stringify({ setup: { model: `models/${ticket.model}` } }));

    socket.onmessage = async (event: MessageEvent<string | Blob>) => {
      const message = JSON.parse(typeof event.data === 'string' ? event.data : await event.data.text()) as LiveMessage;
      if (socketRef.current !== socket) return;

      if (message.setupComplete) {
        readyRef.current = true;
        retriesRef.current = 0;
        lastVoiceRef.current = Date.now();
        setStatus('live');
        if (!resuming) send({ realtimeInput: { text: '(المكالمة بدأت. سلّمي عليه بجملة واحدة قصيرة واسأليه محتاج إيه.)' } });
      }
      if (message.sessionResumptionUpdate?.resumable && message.sessionResumptionUpdate.newHandle) {
        handleRef.current = message.sessionResumptionUpdate.newHandle;
      }
      if (message.toolCall?.functionCalls?.length) void runTools(message.toolCall.functionCalls);
      if (message.goAway) socket.close(); // Google is about to end this connection: onclose opens the next one

      const content = message.serverContent;
      if (!content) return;
      if (content.interrupted) {
        silence();
        saveTurn();
      }
      if (content.inputTranscription?.text) {
        turnRef.current.owner += content.inputTranscription.text;
        lastVoiceRef.current = Date.now();
        if (!turnRef.current.soundAt) turnRef.current.heardAt = Date.now();
        setCaption(turnRef.current.owner);
      }
      for (const part of content.modelTurn?.parts ?? []) {
        if (!part.inlineData) continue;
        turnRef.current.soundAt ||= Date.now();
        play(part.inlineData.data);
      }
      if (content.outputTranscription?.text) {
        turnRef.current.reply += content.outputTranscription.text;
        setCaption(turnRef.current.reply);
      }
      // A turn that only looked something up has no reply yet: its answer comes in the next one
      if (content.turnComplete && turnRef.current.reply) {
        // The model once said a card was on the screen without making one. Words must not stand in for the real thing.
        const promisedOnly = /كارت/.test(turnRef.current.reply) && !cardMadeRef.current;
        cardMadeRef.current = promisedOnly; // one reminder is enough
        if (promisedOnly) turnRef.current.tools.push({ name: 'missing_card', ms: 0, ok: false });
        saveTurn();
        if (promisedOnly) send({ realtimeInput: { text: CARD_REMINDER } });
      }
    };

    socket.onclose = () => {
      if (socketRef.current !== socket) return;
      socketRef.current = null;
      readyRef.current = false;
      if (!wantedRef.current) return;
      if (retriesRef.current >= 2) {
        setError('المكالمة قطعت. دوس تاني عشان تكلمها.');
        hangUp();
        return;
      }
      retriesRef.current += 1;
      setStatus('reconnecting');
      connect().catch(() => {
        setError('المكالمة قطعت. دوس تاني عشان تكلمها.');
        hangUp();
      });
    };
  }, [hangUp, play, runTools, saveTurn, send, silence]);

  /** Returns false when the call could not start, so the caller can fall back to the push-to-talk voice. */
  const start = useCallback(async (): Promise<boolean> => {
    if (wantedRef.current) return true;
    wantedRef.current = true;
    retriesRef.current = 0;
    handleRef.current = null;
    turnRef.current = newTurn();
    setError(null);
    setCaption('');
    setStatus('connecting');
    // Must be created during the tap, or phones keep it muted
    const audio = new AudioContext();
    audioRef.current = audio;

    try {
      const mic = await navigator.mediaDevices.getUserMedia({
        audio: { echoCancellation: true, noiseSuppression: true, autoGainControl: true },
      });
      if (!wantedRef.current) {
        mic.getTracks().forEach((track) => track.stop());
        return true;
      }
      micRef.current = mic;
      await audio.resume();
      await audio.audioWorklet.addModule('/audio/mic-worklet.js');
      const worklet = new AudioWorkletNode(audio, 'mic-worklet', { numberOfOutputs: 0 });
      worklet.port.onmessage = (event: MessageEvent<ArrayBuffer>) =>
        send({ realtimeInput: { audio: { data: toBase64(event.data), mimeType: 'audio/pcm;rate=16000' } } });
      audio.createMediaStreamSource(mic).connect(worklet);
      await connect();
      navigator.wakeLock?.request('screen').then(
        (lock) => {
          if (wantedRef.current) wakeLockRef.current = lock;
          else void lock.release();
        },
        () => {},
      );
      return true;
    } catch (err) {
      const denied = err instanceof DOMException && err.name === 'NotAllowedError';
      hangUp();
      setError(
        denied
          ? 'المايك مقفول. اسمح للموقع يستخدمه من إعدادات المتصفح.'
          : err instanceof ApiError
            ? err.message
            : 'مقدرتش أبدأ المكالمة، جرب تاني.',
      );
      return denied; // without a microphone the fallback cannot work either
    }
  }, [connect, hangUp, send]);

  const say = useCallback((text: string) => send({ realtimeInput: { text } }), [send]);

  useEffect(() => {
    if (status === 'idle') return;
    const timer = window.setInterval(() => {
      if (readyRef.current && playingRef.current.size === 0 && Date.now() - lastVoiceRef.current > SILENCE_LIMIT_MS) hangUp();
    }, 5000);
    window.addEventListener('pagehide', hangUp);
    return () => {
      window.clearInterval(timer);
      window.removeEventListener('pagehide', hangUp);
    };
  }, [status, hangUp]);

  useEffect(
    () => () => {
      if (wantedRef.current) hangUp();
    },
    [hangUp],
  );

  return { status, active: status !== 'idle', speaking, thinking, caption, error, start, hangUp, say };
}
