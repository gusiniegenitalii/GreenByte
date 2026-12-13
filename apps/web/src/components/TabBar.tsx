import { useGame, type Tab } from '../store/gameStore';

const TABS: { id: Tab; icon: string; label: string }[] = [
  { id: 'mission', icon: '📋', label: 'Миссия' },
  { id: 'map', icon: '🗺️', label: 'Карта' },
  { id: 'code', icon: '⌨️', label: 'Код' },
  { id: 'console', icon: '📟', label: 'Консоль' }
];

/** Нижняя панель вкладок для узких экранов (на широких скрыта стилями). */
export function TabBar() {
  const active = useGame(s => s.activeTab);
  const setTab = useGame(s => s.setActiveTab);
  const errors = useGame(s => s.log.filter(l => l.kind === 'error').length);

  return (
    <nav className="tabbar" aria-label="Разделы" data-testid="tabbar">
      {TABS.map(t => (
        <button key={t.id} className={t.id === active ? 'tab active' : 'tab'} onClick={() => setTab(t.id)}
                aria-current={t.id === active} data-testid={`tab-${t.id}`}>
          <span className="tab-icon">{t.icon}</span>
          <span>{t.label}</span>
          {t.id === 'console' && errors > 0 && <span className="badge static">{errors}</span>}
        </button>
      ))}
    </nav>
  );
}
