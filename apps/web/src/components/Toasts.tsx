import { useEffect } from 'react';
import { useGame, type Toast } from '../store/gameStore';

const ICON: Record<Toast['kind'], string> = { xp: '✨', levelup: '⬆️', achievement: '', unlock: '🔓', info: 'ℹ️' };

export function Toasts() {
  const toasts = useGame(s => s.toasts);
  return (
    <div className="toasts" aria-live="polite" data-testid="toasts">
      {toasts.map(t => <ToastItem key={t.id} toast={t} />)}
    </div>
  );
}

function ToastItem({ toast }: { toast: Toast }) {
  const dismiss = useGame(s => s.dismissToast);
  useEffect(() => {
    const timer = setTimeout(() => dismiss(toast.id), 5000);
    return () => clearTimeout(timer);
  }, [toast.id, dismiss]);

  return (
    <div className={`toast toast-${toast.kind}`} onClick={() => dismiss(toast.id)} role="status">
      {ICON[toast.kind]} {toast.text}
    </div>
  );
}
