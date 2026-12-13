import { useGame } from '../store/gameStore';

export function ProfileBar() {
  const me = useGame(s => s.me);
  const setPanel = useGame(s => s.setPanel);
  if (!me) return null;

  const p = me.profile;
  const span = Math.max(1, p.xpForNextLevel - p.xpForCurrentLevel);
  const pct = p.maxLevel ? 100 : Math.min(100, Math.round(((p.experience - p.xpForCurrentLevel) / span) * 100));

  return (
    <div className="profile" data-testid="profile">
      <span className="muted username" title="Гостевой профиль: хранится на сервере, привязан к этому браузеру">👤 {p.username}</span>
      <b data-testid="player-level">Ур. {p.level}</b>
      <div className="bar xp" title={p.maxLevel ? 'Максимальный уровень' : `${p.experience} / ${p.xpForNextLevel} XP`}>
        <div style={{ width: `${pct}%` }} />
      </div>
      <button className="btn small" onClick={() => setPanel('achievements')} title="Достижения">🏆 {me.achievements.length}</button>
      <button className="btn small" onClick={() => setPanel('tech')} title="Технологии">
        🔬{p.techPointsAvailable > 0 && <span className="badge">{p.techPointsAvailable}</span>}
      </button>
      <button className="btn small" onClick={() => setPanel('programs')} title="Мои программы">📁</button>
    </div>
  );
}
