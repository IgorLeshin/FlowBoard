import { useEffect, useRef, useState } from "react";
import { DndContext, DragOverlay, PointerSensor, useSensor, useSensors } from "@dnd-kit/core";
import type { DragEndEvent, DragStartEvent } from "@dnd-kit/core";
import type { Board, Task } from "../types";
import { getBoard, moveTask, deleteTask } from "../api/client";
import { createBoardConnection } from "../api/signalr";
import { KanbanColumn } from "./KanbanColumn";
import { CreateTaskModal } from "./CreateTaskModal";
import { EditTaskModal } from "./EditTaskModal";
import { TaskCard } from "./TaskCard";

const BOARD_ID = 1;

export function BoardPage() {
  const [board, setBoard] = useState<Board | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  const [createColumnId, setCreateColumnId] = useState<number | null>(null);
  const [editTask, setEditTask] = useState<Task | null>(null);
  const [activeTask, setActiveTask] = useState<Task | null>(null);

  const isDraggingRef = useRef(false);

  const sensors = useSensors(
    useSensor(PointerSensor, { activationConstraint: { distance: 5 } })
  );

  const loadBoard = async () => {
    try {
      const data = await getBoard(BOARD_ID);
      setBoard(data);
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

  const handleDeleteTask = async (taskId: number) => {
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
    try {
      await deleteTask(taskId);
      const fresh = await getBoard(BOARD_ID);
      setBoard(fresh);
    } catch {
      await loadBoard();
    }
  };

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
    <div className="min-h-screen bg-gray-100">
      <header className="bg-white border-b border-gray-200 px-6 py-4 flex items-center gap-3">
        <div className="w-6 h-6 bg-blue-500 rounded flex items-center justify-center">
          <span className="text-white text-xs font-bold">F</span>
        </div>
        <h1 className="text-lg font-semibold text-gray-800">{board.name}</h1>
      </header>

      <DndContext sensors={sensors} onDragStart={handleDragStart} onDragEnd={handleDragEnd}>
        <div className="flex gap-5 p-6 overflow-x-auto">
          {board.columns.map((column) => (
            <KanbanColumn
              key={column.id}
              column={column}
              onAddTask={(colId) => setCreateColumnId(colId)}
              onEditTask={(task) => setEditTask(task)}
              onDeleteTask={handleDeleteTask}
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

      {createColumnId !== null && (
        <CreateTaskModal
          columnId={createColumnId}
          onCreated={handleTaskCreated}
          onClose={() => setCreateColumnId(null)}
        />
      )}

      {editTask && (
        <EditTaskModal
          task={editTask}
          onUpdated={handleTaskUpdated}
          onClose={() => setEditTask(null)}
        />
      )}
    </div>
  );
}
