import assert from 'node:assert/strict';
import {
  DEFAULT_SEED,
  GRID_SIZE,
  MAX_HILLS_STROKE_DELTA,
  RIVER_BED,
  UNDO_LIMIT,
  WALK_RADIUS,
  WATER_LEVEL,
} from '../constants';
import { StrokeSession } from '../brushes';
import { BRUSH_RECIPES } from '../recipes';
import { deserializeWorld, encodeRleBytes, serializeWorld } from '../save';
import { scatterKindInWorldRect } from '../scatter';
import { UndoHistory } from '../undo';
import { createStarterValley, WorldData } from '../worldData';

function runTests() {
  let passed = 0;
  const test = (name: string, fn: () => void) => {
    fn();
    passed++;
    console.log(`PASS  ${name}`);
  };

  test('grid dimensions are 512x512 centered on origin', () => {
    const w = new WorldData(DEFAULT_SEED);
    assert.equal(w.size, 512);
    assert.equal(w.heightMap.length, GRID_SIZE * GRID_SIZE);
    assert.equal(w.waterMap.length, GRID_SIZE * GRID_SIZE);
    assert.equal(w.cellToWorldX(0), -255.5);
    assert.equal(w.cellToWorldX(511), 255.5);
  });

  test('base terrain rises into hills beyond 225 m walking radius', () => {
    const w = new WorldData(DEFAULT_SEED);
    const center = w.sampleBaseHeight(0, 0);
    const rim = w.sampleBaseHeight(WALK_RADIUS + 20, 0);
    assert.ok(rim > center + 8, `Expected rim (${rim}) > center + 8 (${center + 8})`);
  });

  test('same seed and strokes produce identical worlds', () => {
    const applyScript = (w: WorldData) => {
      const s1 = new StrokeSession(w, 'hills', 12);
      s1.applyDrag(-20, -10);
      s1.applyDrag(-12, -4);
      s1.applyDrag(0, 2);
      s1.commit();

      const s2 = new StrokeSession(w, 'water', 8);
      s2.applyDrag(15, 20);
      s2.applyDrag(20, 28);
      s2.commit();

      const s3 = new StrokeSession(w, 'forest', 14);
      s3.applyDrag(-35, 22);
      s3.commit();

      const s4 = new StrokeSession(w, 'cabin', 10);
      s4.applyDrag(30, -25);
      s4.commit();
    };

    const a = new WorldData(4242);
    const b = new WorldData(4242);
    applyScript(a);
    applyScript(b);
    assert.ok(a.equals(b), 'Worlds with same seed and strokes must match byte-for-byte');
  });

  test('holding hills brush still caps per-cell raise and never builds a spike', () => {
    const w = new WorldData(1337);
    const s = new StrokeSession(w, 'hills', 10);
    for (let i = 0; i < 60; i++) {
      s.applyDrag(0, 0);
    }
    const delta = s.commit();
    assert.ok(delta !== null);
    let maxIncrease = 0;
    for (let i = 0; i < delta.indices.length; i++) {
      const inc = delta.heightAfter[i] - delta.heightBefore[i];
      if (inc > maxIncrease) maxIncrease = inc;
    }
    assert.ok(
      maxIncrease <= MAX_HILLS_STROKE_DELTA,
      `Expected maxIncrease (${maxIncrease}) <= ${MAX_HILLS_STROKE_DELTA}`,
    );
    assert.ok(maxIncrease > 0, 'Brush should have raised terrain');
  });

  test('water brush carves toward river bed (-1.7 m) below water level (-0.78 m)', () => {
    const w = new WorldData(1337);
    const s = new StrokeSession(w, 'water', 10);
    for (let i = 0; i < 6; i++) s.applyDrag(10, 10);
    s.commit();
    const h = w.sampleHeight(10, 10);
    assert.ok(h < WATER_LEVEL, `Expected painted river (${h}) below ${WATER_LEVEL}`);
    assert.ok(h >= RIVER_BED - 0.15, `Expected river bed (${h}) near ${RIVER_BED}`);
  });

  test('painting far away changes zero tiles or plants in untouched regions', () => {
    const w = new WorldData(999);
    const seedForest = new StrokeSession(w, 'forest', 18);
    seedForest.applyDrag(-60, -60);
    seedForest.commit();

    const pineSpec = BRUSH_RECIPES.forest.plants[0];
    const before = scatterKindInWorldRect(w, pineSpec, -90, -90, -30, -30);
    assert.ok(before.length > 0, 'Expected starter pines inside (-90..-30)');

    // Paint hills, water, meadow, rocks, and cabin far away around (+70, +70)
    const far1 = new StrokeSession(w, 'hills', 24);
    far1.applyDrag(70, 70);
    far1.commit();
    const far2 = new StrokeSession(w, 'water', 20);
    far2.applyDrag(95, 45);
    far2.commit();
    const far3 = new StrokeSession(w, 'cabin', 12);
    far3.applyDrag(50, 80);
    far3.commit();

    const after = scatterKindInWorldRect(w, pineSpec, -90, -90, -30, -30);
    assert.deepEqual(after, before, 'Distant scatter must remain strictly identical');
  });

  test('undo and redo restore exact bytes and cabins across multiple strokes', () => {
    const w = createStarterValley(DEFAULT_SEED);
    const history = new UndoHistory();
    const snap0 = w.clone();

    const s1 = new StrokeSession(w, 'hills', 12);
    s1.applyDrag(20, 15);
    s1.applyDrag(30, 18);
    const d1 = s1.commit();
    assert.ok(d1);
    history.push(d1);
    const snap1 = w.clone();

    const s2 = new StrokeSession(w, 'water', 10);
    s2.applyDrag(-20, 10);
    const d2 = s2.commit();
    assert.ok(d2);
    history.push(d2);
    const snap2 = w.clone();

    const s3 = new StrokeSession(w, 'cabin', 10);
    s3.applyDrag(36, 26);
    const d3 = s3.commit();
    assert.ok(d3);
    history.push(d3);
    const snap3 = w.clone();

    history.undo(w);
    assert.ok(w.equals(snap2), 'Undo 1 must restore snap2');
    history.undo(w);
    assert.ok(w.equals(snap1), 'Undo 2 must restore snap1');
    history.undo(w);
    assert.ok(w.equals(snap0), 'Undo 3 must restore snap0');

    history.redo(w);
    assert.ok(w.equals(snap1), 'Redo 1 must restore snap1');
    history.redo(w);
    assert.ok(w.equals(snap2), 'Redo 2 must restore snap2');
    history.redo(w);
    assert.ok(w.equals(snap3), 'Redo 3 must restore snap3');
  });

  test('undo stack caps at 64 steps', () => {
    const w = new WorldData(1337);
    const history = new UndoHistory();
    for (let i = 0; i < 80; i++) {
      const s = new StrokeSession(w, 'hills', 5);
      s.applyDrag(-120 + (i % 20) * 12, -80 + Math.floor(i / 20) * 20);
      const d = s.commit();
      if (d) history.push(d);
    }
    assert.equal(history.undoCount, UNDO_LIMIT);
  });

  test('RLE save/load round-trip preserves exact world data and cabins', () => {
    const w = createStarterValley(777);
    const s = new StrokeSession(w, 'hills', 15);
    s.applyDrag(28, -22);
    s.commit();

    const json = JSON.stringify(
      serializeWorld(w, {
        camera: { targetX: 4, targetZ: -6, yaw: 0.4, pitch: 0.65, distance: 42 },
      }),
    );
    const loaded = deserializeWorld(JSON.parse(json));
    assert.ok(loaded.world.equals(w), 'Deserialized world must match original byte-for-byte');
    assert.equal(loaded.camera?.distance, 42);
  });

  test('legacy 384x384 save migrates centered into 512x512 world', () => {
    const oldSize = 384;
    const h = new Uint8Array(oldSize * oldSize);
    const empty = new Uint8Array(oldSize * oldSize);
    // Mark exact origin cell (192, 192) -> should land at (256, 256) in 512x512
    h[192 * oldSize + 192] = 42;
    const legacyPayload = {
      version: 1,
      seed: 1337,
      heightRle: encodeRleBytes(h),
      waterRle: encodeRleBytes(empty),
      forestRle: encodeRleBytes(empty),
      meadowRle: encodeRleBytes(empty),
      rocksRle: encodeRleBytes(empty),
      cabins: [{ id: 1, x: 8.6, z: -10.8, rotY: -0.22, baseY: 1.0 }],
      nextCabinId: 2,
    };
    const migrated = deserializeWorld(legacyPayload);
    assert.equal(migrated.world.size, 512);
    assert.equal(migrated.world.heightMap[256 * 512 + 256], 42);
    assert.equal(migrated.world.cabins.length, 1);
  });

  console.log(`\nAll ${passed} world unit tests passed.`);
}

runTests();
