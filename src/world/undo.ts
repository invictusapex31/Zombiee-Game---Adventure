import { UNDO_LIMIT } from './constants';
import { TileDelta, WorldRect } from './types';
import { WorldData } from './worldData';

/**
 * 64-step tile-delta undo/redo history storing ONLY the tiles touched by each stroke.
 */
export class UndoHistory {
  private undoStack: TileDelta[] = [];
  private redoStack: TileDelta[] = [];

  get canUndo(): boolean {
    return this.undoStack.length > 0;
  }

  get canRedo(): boolean {
    return this.redoStack.length > 0;
  }

  get undoCount(): number {
    return this.undoStack.length;
  }

  get redoCount(): number {
    return this.redoStack.length;
  }

  push(delta: TileDelta): void {
    this.undoStack.push(delta);
    if (this.undoStack.length > UNDO_LIMIT) {
      this.undoStack.shift();
    }
    this.redoStack.length = 0;
  }

  clear(): void {
    this.undoStack.length = 0;
    this.redoStack.length = 0;
  }

  undo(world: WorldData): { rect: WorldRect; cabinsChanged: boolean } | null {
    const delta = this.undoStack.pop();
    if (!delta) return null;
    this.apply(world, delta, false);
    this.redoStack.push(delta);
    return {
      rect: delta.rect,
      cabinsChanged: delta.cabinsBefore !== null,
    };
  }

  redo(world: WorldData): { rect: WorldRect; cabinsChanged: boolean } | null {
    const delta = this.redoStack.pop();
    if (!delta) return null;
    this.apply(world, delta, true);
    this.undoStack.push(delta);
    return {
      rect: delta.rect,
      cabinsChanged: delta.cabinsAfter !== null,
    };
  }

  private apply(world: WorldData, delta: TileDelta, forward: boolean): void {
    const idxs = delta.indices;
    const h = forward ? delta.heightAfter : delta.heightBefore;
    const w = forward ? delta.waterAfter : delta.waterBefore;
    const f = forward ? delta.forestAfter : delta.forestBefore;
    const m = forward ? delta.meadowAfter : delta.meadowBefore;
    const r = forward ? delta.rocksAfter : delta.rocksBefore;

    for (let i = 0; i < idxs.length; i++) {
      const idx = idxs[i];
      world.heightMap[idx] = h[i];
      world.waterMap[idx] = w[i];
      world.forestMap[idx] = f[i];
      world.meadowMap[idx] = m[i];
      world.rocksMap[idx] = r[i];
    }

    if (forward && delta.cabinsAfter) {
      world.cabins = delta.cabinsAfter.map((c) => ({ ...c }));
    } else if (!forward && delta.cabinsBefore) {
      world.cabins = delta.cabinsBefore.map((c) => ({ ...c }));
    }
  }
}
