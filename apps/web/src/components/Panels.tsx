import { useEffect, useState } from 'react';
import type { AchievementView, SavedProgram, TechnologyView } from '@greenbyte/game-contracts';
import { deleteProgram, fetchAchievements, fetchPrograms, fetchTechnologies, saveProgram, unlockTechnology } from '../services/api';
import { useGame } from '../store/gameStore';

const BRANCHES: Record<string, string> = {
  agriculture: 'Сельское хозяйство', robotics: 'Робототехника', programming: 'Программирование',
  automation: 'Автоматизация', energy: 'Энергетика'
};

export function Panels() {
  const panel = useGame(s => s.panel);
  const setPanel = useGame(s => s.setPanel);
  if (panel === 'none') return null;

  const title = panel === 'achievements' ? '🏆 Достижения' : panel === 'tech' ? '🔬 Технологии' : '📁 Мои программы';
  return (
    <div className="overlay" onClick={() => setPanel('none')} role="presentation">
      <div className="modal" onClick={e => e.stopPropagation()} role="dialog" aria-label={title} data-testid="panel">
        <header><h2>{title}</h2><button className="btn small" onClick={() => setPanel('none')} aria-label="Закрыть">✕</button></header>
        {panel === 'achievements' && <AchievementsPanel />}
        {panel === 'tech' && <TechPanel />}
        {panel === 'programs' && <ProgramsPanel />}
      </div>
    </div>
  );
}

function useLoaded<T>(load: () => Promise<T>) {
  const [data, setData] = useState<T | null>(null);
  const [error, setError] = useState<string | null>(null);
  useEffect(() => { load().then(setData).catch(e => setError((e as Error).message)); /* eslint-disable-next-line */ }, []);
  return { data, setData, error, setError };
}

function AchievementsPanel() {
  const me = useGame(s => s.me);
  const { data, error } = useLoaded<AchievementView[]>(fetchAchievements);
  const earned = new Set(me?.achievements.map(a => a.id));

  if (error) return <p className="error">{error}</p>;
  if (!data) return <p className="muted">Загрузка…</p>;
  return (
    <ul className="cards" data-testid="achievements">
      {data.map(a => (
        <li key={a.id} className={earned.has(a.id) ? 'card earned' : 'card'}>
          <b>{earned.has(a.id) ? '🏆' : '🔒'} {a.title}</b>
          <span>{a.description}</span>
        </li>
      ))}
    </ul>
  );
}

function TechPanel() {
  const me = useGame(s => s.me);
  const setMe = useGame(s => s.setMe);
  const { data, error, setError } = useLoaded<TechnologyView[]>(fetchTechnologies);
  const [busy, setBusy] = useState(false);

  if (!me) return <p className="muted">Технологии доступны при запущенном API.</p>;
  if (error && !data) return <p className="error">{error}</p>;
  if (!data) return <p className="muted">Загрузка…</p>;

  const unlocked = new Set(me.technologies);
  const points = me.profile.techPointsAvailable;

  async function buy(t: TechnologyView) {
    setBusy(true); setError(null);
    try {
      const r = await unlockTechnology(t.id);
      setMe({ ...me!, profile: r.profile, technologies: r.technologies });
    } catch (e) { setError((e as Error).message); } finally { setBusy(false); }
  }

  return (
    <div data-testid="tech">
      <p>Очки технологий: <b>{points}</b> <span className="muted">(1 очко за каждый уровень выше первого)</span></p>
      <p className="muted">Эффекты технологий откроются в свободном режиме фермы; миссии идут на фиксированных полях.</p>
      {error && <p className="error">{error}</p>}
      {Object.entries(BRANCHES).map(([branch, name]) => (
        <section key={branch}>
          <h3>{name}</h3>
          <ul className="cards">
            {data.filter(t => t.branch === branch).map(t => {
              const has = unlocked.has(t.id);
              const parent = data.find(x => x.id === t.requires);
              const locked = !has && !!t.requires && !unlocked.has(t.requires);
              return (
                <li key={t.id} className={has ? 'card earned' : locked ? 'card locked' : 'card'}>
                  <b>{has ? '✔' : locked ? '🔒' : '○'} {t.title} <span className="muted">· {t.cost} оч.</span></b>
                  <span>{t.description}</span>
                  {locked && <span className="muted">Сначала: {parent?.title}</span>}
                  {!has && !locked && (
                    <button className="btn small" disabled={busy || points < t.cost} onClick={() => void buy(t)} data-testid={`buy-${t.id}`}>
                      {points < t.cost ? `Нужно очков: ${t.cost}` : 'Изучить'}
                    </button>
                  )}
                </li>
              );
            })}
          </ul>
        </section>
      ))}
    </div>
  );
}

function ProgramsPanel() {
  const me = useGame(s => s.me);
  const code = useGame(s => s.code);
  const setCode = useGame(s => s.setCode);
  const setPanel = useGame(s => s.setPanel);
  const { data, setData, error, setError } = useLoaded<SavedProgram[]>(fetchPrograms);
  const [name, setName] = useState('Моя программа');

  if (!me) return <p className="muted">Библиотека программ доступна при запущенном API.</p>;

  async function save() {
    setError(null);
    try {
      await saveProgram(name, code);
      setData(await fetchPrograms());
    } catch (e) { setError((e as Error).message); }
  }

  async function remove(id: string) {
    setError(null);
    try { await deleteProgram(id); setData((data ?? []).filter(p => p.id !== id)); } catch (e) { setError((e as Error).message); }
  }

  return (
    <div data-testid="programs">
      <div className="row">
        <input value={name} onChange={e => setName(e.target.value)} maxLength={100} aria-label="Название программы" />
        <button className="btn primary" onClick={() => void save()}>Сохранить текущий код</button>
      </div>
      {error && <p className="error">{error}</p>}
      {!data ? <p className="muted">Загрузка…</p> : data.length === 0 ? <p className="muted">Пока ничего не сохранено.</p> : (
        <ul className="cards">
          {data.map(p => (
            <li key={p.id} className="card">
              <b>{p.name}</b>
              <span className="muted">{new Date(p.updatedAt).toLocaleString('ru-RU')} · {p.source.split('\n').length} строк</span>
              <div className="row">
                <button className="btn small" onClick={() => { setCode(p.source); setPanel('none'); }}>Загрузить в редактор</button>
                <button className="btn small" onClick={() => void remove(p.id)}>Удалить</button>
              </div>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
