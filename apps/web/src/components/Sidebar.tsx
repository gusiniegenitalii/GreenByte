import type { Evaluation } from '@greenbyte/game-contracts';
import { useGame } from '../store/gameStore';

const API_DOCS: [string, string][] = [
  ['Drone.MoveForward() / MoveBackward()', 'шаг (⚡1); false, если путь закрыт'],
  ['Drone.TurnLeft() / TurnRight()', 'поворот (бесплатно)'],
  ['Drone.Harvest()', 'собрать спелое (⚡2). Неспелое — вырвет!'],
  ['Drone.CanHarvest()', 'можно ли собирать здесь'],
  ['Drone.Plant("Wheat")', 'посадить, нужны семена (⚡2)'],
  ['Drone.Water()', 'полить (⚡1)'],
  ['Drone.Fertilize()', 'удобрить: рост ×2 (⚡3)'],
  ['Drone.Scan()', 'осмотреть клетку (⚡1)'],
  ['Drone.Process()', 'мельница: 2 пшеницы → мука (⚡2)'],
  ['Drone.Deposit()', 'сдать всё на склад (⚡1)'],
  ['Drone.Deliver()', 'выполнить заказы (⚡1)'],
  ['Drone.Recharge()', 'зарядка на станции'],
  ['Drone.Energy / MaxEnergy / Credits', 'состояние (бесплатно)'],
  ['Drone.Count("Wheat")', 'сколько предметов в инвентаре']
];

export function Sidebar() {
  const level = useGame(s => s.level);
  const world = useGame(s => s.world);
  const evaluation = useGame(s => s.evaluation);
  const advice = useGame(s => s.advice);
  const hintsShown = useGame(s => s.hintsShown);
  const showHint = useGame(s => s.showHint);
  const stock = Object.entries(world?.warehouse ?? {}).filter(([, v]) => v > 0);

  return (
    <aside className="sidebar">
      {level && (
        <section>
          <h2>Миссия · этап {level.stage}: {level.stageTitle}</h2>
          <p className="mission-title">{level.title}
            <span className="difficulty" title="Сложность">{'●'.repeat(level.difficulty)}{'○'.repeat(3 - level.difficulty)}</span>
          </p>
          <p>{level.description}</p>
          <p className="goal">Цель: {level.goalText}</p>
          {level.hiddenTests > 0 && (
            <p className="muted" data-testid="hidden-tests">
              Программа будет проверена ещё на {level.hiddenTests} {level.hiddenTests === 1 ? 'другом поле' : 'других полях'}.
            </p>
          )}
        </section>
      )}

      {level && (
        <section data-testid="dialog">
          {level.dialog.map((d, i) => (
            <p key={i} className={d.speaker === 'BYTE' ? 'say byte' : 'say station'}><b>{d.speaker}:</b> {d.text}</p>
          ))}
        </section>
      )}

      {level?.concept && (
        <details className="concept" open data-testid="concept">
          <summary>📘 Новое: {level.concept.title}</summary>
          <p>{level.concept.text}</p>
          <pre>{level.concept.example}</pre>
        </details>
      )}

      {level && (
        <section data-testid="hints">
          {level.hints.slice(0, hintsShown).map((h, i) => <p key={i} className="hint">💡 {h}</p>)}
          {hintsShown < level.hints.length && (
            <button className="btn" onClick={showHint} data-testid="hint-button">
              💡 Подсказка ({hintsShown}/{level.hints.length})
            </button>
          )}
        </section>
      )}

      {!!world?.orders.length && (
        <section data-testid="orders">
          <h2>Заказы</h2>
          <ul className="orders">
            {world.orders.map(o => (
              <li key={o.id} className={o.done ? 'done' : ''}>
                {o.done ? '✔' : '○'} {o.item} ×{o.quantity} <span>+{o.rewardCredits} кр.</span>
              </li>
            ))}
          </ul>
          <p className="muted" data-testid="warehouse">Склад: {stock.length ? stock.map(([k, v]) => `${k} ${v}`).join(', ') : 'пусто'}</p>
        </section>
      )}

      {evaluation && <ResultPanel evaluation={evaluation} />}

      {advice.length > 0 && (
        <section data-testid="advice">
          <h2>Советы по коду</h2>
          {advice.map((a, i) => <p key={i} className="advice">✨ строка {a.line}: {a.message}</p>)}
        </section>
      )}

      <details className="docs">
        <summary>Документация API</summary>
        <ul className="api">
          {API_DOCS.map(([sig, doc]) => <li key={sig}><code>{sig}</code><span>{doc}</span></li>)}
        </ul>
      </details>
    </aside>
  );
}

function ResultPanel({ evaluation: ev }: { evaluation: Evaluation }) {
  const b = ev.breakdown;
  return (
    <section className={ev.goalMet ? 'result ok' : 'result'} data-testid="result">
      <h2>{ev.goalMet ? '✔ Выполнено' : 'Не выполнено'} — {ev.progress}/{ev.goal}</h2>
      <p>Оценка: <b>{ev.score}</b> / {ev.maxScore}</p>
      {ev.goalMet && (
        <ul className="breakdown">
          <li>Выполнение <b>{b.completion}</b>/50</li>
          <li>Число команд <b>{b.efficiency}</b>/20 <span>({ev.commands})</span></li>
          <li>Энергия <b>{b.energy}</b>/15 <span>({ev.energySpent})</span></li>
          <li>Универсальность <b>{b.universality}</b>/15</li>
        </ul>
      )}
      {ev.variants.length > 0 && (
        <ul className="variants" data-testid="variants">
          {ev.variants.map(v => <li key={v.name} className={v.passed ? 'pass' : 'fail'}>{v.passed ? '✔' : '✖'} {v.name}</li>)}
        </ul>
      )}
    </section>
  );
}
