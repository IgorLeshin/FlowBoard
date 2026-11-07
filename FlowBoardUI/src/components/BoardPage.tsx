import { useEffect, useRef, useState } from "react";
import { DndContext, DragOverlay, PointerSensor, useSensor, useSensors } from "@dnd-kit/core";
import type { DragEndEvent, DragStartEvent } from "@dnd-kit/core";
import type { Board, Task } from "../types";
import { getBoard, moveTask, deleteTask } from "../api/client";
import { createBoardConnection } from "../api/signalr";
import { KanbanColumn } from "./KanbanColumn";
import { CreateTaskModal } from "./CreateTaskModal";
import { EditTaskModal } from "./EditTaskModal";
import { TaskDetailModal } from "./TaskDetailModal";
import { TaskCard } from "./TaskCard";
import { UndoToastStack } from "./UndoToastStack";
import { AIToolsPanel } from "./AIToolsPanel";
import type { PendingDeletion } from "./UndoToastStack";

const BOARD_ID = 1;
const UNDO_DURATION = 5000;

export function BoardPage() {
  const [board, setBoard] = useState<Board | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  const [createColumnId, setCreateColumnId] = useState<number | null>(null);
  const [editTask, setEditTask] = useState<Task | null>(null);
  const [detailTaskId, setDetailTaskId] = useState<number | null>(null);
  const [activeTask, setActiveTask] = useState<Task | null>(null);
  const [pendingDeletions, setPendingDeletions] = useState<Map<number, PendingDeletion>>(new Map());

  const isDraggingRef = useRef(false);
  // Suppresses the click that some browsers fire on the card right after a drag ends.
  const justDraggedRef = useRef(false);
  const pendingTimersRef = useRef<Map<number, ReturnType<typeof setTimeout>>>(new Map());
  const pendingIdsRef = useRef<Set<number>>(new Set());

  const sensors = useSensors(
    useSensor(PointerSensor, { activationConstraint: { distance: 5 } })
  );

  const loadBoard = async () => {
    try {
      const data = await getBoard(BOARD_ID);
      const pendingIds = pendingIdsRef.current;
      const filtered = pendingIds.size === 0 ? data : {
        ...data,
        columns: data.columns.map((col) => ({
          ...col,
          tasks: col.tasks.filter((t) => !pendingIds.has(t.id)),
        })),
      };
      setBoard(filtered);
    } catch {
      setError("Failed to load board.");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    loadBoard();

    const connection = createBoardConnection();

    connection.on("BoardUpdated", () => {
      if (!isDraggingRef.current) loadBoard();
    });

    const started = connection.start()
      .then(() => connection.invoke("JoinBoard", BOARD_ID))
      .catch(() => {});

    return () => {
      started.finally(() => connection.stop());
      pendingTimersRef.current.forEach(clearTimeout);
    };
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const handleDragStart = (event: DragStartEvent) => {
    isDraggingRef.current = true;
    const task = event.active.data.current?.task as Task;
    setActiveTask(task ?? null);
  };

  const handleDragEnd = async (event: DragEndEvent) => {
    isDraggingRef.current = false;
    justDraggedRef.current = true;
    setTimeout(() => { justDraggedRef.current = false; }, 0);
    setActiveTask(null);
    const { active, over } = event;
    if (!over || !board) return;

    const task = active.data.current?.task as Task;
    if (!task) return;

    const overId = over.id.toString();
    if (!overId.startsWith("column-")) return;

    const targetColumnId = parseInt(overId.replace("column-", ""), 10);
    if (task.columnId === targetColumnId) return;

    setBoard((prev) => {
      if (!prev) return prev;
      return {
        ...prev,
        columns: prev.columns.map((col) => ({
          ...col,
          tasks:
            col.id === task.columnId
              ? col.tasks.filter((t) => t.id !== task.id)
              : col.id === targetColumnId
              ? [...col.tasks, { ...task, columnId: targetColumnId }]
              : col.tasks,
        })),
      };
    });

    try {
      await moveTask(task.id, targetColumnId);
      const fresh = await getBoard(BOARD_ID);
      setBoard(fresh);
    } catch {
      await loadBoard();
    }
  };

  const handleTaskCreated = async () => {
    const fresh = await getBoard(BOARD_ID);
    setBoard(fresh);
  };

  const handleTaskUpdated = async () => {
    const fresh = await getBoard(BOARD_ID);
    setBoard(fresh);
  };

  const handleDeleteTask = (taskId: number) => {
    const task = board?.columns.flatMap((c) => c.tasks).find((t) => t.id === taskId);
    if (!task) return;

    // Clear the preview so that undoing the delete doesn't reopen it.
    setDetailTaskId((id) => (id === taskId ? null : id));

    setBoard((prev) => {
      if (!prev) return prev;
      return {
        ...prev,
        columns: prev.columns.map((col) => ({
          ...col,
          tasks: col.tasks.filter((t) => t.id !== taskId),
        })),
      };
    });

    pendingIdsRef.current.add(taskId);
    setPendingDeletions((prev) => new Map(prev).set(taskId, { task, startTime: Date.now() }));

    const timerId = setTimeout(async () => {
      pendingIdsRef.current.delete(taskId);
      setPendingDeletions((prev) => {
        const next = new Map(prev);
        next.delete(taskId);
        return next;
      });
      pendingTimersRef.current.delete(taskId);
      try {
        await deleteTask(taskId);
        const fresh = await getBoard(BOARD_ID);
        setBoard(fresh);
      } catch {
        await loadBoard();
      }
    }, UNDO_DURATION);

    pendingTimersRef.current.set(taskId, timerId);
  };

  const handleUndoDelete = async (taskId: number) => {
    const timerId = pendingTimersRef.current.get(taskId);
    if (timerId !== undefined) clearTimeout(timerId);
    pendingTimersRef.current.delete(taskId);
    pendingIdsRef.current.delete(taskId);
    setPendingDeletions((prev) => {
      const next = new Map(prev);
      next.delete(taskId);
      return next;
    });
    const fresh = await getBoard(BOARD_ID);
    setBoard(fresh);
  };

  const handleOpenTask = (task: Task) => {
    if (justDraggedRef.current) return;
    setDetailTaskId(task.id);
  };

  // Read the previewed task from live board state so edits, moves and SignalR updates show up immediately.
  const detailColumn = board?.columns.find((c) => c.tasks.some((t) => t.id === detailTaskId));
  // If the task disappears (deleted elsewhere / via AI chat), detailTask is undefined and the preview simply doesn't render.
  const detailTask = detailColumn?.tasks.find((t) => t.id === detailTaskId);

  if (loading) {
    return (
      <div className="flex items-center justify-center h-screen bg-gray-100">
        <p className="text-gray-500">Loading board…</p>
      </div>
    );
  }

  if (error || !board) {
    return (
      <div className="flex items-center justify-center h-screen bg-gray-100">
        <p className="text-red-500">{error || "Board not found."}</p>
      </div>
    );
  }

  return (
    <div className="h-screen bg-gray-100 flex flex-col">
      <header className="bg-white border-b border-gray-200 px-6 py-4 flex items-center gap-3">
        <div className="w-6 h-6 bg-blue-500 rounded flex items-center justify-center">
          <span className="text-white text-xs font-bold">F</span>
        </div>
        <h1 className="text-lg font-semibold text-gray-800">{board.name}</h1>
      </header>

      <div className="flex flex-1 overflow-hidden">
        <DndContext sensors={sensors} onDragStart={handleDragStart} onDragEnd={handleDragEnd}>
          <div className="flex gap-5 p-6 overflow-x-auto flex-1">
            {board.columns.map((column) => (
              <KanbanColumn
                key={column.id}
                column={column}
                onAddTask={(colId) => setCreateColumnId(colId)}
                onEditTask={(task) => setEditTask(task)}
                onDeleteTask={handleDeleteTask}
                onOpenTask={handleOpenTask}
              />
            ))}
          </div>

          <DragOverlay>
            {activeTask && (
              <div className="rotate-2 opacity-90">
                <TaskCard
                  task={activeTask}
                  onEdit={() => {}}
                  onDelete={() => {}}
                />
              </div>
            )}
          </DragOverlay>
        </DndContext>

      </div>

      {createColumnId !== null && (
        <CreateTaskModal
          columnId={createColumnId}
          onCreated={handleTaskCreated}
          onClose={() => setCreateColumnId(null)}
        />
      )}

      {detailTask && !editTask && (
        <TaskDetailModal
          task={detailTask}
          columnName={detailColumn?.name}
          onEdit={(task) => setEditTask(task)}
          onDelete={handleDeleteTask}
          onClose={() => setDetailTaskId(null)}
        />
      )}

      {editTask && (
        <EditTaskModal
          task={editTask}
          onUpdated={handleTaskUpdated}
          onClose={() => setEditTask(null)}
        />
      )}

      <AIToolsPanel boardId={BOARD_ID} onBoardChanged={loadBoard} />

      <UndoToastStack
        pendingDeletions={pendingDeletions}
        onUndo={handleUndoDelete}
        duration={UNDO_DURATION}
      />
    </div>
  );
}
