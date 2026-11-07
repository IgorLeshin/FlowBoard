import { useEffect } from "react";
import type { Priority, Task } from "../types";

const priorityColors: Record<Priority, string> = {
  Critical: "bg-red-100 text-red-800 border border-red-300",
  High: "bg-orange-100 text-orange-800 border border-orange-300",
  Medium: "bg-yellow-100 text-yellow-800 border border-yellow-300",
  Low: "bg-green-100 text-green-800 border border-green-300",
};

const formatDate = (iso: string) => new Date(iso).toLocaleString();

interface Props {
  task: Task;
  columnName?: string;
  onEdit: (task: Task) => void;
  onDelete: (taskId: number) => void;
  onClose: () => void;
}

export function TaskDetailModal({ task, columnName, onEdit, onDelete, onClose }: Props) {
  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === "Escape") onClose();
    };
    window.addEventListener("keydown", onKeyDown);
    return () => window.removeEventListener("keydown", onKeyDown);
  }, [onClose]);

  return (
    <div
      className="fixed inset-0 bg-black/40 flex items-center justify-center z-50"
      onClick={onClose}
    >
      <div
        role="dialog"
        aria-modal="true"
        aria-labelledby="task-detail-title"
        className="bg-white rounded-xl shadow-xl w-full max-w-lg mx-4 max-h-[85vh] flex flex-col"
        onClick={(e) => e.stopPropagation()}
      >
        <div className="flex items-start justify-between gap-3 px-5 py-4 border-b">
          <h3
            id="task-detail-title"
            className="font-semibold text-gray-800 break-words min-w-0"
          >
            {task.title}
          </h3>
          <button
            onClick={onClose}
            className="text-gray-400 hover:text-gray-600 shrink-0"
            aria-label="Close"
          >
            ✕
          </button>
        </div>

        <div className="px-5 py-4 overflow-y-auto flex-1">
          <div className="flex flex-wrap items-center gap-2 mb-4 text-xs">
            <span
              className={`px-2 py-0.5 rounded-full font-medium ${priorityColors[task.priority]}`}
            >
              {task.priority}
            </span>
            {columnName && (
              <span className="px-2 py-0.5 rounded-full bg-gray-100 text-gray-600">
                {columnName}
              </span>
            )}
            <span className="text-gray-400 font-mono ml-auto">#{task.id}</span>
          </div>

          {task.description ? (
            <p className="text-sm text-gray-700 whitespace-pre-wrap break-words">
              {task.description}
            </p>
          ) : (
            <p className="text-sm text-gray-400 italic">No description.</p>
          )}

          <div className="mt-5 text-xs text-gray-400 flex flex-col gap-0.5">
            <span>Created: {formatDate(task.createdAt)}</span>
            <span>Updated: {formatDate(task.updatedAt)}</span>
          </div>
        </div>

        <div className="flex justify-between gap-2 px-5 py-3 border-t">
          <button
            onClick={() => onDelete(task.id)}
            className="px-4 py-2 text-sm text-red-600 hover:bg-red-50 rounded-lg transition-colors"
          >
            Delete
          </button>
          <div className="flex gap-2">
            <button
              onClick={onClose}
              className="px-4 py-2 text-sm text-gray-600 hover:text-gray-800 transition-colors"
            >
              Close
            </button>
            <button
              autoFocus
              onClick={() => onEdit(task)}
              className="px-4 py-2 text-sm bg-blue-500 text-white rounded-lg hover:bg-blue-600 transition-colors"
            >
              Edit
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}
