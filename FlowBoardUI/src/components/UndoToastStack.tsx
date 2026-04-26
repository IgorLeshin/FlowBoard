import type { Task } from "../types";

export interface PendingDeletion {
  task: Task;
  startTime: number;
}

interface Props {
  pendingDeletions: Map<number, PendingDeletion>;
  onUndo: (taskId: number) => void;
  duration: number;
}

export function UndoToastStack({ pendingDeletions, onUndo, duration }: Props) {
  if (pendingDeletions.size === 0) return null;

  return (
    <>
      <style>{`
        @keyframes undo-progress {
          from { width: 100%; }
          to   { width: 0%; }
        }
      `}</style>
      <div className="fixed bottom-6 left-1/2 -translate-x-1/2 flex flex-col gap-2 z-50 pointer-events-none">
        {Array.from(pendingDeletions.entries()).map(([taskId, { task, startTime }]) => {
          const elapsed = Date.now() - startTime;
          const title = task.title.length > 30 ? task.title.slice(0, 30) + "…" : task.title;
          return (
            <div
              key={taskId}
              className="bg-white rounded-lg shadow-lg border border-gray-200 px-4 py-3 min-w-64 pointer-events-auto overflow-hidden"
            >
              <div className="flex items-center justify-between gap-4">
                <span className="text-sm text-gray-700">
                  <span className="font-medium">"{title}"</span> deleted
                </span>
                <button
                  onClick={() => onUndo(taskId)}
                  className="text-blue-600 font-medium text-sm hover:text-blue-800 transition-colors shrink-0 cursor-pointer"
                >
                  Undo
                </button>
              </div>
              <div className="mt-2 h-0.5 bg-gray-100 rounded-full overflow-hidden">
                <div
                  className="h-full bg-blue-500 rounded-full"
                  style={{
                    animationName: "undo-progress",
                    animationDuration: `${duration}ms`,
                    animationTimingFunction: "linear",
                    animationFillMode: "forwards",
                    animationDelay: `-${elapsed}ms`,
                  }}
                />
              </div>
            </div>
          );
        })}
      </div>
    </>
  );
}
