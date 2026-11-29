import axios, { type AxiosInstance } from "axios";

export interface TaskDto {
  id: number;
  title: string;
  description?: string | null;
  priority: string;
  columnId: number;
  createdAt: string;
  updatedAt: string;
}

export interface ColumnDto {
  id: number;
  name: string;
  order: number;
  boardId: number;
  tasks: TaskDto[];
}

export interface BoardDto {
  id: number;
  name: string;
  columns: ColumnDto[];
}

export interface ApiClient {
  getBoard(): Promise<BoardDto>;
  getBoardSummary(): Promise<{ summary: string }>;
  createTask(data: { title: string; description?: string; priority: string; columnId: number }): Promise<TaskDto>;
  /** Partial update — undefined fields are omitted from the JSON body, so the server keeps their current values. */
  patchTask(id: number, data: { title?: string; description?: string; priority?: string }): Promise<TaskDto>;
  moveTask(id: number, columnId: number): Promise<TaskDto>;
  deleteTask(id: number): Promise<void>;
}

export function createApiClient(baseURL: string): ApiClient {
  const http: AxiosInstance = axios.create({ baseURL });

  return {
    getBoard: () =>
      http.get<BoardDto>("/api/boards/1").then((r) => r.data),

    getBoardSummary: () =>
      http.get<{ summary: string }>("/api/boards/1/summary").then((r) => r.data),

    createTask: (data) =>
      http.post<TaskDto>("/api/tasks", data).then((r) => r.data),

    patchTask: (id, data) =>
      http.patch<TaskDto>(`/api/tasks/${id}`, data).then((r) => r.data),

    // MoveTaskCommand has property ColumnId — body must be { columnId }
    moveTask: (id, columnId) =>
      http.put<TaskDto>(`/api/tasks/${id}/move`, { columnId }).then((r) => r.data),

    deleteTask: (id) =>
      http.delete(`/api/tasks/${id}`).then(() => undefined),
  };
}
