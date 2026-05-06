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

export const getBoardSummary = (boardId: number): Promise<{ summary: string }> =>
  api.get<{ summary: string }>(`/api/boards/${boardId}/summary`).then((r) => r.data);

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

export interface ChatResponse {
  message: string;
  proposedTasks?: ProposedTask[];
  proposedDeletion?: ProposedDeletion;
}

export const sendChatMessage = (boardId: number, message: string): Promise<ChatResponse> =>
  api.post<ChatResponse>(`/api/boards/${boardId}/chat`, { message }).then((r) => r.data);
