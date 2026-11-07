import { useDraggable } from "@dnd-kit/core";
import { CSS } from "@dnd-kit/utilities";
import type { Task, Priority } from "../types";

const priorityColors: Record<Priority, string> = {
  Critical: "bg-red-100 text-red-800 border border-red-300",
  High: "bg-orange-100 text-orange-800 border border-orange-300",
  Medium: "bg-yellow-100 text-yellow-800 border border-yellow-300",
  Low: "bg-green-100 text-green-800 border border-green-300",
};

interface Props {
  task: Task;
  onEdit: (task: Task) => void;
  onDelete: (taskId: number) => void;
  onOpen?: (task: Task) => void;
}

export function TaskCard({ task, onEdit, onDelete, onOpen }: Props) {
  const { attributes, listeners, setNodeRef, transform, isDragging } =
    useDraggable({
      id: `task-${task.id}`,
      data: { task },
    });

  const style = {
    transform: CSS.Translate.toString(transform),
    opacity: isDragging ? 0.4 : 1,
  };

  return (
    <div
      ref={setNodeRef}
      style={style}
      {...listeners}
      {...attributes}
      onClick={() => onOpen?.(task)}
      onKeyDown={(e) => {
        if (e.key === "Enter" && e.target === e.currentTarget) onOpen?.(task);
      }}
      title="Click to view details"
      className="bg-white rounded-lg border border-gray-200 p-3 shadow-sm cursor-grab active:cursor-grabbing select-none hover:border-blue-300 hover:shadow transition-[border-color,box-shadow]"
    >
      <div className="flex items-start justify-between gap-2">
        <span className="flex-1 min-w-0 font-medium text-gray-800 text-sm leading-snug line-clamp-3 break-words">
          {task.title}
        </span>
        <div className="flex gap-1 shrink-0">
          <button
            onClick={(e) => {
              e.stopPropagation();
              onEdit(task);
            }}
            onPointerDown={(e) => e.stopPropagation()}
            className="text-gray-400 hover:text-blue-500 text-xs px-1 transition-colors cursor-pointer"
            title="Edit"
          >
            ✎
          </button>
          <button
            onClick={(e) => {
              e.stopPropagation();
              onDelete(task.id);
            }}
            onPointerDown={(e) => e.stopPropagation()}
            className="text-gray-400 hover:text-red-500 text-xs px-1 transition-colors cursor-pointer"
            title="Delete"
          >
            ✕
          </button>
        </div>
      </div>
      {task.description && (
        <p className="text-gray-500 text-xs mt-1 line-clamp-2 break-words">
          {task.description}
        </p>
      )}
      <div className="mt-2 flex items-center justify-between">
        <span
          className={`text-xs px-2 py-0.5 rounded-full font-medium ${priorityColors[task.priority]}`}
        >
          {task.priority}
        </span>
        <span className="text-xs text-gray-400 font-mono">#{task.id}</span>
      </div>
    </div>
  );
}
