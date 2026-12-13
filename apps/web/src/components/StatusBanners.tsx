import { useGame } from '../store/gameStore';

/** Баннеры состояния приложения: нет сети, доступно обновление. Всегда в DOM (пустой — высота 0). */
export function StatusBanners() {
  const online = useGame(s => s.online);
  const updateReady = useGame(s => s.updateReady);

  return (
    <div className="banners" data-testid="banners">
      {!online && (
        <div className="banner offline" role="status" data-testid="offline-banner">
          📡 Нет соединения. Редактор и черновики работают, запуск программ вернётся вместе с сетью.
        </div>
      )}
      {updateReady && (
        <div className="banner update" role="status" data-testid="update-banner">
          Доступна новая версия приложения.
          <button className="btn small" onClick={() => updateReady()}>Обновить</button>
        </div>
      )}
    </div>
  );
}
