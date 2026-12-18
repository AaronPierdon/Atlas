// ASTROLABE — Story Weaver's star map (Atlas 2.29).
// The world as a sky: places are star systems, people and things orbit where they belong, events burn along the paths
// of time, and wherever much happens a nebula gathers. Three layouts (GALAXY · CHRONOS · WEB), layers, a filter.
// Fed by Atlas over WebView2 messages; a click on a star tells Atlas to open that entry.
import * as THREE from 'three';
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js';
import { EffectComposer } from 'three/examples/jsm/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/examples/jsm/postprocessing/RenderPass.js';
import { UnrealBloomPass } from 'three/examples/jsm/postprocessing/UnrealBloomPass.js';
import { OutputPass } from 'three/examples/jsm/postprocessing/OutputPass.js';
import { CSS2DRenderer, CSS2DObject } from 'three/examples/jsm/renderers/CSS2DRenderer.js';

const host = window.chrome && window.chrome.webview;
const send = m => { try { host && host.postMessage(m); } catch (e) { } };

// ---------------------------------------------------------------- state
let D = null;                       // the data Atlas sent
let Q = 'full';                     // quality: full | balanced | eco | static
let layout = 'galaxy';
const layers = { persona: true, ordo: true, locus: true, relic: true, event: true, bonds: true, paths: true, nebulae: true, labels: true };
let filter = '';
let hovered = -1, selected = -1;
const KINDS = [['persona', 'PERSONAE'], ['ordo', 'ORDINES'], ['locus', 'LOCI'], ['relic', 'RELICS'], ['event', 'CHRONOS']];
const EXTRA = [['bonds', 'BONDS'], ['paths', 'PATHS'], ['nebulae', 'NEBULAE'], ['labels', 'NAMES']];

// ---------------------------------------------------------------- three
const wrap = document.getElementById('sky');
const renderer = new THREE.WebGLRenderer({ antialias: true, powerPreference: 'high-performance' });
renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
renderer.setSize(wrap.clientWidth, wrap.clientHeight);
renderer.toneMapping = THREE.ACESFilmicToneMapping;
wrap.appendChild(renderer.domElement);
const labels = new CSS2DRenderer();
labels.setSize(wrap.clientWidth, wrap.clientHeight);
labels.domElement.className = 'labels';
wrap.appendChild(labels.domElement);

const scene = new THREE.Scene();
const camera = new THREE.PerspectiveCamera(55, wrap.clientWidth / wrap.clientHeight, 1, 20000);
camera.position.set(0, 520, 980);
const controls = new OrbitControls(camera, labels.domElement);
controls.enableDamping = true; controls.dampingFactor = 0.07; controls.minDistance = 40; controls.maxDistance = 5200;
controls.zoomSpeed = 1.1; controls.rotateSpeed = 0.6;
controls.addEventListener('change', () => { if (Q === 'static') draw(); });

let composer = null, bloom = null;
function setupPost() {
  composer = null; bloom = null;
  if (Q === 'eco' || Q === 'static') return;
  composer = new EffectComposer(renderer);
  composer.addPass(new RenderPass(scene, camera));
  bloom = new UnrealBloomPass(new THREE.Vector2(wrap.clientWidth, wrap.clientHeight), Q === 'full' ? 0.95 : 0.65, 0.5, 0.22);
  composer.addPass(bloom);
  composer.addPass(new OutputPass());
}

// a soft round glow, drawn once
function glowTexture(size = 128, hard = 0.18) {
  const c = document.createElement('canvas'); c.width = c.height = size;
  const g = c.getContext('2d'), r = size / 2;
  const grd = g.createRadialGradient(r, r, 0, r, r, r);
  grd.addColorStop(0, 'rgba(255,255,255,1)'); grd.addColorStop(hard, 'rgba(255,255,255,0.85)');
  grd.addColorStop(0.45, 'rgba(255,255,255,0.18)'); grd.addColorStop(1, 'rgba(255,255,255,0)');
  g.fillStyle = grd; g.fillRect(0, 0, size, size);
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t;
}
// a cloud: many soft blobs, seeded so the same place always gets the same cloud
function cloudTexture(seed, size = 256) {
  const c = document.createElement('canvas'); c.width = c.height = size;
  const g = c.getContext('2d'); const rnd = rng(seed);
  for (let i = 0; i < 34; i++) {
    const a = rnd() * Math.PI * 2, d = Math.pow(rnd(), 0.8) * size * 0.32;
    const x = size / 2 + Math.cos(a) * d, y = size / 2 + Math.sin(a) * d, r = size * (0.08 + rnd() * 0.2);
    const grd = g.createRadialGradient(x, y, 0, x, y, r);
    grd.addColorStop(0, `rgba(255,255,255,${0.10 + rnd() * 0.12})`); grd.addColorStop(1, 'rgba(255,255,255,0)');
    g.fillStyle = grd; g.fillRect(0, 0, size, size);
  }
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; return t;
}
const GLOW = glowTexture();

function rng(seed) { let s = (seed >>> 0) || 1; return () => { s ^= s << 13; s ^= s >>> 17; s ^= s << 5; return ((s >>> 0) % 100000) / 100000; }; }
function hash(str) { let h = 2166136261; for (let i = 0; i < str.length; i++) { h ^= str.charCodeAt(i); h = Math.imul(h, 16777619); } return h >>> 0; }
const col = hex => new THREE.Color(hex || '#88ffcc');

// ---------------------------------------------------------------- the sky: background stars + far nebulae
let backdrop = new THREE.Group(); scene.add(backdrop);
function buildBackdrop() {
  scene.remove(backdrop); backdrop = new THREE.Group(); scene.add(backdrop);
  const n = Q === 'full' ? 7000 : Q === 'balanced' ? 3500 : 1400;
  const pos = new Float32Array(n * 3), colr = new Float32Array(n * 3), r = rng(7);
  const tints = [col(D.theme.text), col(D.theme.accent), col(D.theme.select), col(D.theme.warn)];
  for (let i = 0; i < n; i++) {
    const u = r() * 2 - 1, th = r() * Math.PI * 2, rad = 2600 + r() * 3600, s = Math.sqrt(1 - u * u);
    pos[i * 3] = Math.cos(th) * s * rad; pos[i * 3 + 1] = u * rad * 0.7; pos[i * 3 + 2] = Math.sin(th) * s * rad;
    const c = tints[r() < 0.75 ? 0 : 1 + Math.floor(r() * 3)].clone().multiplyScalar(0.35 + r() * 0.65);
    colr[i * 3] = c.r; colr[i * 3 + 1] = c.g; colr[i * 3 + 2] = c.b;
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(pos, 3)); g.setAttribute('color', new THREE.BufferAttribute(colr, 3));
  backdrop.add(new THREE.Points(g, new THREE.PointsMaterial({ size: 7, map: GLOW, vertexColors: true, transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, sizeAttenuation: true })));
  if (Q === 'eco' || Q === 'static') return;
  const far = [D.theme.accent, D.theme.select, D.theme.warn, D.theme.accent];
  far.forEach((c, i) => {
    const m = new THREE.SpriteMaterial({ map: cloudTexture(31 + i * 7), color: col(c), transparent: true, opacity: Q === 'full' ? 0.07 : 0.045, depthWrite: false, blending: THREE.AdditiveBlending });
    const s = new THREE.Sprite(m); const a = i * 1.7 + 0.4;
    s.position.set(Math.cos(a) * 3000, (i % 2 ? 500 : -400), Math.sin(a) * 3000); s.scale.setScalar(3200 + i * 500);
    backdrop.add(s);
  });
}

// ---------------------------------------------------------------- the world
let world = new THREE.Group(); scene.add(world);
let nodes = [];          // { id, name, kind, color, size, target:Vector3, pos:Vector3, deg, label, era, when }
let pointsObj = null, edgesObj = null, nebulaGroup = null;
const byId = new Map();

const KIND_SIZE = { locus: 16, ordo: 13, persona: 11, relic: 8, event: 9, book: 10, chapter: 7, scene: 6, scrap: 5 };

function buildWorld() {
  scene.remove(world); world = new THREE.Group(); scene.add(world);
  nodes = []; byId.clear();
  for (const n of D.nodes) {
    const node = { ...n, pos: new THREE.Vector3(), target: new THREE.Vector3(), deg: 0, vel: new THREE.Vector3() };
    nodes.push(node); byId.set(n.id, node);
  }
  for (const e of D.edges) { const a = byId.get(e.a), b = byId.get(e.b); if (a) a.deg++; if (b) b.deg++; }
  layoutAll(layout, true);

  // stars
  const n = nodes.length;
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(new Float32Array(n * 3), 3));
  g.setAttribute('color', new THREE.BufferAttribute(new Float32Array(n * 3), 3));
  g.setAttribute('size', new THREE.BufferAttribute(new Float32Array(n), 1));
  g.setAttribute('lit', new THREE.BufferAttribute(new Float32Array(n), 1));
  const mat = new THREE.ShaderMaterial({
    uniforms: { map: { value: GLOW }, time: { value: 0 }, scale: { value: renderer.getPixelRatio() * wrap.clientHeight / 2 } },
    vertexShader: `
      attribute float size; attribute float lit; attribute vec3 color; varying vec3 vC; varying float vL; uniform float time; uniform float scale;
      void main(){ vC = color; vL = lit; vec4 mv = modelViewMatrix * vec4(position,1.0);
        float tw = 1.0 + 0.08 * sin(time * 2.0 + position.x * 0.05 + position.z * 0.03);
        gl_PointSize = size * tw * (1.0 + lit * 0.9) * scale / -mv.z; gl_Position = projectionMatrix * mv; }`,
    fragmentShader: `
      uniform sampler2D map; varying vec3 vC; varying float vL;
      void main(){ vec4 t = texture2D(map, gl_PointCoord); float a = t.a * (0.25 + 0.75 * clamp(vL + 0.35, 0.0, 1.0));
        vec3 c = mix(vC, vec3(1.0), t.r * t.r * 0.55 * (0.6 + vL)); gl_FragColor = vec4(c * (0.8 + vL), a); }`,
    transparent: true, depthWrite: false, blending: THREE.AdditiveBlending,
  });
  pointsObj = new THREE.Points(g, mat); world.add(pointsObj);

  // bonds and paths: arcs
  const segs = 10, m = D.edges.length;
  const eg = new THREE.BufferGeometry();
  eg.setAttribute('position', new THREE.BufferAttribute(new Float32Array(m * segs * 2 * 3), 3));
  eg.setAttribute('color', new THREE.BufferAttribute(new Float32Array(m * segs * 2 * 3), 3));
  edgesObj = new THREE.LineSegments(eg, new THREE.LineBasicMaterial({ vertexColors: true, transparent: true, opacity: 0.55, depthWrite: false, blending: THREE.AdditiveBlending }));
  world.add(edgesObj);

  // nebulae where much happens
  nebulaGroup = new THREE.Group(); world.add(nebulaGroup);
  buildNebulae();

  // names
  for (const node of nodes) {
    const div = document.createElement('div'); div.className = 'nm k-' + node.kind; div.textContent = node.name;
    div.style.color = node.color;
    div.addEventListener('pointerdown', ev => { ev.stopPropagation(); });
    div.addEventListener('click', ev => { ev.stopPropagation(); pick(nodes.indexOf(node), true); });
    const o = new CSS2DObject(div); o.center.set(-0.12, 0.5); node.label = o; world.add(o);
  }
  sync(true);
}

function buildNebulae() {
  nebulaGroup.clear();
  if (Q === 'static' && nodes.length > 400) return;
  for (const node of nodes) {
    if (node.kind !== 'locus' && node.kind !== 'ordo') continue;
    if (['realm', 'dimension', 'galaxy'].includes(node.type)) continue;   // containers: their places carry the clouds
    const anchored = nodes.filter(x => x.anchor === node.id).length * 1.5 + node.deg * 0.5;
    if (anchored < 3) continue;
    const blobs = Q === 'full' ? 3 : 1, r = rng(hash(node.id));
    for (let i = 0; i < blobs; i++) {
      const m = new THREE.SpriteMaterial({ map: cloudTexture(hash(node.id) + i), color: col(node.color), transparent: true, opacity: Math.min(0.16, 0.035 + anchored * 0.008), depthWrite: false, blending: THREE.AdditiveBlending });
      const s = new THREE.Sprite(m); s.userData = { op: m.opacity, node, off: new THREE.Vector3((r() - .5) * 40, (r() - .5) * 20, (r() - .5) * 40), spin: (r() - .5) * 0.05 };
      s.scale.setScalar(140 + Math.min(anchored, 30) * 22 * (0.7 + r() * 0.6));
      m.rotation = r() * Math.PI * 2;
      nebulaGroup.add(s);
    }
  }
}

// ---------------------------------------------------------------- layouts
function layoutAll(which, snap) {
  layout = which;
  const R = rng(99);
  const H = id => rng(hash(id));
  if (which === 'galaxy') {
    // places as a tree of star systems: a place's reach grows with everything inside it; containers that hold one
    // thing (a realm around a universe around an existence) sit close, so the eye goes to where things happen
    const loci = nodes.filter(n => n.kind === 'locus');
    const kids = p => loci.filter(n => n.within === p.id && n !== p);
    const anchoredTo = new Map(); nodes.forEach(n => { if (n.anchor) anchoredTo.set(n.anchor, (anchoredTo.get(n.anchor) || 0) + 1); });
    const sizeMemo = new Map();
    const size = (p, guard = 0) => { if (sizeMemo.has(p.id)) return sizeMemo.get(p.id); if (guard > 30) return 1; const v = 1 + (anchoredTo.get(p.id) || 0) * 0.6 + kids(p).reduce((s, c) => s + size(c, guard + 1), 0); sizeMemo.set(p.id, v); return v; };
    const CONTAINER = new Set(['realm', 'dimension', 'galaxy', 'void']);
    const roots = loci.filter(n => !n.within || !byId.get(n.within));
    roots.forEach((n, i) => {
      const a = i * 2.399963, r = roots.length === 1 ? 0 : 420 + 260 * Math.sqrt(i) + 30 * Math.sqrt(size(n));
      n.target.set(Math.cos(a) * r, (H(n.id)() - .5) * 140, Math.sin(a) * r);
    });
    const seen = new Set();
    const place = (p, depth) => {
      if (seen.has(p.id)) return; seen.add(p.id);
      const ks = kids(p).sort((a, b) => size(b) - size(a));
      ks.forEach((c, i) => {
        const h = H(c.id);
        const a = (i / ks.length) * Math.PI * 2 + depth * 0.9 + h() * 0.4;
        const tight = ks.length === 1 && CONTAINER.has(c.type);
        const r = tight ? 50 : 150 + 75 * Math.sqrt(size(c)) + 25 * ks.length;
        c.target.set(p.target.x + Math.cos(a) * r, p.target.y + (h() - .5) * (tight ? 30 : 160), p.target.z + Math.sin(a) * r);
        place(c, depth + 1);
      });
    };
    roots.forEach(r => place(r, 1));
    // the rest gather around their anchor on a sphere (golden spiral), or drift in the outer halo
    const order = ['ordo', 'persona', 'relic', 'event', 'book', 'chapter', 'scene', 'scrap'];
    const slot = new Map();
    for (const k of order) {
      nodes.filter(n => n.kind === k).forEach(n => {
        const a = byId.get(n.anchor); const h = H(n.id);
        if (a && a !== n) {
          const count = anchoredTo.get(a.id) || 1, i = slot.get(a.id) || 0; slot.set(a.id, i + 1);
          const ring = (k === 'event' ? 120 : k === 'persona' ? 85 : 65) + 18 * Math.sqrt(count);
          const y = 1 - 2 * (i + 0.5) / count, rad = Math.sqrt(1 - y * y), th = i * 2.399963 + h();
          n.target.set(a.target.x + Math.cos(th) * rad * ring, a.target.y + y * ring * 0.6, a.target.z + Math.sin(th) * rad * ring);
        } else {
          const ang = h() * Math.PI * 2, rr = 1300 + h() * 500 + (k === 'event' ? 200 : 0);
          n.target.set(Math.cos(ang) * rr, (h() - .5) * 300, Math.sin(ang) * rr);
        }
      });
    }
  } else if (which === 'chronos') {
    // time runs left to right along a slow helix; people float at the middle of their lives, places below
    const ev = nodes.filter(n => n.when !== null && n.when !== undefined);
    let t0 = Math.min(...ev.map(n => n.when), ...(D.eras || []).map(e => e.from)), t1 = Math.max(...ev.map(n => n.when), ...(D.eras || []).map(e => e.to));
    if (!isFinite(t0)) { t0 = 0; t1 = 100; } if (t1 - t0 < 1) { t0 -= 5; t1 += 5; }
    const X = t => -900 + 1800 * (t - t0) / (t1 - t0);
    nodes.forEach(n => {
      const h = H(n.id);
      if (n.kind === 'event') { const a = (n.when - t0) / (t1 - t0) * Math.PI * 6; n.target.set(X(n.when), Math.cos(a) * 70, Math.sin(a) * 70); return; }
      const mine = D.edges.filter(e => e.a === n.id || e.b === n.id).map(e => byId.get(e.a === n.id ? e.b : e.a)).filter(x => x && x.kind === 'event');
      const tm = mine.length ? mine.reduce((s, x) => s + x.when, 0) / mine.length : t0 + (t1 - t0) * h();
      const band = n.kind === 'persona' ? 210 : n.kind === 'ordo' ? 320 : n.kind === 'locus' ? -230 : n.kind === 'relic' ? -330 : 420;
      n.target.set(X(tm) + (h() - .5) * 40, band + (h() - .5) * 90, (h() - .5) * 260);
    });
  } else {
    // the web: a force layout (bonds pull, everything repels)
    nodes.forEach(n => { const h = H(n.id); n.target.set((h() - .5) * 800, (h() - .5) * 500, (h() - .5) * 800); });
    const idx = new Map(nodes.map((n, i) => [n.id, i]));
    const E = D.edges.map(e => [idx.get(e.a), idx.get(e.b), e.w || 0.5]).filter(e => e[0] !== undefined && e[1] !== undefined);
    const P = nodes.map(n => n.target), N = P.length, it = N > 600 ? 120 : 260;
    const f = new Array(N).fill(0).map(() => new THREE.Vector3());
    for (let k = 0; k < it; k++) {
      f.forEach(v => v.set(0, 0, 0));
      for (let i = 0; i < N; i++) for (let j = i + 1; j < N; j++) {
        const d = P[i].clone().sub(P[j]); let l2 = d.lengthSq() + 25; const s = 9000 / l2; d.normalize().multiplyScalar(s);
        f[i].add(d); f[j].sub(d);
      }
      for (const [a, b, w] of E) { const d = P[b].clone().sub(P[a]); const l = d.length(); const s = (l - 90) * 0.02 * (0.5 + w); d.normalize().multiplyScalar(s); f[a].add(d); f[b].sub(d); }
      const cool = 1 - k / it;
      for (let i = 0; i < N; i++) { f[i].add(P[i].clone().multiplyScalar(-0.004)); f[i].clampLength(0, 30 * cool + 1); P[i].add(f[i]); }
    }
  }
  if (snap) nodes.forEach(n => n.pos.copy(n.target));
  flyHome();
}

function flyHome() {
  if (!nodes.length) return;
  // the home view frames where things are (the outer halo of the unplaced is left for zooming out)
  const core = layout === 'galaxy' ? nodes.filter(n => n.kind === 'locus' || byId.get(n.anchor)) : nodes;
  const box = new THREE.Box3(); (core.length ? core : nodes).forEach(n => box.expandByPoint(n.target));
  const c = box.getCenter(new THREE.Vector3()), size = box.getSize(new THREE.Vector3()).length();
  flyTo(c, Math.max(260, size * 0.62));
}
let fly = null;
function flyTo(target, dist) {
  const dir = camera.position.clone().sub(controls.target).normalize();
  if (dir.lengthSq() < 0.1 || Math.abs(dir.y) < 0.25) dir.set(0, 0.62, 1).normalize();
  fly = { t: 0, from: controls.target.clone(), to: target.clone(), cfrom: camera.position.clone(), cto: target.clone().add(dir.multiplyScalar(dist)) };
}

// ---------------------------------------------------------------- per frame: positions, colours, visibility
function visible(n) {
  if (layers[n.kind] === false) return false;
  if (!(n.kind in layers) && !layers.event) return false;
  return true;
}
function matches(n) { return !filter || n.name.toLowerCase().includes(filter) || (n.tags || '').toLowerCase().includes(filter); }

function sync(force) {
  if (!pointsObj) return;
  const pos = pointsObj.geometry.attributes.position, colr = pointsObj.geometry.attributes.color, size = pointsObj.geometry.attributes.size, lit = pointsObj.geometry.attributes.lit;
  const focus = selected >= 0 ? nodes[selected] : null;
  const near = new Set();
  if (focus) { near.add(focus.id); D.edges.forEach(e => { if (e.a === focus.id) near.add(e.b); if (e.b === focus.id) near.add(e.a); }); }
  nodes.forEach((n, i) => {
    pos.setXYZ(i, n.pos.x, n.pos.y, n.pos.z);
    const on = visible(n), m = matches(n), inFocus = !focus || near.has(n.id);
    const c = col(n.color); const dim = !on ? 0 : (m && inFocus ? 1 : 0.18);
    colr.setXYZ(i, c.r * dim, c.g * dim, c.b * dim);
    const base = (KIND_SIZE[n.kind] || 7) * (0.7 + Math.min(n.deg, 12) * 0.06) * (0.6 + (n.weight ?? 0.5) * 0.8);
    size.setX(i, on ? base * 6 * (Q === 'eco' || Q === 'static' ? 1.25 : 1) : 0);
    lit.setX(i, i === hovered || i === selected ? 1 : (filter && m ? 0.6 : 0));
    if (n.label) {
      const show = on && layers.labels && (m || i === hovered) && inFocus && (n.kind === 'locus' || n.kind === 'ordo' || n.kind === 'persona' || i === hovered || i === selected || (filter && m) || (focus && near.has(n.id)) || nodes.length < 25);
      n.label.visible = show; n.label.position.copy(n.pos);
      n.label.element.classList.toggle('hot', i === hovered || i === selected);
    }
  });
  pos.needsUpdate = colr.needsUpdate = size.needsUpdate = lit.needsUpdate = true;
  pointsObj.geometry.computeBoundingSphere();

  // edges as arcs (bonds: persona/ordo ties; paths: everything with an event)
  const ep = edgesObj.geometry.attributes.position, ec = edgesObj.geometry.attributes.color; const segs = 10;
  let k = 0;
  const tmp = new THREE.Vector3();
  D.edges.forEach(e => {
    const a = byId.get(e.a), b = byId.get(e.b);
    const isPath = a && b && (a.kind === 'event' || b.kind === 'event');
    const on = a && b && visible(a) && visible(b) && (isPath ? layers.paths : layers.bonds);
    const hl = focus && (e.a === focus.id || e.b === focus.id);
    const f = !on ? 0 : focus ? (hl ? 1 : 0.06) : (filter ? (matches(a) || matches(b) ? 0.8 : 0.08) : (isPath ? 0.28 : 0.55) * (0.4 + (e.w ?? 0.5)));
    const ca = col(e.color || (a && a.color)), cb = col(e.color || (b && b.color));
    const mid = a && b ? a.pos.clone().add(b.pos).multiplyScalar(0.5) : tmp;
    if (a && b) mid.y += a.pos.distanceTo(b.pos) * 0.16;
    for (let s = 0; s < segs; s++) {
      for (const tt of [s / segs, (s + 1) / segs]) {
        if (a && b) {
          const u = 1 - tt; const x = u * u * a.pos.x + 2 * u * tt * mid.x + tt * tt * b.pos.x;
          const y = u * u * a.pos.y + 2 * u * tt * mid.y + tt * tt * b.pos.y; const z = u * u * a.pos.z + 2 * u * tt * mid.z + tt * tt * b.pos.z;
          ep.setXYZ(k, x, y, z);
          const glow = f * (0.55 + 0.45 * Math.sin(Math.PI * tt));
          ec.setXYZ(k, (ca.r * (1 - tt) + cb.r * tt) * glow, (ca.g * (1 - tt) + cb.g * tt) * glow, (ca.b * (1 - tt) + cb.b * tt) * glow);
        } else { ep.setXYZ(k, 0, 0, 0); ec.setXYZ(k, 0, 0, 0); }
        k++;
      }
    }
  });
  ep.needsUpdate = ec.needsUpdate = true;
  edgesObj.geometry.computeBoundingSphere();
  nebulaGroup.visible = layers.nebulae;
  const nebK = layout === 'galaxy' ? 1 : 0.45;
  nebulaGroup.children.forEach(s => { s.position.copy(s.userData.node.pos).add(s.userData.off); s.visible = visible(s.userData.node); s.material.opacity = s.userData.op * nebK; });
}

// ---------------------------------------------------------------- picking
const ray = new THREE.Raycaster(); const mouse = new THREE.Vector2();
function hit(ev) {
  if (!pointsObj) return -1;
  const r = renderer.domElement.getBoundingClientRect();
  mouse.x = ((ev.clientX - r.left) / r.width) * 2 - 1; mouse.y = -((ev.clientY - r.top) / r.height) * 2 + 1;
  ray.setFromCamera(mouse, camera);
  const d = camera.position.distanceTo(controls.target);
  ray.params.Points.threshold = Math.max(4, d * 0.012);
  const hits = ray.intersectObject(pointsObj).filter(h => visible(nodes[h.index]));
  if (!hits.length) return -1;
  hits.sort((a, b) => a.distanceToRay - b.distanceToRay || a.distance - b.distance);
  return hits[0].index;
}
let downAt = null;
labels.domElement.addEventListener('pointerdown', ev => { downAt = { x: ev.clientX, y: ev.clientY }; });
labels.domElement.addEventListener('pointermove', ev => {
  const h = hit(ev); if (h !== hovered) { hovered = h; card(h >= 0 ? nodes[h] : (selected >= 0 ? nodes[selected] : null)); sync(); if (Q === 'static') draw(); }
  labels.domElement.style.cursor = h >= 0 ? 'pointer' : 'grab';
});
labels.domElement.addEventListener('pointerup', ev => {
  if (!downAt || Math.hypot(ev.clientX - downAt.x, ev.clientY - downAt.y) > 4) return;
  const h = hit(ev); pick(h, false);
});
labels.domElement.addEventListener('dblclick', ev => { const h = hit(ev); if (h >= 0) send({ type: 'open', id: nodes[h].id }); });
function pick(i, open) {
  if (i < 0) { selected = -1; card(null); sync(); if (Q === 'static') draw(); return; }
  selected = i; const n = nodes[i];
  card(n); sync();
  flyTo(n.pos, Math.max(160, camera.position.distanceTo(controls.target) * 0.55));
  if (open) send({ type: 'open', id: n.id });
}

// ---------------------------------------------------------------- the info card
const cardEl = document.getElementById('card');
function card(n) {
  if (!n) { cardEl.classList.remove('on'); return; }
  const links = D.edges.filter(e => e.a === n.id || e.b === n.id).map(e => ({ e, o: byId.get(e.a === n.id ? e.b : e.a) })).filter(x => x.o);
  cardEl.innerHTML = `<div class="k" style="color:${n.color}">${n.kind.toUpperCase()}${n.era ? ' · ' + esc(n.era) : ''}${n.when !== null && n.when !== undefined ? ' · ' + n.when : ''}</div>
    <div class="t">${esc(n.name)}</div><div class="b">${esc(n.blurb || '')}</div>
    <div class="ls">${links.slice(0, 10).map(x => `<span class="l" data-id="${esc(x.o.id)}" style="border-color:${x.o.color};color:${x.o.color}">${esc(x.e.type || '')} · ${esc(x.o.name)}</span>`).join('')}${links.length > 10 ? `<span class="more">+${links.length - 10}</span>` : ''}</div>
    <div class="go" data-open="${esc(n.id)}">OPEN IN THE WEAVER  ↗</div>`;
  cardEl.classList.add('on');
  cardEl.querySelectorAll('.l').forEach(el => el.onclick = () => { const i = nodes.findIndex(x => x.id === el.dataset.id); if (i >= 0) pick(i, false); });
  cardEl.querySelector('.go').onclick = () => send({ type: 'open', id: n.id });
}
const esc = s => String(s).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));

// ---------------------------------------------------------------- the deck (layouts, layers, filter)
function buildDeck() {
  const lay = document.getElementById('layouts'); lay.innerHTML = '';
  for (const [id, label, tip] of [['galaxy', 'GALAXY', 'places as star systems; who and what orbit where they belong'], ['chronos', 'CHRONOS', 'time left to right; lives float over their years'], ['web', 'WEB', 'only the ties: bonds pull, the rest drifts apart']]) {
    const b = document.createElement('div'); b.className = 'btn' + (layout === id ? ' on' : ''); b.textContent = label; b.title = tip;
    b.onclick = () => { send({ type: 'layout', id }); layoutAll(id, Q === 'static' || Q === 'eco'); buildDeck(); sync(); if (Q === 'static') draw(); };
    lay.appendChild(b);
  }
  const ly = document.getElementById('layers'); ly.innerHTML = '';
  for (const [id, label] of [...KINDS, ...EXTRA]) {
    const count = KINDS.some(k => k[0] === id) ? nodes.filter(n => n.kind === id).length : null;
    const b = document.createElement('div'); b.className = 'chip' + (layers[id] ? ' on' : '');
    b.innerHTML = `<i></i>${label}${count !== null ? `<em>${count}</em>` : ''}`;
    b.onclick = () => { layers[id] = !layers[id]; buildDeck(); sync(); if (Q === 'static') draw(); };
    ly.appendChild(b);
  }
}
const findBox = document.getElementById('find');
findBox.addEventListener('input', () => {
  filter = findBox.value.trim().toLowerCase(); sync(); if (Q === 'static') draw();
});
findBox.addEventListener('keydown', ev => {
  if (ev.key === 'Enter') { const i = nodes.findIndex(n => visible(n) && matches(n)); if (i >= 0) pick(i, false); }
  if (ev.key === 'Escape') { findBox.value = ''; filter = ''; pick(-1); }
});
document.getElementById('home').onclick = () => { pick(-1); flyHome(); };
window.addEventListener('keydown', ev => { if (ev.key === 'Escape' && document.activeElement !== findBox) { pick(-1); } });

// ---------------------------------------------------------------- theme
function applyTheme(t) {
  const r = document.documentElement.style;
  for (const [k, v] of Object.entries(t)) if (typeof v === 'string') r.setProperty('--' + k, v);
  renderer.setClearColor(col(t.bg), 1);
  scene.fog = new THREE.FogExp2(col(t.bg), 0.00012);
}

// ---------------------------------------------------------------- loop
const clock = new THREE.Clock(); let raf = 0;
function draw() {
  if (composer) composer.render(); else renderer.render(scene, camera);
  labels.render(scene, camera);
}
function frame() {
  raf = requestAnimationFrame(frame);
  const dt = Math.min(0.05, clock.getDelta()), t = clock.elapsedTime;
  let moving = false;
  for (const n of nodes) { const d = n.target.clone().sub(n.pos); if (d.lengthSq() > 0.01) { n.pos.add(d.multiplyScalar(Math.min(1, dt * 3.2))); moving = true; } }
  if (fly) {
    fly.t = Math.min(1, fly.t + dt * 1.4); const e = 1 - Math.pow(1 - fly.t, 3);
    controls.target.lerpVectors(fly.from, fly.to, e); camera.position.lerpVectors(fly.cfrom, fly.cto, e);
    if (fly.t >= 1) fly = null;
  }
  if (moving || fly) sync();
  if (Q === 'full') {
    world.rotation.y += dt * 0.012;
    backdrop.rotation.y -= dt * 0.004;
    nebulaGroup && nebulaGroup.children.forEach(s => { s.material.rotation += s.userData.spin * dt; });
  }
  if (pointsObj) pointsObj.material.uniforms.time.value = Q === 'full' ? t : 0;
  controls.update();
  draw();
  if (Q === 'static' && !moving && !fly) { cancelAnimationFrame(raf); raf = 0; }
}
function wake() { if (!raf) { clock.getDelta(); raf = requestAnimationFrame(frame); } }
controls.addEventListener('start', wake);

window.addEventListener('resize', () => {
  const w = wrap.clientWidth, h = wrap.clientHeight;
  camera.aspect = w / h; camera.updateProjectionMatrix();
  renderer.setSize(w, h); labels.setSize(w, h);
  if (composer) composer.setSize(w, h);
  if (pointsObj) pointsObj.material.uniforms.scale.value = renderer.getPixelRatio() * h / 2;
  draw();
});

// ---------------------------------------------------------------- messages from Atlas
function receive(m) {
  if (!m) return;
  if (m.type === 'data') {
    D = m; Q = m.quality || 'full';
    document.body.className = 'q-' + Q;
    applyTheme(m.theme);
    if (m.layout) layout = m.layout;
    setupPost(); buildBackdrop(); buildWorld(); buildDeck();
    document.getElementById('title').textContent = (m.title || '').toUpperCase();
    document.getElementById('stats').textContent = `${nodes.length} STARS  ·  ${D.edges.length} THREADS`;
    wake();
  } else if (m.type === 'focus') {
    const i = nodes.findIndex(n => n.id === m.id); if (i >= 0) { pick(i, false); wake(); }
  }
}
if (host) host.addEventListener('message', ev => receive(ev.data));
window.astrolabe = { receive };
send({ type: 'ready' });
