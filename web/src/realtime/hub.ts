import { HubConnectionBuilder, LogLevel, type HubConnection } from "@microsoft/signalr";
import { useEffect, useRef, useState } from "react";
import { apiUrl } from "@/api/base";
import { sessionStore } from "@/auth/session";

export type HubStatus = "connecting" | "connected" | "reconnecting" | "disconnected";

/**
 * Connects to a SignalR hub, calls `Subscribe(subscribeArg)` and forwards `eventName` messages to `onMessage`.
 * Reconnects automatically and re-subscribes. The access token goes in the query string (hubs cannot use headers).
 */
export function useHubSubscription<T>(options: {
  hub: "/hubs/inbox" | "/hubs/timeline";
  eventName: string;
  subscribeArg: string | null;
  onMessage: (message: T) => void;
}): HubStatus {
  const { hub, eventName, subscribeArg } = options;
  const onMessage = useRef(options.onMessage);
  onMessage.current = options.onMessage;
  const [status, setStatus] = useState<HubStatus>("connecting");

  useEffect(() => {
    if (!subscribeArg) {
      return undefined;
    }

    let disposed = false;
    const connection: HubConnection = new HubConnectionBuilder()
      .withUrl(apiUrl(hub), { accessTokenFactory: async () => sessionStore.accessToken() ?? ((await sessionStore.refresh()) ? sessionStore.accessToken() ?? "" : "") })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    connection.on(eventName, (message: T) => onMessage.current(message));
    connection.onreconnecting(() => setStatus("reconnecting"));
    connection.onreconnected(async () => {
      await connection.invoke("Subscribe", subscribeArg);
      setStatus("connected");
    });
    connection.onclose(() => !disposed && setStatus("disconnected"));

    void (async () => {
      try {
        await connection.start();
        await connection.invoke("Subscribe", subscribeArg);
        if (!disposed) setStatus("connected");
      } catch {
        if (!disposed) setStatus("disconnected");
      }
    })();

    return () => {
      disposed = true;
      void connection.stop();
    };
  }, [hub, eventName, subscribeArg]);

  return status;
}
