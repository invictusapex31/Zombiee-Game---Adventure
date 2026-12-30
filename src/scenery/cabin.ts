import * as THREE from 'three';
import { ValleyPalette } from '../core/palette';
import { ProceduralTextureSet } from './textures';
import { createRng } from '../core/noise';
import { CABIN_POS, sampleTerrainHeight } from './terrain';

export interface CabinSystem {
  group: THREE.Group;
  update: (time: number) => void;
  dispose: () => void;
}

interface SmokePuff {
  sprite: THREE.Sprite;
  phase: number;
  speed: number;
  driftX: number;
  driftZ: number;
}

export function createCabinSystem(
  palette: ValleyPalette,
  textures: ProceduralTextureSet,
): CabinSystem {
  const group = new THREE.Group();
  const baseY = sampleTerrainHeight(CABIN_POS.x, CABIN_POS.z);
  group.position.set(CABIN_POS.x, baseY, CABIN_POS.z);
  group.rotation.y = CABIN_POS.rotY;

  const disposables: Array<{ dispose: () => void }> = [];
  const track = <T extends { dispose: () => void }>(obj: T): T => {
    disposables.push(obj);
    return obj;
  };

  // Materials
  const logMat = track(
    new THREE.MeshStandardMaterial({
      map: textures.logWall,
      color: new THREE.Color('#c89c78'),
      roughness: 0.86,
      metalness: 0.02,
    }),
  );
  const logEndMat = track(
    new THREE.MeshStandardMaterial({
      map: textures.logEnd,
      color: new THREE.Color('#d2aa86'),
      roughness: 0.9,
      metalness: 0.02,
    }),
  );
  const darkTimberMat = track(
    new THREE.MeshStandardMaterial({
      map: textures.logWall,
      color: new THREE.Color('#5a3925'),
      roughness: 0.82,
      metalness: 0.04,
    }),
  );
  const roofWoodMat = track(
    new THREE.MeshStandardMaterial({
      map: textures.woodShingle,
      color: new THREE.Color('#705a50'),
      roughness: 0.9,
      metalness: 0.02,
    }),
  );
  const snowRoofMat = track(
    new THREE.MeshStandardMaterial({
      color: new THREE.Color(palette.snowLit),
      roughness: 0.88,
      metalness: 0.0,
      emissive: new THREE.Color('#2a3548'),
      emissiveIntensity: 0.35,
    }),
  );
  const stoneMat = track(
    new THREE.MeshStandardMaterial({
      map: textures.stoneWall,
      color: new THREE.Color('#9fa3aa'),
      roughness: 0.92,
      metalness: 0.04,
    }),
  );
  const ironMat = track(
    new THREE.MeshStandardMaterial({
      color: new THREE.Color('#26282e'),
      roughness: 0.42,
      metalness: 0.85,
    }),
  );
  const icicleMat = track(
    new THREE.MeshStandardMaterial({
      color: new THREE.Color('#d8e6f2'),
      roughness: 0.14,
      metalness: 0.1,
      transparent: true,
      opacity: 0.68,
    }),
  );
  // Bright warm HDR window pane material so selective bloom catches only windows & lantern!
  const windowGlowMat = track(
    new THREE.MeshBasicMaterial({
      map: textures.windowInterior,
      color: new THREE.Color(2.15, 1.38, 0.62),
      toneMapped: false,
    }),
  );
  const lanternGlassMat = track(
    new THREE.MeshBasicMaterial({
      color: new THREE.Color(2.4, 1.65, 0.72),
      toneMapped: false,
    }),
  );

  // Dimensions
  const W = 6.2; // width along X
  const D = 5.0; // depth along Z
  const foundH = 0.78;
  const wallH = 3.0;
  const logR = 0.17;
  const logStep = 0.285;
  const overhang = 0.56;

  // 1. Stone Foundation (extends deep below y=0 so nothing floats on the knoll)
  const foundGeo = track(new THREE.BoxGeometry(W + 0.38, foundH + 1.15, D + 0.38));
  const foundMesh = new THREE.Mesh(foundGeo, stoneMat);
  foundMesh.position.y = foundH * 0.5 - 0.57;
  foundMesh.castShadow = true;
  foundMesh.receiveShadow = true;
  group.add(foundMesh);

  // 2. Stacked Rounded Horizontal Log Walls with Saddle-Notched Corners
  const rows = Math.ceil(wallH / logStep);
  const logXGeo = track(new THREE.CylinderGeometry(logR, logR, W + overhang * 2, 10));
  logXGeo.rotateZ(Math.PI / 2);
  const logZGeo = track(new THREE.CylinderGeometry(logR, logR, D + overhang * 2, 10));
  logZGeo.rotateX(Math.PI / 2);

  const logMats = [logMat, logEndMat, logEndMat];
  for (let r = 0; r < rows; r++) {
    const y = foundH + logR + r * logStep;
    const slightJ = (r % 2 === 0 ? 1 : -1) * 0.01;
    // Front & back walls (along X)
    const lf = new THREE.Mesh(logXGeo, logMats);
    lf.position.set(slightJ, y, D * 0.5);
    lf.castShadow = true;
    lf.receiveShadow = true;
    group.add(lf);

    const lb = new THREE.Mesh(logXGeo, logMats);
    lb.position.set(-slightJ, y, -D * 0.5);
    lb.castShadow = true;
    lb.receiveShadow = true;
    group.add(lb);

    // Left & right walls (along Z), offset half log vertically like real saddle-notched cabins
    const ySide = y + logStep * 0.45;
    if (ySide < foundH + wallH + 0.05) {
      const ll = new THREE.Mesh(logZGeo, logMats);
      ll.position.set(-W * 0.5, ySide, slightJ);
      ll.castShadow = true;
      ll.receiveShadow = true;
      group.add(ll);

      const lr = new THREE.Mesh(logZGeo, logMats);
      lr.position.set(W * 0.5, ySide, -slightJ);
      lr.castShadow = true;
      lr.receiveShadow = true;
      group.add(lr);
    }
  }

  // Slight dark inner core behind walls to prevent light leaks between log cylinders
  const coreGeo = track(new THREE.BoxGeometry(W - 0.14, wallH + 0.08, D - 0.14));
  const coreMesh = new THREE.Mesh(coreGeo, darkTimberMat);
  coreMesh.position.y = foundH + wallH * 0.5;
  group.add(coreMesh);

  // 3. Gable Triangular Log Ends (Front +Z and Back -Z... wait: ridge runs along X so gables are on -X/+X!)
  const gableH = 2.65;
  const gableShape = new THREE.Shape();
  gableShape.moveTo(-D * 0.5 - 0.05, 0);
  gableShape.lineTo(D * 0.5 + 0.05, 0);
  gableShape.lineTo(0, gableH);
  gableShape.closePath();

  const gableGeo = track(
    new THREE.ExtrudeGeometry(gableShape, {
      depth: 0.34,
      bevelEnabled: false,
    }),
  );
  gableGeo.rotateY(Math.PI / 2);

  const gableL = new THREE.Mesh(gableGeo, logMat);
  gableL.position.set(-W * 0.5 - 0.17, foundH + wallH - 0.02, 0);
  gableL.castShadow = true;
  gableL.receiveShadow = true;
  group.add(gableL);

  const gableR = new THREE.Mesh(gableGeo, logMat);
  gableR.position.set(W * 0.5 - 0.17, foundH + wallH - 0.02, 0);
  gableR.castShadow = true;
  gableR.receiveShadow = true;
  group.add(gableR);

  // Exposed ridge log & purlin beams protruding gently past gable walls
  const ridgeBeamGeo = track(new THREE.CylinderGeometry(0.16, 0.16, W + 2.05, 10));
  ridgeBeamGeo.rotateZ(Math.PI / 2);
  const ridgeBeam = new THREE.Mesh(ridgeBeamGeo, logMats);
  ridgeBeam.position.set(0, foundH + wallH + gableH - 0.14, 0);
  ridgeBeam.castShadow = true;
  group.add(ridgeBeam);

  const purlinGeo = track(new THREE.CylinderGeometry(0.12, 0.12, W + 1.85, 8));
  purlinGeo.rotateZ(Math.PI / 2);
  for (const side of [-1, 1]) {
    const purlin = new THREE.Mesh(purlinGeo, logMats);
    purlin.position.set(0, foundH + wallH + gableH * 0.46, side * D * 0.28);
    group.add(purlin);
  }

  // 4. Steep Pitched Shake Roof + Thick Pillowy Snow Blanket & Icicles
  const roofPitchLen = Math.hypot(D * 0.5 + 0.85, gableH + 0.18);
  const roofSlopeAngle = Math.atan2(gableH + 0.18, D * 0.5 + 0.85);
  const roofW = W + 1.85;
  const roofSlabGeo = track(new THREE.BoxGeometry(roofW, 0.22, roofPitchLen));
  const snowSlopeGeo = track(new THREE.BoxGeometry(roofW + 0.22, 0.34, roofPitchLen + 0.22));

  // Round off snow roof edges with soft pillow cylinders along eaves & ridge
  const snowEaveGeo = track(new THREE.CylinderGeometry(0.24, 0.24, roofW + 0.22, 12));
  snowEaveGeo.rotateZ(Math.PI / 2);
  const snowRidgeGeo = track(new THREE.CylinderGeometry(0.32, 0.32, roofW + 0.26, 12));
  snowRidgeGeo.rotateZ(Math.PI / 2);
  const icicleGeo = track(new THREE.ConeGeometry(0.032, 0.34, 6));
  const rng = createRng(404);

  for (const side of [-1, 1]) {
    const slopeGroup = new THREE.Group();
    slopeGroup.position.set(0, foundH + wallH + gableH * 0.5, side * (D * 0.25 + 0.42));
    slopeGroup.rotation.x = side * roofSlopeAngle;

    const slab = new THREE.Mesh(roofSlabGeo, roofWoodMat);
    slab.castShadow = true;
    slab.receiveShadow = true;
    slopeGroup.add(slab);

    const snow = new THREE.Mesh(snowSlopeGeo, snowRoofMat);
    snow.position.y = 0.24;
    snow.castShadow = true;
    snow.receiveShadow = true;
    slopeGroup.add(snow);

    // Soft rounded overhanging snow lip at bottom eave
    const lip = new THREE.Mesh(snowEaveGeo, snowRoofMat);
    lip.position.set(0, 0.16, side * (roofPitchLen * 0.5 + 0.04));
    slopeGroup.add(lip);

    // Gentle snow lumps on roof so it feels pillowy, not ruled
    const bumpGeo = track(new THREE.SphereGeometry(0.55, 10, 8));
    for (let b = 0; b < 7; b++) {
      const bm = new THREE.Mesh(bumpGeo, snowRoofMat);
      bm.position.set(
        (b / 6 - 0.5) * (roofW - 1.2) + (rng() - 0.5) * 0.4,
        0.31,
        (rng() - 0.5) * (roofPitchLen - 1.0),
      );
      bm.scale.set(1.5 + rng() * 0.8, 0.26 + rng() * 0.14, 1.1 + rng() * 0.6);
      slopeGroup.add(bm);
    }

    // Delicate icicles dangling beneath the front/back eaves
    for (let i = 0; i < 12; i++) {
      const ic = new THREE.Mesh(icicleGeo, icicleMat);
      ic.rotation.x = Math.PI - side * roofSlopeAngle; // hang straight down vertically
      ic.position.set(
        (rng() - 0.5) * (roofW - 0.8),
        -0.18,
        side * (roofPitchLen * 0.5 - 0.15),
      );
      ic.scale.set(0.8 + rng() * 0.6, 0.6 + rng() * 1.1, 0.8 + rng() * 0.6);
      slopeGroup.add(ic);
    }

    group.add(slopeGroup);
  }

  // Snow crest along the ridge
  const snowRidge = new THREE.Mesh(snowRidgeGeo, snowRoofMat);
  snowRidge.position.set(0, foundH + wallH + gableH + 0.28, 0);
  group.add(snowRidge);

  // 5. Timber Front Porch, Steps, Posts, Braces & Railing (facing +Z toward river & hero camera)
  const porchD = 1.95;
  const porchW = W + 0.4;
  const deckGeo = track(new THREE.BoxGeometry(porchW, 0.16, porchD));
  const deck = new THREE.Mesh(deckGeo, darkTimberMat);
  deck.position.set(0, foundH - 0.02, D * 0.5 + porchD * 0.5);
  deck.castShadow = true;
  deck.receiveShadow = true;
  group.add(deck);

  // Small porch shed awning roof extending over front deck
  const awningLen = porchD + 0.45;
  const awningGeo = track(new THREE.BoxGeometry(porchW + 0.55, 0.15, awningLen));
  const awningSnowGeo = track(new THREE.BoxGeometry(porchW + 0.65, 0.26, awningLen + 0.15));
  const awningGroup = new THREE.Group();
  awningGroup.position.set(0, foundH + wallH - 0.36, D * 0.5 + porchD * 0.52);
  awningGroup.rotation.x = 0.26;
  const awning = new THREE.Mesh(awningGeo, roofWoodMat);
  awning.castShadow = true;
  awning.receiveShadow = true;
  awningGroup.add(awning);
  const awningSnow = new THREE.Mesh(awningSnowGeo, snowRoofMat);
  awningSnow.position.y = 0.18;
  awningGroup.add(awningSnow);
  const awningLip = new THREE.Mesh(
    track(new THREE.CylinderGeometry(0.18, 0.18, porchW + 0.65, 10)).rotateZ(Math.PI / 2),
    snowRoofMat,
  );
  awningLip.position.set(0, 0.12, awningLen * 0.5 + 0.04);
  awningGroup.add(awningLip);
  group.add(awningGroup);

  // Porch posts grounded on stone plinths
  const postGeo = track(new THREE.CylinderGeometry(0.11, 0.12, wallH - 0.35, 8));
  const postXs = [-porchW * 0.46, -1.15, 1.15, porchW * 0.46];
  const braceGeo = track(new THREE.BoxGeometry(0.09, 0.72, 0.09));
  for (const px of postXs) {
    const post = new THREE.Mesh(postGeo, darkTimberMat);
    post.position.set(px, foundH + (wallH - 0.35) * 0.5 - 0.02, D * 0.5 + porchD - 0.18);
    post.castShadow = true;
    group.add(post);

    // Stone pier beneath post into terrain
    const pier = new THREE.Mesh(track(new THREE.BoxGeometry(0.36, foundH + 0.8, 0.36)), stoneMat);
    pier.position.set(px, foundH * 0.5 - 0.42, D * 0.5 + porchD - 0.18);
    group.add(pier);

    // Decorative angled knee brace under porch beam
    const brace = new THREE.Mesh(braceGeo, darkTimberMat);
    brace.position.set(px, foundH + wallH - 0.75, D * 0.5 + porchD - 0.42);
    brace.rotation.x = -0.68;
    group.add(brace);
  }

  // Horizontal porch railings flanking the center steps
  const railGeo = track(new THREE.BoxGeometry(1.78, 0.08, 0.09));
  const snowRailGeo = track(new THREE.CylinderGeometry(0.065, 0.065, 1.72, 8));
  snowRailGeo.rotateZ(Math.PI / 2);
  for (const side of [-1, 1]) {
    const rx = side * 2.02;
    const topR = new THREE.Mesh(railGeo, darkTimberMat);
    topR.position.set(rx, foundH + 0.82, D * 0.5 + porchD - 0.18);
    group.add(topR);
    const botR = new THREE.Mesh(railGeo, darkTimberMat);
    botR.position.set(rx, foundH + 0.28, D * 0.5 + porchD - 0.18);
    group.add(botR);
    const sTop = new THREE.Mesh(snowRailGeo, snowRoofMat);
    sTop.position.set(rx, foundH + 0.88, D * 0.5 + porchD - 0.18);
    group.add(sTop);
  }

  // Front porch steps descending toward the meadow & river
  for (let s = 0; s < 3; s++) {
    const stepGeo = track(new THREE.BoxGeometry(2.1, 0.22, 0.42));
    const step = new THREE.Mesh(stepGeo, darkTimberMat);
    step.position.set(0, foundH - 0.16 - s * 0.23, D * 0.5 + porchD + 0.18 + s * 0.36);
    step.castShadow = true;
    step.receiveShadow = true;
    group.add(step);
  }

  // Flagstone stepping stones curving warmly from the porch steps down into the meadow
  const slabGeo = track(new THREE.CylinderGeometry(0.46, 0.52, 0.14, 7));
  const pathOffsets = [
    [-0.15, 5.75, 1.05],
    [-0.65, 6.75, 0.92],
    [-1.45, 7.65, 1.12],
    [-2.45, 8.55, 0.88],
  ];
  const cosR = Math.cos(CABIN_POS.rotY);
  const sinR = Math.sin(CABIN_POS.rotY);
  for (const [sx, sz, sc] of pathOffsets) {
    const wx = CABIN_POS.x + sx * cosR + sz * sinR;
    const wz = CABIN_POS.z - sx * sinR + sz * cosR;
    const stone = new THREE.Mesh(slabGeo, stoneMat);
    stone.position.set(sx, sampleTerrainHeight(wx, wz) - baseY + 0.02, sz);
    stone.scale.set(sc * 1.15, 1, sc * 0.88);
    stone.rotation.y = sc * 2.3;
    stone.receiveShadow = true;
    group.add(stone);
  }

  // 6. Helper to add a warm glowing mullioned window with frame, shutters, snow sill & soft halo
  const addWindow = (
    x: number,
    y: number,
    z: number,
    rotY: number,
    w: number,
    h: number,
    glowScale = 1.0,
    withShutters = true,
  ) => {
    const wg = new THREE.Group();
    wg.position.set(x, y, z);
    wg.rotation.y = rotY;

    // Outer frame
    const frameDepth = 0.18;
    const border = 0.11;
    const topBar = new THREE.Mesh(track(new THREE.BoxGeometry(w + border * 2, border, frameDepth)), darkTimberMat);
    topBar.position.y = h * 0.5 + border * 0.5;
    wg.add(topBar);
    const botBar = new THREE.Mesh(track(new THREE.BoxGeometry(w + border * 2.4, border * 1.15, frameDepth + 0.08)), darkTimberMat);
    botBar.position.set(0, -h * 0.5 - border * 0.5, 0.04);
    wg.add(botBar);
    const sideBarGeo = track(new THREE.BoxGeometry(border, h + border, frameDepth));
    const lb = new THREE.Mesh(sideBarGeo, darkTimberMat);
    lb.position.x = -w * 0.5 - border * 0.5;
    wg.add(lb);
    const rb = new THREE.Mesh(sideBarGeo, darkTimberMat);
    rb.position.x = w * 0.5 + border * 0.5;
    wg.add(rb);

    // Snow cushion resting on the window sill
    const sillSnow = new THREE.Mesh(
      track(new THREE.CylinderGeometry(0.085, 0.085, w + border * 2.1, 8)).rotateZ(Math.PI / 2),
      snowRoofMat,
    );
    sillSnow.position.set(0, -h * 0.5 + 0.02, 0.09);
    sillSnow.scale.set(1, 0.65, 1.1);
    wg.add(sillSnow);

    // Glowing warm HDR pane
    const pane = new THREE.Mesh(track(new THREE.PlaneGeometry(w, h)), windowGlowMat);
    pane.position.z = 0.02;
    wg.add(pane);

    // Crisp timber mullions dividing the pane into cozy storybook squares
    const vMul = new THREE.Mesh(track(new THREE.BoxGeometry(0.055, h, 0.06)), darkTimberMat);
    vMul.position.z = 0.055;
    wg.add(vMul);
    const hMul = new THREE.Mesh(track(new THREE.BoxGeometry(w, 0.055, 0.06)), darkTimberMat);
    hMul.position.z = 0.055;
    wg.add(hMul);

    if (withShutters) {
      const shGeo = track(new THREE.BoxGeometry(w * 0.34, h + 0.06, 0.06));
      for (const s of [-1, 1]) {
        const sh = new THREE.Mesh(shGeo, darkTimberMat);
        sh.position.set(s * (w * 0.5 + border + w * 0.19), 0, 0.03);
        sh.rotation.y = s * -0.18;
        wg.add(sh);
      }
    }

    // Soft additive amber halo around window so even without multi-pass bloom it glows poetically
    const haloMat = track(
      new THREE.SpriteMaterial({
        map: textures.softGlow,
        color: new THREE.Color(palette.windowGlow),
        transparent: true,
        opacity: 0.42,
        blending: THREE.AdditiveBlending,
        depthWrite: false,
      }),
    );
    const halo = new THREE.Sprite(haloMat);
    halo.position.z = 0.35;
    halo.scale.set(w * 3.1 * glowScale, h * 3.1 * glowScale, 1);
    wg.add(halo);

    group.add(wg);
  };

  // Front windows flanking the door
  addWindow(-1.9, foundH + 1.55, D * 0.5 + 0.14, 0, 1.15, 1.15, 1.1, true);
  addWindow(1.9, foundH + 1.55, D * 0.5 + 0.14, 0, 1.15, 1.15, 1.1, true);

  // Cozy west side windows (facing the river & low evening sun / hero camera!)
  addWindow(-W * 0.5 - 0.14, foundH + 1.52, -0.35, -Math.PI / 2, 1.55, 1.18, 1.22, true);
  // High west gable loft window glowing warmly beneath the snow eaves!
  addWindow(-W * 0.5 - 0.18, foundH + wallH + 0.98, 0, -Math.PI / 2, 0.86, 0.92, 1.05, false);

  // Subtle back window glow
  addWindow(0.8, foundH + 1.55, -D * 0.5 - 0.14, Math.PI, 1.1, 1.05, 0.95, true);

  // 7. Planked Timber Front Door with Arched Frame & Iron Handle
  const doorGroup = new THREE.Group();
  doorGroup.position.set(0, foundH + 1.08, D * 0.5 + 0.12);
  const doorFrame = new THREE.Mesh(track(new THREE.BoxGeometry(1.36, 2.24, 0.2)), darkTimberMat);
  doorGroup.add(doorFrame);
  const doorPanel = new THREE.Mesh(track(new THREE.BoxGeometry(1.06, 2.04, 0.23)), logMat);
  doorPanel.position.y = -0.05;
  doorGroup.add(doorPanel);
  // Tiny warm diamond window in the upper door
  const doorWin = new THREE.Mesh(track(new THREE.PlaneGeometry(0.32, 0.32)), windowGlowMat);
  doorWin.rotation.z = Math.PI / 4;
  doorWin.position.set(0, 0.42, 0.125);
  doorGroup.add(doorWin);
  // Iron ring handle
  const handle = new THREE.Mesh(track(new THREE.TorusGeometry(0.065, 0.018, 8, 14)), ironMat);
  handle.position.set(0.34, -0.1, 0.14);
  doorGroup.add(handle);
  group.add(doorGroup);

  // 8. Hanging Glowing Brass Porch Lantern
  const lanternPos = new THREE.Vector3(-0.98, foundH + 2.22, D * 0.5 + porchD - 0.18);
  const lanternCap = new THREE.Mesh(track(new THREE.ConeGeometry(0.16, 0.12, 6)), ironMat);
  lanternCap.position.set(lanternPos.x, lanternPos.y + 0.14, lanternPos.z);
  group.add(lanternCap);
  const lanternGlass = new THREE.Mesh(track(new THREE.CylinderGeometry(0.09, 0.075, 0.2, 6)), lanternGlassMat);
  lanternGlass.position.copy(lanternPos);
  group.add(lanternGlass);
  const lanternBase = new THREE.Mesh(track(new THREE.CylinderGeometry(0.1, 0.12, 0.06, 6)), ironMat);
  lanternBase.position.set(lanternPos.x, lanternPos.y - 0.12, lanternPos.z);
  group.add(lanternBase);

  const lanternHaloMat = track(
    new THREE.SpriteMaterial({
      map: textures.softGlow,
      color: new THREE.Color(palette.lanternGlow),
      transparent: true,
      opacity: 0.72,
      blending: THREE.AdditiveBlending,
      depthWrite: false,
    }),
  );
  const lanternHalo = new THREE.Sprite(lanternHaloMat);
  lanternHalo.position.copy(lanternPos);
  lanternHalo.scale.set(2.8, 2.8, 1);
  group.add(lanternHalo);

  // Real warm lights pouring from porch lantern & west river-facing window onto snow
  const porchLight = new THREE.PointLight(new THREE.Color(palette.lanternGlow), 16, 17, 1.5);
  porchLight.position.set(lanternPos.x, lanternPos.y - 0.05, lanternPos.z + 0.45);
  group.add(porchLight);

  const sideWinLight = new THREE.PointLight(new THREE.Color(palette.windowGlow), 14, 15, 1.6);
  sideWinLight.position.set(-W * 0.5 - 1.1, foundH + 1.55, -0.35);
  group.add(sideWinLight);

  // 9. Tall Stone River-Cobble Chimney with Cap & Rising Animated Smoke Curl
  const chimX = W * 0.5 - 0.05;
  const chimZ = -0.85;
  const chimBase = new THREE.Mesh(track(new THREE.BoxGeometry(1.38, 3.6, 1.55)), stoneMat);
  chimBase.position.set(chimX + 0.35, 1.65, chimZ);
  chimBase.castShadow = true;
  chimBase.receiveShadow = true;
  group.add(chimBase);

  const chimShaft = new THREE.Mesh(track(new THREE.BoxGeometry(1.06, 4.4, 1.16)), stoneMat);
  chimShaft.position.set(chimX + 0.25, 4.95, chimZ);
  chimShaft.castShadow = true;
  group.add(chimShaft);

  const chimCap = new THREE.Mesh(track(new THREE.BoxGeometry(1.34, 0.16, 1.44)), stoneMat);
  chimCap.position.set(chimX + 0.25, 7.22, chimZ);
  group.add(chimCap);

  const chimSnow = new THREE.Mesh(track(new THREE.BoxGeometry(1.26, 0.16, 1.36)), snowRoofMat);
  chimSnow.position.set(chimX + 0.25, 7.36, chimZ);
  group.add(chimSnow);

  // Animated drifting woodsmoke wisps
  const smokePuffs: SmokePuff[] = [];
  const puffCount = 14;
  for (let i = 0; i < puffCount; i++) {
    const sMat = track(
      new THREE.SpriteMaterial({
        map: textures.smokePuff,
        color: new THREE.Color(palette.smokeColor),
        transparent: true,
        opacity: 0.45,
        depthWrite: false,
      }),
    );
    const sp = new THREE.Sprite(sMat);
    sp.position.set(chimX + 0.25, 7.6, chimZ);
    group.add(sp);
    smokePuffs.push({
      sprite: sp,
      phase: i / puffCount,
      speed: 0.085 + (i % 3) * 0.012,
      driftX: 1.6 + (i % 4) * 0.35,
      driftZ: 0.45 + ((i * 7) % 5) * 0.18,
    });
  }

  // 10. Stacked Split Firewood Rack under the West Eave (supported to terrain)
  const rackBase = new THREE.Mesh(track(new THREE.BoxGeometry(0.66, foundH + 0.35, 1.24)), darkTimberMat);
  rackBase.position.set(-W * 0.5 - 0.52, (foundH + 0.02) * 0.5 - 0.16, 1.55);
  rackBase.castShadow = true;
  rackBase.receiveShadow = true;
  group.add(rackBase);

  const fwLogGeo = track(new THREE.CylinderGeometry(0.085, 0.095, 0.56, 6));
  fwLogGeo.rotateZ(Math.PI / 2);
  for (let row = 0; row < 4; row++) {
    for (let col = 0; col < 6; col++) {
      const l = new THREE.Mesh(fwLogGeo, row % 2 === 0 ? logMat : logEndMat);
      l.position.set(
        -W * 0.5 - 0.52,
        foundH + 0.12 + row * 0.15,
        1.1 + col * 0.18 + (rng() - 0.5) * 0.03,
      );
      group.add(l);
    }
  }
  const fwSnow = new THREE.Mesh(track(new THREE.BoxGeometry(0.56, 0.12, 1.15)), snowRoofMat);
  fwSnow.position.set(-W * 0.5 - 0.52, foundH + 0.72, 1.55);
  group.add(fwSnow);

  // Split-rail wooden fence leading warmly beside the cabin knoll, grounded to terrain
  const fencePostGeo = track(new THREE.CylinderGeometry(0.065, 0.075, 1.35, 6));
  const fenceRailGeo = track(new THREE.CylinderGeometry(0.042, 0.042, 1.0, 6));
  fenceRailGeo.rotateZ(Math.PI / 2);
  const fenceSnowGeo = track(new THREE.CylinderGeometry(0.036, 0.036, 0.96, 6));
  fenceSnowGeo.rotateZ(Math.PI / 2);
  const fencePoints: Array<[number, number]> = [
    [-2.8, 5.4],
    [-4.8, 6.2],
    [-6.6, 7.2],
    [-8.2, 8.6],
  ];
  const fenceGroundY = fencePoints.map(([fx, fz]) => {
    const wx = CABIN_POS.x + fx * cosR + fz * sinR;
    const wz = CABIN_POS.z - fx * sinR + fz * cosR;
    return sampleTerrainHeight(wx, wz) - baseY;
  });
  for (let i = 0; i < fencePoints.length; i++) {
    const [fx, fz] = fencePoints[i];
    const gy = fenceGroundY[i];
    const post = new THREE.Mesh(fencePostGeo, darkTimberMat);
    post.position.set(fx, gy + 0.42, fz);
    post.rotation.z = (rng() - 0.5) * 0.06;
    post.castShadow = true;
    group.add(post);

    if (i < fencePoints.length - 1) {
      const [nx, nz] = fencePoints[i + 1];
      const ngy = fenceGroundY[i + 1];
      const dx = nx - fx;
      const dz = nz - fz;
      const dy = ngy - gy;
      const span = Math.hypot(dx, dz, dy);
      const horizSpan = Math.hypot(dx, dz);
      const mx = (fx + nx) * 0.5;
      const mz = (fz + nz) * 0.5;
      const my = (gy + ngy) * 0.5;
      const yaw = -Math.atan2(dz, dx);
      const pitch = Math.atan2(dy, horizSpan);
      for (const ry of [0.36, 0.78]) {
        const rail = new THREE.Mesh(fenceRailGeo, darkTimberMat);
        rail.position.set(mx, my + ry, mz);
        rail.rotation.set(0, yaw, pitch);
        rail.scale.set(span, 1, 1);
        group.add(rail);
      }
      const railSnow = new THREE.Mesh(fenceSnowGeo, snowRoofMat);
      railSnow.position.set(mx, my + 0.84, mz);
      railSnow.rotation.set(0, yaw, pitch);
      railSnow.scale.set(span, 1, 1);
      group.add(railSnow);
    }
  }

  return {
    group,
    update: (time: number) => {
      // Gentle living hearth flicker on porch light & lantern halo
      const flick = 1 + Math.sin(time * 3.1) * 0.06 + Math.sin(time * 7.3) * 0.03;
      porchLight.intensity = 16 * flick;
      sideWinLight.intensity = 14 * (1 + Math.sin(time * 2.4 + 1.2) * 0.05);
      lanternHalo.scale.set(2.8 * flick, 2.8 * flick, 1);

      // Slowly rising woodsmoke curl
      for (const p of smokePuffs) {
        const t = (p.phase + time * p.speed) % 1;
        const h = t * 9.8;
        const curlX = Math.sin(t * 5.2 + time * 0.5) * 0.48 * t + t * t * p.driftX * 2.4;
        const curlZ = Math.cos(t * 4.1 + time * 0.4) * 0.36 * t + t * p.driftZ * 1.6;
        p.sprite.position.set(chimX + 0.25 + curlX, 7.5 + h, chimZ + curlZ);
        const s = 0.75 + t * 4.2;
        p.sprite.scale.set(s, s * 0.92, 1);
        const mat = p.sprite.material as THREE.SpriteMaterial;
        mat.opacity = Math.sin(t * Math.PI) * (1 - t * 0.35) * 0.42;
      }
    },
    dispose: () => {
      disposables.forEach((d) => d.dispose());
    },
  };
}
