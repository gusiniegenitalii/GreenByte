import { useGame } from '../store/gameStore';

const API_DOCS: [string, string][] = [
  ['Drone.MoveForward()', 'шаг вперёд (⚡1)'],
  ['Drone.MoveBackward()', 'шаг назад (⚡1)'],
  ['Drone.TurnLeft() / TurnRight()', 'поворот (бесплатно)'],
  ['Drone.Harvest()', 'собрать урожай (⚡2)'],
  ['Drone.Plant("Wheat")', 'посадить (⚡2)'],
  ['Drone.Water()', 'полить (⚡1)'],
  ['Drone.CanHarvest()', 'можно ли собирать здесь'],
  ['Drone.Energy', 'текущий заряд']
];

export function Sidebar() {
  const level = useGame(s => s.level);
  const evaluation = useGame(s => s.evaluation);

  return (
    <aside className="sidebar">
      <section>
        <h2>Задача</h2>
        <p>{level?.description ?? '…'}</p>
        {level && <p className="goal">Цель: собрать {level.goalHarvest} × {level.goalCrop}</p>}
      </section>
      {evaluation && (
        <section className={evaluation.goalMet ? 'result ok' : 'result'} data-testid="result">
          <h2>{evaluation.goalMet ? '✔ Выполнено' : 'Не выполнено'}</h2>
          <p>Оценка: <b>{evaluation.score}</b> / {evaluation.maxScore}</p>
          <p>Команд: {evaluation.commands} · Энергии: {evaluation.energySpent}</p>
        </section>
      )}
      <section>
        <h2>Документация API</h2>
        <ul className="api">
          {API_DOCS.map(([sig, doc]) => <li key={sig}><code>{sig}</code><span>{doc}</span></li>)}
        </ul>
      </section>
    </aside>
  );
}
