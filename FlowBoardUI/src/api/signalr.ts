import * as signalR from "@microsoft/signalr";

export function createBoardConnection() {
  return new signalR.HubConnectionBuilder()
    .withUrl(`${import.meta.env.VITE_API_URL ?? ""}/hubs/board`)
    .withAutomaticReconnect()
    .build();
}
