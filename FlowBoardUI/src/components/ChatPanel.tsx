import { useRef, useState } from "react";
import { sendChatMessage, createTask } from "../api/client";
import type { ProposedTask } from "../api/client";

interface ChatMessage {
  role: "user" | "assistant";
  text: string;
  proposedTasks?: ProposedTask[];
}

interface Props {
  boardId: number;
  onClose: () => void;
  onBoardChanged: () => void;
}

function renderText(text: string) {
  const parts = text.split("**");
  if (parts.length === 1) return <>{text}</>;
  return (
    <>
      {parts.map((part, i) =>
        i % 2 === 1 ? <strong key={i}>{part}</strong> : part
      )}
    </>
  );
}

export function ChatPanel({ boardId, onClose, onBoardChanged }: Props) {
  const [messages, setMessages] = useState<ChatMessage[]>([]);
  const [input, setInput] = useState("");
  const [loading, setLoading] = useState(false);
  const [creatingFor, setCreatingFor] = useState<number | null>(null);
  const bottomRef = useRef<HTMLDivElement>(null);

  const scrollToBottom = () => {
    setTimeout(() => bottomRef.current?.scrollIntoView({ behavior: "smooth" }), 50);
  };

  const handleSend = async () => {
    const text = input.trim();
    if (!text || loading) return;

    setInput("");
    setMessages((prev) => [...prev, { role: "user", text }]);
    setLoading(true);
    scrollToBottom();

    try {
      const response = await sendChatMessage(boardId, text);
      setMessages((prev) => [
        ...prev,
        { role: "assistant", text: response.message, proposedTasks: response.proposedTasks },
      ]);
      if (!response.proposedTasks?.length) {
        onBoardChanged();
      }
    } catch {
      setMessages((prev) => [
        ...prev,
        { role: "assistant", text: "Ошибка связи с AI. Попробуйте снова." },
      ]);
    } finally {
      setLoading(false);
      scrollToBottom();
    }
  };

  const handleCreateProposed = async (msgIndex: number, tasks: ProposedTask[]) => {
    setCreatingFor(msgIndex);
    try {
      await Promise.all(tasks.map((t) => createTask(t)));
      setMessages((prev) =>
        prev.map((m, i) =>
          i === msgIndex ? { ...m, proposedTasks: undefined, text: m.text + "\n\n✓ Задачи созданы." } : m
        )
      );
      onBoardChanged();
    } catch {
      setMessages((prev) =>
        prev.map((m, i) =>
          i === msgIndex ? { ...m, text: m.text + "\n\nОшибка при создании задач." } : m
        )
      );
    } finally {
      setCreatingFor(null);
    }
  };

  const priorityLabel: Record<string, string> = {
    Low: "Низкий",
    Medium: "Средний",
    High: "Высокий",
    Critical: "Критический",
  };

  const priorityColor: Record<string, string> = {
    Low: "bg-gray-100 text-gray-600",
    Medium: "bg-blue-100 text-blue-700",
    High: "bg-orange-100 text-orange-700",
    Critical: "bg-red-100 text-red-700",
  };

  return (
    <div className="flex flex-col w-96 border-l border-gray-200 bg-white h-full">
      <div className="flex items-center justify-between px-4 py-3 border-b border-gray-200">
        <h2 className="font-semibold text-gray-800 text-sm">AI Чат</h2>
        <button
          onClick={onClose}
          className="text-gray-400 hover:text-gray-600 text-lg leading-none"
        >
          ✕
        </button>
      </div>

      <div className="flex-1 overflow-y-auto p-4 space-y-3 min-h-0">
        {messages.length === 0 && (
          <p className="text-gray-400 text-sm text-center mt-8">
            Напишите команду, например:<br />
            «Создай задачу обновить зависимости»<br />
            «Разбей задачу X на подзадачи»<br />
            «Покажи сводку доски»
          </p>
        )}
        {messages.map((msg, i) => (
          <div key={i} className={`flex ${msg.role === "user" ? "justify-end" : "justify-start"}`}>
            <div
              className={`max-w-[85%] rounded-xl px-3 py-2 text-sm leading-relaxed ${
                msg.role === "user"
                  ? "bg-blue-500 text-white"
                  : "bg-gray-100 text-gray-800"
              }`}
            >
              {msg.text.split("\n").map((line, j) => (
                <p key={j} className={j > 0 ? "mt-1" : ""}>
                  {renderText(line)}
                </p>
              ))}

              {msg.proposedTasks && msg.proposedTasks.length > 0 && (
                <div className="mt-3 border-t border-gray-200 pt-3">
                  <p className="text-xs text-gray-500 mb-2 font-medium">Предлагаемые задачи:</p>
                  <ul className="space-y-1.5 mb-3">
                    {msg.proposedTasks.map((t, j) => (
                      <li key={j} className="flex items-start gap-2">
                        <span
                          className={`text-xs px-1.5 py-0.5 rounded font-medium shrink-0 mt-0.5 ${
                            priorityColor[t.priority] ?? "bg-gray-100 text-gray-600"
                          }`}
                        >
                          {priorityLabel[t.priority] ?? t.priority}
                        </span>
                        <span className="text-sm text-gray-800">{t.title}</span>
                      </li>
                    ))}
                  </ul>
                  <button
                    onClick={() => handleCreateProposed(i, msg.proposedTasks!)}
                    disabled={creatingFor === i}
                    className="w-full px-3 py-1.5 text-xs bg-blue-500 text-white rounded-lg hover:bg-blue-600 disabled:opacity-50 transition-colors"
                  >
                    {creatingFor === i ? "Создание…" : `Создать задачи (${msg.proposedTasks.length})`}
                  </button>
                </div>
              )}
            </div>
          </div>
        ))}
        {loading && (
          <div className="flex justify-start">
            <div className="bg-gray-100 rounded-xl px-3 py-2 text-sm text-gray-400">
              Думаю…
            </div>
          </div>
        )}
        <div ref={bottomRef} />
      </div>

      <div className="border-t border-gray-200 p-3 flex gap-2">
        <input
          type="text"
          value={input}
          onChange={(e) => setInput(e.target.value)}
          onKeyDown={(e) => e.key === "Enter" && !e.shiftKey && handleSend()}
          placeholder="Напишите команду…"
          disabled={loading}
          className="flex-1 px-3 py-2 text-sm border border-gray-200 rounded-lg focus:outline-none focus:ring-2 focus:ring-blue-300 disabled:opacity-50"
        />
        <button
          onClick={handleSend}
          disabled={loading || !input.trim()}
          className="px-3 py-2 bg-blue-500 text-white text-sm rounded-lg hover:bg-blue-600 disabled:opacity-50 transition-colors"
        >
          →
        </button>
      </div>
    </div>
  );
}
