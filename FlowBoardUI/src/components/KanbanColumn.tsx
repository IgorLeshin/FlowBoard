import { useDroppable } from "@dnd-kit/core";
import type { Column, Task } from "../types";
import { TaskCard } from "./TaskCard";

interface Props {
  column: Column;
  onAddTask: (columnId: number) => void;
  onEditTask: (task: Task) => void;
  onDeleteTask: (taskId: number) => void;
  onOpenTask: (task: Task) => void;
}

export function KanbanColumn({ column, onAddTask, onEditTask, onDeleteTask, onOpenTask }: Props) {
  const { setNodeRef, isOver } = useDroppable({ id: `column-${column.id}` });

  return (
    <div className="flex flex-col w-72 shrink-0">
      <div className="flex items-center justify-between mb-3">
        <h2 className="font-semibold text-gray-700 text-sm uppercase tracking-wide">
          {column.name}
        </h2>
        <span className="text-xs text-gray-400 bg-gray-100 rounded-full px-2 py-0.5">
          {column.tasks.length}
        </span>
      </div>

      <div
        ref={setNodeRef}
        className={`kanban-scroll flex-1 flex flex-col gap-2 min-h-[120px] overflow-y-auto rounded-lg p-2 transition-colors ${
          isOver ? "bg-blue-50 border-2 border-blue-200 border-dashed" : "bg-gray-50"
        }`}
      >
        {column.tasks.map((task) => (
          <TaskCard
            key={task.id}
            task={task}
            onEdit={onEditTask}
            onDelete={onDeleteTask}
            onOpen={onOpenTask}
          />
        ))}
      </div>

      <button
        onClick={() => onAddTask(column.id)}
        className="mt-2 w-full text-sm text-gray-500 hover:text-gray-700 hover:bg-gray-100 rounded-lg py-2 transition-colors text-left px-3"
      >
        + Add task
      </button>
    </div>
  );
}
