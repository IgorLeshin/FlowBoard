import axios from "axios";
import type { Board, Task, Priority } from "../types";

const api = axios.create({ baseURL: import.meta.env.VITE_API_URL ?? "" });

export const getBoard = (id: number): Promise<Board> =>
  api.get<Board>(`/api/boards/${id}`).then((r) => r.data);

export const createTask = (data: {
  title: string;
  description?: string;
  priority: Priority;
  columnId: number;
}): Promise<Task> => api.post<Task>("/api/tasks", data).then((r) => r.data);

export const updateTask = (
  id: number,
  data: { title: string; description?: string; priority: Priority }
): Promise<Task> =>
  api.put<Task>(`/api/tasks/${id}`, data).then((r) => r.data);

export const moveTask = (id: number, columnId: number): Promise<Task> =>
  api.put<Task>(`/api/tasks/${id}/move`, { columnId }).then((r) => r.data);

export const deleteTask = (id: number): Promise<void> =>
  api.delete(`/api/tasks/${id}`).then(() => undefined);

export const createColumn = (data: {
  name: string;
  boardId: number;
  position?: number;
}) => api.post("/api/columns", data).then((r) => r.data);

export const updateColumn = (id: number, name: string) =>
  api.put(`/api/columns/${id}`, { name }).then((r) => r.data);

export const deleteColumn = (id: number): Promise<void> =>
  api.delete(`/api/columns/${id}`).then(() => undefined);

export const reorderColumns = (
  boardId: number,
  orderedColumnIds: number[]
): Promise<void> =>
  api
    .put(`/api/boards/${boardId}/columns/reorder`, { orderedColumnIds })
    .then(() => undefined);

export const getBoardSummary = (boardId: number, signal?: AbortSignal): Promise<{ summary: string }> =>
  api.get<{ summary: string }>(`/api/boards/${boardId}/summary`, { signal }).then((r) => r.data);

export interface ProposedTask {
  title: string;
  description?: string;
  priority: Priority;
  columnId: number;
}

export interface ProposedDeletion {
  taskId: number;
  taskTitle: string;
}

/** One tool call the server ran (or skipped) — rendered as a checklist under the assistant reply. */
export interface ChatAction {
  tool: string;
  taskId?: number | null;
  ok: boolean;
  summary: string;
}

/** Payload of the SSE "done" event (ChatDoneDto on the API). */
export interface ChatDone {
  message: string;
  proposedTasks?: ProposedTask[] | null;
  proposedDeletions?: ProposedDeletion[] | null;
  actions: ChatAction[];
  /** Server-side notice the user must see (action limit, budget exhausted, reply cut off). */
  notice?: string | null;
}

/** One earlier message replayed to the model so follow-ups ("move it to Done") have context. */
export interface ChatHistoryMessage {
  role: "user" | "assistant";
  text: string;
}

export type ChatStreamEvent =
  | { event: "token";     data: { text: string } }
  | { event: "tool_call"; data: { name: string } }
  | { event: "done";      data: ChatDone }
  | { event: "error";     data: { message: string } };

/** Must match ChatRequest.MaxMessageLength on the API. */
export const CHAT_MAX_MESSAGE_LENGTH = 2000;

/** Must match the history limits in AiLimits on the API (MaxHistoryMessages / MaxHistoryAssistantChars / MaxHistoryTotalChars). */
export const CHAT_HISTORY_MAX_MESSAGES = 6;
export const CHAT_HISTORY_ASSISTANT_MAX_LENGTH = 1500;
export const CHAT_HISTORY_MAX_TOTAL_LENGTH = 8000;

/** Must match BoardTextLimits on the API (FlowBoardAPI/Features/BoardTextLimits.cs). */
export const TASK_TITLE_MAX_LENGTH = 200;
export const TASK_DESCRIPTION_MAX_LENGTH = 2000;

export const AI_RATE_LIMIT_MESSAGE = "AI request limit reached. Please try again later.";

/** Thrown when the API refuses an AI request with HTTP 429 (rate limit or daily AI budget). */
export class RateLimitError extends Error {
  constructor(message?: string) {
    super(message || AI_RATE_LIMIT_MESSAGE);
    this.name = "RateLimitError";
  }
}

/** Reads the `message` field of a JSON error body, if there is one. */
async function readErrorMessage(response: Response): Promise<string | undefined> {
  try {
    const body = await response.json();
    return typeof body?.message === "string" ? body.message : undefined;
  } catch {
    return undefined;
  }
}

export async function* streamChatMessage(
  boardId: number,
  message: string,
  history: ChatHistoryMessage[],
  signal?: AbortSignal
): AsyncGenerator<ChatStreamEvent> {
  const baseUrl = (import.meta.env.VITE_API_URL as string) ?? "";
  const response = await fetch(`${baseUrl}/api/boards/${boardId}/chat/stream`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ message, history }),
    signal,
  });

  if (response.status === 429) throw new RateLimitError(await readErrorMessage(response));
  if (!response.ok || !response.body) throw new Error(`HTTP ${response.status}`);

  const reader = response.body.getReader();
  const decoder = new TextDecoder();
  let buffer = "";

  while (true) {
    const { done, value } = await reader.read();
    if (done) break;
    buffer += decoder.decode(value, { stream: true });

    const parts = buffer.split("\n\n");
    buffer = parts.pop() ?? "";

    for (const part of parts) {
      if (!part.trim()) continue;
      let eventName = "";
      let dataLine = "";
      for (const line of part.split("\n")) {
        if (line.startsWith("event: ")) eventName = line.slice(7).trim();
        else if (line.startsWith("data: ")) dataLine = line.slice(6).trim();
      }
      if (eventName && dataLine)
        yield { event: eventName, data: JSON.parse(dataLine) } as ChatStreamEvent;
    }
  }
}
