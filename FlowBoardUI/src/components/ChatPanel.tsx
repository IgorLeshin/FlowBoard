import { useRef, useState } from "react";
import { streamChatMessage, createTask, deleteTask, RateLimitError, CHAT_MAX_MESSAGE_LENGTH } from "../api/client";
import type { ProposedTask, ProposedDeletion } from "../api/client";

type SpeechRecognitionInstance = {
  lang: string;
  interimResults: boolean;
  continuous: boolean;
  onresult: ((e: SpeechRecognitionEvent) => void) | null;
  onend: (() => void) | null;
  onerror: (() => void) | null;
  start: () => void;
  stop: () => void;
};

type SpeechRecognitionEvent = {
  resultIndex: number;
  results: { [i: number]: { isFinal: boolean; [j: number]: { transcript: string } } };
};

const getSpeechRecognition = (): (new () => SpeechRecognitionInstance) | null =>
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  (window as any).SpeechRecognition ?? (window as any).webkitSpeechRecognition ?? null;

interface ChatMessage {
  role: "user" | "assistant";
  text: string;
  proposedTasks?: ProposedTask[];
  proposedDeletion?: ProposedDeletion;
  streaming?: boolean;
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
  const [deletingFor, setDeletingFor] = useState<number | null>(null);
  const [isRecording, setIsRecording] = useState(false);
  const bottomRef = useRef<HTMLDivElement>(null);
  const recognitionRef = useRef<SpeechRecognitionInstance | null>(null);
  const shouldRecordRef = useRef(false);
  const abortRef = useRef<AbortController | null>(null);

  const toggleMic = () => {
    if (isRecording) {
      shouldRecordRef.current = false;
      recognitionRef.current?.stop();
      setIsRecording(false);
      return;
    }

    const SR = getSpeechRecognition();
    if (!SR) return;

    const recognition = new SR();
    recognition.lang = "en-US";
    recognition.interimResults = false;
    recognition.continuous = true;

    recognition.onresult = (e) => {
      for (let i = e.resultIndex; i < Object.keys(e.results).length; i++) {
        if (e.results[i].isFinal) {
          const transcript = e.results[i][0].transcript;
          setInput((prev) => (prev ? prev + " " + transcript : transcript));
        }
      }
    };
    recognition.onend = () => {
      if (shouldRecordRef.current) {
        try { recognition.start(); } catch { /* already started */ }
      } else {
        setIsRecording(false);
      }
    };
    recognition.onerror = () => {
      shouldRecordRef.current = false;
      setIsRecording(false);
    };

    recognitionRef.current = recognition;
    shouldRecordRef.current = true;
    recognition.start();
    setIsRecording(true);
  };

  const micSupported = getSpeechRecognition() !== null;

  const scrollToBottom = () => {
    setTimeout(() => bottomRef.current?.scrollIntoView({ behavior: "smooth" }), 50);
  };

  const handleSend = async () => {
    const text = input.trim();
    if (!text || loading) return;

    setInput("");
    setLoading(true);
    setMessages((prev) => [
      ...prev,
      { role: "user", text },
      { role: "assistant", text: "", streaming: true },
    ]);
    scrollToBottom();

    const controller = new AbortController();
    abortRef.current = controller;

    try {
      for await (const event of streamChatMessage(boardId, text, controller.signal)) {
        if (event.event === "token") {
          setMessages((prev) => {
            const updated = [...prev];
            const last = updated[updated.length - 1];
            if (last?.role === "assistant")
              updated[updated.length - 1] = { ...last, text: last.text + event.data.text };
            return updated;
          });
          scrollToBottom();
        } else if (event.event === "done") {
          setMessages((prev) => {
            const updated = [...prev];
            const last = updated[updated.length - 1];
            if (last?.role === "assistant")
              updated[updated.length - 1] = {
                ...last,
                text: last.text || event.data.message,
                proposedTasks: event.data.proposedTasks,
                proposedDeletion: event.data.proposedDeletion,
                streaming: false,
              };
            return updated;
          });
          if (!event.data.proposedTasks?.length && !event.data.proposedDeletion) {
            onBoardChanged();
          }
        } else if (event.event === "error") {
          throw new Error(event.data.message);
        }
      }
    } catch (err) {
      if ((err as Error).name !== "AbortError") {
        setMessages((prev) => {
          const updated = [...prev];
          const last = updated[updated.length - 1];
          if (last?.role === "assistant")
            updated[updated.length - 1] = {
              ...last,
              text: err instanceof RateLimitError ? err.message : "AI connection error. Please try again.",
              streaming: false,
            };
          return updated;
        });
      }
    } finally {
      setLoading(false);
      setMessages((prev) => {
        const updated = [...prev];
        const last = updated[updated.length - 1];
        if (last?.role === "assistant" && last.streaming)
          updated[updated.length - 1] = { ...last, streaming: false };
        return updated;
      });
      abortRef.current = null;
      scrollToBottom();
    }
  };

  const handleCreateProposed = async (msgIndex: number, tasks: ProposedTask[]) => {
    setCreatingFor(msgIndex);
    try {
      await Promise.all(tasks.map((t) => createTask(t)));
      setMessages((prev) =>
        prev.map((m, i) =>
          i === msgIndex ? { ...m, proposedTasks: undefined, text: m.text + "\n\n✓ Tasks created." } : m
        )
      );
      onBoardChanged();
    } catch {
      setMessages((prev) =>
        prev.map((m, i) =>
          i === msgIndex ? { ...m, text: m.text + "\n\nError creating tasks." } : m
        )
      );
    } finally {
      setCreatingFor(null);
    }
  };

  const handleConfirmDeletion = async (msgIndex: number, deletion: ProposedDeletion) => {
    setDeletingFor(msgIndex);
    try {
      await deleteTask(deletion.taskId);
      setMessages((prev) =>
        prev.map((m, i) =>
          i === msgIndex
            ? { ...m, proposedDeletion: undefined, text: m.text + `\n\n✓ Task "${deletion.taskTitle}" deleted.` }
            : m
        )
      );
      onBoardChanged();
    } catch {
      setMessages((prev) =>
        prev.map((m, i) =>
          i === msgIndex ? { ...m, text: m.text + "\n\nError deleting task." } : m
        )
      );
    } finally {
      setDeletingFor(null);
    }
  };

  const priorityLabel: Record<string, string> = {
    Low: "Low",
    Medium: "Medium",
    High: "High",
    Critical: "Critical",
  };

  const priorityColor: Record<string, string> = {
    Low: "bg-gray-100 text-gray-600",
    Medium: "bg-blue-100 text-blue-700",
    High: "bg-orange-100 text-orange-700",
    Critical: "bg-red-100 text-red-700",
  };

  return (
    <div className="flex flex-col bg-white h-full">
      <div className="flex items-center justify-between px-4 py-3 border-b border-gray-200">
        <h2 className="font-semibold text-gray-800 text-sm">AI Chat</h2>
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
            Type a command, for example:<br />
            "Create a task: update dependencies"<br />
            "Break task X into subtasks"<br />
            "Show board summary"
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
              {msg.streaming && !msg.text
                ? <span className="text-gray-400 italic">Thinking…</span>
                : msg.text.split("\n").map((line, j) => (
                    <p key={j} className={j > 0 ? "mt-1" : ""}>
                      {renderText(line)}
                    </p>
                  ))
              }

              {msg.proposedTasks && msg.proposedTasks.length > 0 && (
                <div className="mt-3 border-t border-gray-200 pt-3">
                  <p className="text-xs text-gray-500 mb-2 font-medium">Proposed tasks:</p>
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
                    {creatingFor === i ? "Creating…" : `Create tasks (${msg.proposedTasks.length})`}
                  </button>
                </div>
              )}

              {msg.proposedDeletion && (
                <div className="mt-3 border-t border-gray-200 pt-3">
                  <p className="text-xs text-gray-500 mb-2 font-medium">Proposed action:</p>
                  <p className="text-sm text-gray-800 mb-3">
                    Delete task: <strong>{msg.proposedDeletion.taskTitle}</strong>
                  </p>
                  <button
                    onClick={() => handleConfirmDeletion(i, msg.proposedDeletion!)}
                    disabled={deletingFor === i}
                    className="w-full px-3 py-1.5 text-xs bg-red-500 text-white rounded-lg hover:bg-red-600 disabled:opacity-50 transition-colors"
                  >
                    {deletingFor === i ? "Deleting…" : "Delete task"}
                  </button>
                </div>
              )}
            </div>
          </div>
        ))}
        <div ref={bottomRef} />
      </div>

      <div className="border-t border-gray-200 p-3 flex gap-2">
        <textarea
          value={input}
          onChange={(e) => setInput(e.target.value)}
          maxLength={CHAT_MAX_MESSAGE_LENGTH}
          onKeyDown={(e) => {
            if (e.key === "Enter" && e.shiftKey) {
              e.preventDefault();
              handleSend();
            }
          }}
          placeholder={isRecording ? "Listening…" : "Type a command… (Shift+Enter to send)"}
          disabled={loading}
          rows={2}
          className="flex-1 px-3 py-2 text-sm border border-gray-200 rounded-lg focus:outline-none focus:ring-2 focus:ring-blue-300 disabled:opacity-50 resize-none"
        />
        {micSupported && (
          <button
            onClick={toggleMic}
            disabled={loading}
            title={isRecording ? "Stop recording" : "Speak"}
            className={`px-3 py-2 rounded-lg transition-colors disabled:opacity-50 ${
              isRecording
                ? "bg-red-500 text-white animate-pulse hover:bg-red-600"
                : "bg-gray-100 text-gray-500 hover:bg-gray-200"
            }`}
          >
            <svg xmlns="http://www.w3.org/2000/svg" className="w-4 h-4" viewBox="0 0 24 24" fill="currentColor">
              <path d="M12 15a3 3 0 0 0 3-3V6a3 3 0 0 0-6 0v6a3 3 0 0 0 3 3zm5-3a5 5 0 0 1-10 0H5a7 7 0 0 0 6 6.93V21h2v-2.07A7 7 0 0 0 19 12h-2z"/>
            </svg>
          </button>
        )}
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
