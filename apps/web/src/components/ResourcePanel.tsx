import { isGoods, isSeed } from '@greenbyte/game-contracts';
import { useGame } from '../store/gameStore';

const ICONS: Record<string, string> = {
  Wheat: '🌾', Carrot: '🥕', Potato: '🥔', Corn: '🌽', Pumpkin: '🎃', Flour: '🥣', Cornmeal: '🥣', Fertilizer: '🧪'
};
const icon = (item: string) => ICONS[item.replace(/Seed$/, '')] ?? '📦';

/** Панель ресурсов: энергия, инвентарь робота, семена, склад и кредиты. */
export function ResourcePanel() {
  const world = useGame(s => s.world);
  if (!world) return null;

  const r = world.robot;
  const goods = Object.entries(r.inventory).filter(([k, v]) => v > 0 && isGoods(k));
  const seeds = Object.entries(r.inventory).filter(([k, v]) => v > 0 && isSeed(k));
  const fertilizer = r.inventory.Fertilizer ?? 0;
  const stock = Object.entries(world.warehouse).filter(([, v]) => v > 0);
  const pct = Math.round((r.energy / r.maxEnergy) * 100);
  const low = pct <= 25;

  return (
    <div className="resources" data-testid="resources">
      <div className="res-row">
        <span className="res-label">⚡ Энергия</span>
        <div className={low ? 'bar low' : 'bar'} role="progressbar" aria-valuenow={r.energy} aria-valuemax={r.maxEnergy}>
          <div style={{ width: `${pct}%` }} />
        </div>
        <b data-testid="res-energy">{r.energy}/{r.maxEnergy}</b>
      </div>
      <div className="chips">
        <Group title="Инвентарь" items={goods} empty="пусто" testid="res-goods" />
        <Group title="Семена" items={seeds} empty="нет" testid="res-seeds" />
        {fertilizer > 0 && <Group title="Удобрения" items={[['Fertilizer', fertilizer]]} empty="" testid="res-fertilizer" />}
        {(world.orders.length > 0 || stock.length > 0) && <Group title="Склад" items={stock} empty="пусто" testid="res-stock" />}
        <span className="chip money" title="Кредиты">💰 <b data-testid="res-credits">{world.credits}</b></span>
      </div>
    </div>
  );
}

function Group({ title, items, empty, testid }: { title: string; items: [string, number][]; empty: string; testid: string }) {
  return (
    <span className="group" data-testid={testid}>
      <span className="res-label">{title}</span>
      {items.length === 0
        ? <span className="muted">{empty}</span>
        : items.map(([k, v]) => <span key={k} className="chip" title={k}>{icon(k)} {k.replace(/Seed$/, '')} <b>{v}</b></span>)}
    </span>
  );
}
