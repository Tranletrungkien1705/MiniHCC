// A customer service hall in the morning sun. One counter per kind of waiting work, one visitor in line per case, a split-flap board with the true number.
// data: [{ label, value }]  up to 6 visitors are drawn per counter, the board always shows the full count.
import {
  BoxGeometry, BufferAttribute, CapsuleGeometry, Color, CylinderGeometry, DoubleSide, Fog, Group, InstancedMesh, LatheGeometry, Mesh, MeshBasicMaterial, MeshPhysicalMaterial, MeshStandardMaterial, Object3D, PlaneGeometry, SphereGeometry, TorusGeometry, Vector2,
} from 'three';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
import { RoundedBoxGeometry } from 'three/examples/jsm/geometries/RoundedBoxGeometry.js';
import { box, clamp, noise, normalsOf, paint, pixels, rnd } from './stage.js';

const N = 5; const LINE = 6; const FACE = '"Roboto Slab Variable", Georgia, serif';
const flat = (l) => mergeGeometries(l.map((g) => (g.index ? g.toNonIndexed() : g))); const round = (w, h, d, r, x, y, z) => new RoundedBoxGeometry(w, h, d, 2, r).translate(x, y, z);
const cyl = (a, b, h, x, y, z, n = 20) => new CylinderGeometry(a, b, h, n).translate(x, y, z);

function terrazzo() {
  const a = noise(512, 5, 4);
  return paint(512, 512, (g, w, h) => {
    const im = g.createImageData(w, h); for (let i = 0; i < w * h; i++) { const k = 0.93 + a[i] * 0.14; im.data.set([229 * k, 218 * k, 196 * k, 255], i * 4); } g.putImageData(im, 0, 0);
    for (let i = 0; i < 1500; i++) { g.fillStyle = ['#b9a27a', '#8d7f63', '#f5efe0', '#c2b28f', '#6d6452', '#d8c08a'][(rnd() * 6) | 0]; g.globalAlpha = 0.35 + rnd() * 0.5; const s = 1 + rnd() * 4; g.beginPath(); g.ellipse(rnd() * w, rnd() * h, s, s * (0.4 + rnd() * 0.6), rnd() * 3, 0, 7); g.fill(); }
    g.globalAlpha = 1; g.fillStyle = '#a58b45'; g.fillRect(0, 0, w, 3); g.fillRect(0, 0, 3, h);
  }, { repeat: [9, 7] });
}
function stone() { const a = noise(256, 3, 5); const b = noise(256, 24, 2); return pixels(256, (i, x, y) => { const band = Math.sin((y / 256) * 20 + a[i] * 9) * 0.045; const k = 0.9 + a[i] * 0.16 + band + (b[i] > 0.66 ? -0.1 : 0); return [236 * k, 224 * k, 199 * k]; }, { repeat: [2, 2] }); }
function walnut() { const a = noise(256, 4, 4); return pixels(256, (i, x, y) => { const k = 0.72 + a[i] * 0.32 + Math.sin(x * 0.32 + a[i] * 16) * 0.07; return [132 * k, 88 * k, 48 * k]; }); }
function street() { // what you see through the glass: trees, houses and early light
  return paint(1024, 512, (g, w, h) => {
    const s = g.createLinearGradient(0, 0, 0, h); s.addColorStop(0, '#bfe0f2'); s.addColorStop(0.45, '#fdf3d5'); s.addColorStop(1, '#f6e3b0'); g.fillStyle = s; g.fillRect(0, 0, w, h);
    for (let x = 0; x < w; x += 70 + rnd() * 40) { const bh = 150 + rnd() * 190; g.fillStyle = ['#efd9ae', '#e9c99a', '#f4e6c8', '#dfc7a4'][(rnd() * 4) | 0]; g.fillRect(x, h - bh, 88, bh); g.fillStyle = 'rgba(120,96,60,.35)'; for (let a = x + 12; a < x + 78; a += 22) for (let b = h - bh + 16; b < h - 70; b += 34) g.fillRect(a, b, 11, 18); }
    for (let t = 0; t < 15; t++) { const cx = rnd() * w; const cy = h * (0.5 + rnd() * 0.2); g.fillStyle = '#6b5132'; g.fillRect(cx - 4, cy, 8, h); for (let k = 0; k < 130; k++) { g.fillStyle = ['#8fae58', '#a9c26a', '#718f42', '#c6d489'][(rnd() * 4) | 0]; g.globalAlpha = 0.65; const r = 9 + rnd() * 17; const an = rnd() * 6.3; const d = Math.sqrt(rnd()) * 66; g.beginPath(); g.arc(cx + Math.cos(an) * d, cy - 20 + Math.sin(an) * d * 0.8, r, 0, 7); g.fill(); } g.globalAlpha = 1; }
  });
}
const DIGITS = ' 0123456789'; // one strip of flap faces
const strip = () => paint(11 * 128, 192, (g) => { for (let i = 0; i < 11; i++) { const s = g.createLinearGradient(0, 0, 0, 192); s.addColorStop(0, '#38321f'); s.addColorStop(0.49, '#2a2517'); s.addColorStop(0.5, '#1b180f'); s.addColorStop(1, '#2c271a'); g.fillStyle = s; g.fillRect(i * 128, 0, 128, 192); g.fillStyle = '#fff4cf'; g.font = `600 158px ${FACE}`; g.textAlign = 'center'; g.textBaseline = 'middle'; g.fillText(DIGITS[i], i * 128 + 64, 104); g.fillStyle = 'rgba(0,0,0,.75)'; g.fillRect(i * 128, 94, 128, 4); } });

export function build({ scene, key, lamp, redraw }) {
  scene.fog = new Fog('#f7ebca', 24, 52); scene.environmentIntensity = 0.62; key.color.set('#ffe6ae'); key.intensity = 3.1; key.position.set(7.5, 11, -7.5); key.target.position.set(-0.5, 0, 2); scene.add(key.target); Object.assign(key.shadow.camera, { left: -11, right: 11, top: 10, bottom: -9 }); key.shadow.mapSize.set(2048, 2048); key.shadow.radius = 4;
  const mesh = (geo, mat, parent = scene, cast = true) => { const m = new Mesh(geo, mat); m.castShadow = cast; m.receiveShadow = true; parent.add(m); return m; };
  const std = (color, roughness = 0.6, more = {}) => new MeshStandardMaterial({ color, roughness, ...more }); const grain = normalsOf(noise(256, 30, 3), 256, 1.3, { repeat: [3, 3] });
  const wall = std('#ffffff', 0.85, { map: stone(), normalMap: grain }); const brass = std('#c49a3c', 0.26, { metalness: 0.92 }); const olive = std('#5c4c00', 0.38, { metalness: 0.08 }); const wood = std('#ffffff', 0.5, { map: walnut() }); const top = std('#f6efdf', 0.16, { metalness: 0.04 }); const dark = std('#2b2618', 0.5, { metalness: 0.3 }); const leaf = std('#6f8f3f', 0.85); const clay = std('#b9764a', 0.8);
  const glass = new MeshPhysicalMaterial({ color: '#fffbe8', roughness: 0.04, transparent: true, opacity: 0.16, depthWrite: false, side: DoubleSide });

  mesh(new PlaneGeometry(40, 28).rotateX(-Math.PI / 2).translate(0, 0, 4), std('#ffffff', 0.2, { map: terrazzo(), metalness: 0.05 }), scene, false);
  mesh(new PlaneGeometry(34, 13).translate(0, 5.4, -9), new MeshBasicMaterial({ map: street(), fog: false }), scene, false);
  // glass front: stone pillars, brass bars, a sliding door in the middle
  const Z = -4.2; const pillars = []; for (const x of [-10.4, -6.6, -2.35, 2.35, 6.6, 10.4]) pillars.push(round(0.72, 8.4, 0.72, 0.05, x, 4.2, Z), round(0.98, 0.34, 0.98, 0.06, x, 0.17, Z), round(0.98, 0.28, 0.98, 0.06, x, 6.5, Z)); mesh(flat([...pillars, round(24, 1.8, 0.8, 0.05, 0, 7.6, Z)]), wall);
  const bars = []; for (const [a, b] of [[-10, -7], [-6.2, -2.75], [2.75, 6.2], [7, 10]]) { for (let k = 0; k <= 3; k++) bars.push(box(0.07, 6.4, 0.09, a + ((b - a) * k) / 3, 3.3, Z)); for (const y of [0.25, 2.5, 4.6]) bars.push(box(b - a, 0.08, 0.09, (a + b) / 2, y, Z)); } bars.push(box(4, 0.12, 0.12, 0, 4.75, Z), box(0.07, 1.7, 0.09, 0, 5.6, Z), box(0.07, 1.7, 0.09, -1, 5.6, Z), box(0.07, 1.7, 0.09, 1, 5.6, Z)); mesh(flat(bars), brass);
  const leafGeo = flat([box(0.08, 4.6, 0.08, -0.94, 2.35, 0), box(0.08, 4.6, 0.08, 0.94, 2.35, 0), box(1.9, 0.1, 0.08, 0, 4.6, 0), box(1.9, 0.16, 0.08, 0, 0.1, 0), cyl(0.03, 0.03, 1.3, 0.72, 1.7, 0.09)]); const doors = [-1, 1].map((s) => { const g = new Group(); g.position.set(s, 0, Z + 0.12); scene.add(g); mesh(s < 0 ? leafGeo : leafGeo.clone().rotateY(Math.PI), brass, g); mesh(new PlaneGeometry(1.8, 4.4).translate(0, 2.35, 0), glass, g, false); return g; });
  // light that falls through the windows, and dust in it
  const beam = paint(64, 256, (g) => { const s = g.createLinearGradient(0, 0, 0, 256); s.addColorStop(0, 'rgba(255,240,190,.5)'); s.addColorStop(1, 'rgba(255,240,190,0)'); g.fillStyle = s; g.fillRect(0, 0, 64, 256); }); const beams = [-4.5, 0, 4.5].map((x) => { const m = mesh(new PlaneGeometry(2.6, 11).rotateX(0.95).translate(x - 1.6, 2.9, -0.6), new MeshBasicMaterial({ map: beam, transparent: true, opacity: 0.34, depthWrite: false, side: DoubleSide, fog: false }), scene, false); m.rotation.y = -0.2; return m; });
  const dust = new InstancedMesh(new SphereGeometry(0.018, 6, 4), new MeshBasicMaterial({ color: '#fff3c4', transparent: true, opacity: 0.75 }), 46); scene.add(dust); const motes = Array.from({ length: 46 }, () => [rnd() * 14 - 7, rnd() * 5, rnd() * 6 - 3, rnd() * 9]);
  // plants and a clock
  for (const x of [-8.5, 8.5]) { const pot = new Group(); pot.position.set(x, 0, -2.6); scene.add(pot); mesh(new LatheGeometry([[0, 0], [0.4, 0], [0.56, 0.8], [0.62, 0.86], [0.5, 0.86]].map(([a, b]) => new Vector2(a, b)), 28), clay, pot); mesh(flat(Array.from({ length: 34 }, (_, k) => new SphereGeometry(0.2, 8, 6).scale(0.34, 2.6 + (k % 3) * 0.6, 1).translate(0, 0.62, 0).rotateX(0.12 + rnd() * 0.85).rotateY(k * 2.4).translate(0, 0.86, 0))), leaf, pot); }
  const clock = new Group(); clock.position.set(0, 7.55, Z + 0.46); scene.add(clock); mesh(new TorusGeometry(0.56, 0.06, 12, 44), brass, clock); mesh(cyl(0.55, 0.55, 0.05, 0, 0, 0, 40).rotateX(Math.PI / 2), std('#fffaf0', 0.5), clock); const hands = [[0.05, 0.3], [0.035, 0.46]].map(([w, h]) => mesh(box(w, h, 0.03, 0, h / 2 - 0.05, 0.06), dark, clock, false));

  const faces = strip(); const tileMat = new MeshBasicMaterial({ map: faces, toneMapped: false }); const hidden = new MeshBasicMaterial({ visible: false }); const o = new Object3D(); const c = new Color();
  const coats = ['#9a7b1c', '#f0e8d6', '#49627a', '#b75f45', '#6e7f4a', '#2f3a46', '#d4a861', '#8a5a6b']; const skins = ['#e6b992', '#d79f78', '#f0c9a6'];
  const coat = flat([new LatheGeometry([[0, 0.42], [0.2, 0.42], [0.18, 0.75], [0.15, 0.95], [0.2, 1.16], [0.15, 1.27], [0, 1.31]].map(([a, b]) => new Vector2(a, b)), 20).scale(1.08, 1, 0.74), new CapsuleGeometry(0.05, 0.42, 4, 10).rotateZ(0.12).translate(-0.24, 0.98, 0.02), new CapsuleGeometry(0.05, 0.42, 4, 10).rotateZ(-0.12).translate(0.24, 0.98, 0.02)]);
  const legs = flat([new CapsuleGeometry(0.065, 0.36, 4, 10).translate(-0.09, 0.25, 0), new CapsuleGeometry(0.065, 0.36, 4, 10).translate(0.09, 0.25, 0), round(0.12, 0.07, 0.22, 0.03, -0.09, 0.035, -0.04), round(0.12, 0.07, 0.22, 0.03, 0.09, 0.035, -0.04)]); const face = new SphereGeometry(0.125, 20, 14).scale(0.92, 1.1, 1).translate(0, 1.46, 0); const hair = new SphereGeometry(0.135, 20, 12, 0, Math.PI * 2, 0, 1.75).scale(0.96, 1.08, 1.02).translate(0, 1.49, 0.018);
  const inst = (geo, mat, g) => { const m = new InstancedMesh(geo, mat, LINE); m.castShadow = true; m.receiveShadow = true; g.add(m); return m; };
  const desk = flat([round(1.72, 0.94, 0.62, 0.07, 0, 0.47, 0)]); const slats = flat(Array.from({ length: 13 }, (_, k) => box(0.05, 0.7, 0.04, -0.75 + k * 0.125, 0.48, 0.32))); const posts = flat([-0.62, 0.62].flatMap((x) => [0.95, 2.4].flatMap((z) => [cyl(0.03, 0.03, 0.86, x, 0.45, z, 12), cyl(0.15, 0.17, 0.04, x, 0.02, z, 22), new SphereGeometry(0.055, 12, 8).translate(x, 0.9, z)])));
  const rope = flat([-0.62, 0.62].flatMap((x) => Array.from({ length: 12 }, (_, k) => { const u = (k + 0.5) / 12; const sag = Math.sin(u * Math.PI); const slope = Math.cos(u * Math.PI) * 0.62; return new CapsuleGeometry(0.026, 0.1, 3, 8).rotateX(Math.PI / 2 + slope * 0.72).translate(x, 0.82 - sag * 0.24, 0.95 + u * 1.45); })));
  const counters = Array.from({ length: N }, (_, i) => {
    const s = i - 2; const g = new Group(); g.userData.i = i; g.position.set(s * 2.42, 0, -1.5 + s * s * 0.3); g.rotation.y = -s * 0.13; scene.add(g);
    mesh(desk, wood, g); mesh(slats, olive, g); mesh(flat([round(1.9, 0.07, 0.8, 0.03, 0, 0.97, 0.02), round(0.7, 0.045, 0.3, 0.02, 0.38, 1.03, 0.16)]), top, g); mesh(flat([box(1.74, 0.07, 0.64, 0, 0.06, 0), round(0.36, 0.26, 0.03, 0.01, -0.45, 1.24, -0.06), box(0.05, 0.12, 0.05, -0.45, 1.06, -0.08)]), dark, g); mesh(posts, brass, g); mesh(rope, std('#7d2f2a', 0.8), g); const bell = mesh(flat([new SphereGeometry(0.08, 18, 10, 0, 7, 0, 1.6).translate(0.72, 1.02, 0.22), cyl(0.014, 0.014, 0.04, 0.72, 1.11, 0.22, 8)]), brass, g); mesh(box(2.2, 3.7, 3.6, 0, 1.85, 1.1), hidden, g, false);
    const clerk = new Group(); clerk.position.set(0.05, 0.06, -0.62); clerk.rotation.y = Math.PI; g.add(clerk); mesh(coat, olive, clerk); mesh(face, std(skins[i % 3], 0.6), clerk); mesh(hair, std('#2c211a', 0.9), clerk); mesh(box(0.1, 0.16, 0.02, 0, 1.16, -0.16), std('#fff8e6', 0.6), clerk, false); const arm = new Group(); arm.position.set(-0.24, 1.18, 0); clerk.add(arm); mesh(flat([new CapsuleGeometry(0.047, 0.3, 4, 10).translate(0, 0.2, 0), new SphereGeometry(0.055, 12, 8).translate(0, 0.41, 0)]), std(skins[i % 3], 0.6), arm);
    const plate = new Group(); plate.position.set(0, 3.02, -0.1); g.add(plate); mesh(flat([round(2.12, 1.36, 0.16, 0.05, 0, 0, 0)]), dark, plate); mesh(flat([box(0.03, 2.4, 0.03, -0.8, 1.88, 0), box(0.03, 2.4, 0.03, 0.8, 1.88, 0), box(2.14, 0.05, 0.18, 0, 0.7, 0), box(2.14, 0.05, 0.18, 0, -0.7, 0)]), brass, plate);
    const tiles = [0, 1, 2].map((k) => { const m = mesh(new PlaneGeometry(0.58, 0.8), tileMat, plate, false); m.position.set((k - 1) * 0.63, 0.2, 0.09); return m; }); const print = paint(512, 104, () => {}); mesh(new PlaneGeometry(2.0, 0.406).translate(0, -0.44, 0.09), new MeshBasicMaterial({ map: print, toneMapped: false }), plate, false);
    const crowd = { coat: inst(coat, std('#ffffff', 0.85, { normalMap: grain }), g), legs: inst(legs, std('#3a3a40', 0.85), g), face: inst(face, std('#ffffff', 0.62), g), hair: inst(hair, std('#ffffff', 0.92), g) };
    for (let k = 0; k < LINE; k++) { crowd.coat.setColorAt(k, c.set(coats[(k * 3 + i * 2) % 8])); crowd.legs.setColorAt(k, c.set(['#34363d', '#5a4c3a', '#46546b'][(k + i) % 3])); crowd.face.setColorAt(k, c.set(skins[(k + i) % 3])); crowd.hair.setColorAt(k, c.set(['#2b211b', '#4a3526', '#191615', '#8a8580'][(k * 2 + i) % 4])); }
    const glow = lamp(0, 2.2, 0.6, 2.6, '#ffdf8a', g); return { g, plate, tiles, print, clerk, arm, bell, crowd, glow, shown: '', text: '  0', want: 0, pop: 0, flip: [9, 9, 9], phase: rnd() * 9 };
  });

  const setTile = (m, ch) => { const k = DIGITS.indexOf(ch); const a = k / 11 + 0.0006; const b = (k + 1) / 11 - 0.0006; m.geometry.setAttribute('uv', new BufferAttribute(new Float32Array([a, 1, b, 1, a, 0, b, 0]), 2)); };
  const write = (f, d) => { const g = f.print.image.getContext('2d'); g.fillStyle = '#2b2618'; g.fillRect(0, 0, 512, 104); g.fillStyle = '#ffe9ad'; g.textAlign = 'center'; g.textBaseline = 'middle'; let px = 64; do { g.font = `500 ${px}px ${FACE}`; px -= 2; } while (g.measureText(d.label).width > 484 && px > 28); g.fillText(d.label, 256, 50); f.print.needsUpdate = true; };
  let door = 0; let nudge = 3;

  return {
    eye: [0, 6.6, 15.2], look: [0, 2.05, -0.6], fov: 33, aspect: 1.44, sway: 1, hot: counters.map((f) => f.g),
    setData(list = []) { counters.forEach((f, i) => { const d = (list || [])[i]; f.plate.visible = Boolean(d); f.want = d ? Math.min(LINE, d.value) : 0; f.text = d ? (d.value > 999 ? '999' : String(d.value).padStart(3, ' ')) : '   '; f.shown = '   '; f.tiles.forEach((m) => setTile(m, ' ')); f.flip = [9, 9, 9]; if (d) write(f, d); }); },
    update(t, dt, { open, mouse }) {
      const e = 1 - Math.pow(0.87, dt); const step = dt / 60; if ((nudge -= step) < 0) { nudge = 2.4 + rnd() * 2; const f = counters[(rnd() * N) | 0]; f.flip[2] = 0; }
      const want = Math.max(0, Math.sin(t * 0.55)) > 0.35 ? 1 : 0; door += (want - door) * (1 - Math.pow(0.955, dt)); doors[0].position.x = -1 - door * 1.15; doors[1].position.x = 1 + door * 1.15;
      const now = new Date(); hands[0].rotation.z = -((now.getHours() % 12) + now.getMinutes() / 60) * (Math.PI / 6); hands[1].rotation.z = -(now.getMinutes() + now.getSeconds() / 60) * (Math.PI / 30);
      beams.forEach((m, i) => { m.material.opacity = 0.26 + Math.sin(t * 0.4 + i * 2) * 0.08; }); motes.forEach(([x, y, z, p], i) => { o.position.set(x + Math.sin(t * 0.2 + p) * 0.6, (y + t * 0.05 + p) % 5, z + Math.cos(t * 0.17 + p) * 0.5); o.rotation.set(0, 0, 0); o.scale.setScalar(0.6 + Math.sin(t + p) * 0.35); o.updateMatrix(); dust.setMatrixAt(i, o.matrix); }); dust.instanceMatrix.needsUpdate = true;
      counters.forEach((f, i) => {
        const on = open === i; f.pop += ((on ? 1 : 0) - f.pop) * e; f.plate.position.z = -0.1 + f.pop * 0.45; f.plate.scale.setScalar(1 + f.pop * 0.08); f.plate.rotation.z = Math.sin(t * 0.7 + f.phase) * 0.008; f.glow.material.opacity = 0.1 + f.pop * 0.45;
        f.tiles.forEach((m, k) => { const at = t - 0.5 - i * 0.16 - k * 0.12; const goal = f.text[k]; if (f.shown[k] !== goal && at > 0) { const spin = clamp(at * 13, 0, 12) | 0; const ch = spin >= 12 || goal === ' ' ? goal : DIGITS[1 + ((spin + k * 3) % 10)]; if (ch !== f.last?.[k]) { setTile(m, ch); f.last = Object.assign(f.last || {}, { [k]: ch }); } if (ch === goal && (spin >= 12 || goal === ' ')) f.shown = f.shown.slice(0, k) + goal + f.shown.slice(k + 1); m.scale.y = 0.35 + 0.65 * Math.abs(Math.cos(at * 20)); return; } if (f.flip[k] < 1) { f.flip[k] += step * 3.2; m.scale.y = Math.max(0.06, Math.abs(Math.cos(clamp(f.flip[k], 0, 1) * Math.PI))); } else m.scale.y = 1; });
        f.arm.rotation.set(on ? -0.15 : -2.2, 0, on ? 0.35 + Math.sin(t * 9) * 0.35 : 0.15); f.arm.rotation.x = on ? -0.1 : 2.35 + Math.sin(t * 2.2 + f.phase) * 0.12; f.clerk.rotation.y = Math.PI + Math.sin(t * 0.6 + f.phase) * 0.2;
        const n = Math.min(f.want, Math.floor(clamp((t - 0.7 - i * 0.12) * 5, 0, f.want))); const { crowd } = f;
        for (let k = 0; k < LINE; k++) { const sway = Math.sin(t * 0.8 + k * 1.9 + f.phase); const z = 0.98 + k * 0.62; o.position.set(sway * 0.035 + (k % 2 ? 0.07 : -0.06), Math.abs(Math.sin(t * 1.1 + k + f.phase)) * 0.012, z); o.rotation.set(0, sway * 0.12 + ((k * 7 + i) % 5 === 0 ? 0.5 : 0), sway * 0.012); o.scale.setScalar(k < n ? 0.94 + ((k * 5 + i * 3) % 5) * 0.03 : 0.0001); o.updateMatrix(); crowd.coat.setMatrixAt(k, o.matrix); crowd.legs.setMatrixAt(k, o.matrix); o.rotation.y += sway * 0.3 + mouse.x * 0.25 + f.pop * 0.4 * (k % 2 ? 1 : -1); o.updateMatrix(); crowd.face.setMatrixAt(k, o.matrix); crowd.hair.setMatrixAt(k, o.matrix); }
        for (const m of Object.values(crowd)) m.instanceMatrix.needsUpdate = true;
      }); redraw();
    },
  };
}
