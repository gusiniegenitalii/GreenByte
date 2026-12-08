import type { SimEvent, WorldSnapshot } from '@greenbyte/game-contracts';

/** Чистый reducer: применяет событие симуляции к снимку мира. Используется при воспроизведении. */
export function applyEvent(state: WorldSnapshot, ev: SimEvent): WorldSnapshot {
  const idx = ev.y * state.width + ev.x;
  const robot = { ...state.robot, inventory: { ...state.robot.inventory } };
  let cells = state.cells;

  if (ev.type === 'grow') {
    cells = cells.map((c, i) => (i === idx && c.plant ? { ...c, plant: { ...c.plant, stage: ev.stage ?? c.plant.stage } } : c));
    return { ...state, tick: ev.tick, cells };
  }

  robot.x = ev.x;
  robot.y = ev.y;
  robot.facing = ev.facing;
  robot.energy = ev.energy;

  if (ev.type === 'plant' && ev.crop) {
    cells = cells.map((c, i) => (i === idx ? { ...c, plant: { crop: ev.crop!, stage: 0 } } : c));
    robot.inventory.Seeds = (robot.inventory.Seeds ?? 0) - 1;
  } else if (ev.type === 'harvest' && ev.crop) {
    cells = cells.map((c, i) => (i === idx ? { ...c, plant: null } : c));
    robot.inventory[ev.crop] = (robot.inventory[ev.crop] ?? 0) + (ev.amount ?? 1);
  }

  return { ...state, tick: ev.tick, cells, robot };
}

export function describeEvent(ev: SimEvent): string {
  switch (ev.type) {
    case 'move': return `Робот перешёл на (${ev.x}, ${ev.y}). Энергия: ${ev.energy}`;
    case 'turn': return `Поворот: теперь лицом на ${ev.facing}`;
    case 'harvest': return `Собрано: ${ev.crop} ×${ev.amount ?? 1}. Энергия: ${ev.energy}`;
    case 'plant': return `Посажено: ${ev.crop}. Энергия: ${ev.energy}`;
    case 'water': return `Полито: ${ev.crop}. Энергия: ${ev.energy}`;
    case 'grow': return `Растение (${ev.x}, ${ev.y}) выросло до стадии ${ev.stage}`;
    case 'fail': return `${ev.action}: не удалось (${reasonText(ev.reason)})`;
  }
}

function reasonText(reason?: string): string {
  switch (reason) {
    case 'blocked': return 'путь заблокирован';
    case 'no_energy': return 'не хватает энергии';
    case 'nothing_to_harvest': return 'нечего собирать';
    case 'cell_occupied': return 'клетка занята';
    case 'no_seeds': return 'нет семян';
    case 'unknown_crop': return 'неизвестная культура';
    case 'no_plant': return 'здесь нет растения';
    default: return reason ?? 'неизвестная причина';
  }
}
