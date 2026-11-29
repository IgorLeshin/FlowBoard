import { useEffect, useState } from "react";
import { isAxiosError } from "axios";
import { getBoardSummary, AI_RATE_LIMIT_MESSAGE } from "../api/client";

interface Props {
  boardId: number;
  onClose: () => void;
}

function renderLine(line: string, index: number) {
  const parts = line.split("**");
  if (parts.length === 1) {
    return <span key={index}>{line}</span>;
  }
  return (
    <span key={index}>
      {parts.map((part, i) =>
        i % 2 === 1 ? <strong key={i}>{part}</strong> : part
      )}
    </span>
  );
}

export function SummarizeBoardModal({ boardId, onClose }: Props) {
  const [summary, setSummary] = useState("");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => {
    // Cancel on unmount: StrictMode mounts twice in dev, and closing the modal
    // should stop a paid request whose result nobody will see.
    const controller = new AbortController();
    getBoardSummary(boardId, controller.signal)
      .then((data) => setSummary(data.summary))
      .catch((err) => {
        if (controller.signal.aborted) return;
        setError(
          isAxiosError(err) && err.response?.status === 429
            ? (typeof err.response.data?.message === "string" ? err.response.data.message : AI_RATE_LIMIT_MESSAGE)
            : "Failed to get summary. Check your API key and try again."
        );
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [boardId]);

  return (
    <div className="fixed inset-0 bg-black/40 flex items-center justify-center z-50">
      <div className="bg-white rounded-xl shadow-xl w-full max-w-lg mx-4">
        <div className="flex items-center justify-between px-5 py-4 border-b">
          <h3 className="font-semibold text-gray-800">Board Summary</h3>
          <button onClick={onClose} className="text-gray-400 hover:text-gray-600">✕</button>
        </div>

        <div className="p-5">
          {loading && (
            <p className="text-gray-500 text-sm text-center py-6">Analyzing board…</p>
          )}
          {error && (
            <p className="text-red-500 text-sm">{error}</p>
          )}
          {!loading && !error && (
            <div className="text-sm text-gray-700 leading-relaxed space-y-1">
              {summary.split("\n").map((line, i) => (
                <p key={i}>{renderLine(line, i)}</p>
              ))}
            </div>
          )}
        </div>

        <div className="flex justify-end px-5 py-4 border-t">
          <button
            onClick={onClose}
            className="px-4 py-2 text-sm bg-gray-100 text-gray-700 rounded-lg hover:bg-gray-200 transition-colors"
          >
            Close
          </button>
        </div>
      </div>
    </div>
  );
}
