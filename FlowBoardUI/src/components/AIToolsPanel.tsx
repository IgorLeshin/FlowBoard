import { useRef, useState } from "react";
import { ChatPanel } from "./ChatPanel";
import { SummarizeBoardModal } from "./SummarizeBoardModal";

interface Props {
  boardId: number;
  onBoardChanged: () => void;
}

const DEFAULT_HEIGHT = 740;
const MIN_HEIGHT = 240;

export function AIToolsPanel({ boardId, onBoardChanged }: Props) {
  const [chatOpen, setChatOpen] = useState(false);
  const [summaryOpen, setSummaryOpen] = useState(false);
  const [chatHeight, setChatHeight] = useState(DEFAULT_HEIGHT);
  const [isResizing, setIsResizing] = useState(false);
  const resizeStartRef = useRef<{ y: number; height: number } | null>(null);

  const handleResizeStart = (e: React.MouseEvent) => {
    e.preventDefault();
    e.stopPropagation();
    resizeStartRef.current = { y: e.clientY, height: chatHeight };
    setIsResizing(true);

    const onMouseMove = (ev: MouseEvent) => {
      if (!resizeStartRef.current) return;
      const delta = resizeStartRef.current.y - ev.clientY;
      const maxHeight = window.innerHeight - 100;
      const next = Math.max(MIN_HEIGHT, Math.min(maxHeight, resizeStartRef.current.height + delta));
      setChatHeight(next);
    };

    const onMouseUp = () => {
      resizeStartRef.current = null;
      setIsResizing(false);
      document.removeEventListener("mousemove", onMouseMove);
      document.removeEventListener("mouseup", onMouseUp);
    };

    document.addEventListener("mousemove", onMouseMove);
    document.addEventListener("mouseup", onMouseUp);
  };

  return (
    <>
      <div className="fixed bottom-0 right-4 z-40 w-96">
        <div
          className={`overflow-hidden ${isResizing ? "" : "transition-all duration-300 ease-in-out"}`}
          style={{ maxHeight: chatOpen ? `${chatHeight}px` : "0px" }}
        >
          <div
            style={{ height: `${chatHeight}px` }}
            className="border border-b-0 border-gray-200 rounded-t-lg bg-white shadow-xl flex flex-col"
          >
            {/* Resize handle */}
            <div
              onMouseDown={handleResizeStart}
              className="h-3 shrink-0 flex items-center justify-center cursor-ns-resize group rounded-t-lg hover:bg-gray-50"
            >
              <div className="w-8 h-1 rounded-full bg-gray-300 group-hover:bg-gray-400 transition-colors" />
            </div>

            <ChatPanel
              boardId={boardId}
              onClose={() => setChatOpen(false)}
              onBoardChanged={onBoardChanged}
            />
          </div>
        </div>

        <div
          onClick={() => setChatOpen((v) => !v)}
          className={`h-11 bg-white border border-gray-200 shadow-lg px-3 flex items-center gap-2 cursor-pointer select-none transition-colors hover:bg-gray-50 ${
            chatOpen ? "rounded-b-lg" : "rounded-lg"
          }`}
        >
          <svg
            xmlns="http://www.w3.org/2000/svg"
            className="w-4 h-4 text-blue-500 shrink-0"
            viewBox="0 0 24 24"
            fill="currentColor"
          >
            <path d="M12 2C6.48 2 2 6.03 2 11c0 2.69 1.27 5.1 3.28 6.76L4 22l4.44-1.48A10.16 10.16 0 0 0 12 21c5.52 0 10-4.03 10-9S17.52 2 12 2z" />
          </svg>
          <span className="text-sm font-semibold text-gray-700 flex-1">AI Tools</span>
          <button
            onClick={(e) => {
              e.stopPropagation();
              setSummaryOpen(true);
            }}
            className="px-2 py-1 text-xs bg-purple-500 text-white rounded hover:bg-purple-600 transition-colors"
          >
            Summary
          </button>
          <span className="text-gray-400 text-xs ml-1">{chatOpen ? "▼" : "▲"}</span>
        </div>
      </div>

      {summaryOpen && (
        <SummarizeBoardModal
          boardId={boardId}
          onClose={() => setSummaryOpen(false)}
        />
      )}
    </>
  );
}
