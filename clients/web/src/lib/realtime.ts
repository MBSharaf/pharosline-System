import { useEffect, useRef, useState } from 'react';
import * as signalR from '@microsoft/signalr';
import type { LiveOpsAlert, PipelineEventItem } from './api';

export type RealtimeStatus = 'connected' | 'reconnecting' | 'disconnected';

interface UseLiveHubOptions {
  isAuthenticated: boolean;
  activeWorkspaceSlug: string | null;
  onAlert: (alert: LiveOpsAlert) => void;
  onPipelineEvent?: (evt: PipelineEventItem) => void;
  onReconnected?: () => void;
}

export function useLiveHub({
  isAuthenticated,
  activeWorkspaceSlug,
  onAlert,
  onPipelineEvent,
  onReconnected,
}: UseLiveHubOptions) {
  const [status, setStatus] = useState<RealtimeStatus>('disconnected');
  const connRef = useRef<signalR.HubConnection | null>(null);
  const onAlertRef = useRef(onAlert);
  const onPipelineRef = useRef(onPipelineEvent);
  const onReconnectedRef = useRef(onReconnected);

  onAlertRef.current = onAlert;
  onPipelineRef.current = onPipelineEvent;
  onReconnectedRef.current = onReconnected;

  useEffect(() => {
    if (!isAuthenticated) {
      setStatus('disconnected');
      return;
    }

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
        if (activeWorkspaceSlug) {
          connection.invoke('JoinWorkspace', activeWorkspaceSlug).catch(() => {});
        }
      })
      .catch(() => setStatus('disconnected'));

    return () => {
      connection.stop().catch(() => {});
      connRef.current = null;
    };
  }, [isAuthenticated]);

  useEffect(() => {
    const conn = connRef.current;
    if (!conn || conn.state !== signalR.HubConnectionState.Connected || !activeWorkspaceSlug) return;
    conn.invoke('JoinWorkspace', activeWorkspaceSlug).catch(() => {});
    return () => {
      if (conn.state === signalR.HubConnectionState.Connected) {
        conn.invoke('LeaveWorkspace', activeWorkspaceSlug).catch(() => {});
      }
    };
  }, [activeWorkspaceSlug]);

  return status;
}
