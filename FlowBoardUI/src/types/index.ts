export type Priority = "Low" | "Medium" | "High" | "Critical";

export interface Task {
  id: number;
  title: string;
  description?: string;
  priority: Priority;
  columnId: number;
  createdAt: string;
  updatedAt: string;
}

export interface Column {
  id: number;
  name: string;
  order: number;
  boardId: number;
  tasks: Task[];
}

export interface Board {
  id: number;
  name: string;
  columns: Column[];
}
