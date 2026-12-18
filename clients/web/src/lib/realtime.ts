import { useEffect, useRef, useState } from 'react';
import type * as SignalR from '@microsoft/signalr';
import type { ContentStageUpdatedEvent, InboxMessageReceivedEvent, LiveOpsAlert, PipelineEventItem } from './api';

const CONNECTED = 'Connected';

export type RealtimeStatus = 'connected' | 'reconnecting' | 'disconnected';

interface UseLiveHubOptions {
  isAuthenticated: boolean;
  activeWorkspaceSlug: string | null;
  onAlert: (alert: LiveOpsAlert) => void;
  onPipelineEvent?: (evt: PipelineEventItem) => void;
  onInboxEvent?: (evt: InboxMessageReceivedEvent) => void;
  onContentStageEvent?: (evt: ContentStageUpdatedEvent) => void;
  onReconnected?: () => void;
}

export function useLiveHub({
  isAuthenticated,
  activeWorkspaceSlug,
  onAlert,
  onPipelineEvent,
  onInboxEvent,
  onContentStageEvent,
  onReconnected,
}: UseLiveHubOptions) {
  const [status, setStatus] = useState<RealtimeStatus>('disconnected');
  const connRef = useRef<SignalR.HubConnection | null>(null);
  const activeSlugRef = useRef(activeWorkspaceSlug);
  activeSlugRef.current = activeWorkspaceSlug;
  const onAlertRef = useRef(onAlert);
  const onPipelineRef = useRef(onPipelineEvent);
  const onInboxRef = useRef(onInboxEvent);
  const onContentStageRef = useRef(onContentStageEvent);
  const onReconnectedRef = useRef(onReconnected);

  onAlertRef.current = onAlert;
  onPipelineRef.current = onPipelineEvent;
  onInboxRef.current = onInboxEvent;
  onContentStageRef.current = onContentStageEvent;
  onReconnectedRef.current = onReconnected;

  useEffect(() => {
    if (!isAuthenticated) {
      setStatus('disconnected');
      return;
    }

    // Live updates are not needed to draw the first screen, so their library loads after it
    let cancelled = false;
    const connect = async () => {
      const signalR = await import('@microsoft/signalr');
      if (cancelled) return;
      const connection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/live', { withCredentials: true })
        .withAutomaticReconnect([0, 1500, 4000, 8000])
        .configureLogging(signalR.LogLevel.Warning)
        .build();

      connRef.current = connection;

      connection.on('ops.alert', (alert: LiveOpsAlert) => {
        onAlertRef.current(alert);
      });

      connection.on('pipeline.event', (evt: PipelineEventItem) => {
        onPipelineRef.current?.(evt);
      });

      connection.on('inbox.message.received', (evt: InboxMessageReceivedEvent) => {
        onInboxRef.current?.(evt);
      });

      connection.on('content.stage.updated', (evt: ContentStageUpdatedEvent) => {
        onContentStageRef.current?.(evt);
      });

      connection.onreconnecting(() => setStatus('reconnecting'));
      connection.onreconnected(() => {
        setStatus('connected');
        onReconnectedRef.current?.();
      });
      connection.onclose(() => setStatus('disconnected'));

      connection
        .start()
        .then(() => {
          setStatus('connected');
          if (activeSlugRef.current) {
            connection.invoke('JoinWorkspace', activeSlugRef.current).catch(() => {});
          }
        })
        .catch(() => setStatus('disconnected'));
    };
    connect().catch(() => setStatus('disconnected'));

    return () => {
      cancelled = true;
      connRef.current?.stop().catch(() => {});
      connRef.current = null;
    };
  }, [isAuthenticated]);

  useEffect(() => {
    const conn = connRef.current;
    if (!conn || conn.state !== CONNECTED || !activeWorkspaceSlug) return;
    conn.invoke('JoinWorkspace', activeWorkspaceSlug).catch(() => {});
    return () => {
      if (conn.state === CONNECTED) {
        conn.invoke('LeaveWorkspace', activeWorkspaceSlug).catch(() => {});
      }
    };
  }, [activeWorkspaceSlug]);

  return status;
}
