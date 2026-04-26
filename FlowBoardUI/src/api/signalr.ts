import * as signalR from "@microsoft/signalr";

export function createBoardConnection() {
  return new signalR.HubConnectionBuilder()
    .withUrl("http://localhost:5284/hubs/board")
    .withAutomaticReconnect()
    .build();
}
