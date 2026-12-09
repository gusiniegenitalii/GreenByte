import type { SimEvent, WorldSnapshot } from '@greenbyte/game-contracts';
import { seedOf } from '@greenbyte/game-contracts';

const add = (m: Record<string, number>, key: string, delta: number) => { m[key] = (m[key] ?? 0) + delta; };

/**
 * Чистый reducer: применяет событие симуляции к снимку мира. Используется при воспроизведении.
 * Совпадение с серверным итоговым состоянием проверяется тестами на реальных фикстурах API.
 */
export function applyEvent(state: WorldSnapshot, ev: SimEvent): WorldSnapshot {
  const idx = ev.y * state.width + ev.x;

  if (ev.type === 'grow') {
    const cells = state.cells.map((c, i) =>
      i === idx && c.plant ? { ...c, plant: { ...c.plant, stage: ev.stage ?? c.plant.stage } } : c);
    return { ...state, tick: ev.tick, cells };
  }

  const robot = { ...state.robot, inventory: { ...state.robot.inventory } };
  const warehouse = { ...state.warehouse };
  let cells = state.cells;
  let credits = state.credits;
  let orders = state.orders;

  robot.x = ev.x;
  robot.y = ev.y;
  robot.facing = ev.facing;
  robot.energy = ev.energy;

  const crop = ev.crop ?? '';
  const amount = ev.amount ?? 1;

  switch (ev.type) {
    case 'plant':
      cells = cells.map((c, i) => (i === idx ? { ...c, plant: { crop, stage: 0 } } : c));
      add(robot.inventory, seedOf(crop), -1);
      break;
    case 'harvest':
      cells = cells.map((c, i) => (i === idx ? { ...c, plant: undefined } : c)); // сервер опускает null-поля
      add(robot.inventory, crop, amount);
      break;
    case 'uproot': // неспелое растение вырвано при Harvest()
      cells = cells.map((c, i) => (i === idx ? { ...c, plant: undefined } : c));
      break;
    case 'fertilize':
      add(robot.inventory, 'Fertilizer', -1);
      break;
    case 'consume':
      add(robot.inventory, crop, -amount);
      break;
    case 'process':
      add(robot.inventory, crop, amount);
      break;
    case 'deposit':
      add(robot.inventory, crop, -amount);
      add(warehouse, crop, amount);
      break;
    case 'deliver':
      add(warehouse, crop, -amount);
      credits += ev.reward ?? 0;
      orders = orders.map(o => (o.id === ev.orderId ? { ...o, done: true } : o));
      break;
    default:
      break; // move, turn, water, scan, recharge, fail: меняются только поля робота выше
  }

  return { ...state, tick: ev.tick, cells, robot, warehouse, credits, orders };
}

export function describeEvent(ev: SimEvent): string {
  switch (ev.type) {
    case 'move': return `Робот перешёл на (${ev.x}, ${ev.y}). Энергия: ${ev.energy}`;
    case 'turn': return `Поворот: теперь лицом на ${ev.facing}`;
    case 'harvest': return `Собрано: ${ev.crop} ×${ev.amount ?? 1}. Энергия: ${ev.energy}`;
    case 'uproot': return `Росток вырван: ${ev.crop}! Сначала проверяй Drone.CanHarvest()`;
    case 'plant': return `Посажено: ${ev.crop}. Энергия: ${ev.energy}`;
    case 'water': return `Полито: ${ev.crop}. Энергия: ${ev.energy}`;
    case 'fertilize': return `Удобрено: ${ev.crop}. Энергия: ${ev.energy}`;
    case 'scan': return ev.crop ? `Скан: ${ev.crop}, стадия ${ev.stage}` : 'Скан: пустая клетка';
    case 'grow': return `Растение (${ev.x}, ${ev.y}) выросло до стадии ${ev.stage}`;
    case 'consume': return `Мельница принимает: ${ev.crop} ×${ev.amount}`;
    case 'process': return `Мельница выдаёт: ${ev.crop} ×${ev.amount}. Энергия: ${ev.energy}`;
    case 'deposit': return `На склад: ${ev.crop} ×${ev.amount}`;
    case 'deliver': return `Заказ выполнен: ${ev.crop} ×${ev.amount}, награда ${ev.reward} кр.`;
    case 'recharge': return `Заряжено +${ev.amount}. Энергия: ${ev.energy}`;
    case 'fail': return `${ev.action}: не удалось (${reasonText(ev.reason)})`;
  }
}

function reasonText(reason?: string): string {
  switch (reason) {
    case 'blocked': return 'путь заблокирован';
    case 'not_ripe': return 'растение ещё не созрело';
    case 'no_energy': return 'не хватает энергии';
    case 'nothing_to_harvest': return 'нечего собирать';
    case 'cell_occupied': return 'клетка занята';
    case 'no_seeds': return 'нет семян';
    case 'unknown_crop': return 'неизвестная культура';
    case 'no_plant': return 'здесь нет растения';
    case 'no_fertilizer': return 'нет удобрений';
    case 'already_fertilized': return 'уже удобрено';
    case 'not_at_warehouse': return 'нужно стоять на складе';
    case 'not_at_mill': return 'нужно стоять на мельнице';
    case 'not_at_charger': return 'нужно стоять на зарядной станции';
    case 'nothing_to_deposit': return 'нечего сдавать';
    case 'nothing_to_process': return 'не хватает сырья';
    case 'no_order_ready': return 'нет заказов, покрытых складом';
    case 'already_full': return 'энергия уже полная';
    default: return reason ?? 'неизвестная причина';
  }
}
