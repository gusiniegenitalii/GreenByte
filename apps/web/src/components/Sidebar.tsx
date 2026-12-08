import { useGame } from '../store/gameStore';

const API_DOCS: [string, string][] = [
  ['Drone.MoveForward() / MoveBackward()', 'шаг (⚡1)'],
  ['Drone.TurnLeft() / TurnRight()', 'поворот (бесплатно)'],
  ['Drone.Harvest()', 'собрать урожай (⚡2)'],
  ['Drone.Plant("Wheat")', 'посадить, нужны семена (⚡2)'],
  ['Drone.Water()', 'полить (⚡1)'],
  ['Drone.Fertilize()', 'удобрить: рост ×2 (⚡3)'],
  ['Drone.Scan()', 'осмотреть клетку (⚡1)'],
  ['Drone.Process()', 'мельница: 2 пшеницы → мука (⚡2)'],
  ['Drone.Deposit()', 'сдать всё на склад (⚡1)'],
  ['Drone.Deliver()', 'выполнить заказы (⚡1)'],
  ['Drone.Recharge()', 'зарядка на станции'],
  ['Drone.CanHarvest()', 'можно ли собирать здесь'],
  ['Drone.Energy / Credits / Count("Wheat")', 'состояние (бесплатно)']
];

export function Sidebar() {
  const level = useGame(s => s.level);
  const world = useGame(s => s.world);
  const evaluation = useGame(s => s.evaluation);
  const stock = Object.entries(world?.warehouse ?? {}).filter(([, v]) => v > 0);

  return (
    <aside className="sidebar">
      <section>
        <h2>Задача</h2>
        <p>{level?.description ?? '…'}</p>
        {level && <p className="goal">Цель: {level.goalText}</p>}
      </section>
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
        </section>
      )}
      {(world?.orders.length ?? 0) > 0 && (
        <section>
          <h2>Склад</h2>
          <p data-testid="warehouse">{stock.length ? stock.map(([k, v]) => `${k} ${v}`).join(', ') : 'пусто'}</p>
        </section>
      )}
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
