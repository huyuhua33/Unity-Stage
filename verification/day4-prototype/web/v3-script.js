(() => {
const ROOMS = /*ROOMS*/;
// Jimmy and the Day 3 props, downscaled from the Unity project's own art (Assets/Art/Characters/Protagonist, Assets/Art/Day3/Objects)
const SPR_SRC = /*SPRITES*/;
const SPR = {};
for (const [k, v] of Object.entries(SPR_SRC)) SPR[k] = Array.isArray(v) ? v.map(src => Object.assign(new Image(), { src })) : Object.assign(new Image(), { src: v });
const ready = i => i && i.complete && i.naturalWidth;

const T = 40, ROWS = 18, VW = 1280, H = ROWS * T, U = 64; // 1 Unity unit = 64 px; VW = what the screen shows
let COLS = 32, W = COLS * T, camX = 0; // a room can be wider than the screen; the camera follows Jimmy
const P = { w: 44, h: 72, run: 5.78125 * U, jump: 10.3125 * U, fart: 8.75 * U, g: 31.25 * U, fallMul: 1.5, cutMul: 2.4, maxFall: 16 * U };
const BODY = { w: 84, h: 22 };
// tier-2 launch: a short hit-stop on contact, then Jimmy is thrown; the direction is whatever you are holding
const LAUNCH = { speed: 1150, lowG: 0.4, lowT: 0.35, stop: 0.1, stopScale: 0.05, cool: 0.5, steer: 900, dashDrag: 1700 };
const GUARD = { w: 40, h: 100, speed: 120 }, CHAIR = { w: 40, h: 44, speed: 110 };
const BELT = 160, CART = 120, CARRY_DECAY = 500;
const SLIDE = { acc: 700, max: 480 };            // wine puddle: speeds up only the way you push, cannot brake
const CRATE = { wait: 0.45, back: 2.5 };         // cardboard box: gives way under you, comes back
const SHUT = { open: 1.4, closed: 0.9, warn: 0.4 };
const SIGN = { warn: 0.3 };
const TRAIN = { h: 120, warn: 1.2 };             // a train runs the whole width of the room on its rail
const TRASH = { w: 36, h: 40, speed: 150 };      // drunk: the bin grows legs
const worldDelay = 3;
// the metro line runs along the bottom of every room (rail on row 17, trains fill rows 14-16). trains only run from 4-11 on (room.line);
// they keep a day-wide clock, so a train that leaves one room on the right is the one that comes into the next room on the left.
const METRO = { rail: 17, len: 1100, speed: 900, period: 4.5, dir: 1 };
let dayT = 0, pan = null, shot = false, camFix = null; // shot: drawing the map for the art team (no player, no HUD)

const cv = document.getElementById("game"), cx = cv.getContext("2d");
const keys = new Set(), pressed = new Set();
const GAME_KEYS = ["KeyA","KeyD","ArrowLeft","ArrowRight","ArrowUp","ArrowDown","KeyW","KeyS","Space","KeyJ","KeyK","KeyR","KeyP","KeyN","KeyB","Enter","Escape"];
let started = false, auto = null;
addEventListener("keydown", e => {
  if (!GAME_KEYS.includes(e.code)) return;
  if (started) e.preventDefault();
  if (auto && e.code !== "KeyP" && e.code !== "KeyR") return;
  if (!keys.has(e.code)) pressed.add(e.code); keys.add(e.code);
});
addEventListener("keyup", e => keys.delete(e.code));
addEventListener("blur", () => keys.clear());
const cover = document.getElementById("cover");
cover.addEventListener("click", () => { started = true; cover.hidden = true; cv.focus(); });
cv.addEventListener("pointerdown", () => cv.focus());
addEventListener("visibilitychange", () => keys.clear());

// ---------- touch controls (phones): an 8-way stick for move / aim, and buttons that press the same keys as the keyboard
let isTouch = typeof matchMedia === "function" && matchMedia("(pointer: coarse)").matches;
const tDown = c => { if (!started || (auto && c !== "KeyP" && c !== "KeyR")) return; if (!keys.has(c)) pressed.add(c); keys.add(c); };
const tUp = c => keys.delete(c);
addEventListener("touchstart", () => { isTouch = true; document.body.classList.add("touch"); }, { passive: true, once: true });
(document.querySelectorAll ? [...document.querySelectorAll("[data-key]")] : []).forEach(b => {
  const c = b.dataset.key, on = e => { e.preventDefault(); try { b.setPointerCapture(e.pointerId); } catch (_) {} b.classList.add("on"); tDown(c); }, off = () => { b.classList.remove("on"); tUp(c); };
  b.addEventListener("pointerdown", on); ["pointerup", "pointercancel", "lostpointercapture"].forEach(n => b.addEventListener(n, off));
  b.addEventListener("contextmenu", e => e.preventDefault());
});
{ const st = document.getElementById("stick"), knob = st && st.firstElementChild; let id = null;
  const dirs = { l: "ArrowLeft", r: "ArrowRight", u: "ArrowUp", d: "ArrowDown" };
  const set = (dx, dy) => { // horizontal from a small push; up / down only from a clear push (up also jumps, like W on the keyboard)
    const rad = st.clientWidth / 2, x = dx / rad, y = dy / rad, want = { l: x < -0.3, r: x > 0.3, u: y < -0.55 && -y > Math.abs(x) * 0.7, d: y > 0.55 && y > Math.abs(x) * 0.7 };
    for (const k in dirs) want[k] ? tDown(dirs[k]) : tUp(dirs[k]);
    const m = Math.min(1, Math.hypot(x, y)) / (Math.hypot(x, y) || 1); knob.style.transform = `translate(${x * m * rad * 0.6}px, ${y * m * rad * 0.6}px)`;
  };
  const at = e => { const r = st.getBoundingClientRect(); set(e.clientX - r.left - r.width / 2, e.clientY - r.top - r.height / 2); };
  if (st) {
    st.addEventListener("pointerdown", e => { e.preventDefault(); id = e.pointerId; try { st.setPointerCapture(id); } catch (_) {} at(e); });
    st.addEventListener("pointermove", e => { if (e.pointerId === id) at(e); });
    ["pointerup", "pointercancel", "lostpointercapture"].forEach(n => st.addEventListener(n, e => { if (e.pointerId !== id) return; id = null; set(0, 0); }));
  }
}

// ---------- state
let talk = null, seen = new Set(), loads = 0, room, ri = 0, grid, pl, bottles, bodies, guards, carts, crates, signs, drinks, trash, trashCells, trains, grade, world, changes, clock, anchor, toast, toastT, roomT, best = {}, finished, puffs, suppressed, stop, shake, lastTimes = {}, held = false, sensSolid = new Set(), got = {};
function load(i, msg, keep) {
  if (i === 0 && (!room || ri !== i || finished)) {
    for (const key in bossCk) delete bossCk[key];
    seen.clear();
  }
  ri = i; room = ROOMS[i]; room.broken = new Set();
  grid = room.tiles.map(r => [...r]); COLS = grid[0].length; W = COLS * T;
  bottles = []; guards = []; carts = []; signs = []; drinks = []; trash = []; crates = new Map(); let spawn;
  grid.forEach((row, r) => row.forEach((c, x) => {
    const px = (x + 0.5) * T, py = (r + 1) * T;
    if (c === "D") bottles.push({ x: px, y: py, taken: false, holds: false, armed: false, inside: false });
    else if (c === "P") spawn = { x: px, y: py };
    else if (c === "R" || c === "r") guards.push({ x: px, y: py, dir: room.guardDir || -1, vy: 0, alive: true, t: 0, kind: c === "R" ? GUARD : CHAIR });
    else if (c === "M") { if (x === 0 || row[x - 1] !== "M") { let n = 0; while (row[x + n] === "M") n++; carts.push({ x: x * T, y: r * T, w: n * T, v: (room.cart || CART) * (room.cartDir || 1) }); } }
    else if (c === "L") signs.push({ x: px, y: r * T, s: "idle", t: 0, vy: 0 });
    else if (c === "*") drinks.push({ x: px, y: py - 14, s: "free" });
    else if (c === "B") trash.push({ x: px, y: py, mode: "box", dir: room.trashDir || -1, vy: 0, hop: 0 });
    else return;
    row[x] = ".";
  }));
  trains = (room.trains || []).map(o => ({ ...o, n: Math.floor((o.offset || 0) / o.period), pass: null }));
  if (room.line) { // this room's stretch of the line: its clock is shifted by how far down the line the room is
    const L = { ...METRO, ...(room.line === true ? {} : room.line), global: true, roof: room.line.roof !== false };
    L.offset = (ROOMS.slice(0, i).filter(o => !o.boss).length * VW) / L.speed; trains.push(L);
    const ph = (((dayT + L.offset) % L.period) + L.period) % L.period; L.n = Math.floor((dayT + L.offset) / L.period);
    if (ph * L.speed < W + L.len) L.pass = { dir: L.dir, x: -L.len + ph * L.speed }; else L.pass = null; // a train already under way
  }
  boss = makeBoss();
  pl = { x: spawn.x, y: spawn.y, vx: 0, vy: 0, face: 1, ground: false, coyote: 0, buffer: 0, cut: false, noCut: false, animT: 0, drinkT: 0, fartT: 0, landT: 0, launch: null, carry: 0, on: null, slide: null };
  if (keep && !auto) { pl.x = P.w / 2 + 1; pl.y = keep.y; pl.vx = keep.vx; pl.vy = keep.vy; pl.face = keep.face; pl.launch = keep.launch; pl.carry = keep.carry; pl.ground = keep.ground; } // walked in from the last room (auto-play always starts a room from P, where its route begins)
  // a retry starts at P, which every room puts at its left entrance
  if (boss && boss.ph > 0) { pl.x = Math.floor(boss.x / VW) * VW + 100; pl.y = room.roof * T; } // died in a later car: start there
  if (room.chase && boss.c1 === "chase") {
    pl.x = CHASE.safe + 60; pl.y = room.roof * T;
  }
  if (room.climb) { pl.x = room.climb * T; pl.y = 15 * T + 30; pl.vy = -760; pl.noCut = true; pl.climbing = true; } // climbs up out of the 3-20 shaft
  bodies = []; grade = 0; world = 0; changes = []; clock = 0; anchor = null; roomT = 0; finished = false; puffs = []; suppressed = new Set(); stop = null; shake = { t: 0, m: 0 };
  held = false; sensSolid = new Set(); trashCells = new Set(); syncTrash(); updateSensors(); got[room.id] = got[room.id] || 0;
  if (auto) { auto.i = 0; auto.t = 0; auto.fly = null; auto.hop = 0; keys.clear(); const pa = PLANS[room.id] && PLANS[room.id].phaseAt; if (pa && boss) auto.i = pa[boss.fin ? boss.phases.length : boss.ph] || 0; } // a boss retry starts that car's part of the route
  if (auto && room.chase && boss.c1 === "chase") auto.i = PLANS[room.id].c1.chase;
  loads++;
  updateBrief(); say(msg || (i === 0 ? "第四天　天快亮了" : ""));
}
function restart(msg) { load(ri, msg); }
let lastDie = null;
function die(msg) { lastDie = { msg, x: Math.round(pl.x), y: Math.round(pl.y), t: roomT, launch: !!pl.launch }; restart(msg + "，重來這間"); }
function say(m) { toast = m; toastT = m ? 2 : 0; }
function quake(t, m) { if (m >= shake.m || shake.t <= 0) shake = { t, m }; }

// ---------- tiles
const key = (x, r) => x + "," + r;
const raw = (x, r) => (r < 0 || r >= ROWS || x < 0 || x >= COLS) ? (r < 0 ? "#" : ".") : room.broken.has(key(x, r)) ? "." : grid[r][x];
const drunkCh = (x, r) => room.drunk && r >= 0 && r < ROWS && x >= 0 && x < COLS ? room.drunk[r][x] : ".";
function shutPhase(x) {
  const s = room.shutter || {}, open = s.open ?? SHUT.open, closed = s.closed ?? SHUT.closed, cyc = open + closed;
  const off = (s.offs && s.offs[x] !== undefined) ? s.offs[x] : (s.offset || 0);
  const ph = (((roomT + off) % cyc) + cyc) % cyc; return { closed: ph >= open, warn: ph >= open - SHUT.warn && ph < open, k: ph >= open ? Math.min(1, (ph - open) / 0.15) : 0 };
}
// what is at a cell right now: drunk overlay '#' adds ground while drunk, '=' adds a route-map ledge while drunk, '_' takes it away while drunk
function ch(x, r) {
  const d = drunkCh(x, r), k = key(x, r);
  if (room.broken.has(k)) return "."; // smashed for good, in both worlds
  if (world > 0 && d === "#" && !suppressed.has(k)) return "#";
  if (world > 0 && SWAP.includes(d) && !(SOLID.includes(d) && suppressed.has(k))) return d; // drunk, this cell turns into something else
  if (world > 0 && d === "=") return "=";
  if (world > 0 && d === "_") return ".";
  const c = raw(x, r);
  if (c === "椅" || c === "架") return "=";
  if (c === "台") return "#";
  if (c === "言") return boss.broadcast.lit ? "=" : ".";
  if (c === "G" || c === "g") return sensSolid.has(k) ? c : "."; // sensor door / bridge
  if (c === "C") return crates.get(k)?.gone ? "." : "C";
  if (c === "Z") return shutPhase(x).closed ? "Z" : ".";
  if (c === "." && trashCells.has(k)) return "B";
  return c;
}
const SOLID = "#X><SGgCZB~";
// drunk-layer letters that swap a cell for another thing in the drunk world: glass, wine puddle, belts, sofa, wooden board, cardboard box, shelf
const SWAP = "^~><SXC";
const solid = (x, r) => SOLID.includes(ch(x, r));
function oneWayTop(box, prevBottom) {
  for (let r = Math.floor(box.t / T); r <= Math.floor((box.b - 0.01) / T); r++)
    for (let x = Math.floor(box.l / T); x <= Math.floor((box.r - 0.01) / T); x++)
      if (ch(x, r) === "=") { const top = r * T; if (prevBottom <= top + 0.5 && box.b >= top) return top; }
  return null;
}
const overlap = (a, b) => a.l < b.r && a.r > b.l && a.t < b.b && a.b > b.t;
const pBox = () => ({ l: pl.x - P.w / 2, r: pl.x + P.w / 2, t: pl.y - P.h, b: pl.y });
const bBox = b => ({ l: b.x - BODY.w / 2, r: b.x + BODY.w / 2, t: b.y - BODY.h, b: b.y });
const gBox = g => ({ l: g.x - g.kind.w / 2, r: g.x + g.kind.w / 2, t: g.y - g.kind.h, b: g.y });
const tBox = (x, r) => ({ l: x * T, r: x * T + T, t: r * T, b: r * T + T });
const mBox = t => ({ l: t.x - TRASH.w / 2, r: t.x + TRASH.w / 2, t: t.y - TRASH.h, b: t.y });
const trBox = tr => tr.pass && { l: tr.pass.x, r: tr.pass.x + tr.len, t: tr.rail * T - TRAIN.h, b: tr.rail * T };
function hitsSolid(box) {
  for (let r = Math.floor(box.t / T); r <= Math.floor((box.b - 0.01) / T); r++)
    for (let x = Math.floor(box.l / T); x <= Math.floor((box.r - 0.01) / T); x++) if (solid(x, r)) return { x, r, c: ch(x, r) };
  return null;
}
// sensor zones (H): held by Jimmy, a settled body, a guard or a bin monster. A door (G) is a wall until held; a bridge (g) only exists while held.
// neither turns solid on top of Jimmy: it waits until he has stepped out
function updateSensors() {
  const boxes = [pBox(), ...bodies.map(bBox), ...guards.filter(g => g.alive).map(gBox), ...trash.filter(t => !t.dead).map(mBox)];
  held = false;
  grid.forEach((row, r) => row.forEach((c, x) => { if (c === "H" && boxes.some(b => overlap(b, tBox(x, r)))) held = true; }));
  const pb = pBox();
  grid.forEach((row, r) => row.forEach((c, x) => {
    if (c !== "G" && c !== "g") return;
    const k = key(x, r), want = c === "G" ? !held : held;
    if (!want) sensSolid.delete(k); else if (!sensSolid.has(k) && !overlap(pb, tBox(x, r))) sensSolid.add(k);
  }));
}
const floorUnder = (x, y) => ch(Math.floor(x / T), Math.floor((y + 1) / T));
function each(c, fn) { grid.forEach((row, r) => row.forEach((k, x) => { if (k === c && !room.broken.has(key(x, r))) fn(x, r); })); }
function onGlass(box) {
  let found = false;
  for (let r = Math.max(0, Math.floor(box.t / T)); r <= Math.min(ROWS - 1, Math.floor(box.b / T)); r++) for (let x = Math.max(0, Math.floor(box.l / T)); x <= Math.min(COLS - 1, Math.floor(box.r / T)); x++) if (ch(x, r) === "^" && !room.broken.has(key(x, r))) { if (overlap(box, { l: x * T + 12, r: x * T + T - 12, t: r * T + T - 24, b: r * T + T })) found = true; }
  if (false) each("^", (x, r) => { if (overlap(box, { l: x * T + 12, r: x * T + T - 12, t: r * T + T - 24, b: r * T + T })) found = true; });
  return found;
}

// ---------- grade and world
function setGrade(g) { if (g === grade) return; grade = g; changes.push({ at: clock + worldDelay, g }); }
function tickWorld(dt) {
  clock += dt;
  while (changes.length && changes[0].at <= clock) {
    world = changes.shift().g;
    if (world > 0) { // drunk ground never appears inside the character; it waits until he steps out
      suppressed = new Set(); const b = pBox();
      for (let r = 0; r < ROWS; r++) for (let x = 0; x < COLS; x++) if ((drunkCh(x, r) === "#" || (SWAP.includes(drunkCh(x, r)) && SOLID.includes(drunkCh(x, r)))) && overlap(b, tBox(x, r))) suppressed.add(key(x, r));
    }
  }
  if (suppressed.size) { const b = pBox(); for (const k of [...suppressed]) { const [x, r] = k.split(",").map(Number); if (!overlap(b, tBox(x, r))) suppressed.delete(k); } }
}

// ---------- bodies
function warpTo(b) { puffs.push({ x: pl.x, y: pl.y - 36, t: 0.3 }); pl.x = b.x; pl.y = b.y; pl.vx = pl.vy = 0; pl.carry = 0; pl.slide = null; pl.launch = null; b.inside = false; puffs.push({ x: pl.x, y: pl.y - 36, t: 0.3 });
  if (hitsSolid(pBox())) for (const [dx, dy] of [[0, 8], [0, 16], [0, 24], [0, 32], [-12, 0], [12, 0], [-24, 0], [24, 0], [-12, 16], [12, 16], [0, 40]]) { pl.x += dx; pl.y += dy; if (!hitsSolid(pBox())) break; pl.x -= dx; pl.y -= dy; } } // a bottle tucked under a ceiling: step out of the wall instead of being pushed through it
function recall(body, why) {
  bodies.splice(bodies.indexOf(body), 1);
  body.bottle.holds = false; body.bottle.armed = false; body.bottle.taken = false; // day 4: recalling gives the bottle back
  if (body.linked) { body.linked.taken = false; body.linked.locked = false; } // tier 2: the first bottle refills with it
  if (why) say(why);
}
function placeBody() {
  if (grade > 0) {
    if (!anchor || anchor.holds) return;
    const b = anchor, tier = grade;
    const body = { x: pl.x, y: pl.y, bottle: b, face: pl.face, tier, cool: 0, touching: true, linked: tier > 1 ? b.prev : null };
    if (body.linked) body.linked.locked = true; b.prev = null;
    bodies.push(body);
    b.holds = true; b.armed = false; anchor = null; setGrade(0); warpTo(b); b.inside = true;
    body.fresh = overlap(pBox(), bBox(body)); // warped back onto it: any step fires it
    if (!room.arena) say(tier > 1 ? "二階身體：撞上去就被丟出去" : "身體留在原地");
  } else if (bodies.length) {
    const body = bodies[bodies.length - 1], b = body.bottle;
    recall(body); warpTo(b); say("收回身體，酒還你");
  }
}
function fart() {
  if (grade === 0) return;
  if (grade < 2) anchor = null; else if (anchor) anchor.prev = null; setGrade(grade - 1); pl.vy = -P.fart; pl.launch = null; pl.cut = false; pl.ground = false; pl.fartT = 0.44; pl.noCut = true;
  puffs.push({ x: pl.x, y: pl.y, t: 0.35 }); say("噗——花掉一瓶");
}

// ---------- launch
function aimDir() {
  const dx = (keys.has("KeyD") || keys.has("ArrowRight") ? 1 : 0) - (keys.has("KeyA") || keys.has("ArrowLeft") ? 1 : 0);
  const up = keys.has("KeyW") || keys.has("ArrowUp"), down = keys.has("KeyS") || keys.has("ArrowDown");
  const f = dx || pl.face;
  let x, y;
  if (down) { x = f; y = -0.06; }            // ground dash
  else if (up && dx) { x = dx; y = -1; }     // 45°
  else if (up) { x = f * 0.28; y = -1; }     // nearly straight up, drifting forward
  else if (dx) { x = dx; y = -0.38; }        // low and long
  else { x = f; y = -0.75; }                 // nothing held: forward and up
  const n = Math.hypot(x, y); return { x: x / n, y: y / n };
}
function touchLaunch(body) { stop = { t: LAUNCH.stop, body }; pl.vx = pl.vy = 0; }
function launch(body) {
  const d = aimDir(); body.cool = LAUNCH.cool;
  pl.face = d.x ? Math.sign(d.x) : pl.face;
  pl.vx = d.x * LAUNCH.speed; pl.vy = d.y * LAUNCH.speed; pl.y -= 2; pl.ground = false; pl.buffer = 0; pl.coyote = 0; pl.carry = 0; pl.slide = null;
  pl.launch = { t: 0, from: body, spin: 0, dash: d.y > -0.1 }; quake(0.22, 9);
  puffs.push({ x: pl.x, y: pl.y - 20, t: 0.4 }); puffs.push({ x: body.x, y: body.y - 10, t: 0.3 });
}
// a thrown Jimmy breaks boards and glass and bowls guards, bins and signs over; each hit freezes the frame for a beat
function smash() {
  const box = pBox(); let hit = 0;
  for (let r = Math.floor(box.t / T); r <= Math.floor((box.b - 0.01) / T); r++)
    for (let x = Math.floor(box.l / T); x <= Math.floor((box.r - 0.01) / T); x++) {
      const c = ch(x, r); // what is there in the world as it is right now (a drunk-only board breaks, a sober-only one is not there)
      if (c === "X" || c === "^") { room.broken.add(key(x, r)); puffs.push({ x: x * T + T / 2, y: r * T + T / 2, t: 0.35, chip: c === "X" ? "#b07a40" : "#c9eef6" }); hit++; }
    }
  for (const g of guards) if (g.alive && overlap(box, gBox(g))) { g.alive = false; g.fly = { vx: Math.sign(pl.vx || 1) * 700, vy: -650, rot: 0 }; hit += 2; }
  for (const t of trash) if (!t.dead && t.mode === "mon" && overlap(box, mBox(t))) { t.dead = true; t.fly = { vx: Math.sign(pl.vx || 1) * 650, vy: -700, rot: 0 }; hit += 2; }
  for (const s of signs) if (s.s !== "gone" && s.s !== "idle" && overlap(box, sBox(s))) { s.s = "gone"; puffs.push({ x: s.x, y: s.y + 10, t: 0.35, chip: "#f6d35b" }); hit++; }
  if (hit) {
    pl.vx *= 0.96; quake(0.16, 7);
    if (roomT - (pl.launch.lastSmash ?? -1) > 0.2) stop = stop || { t: 0.03 }; // one freeze per burst, chips carry the rest
    pl.launch.lastSmash = roomT;
  }
}

// ---------- moving things
function stepCarts(dt) {
  for (const c of carts) {
    const nx = c.x + c.v * dt, edge = c.v > 0 ? nx + c.w : nx, r = Math.floor(c.y / T);
    if (edge < 0 || edge > W || solid(Math.floor((c.v > 0 ? edge - 0.01 : edge) / T), r)) c.v = -c.v; else c.x = nx;
  }
}
function stepTrains(dt) {
  for (const tr of trains) {
    const n = Math.floor(((tr.global ? dayT : roomT) + (tr.offset || 0)) / tr.period);
    if (n !== tr.n) { tr.n = n; const dir = world > 0 && tr.drunkDir ? tr.drunkDir : tr.dir; tr.pass = { dir, x: dir > 0 ? -tr.len : W }; quake(0.3, 4); }
    if (!tr.pass) continue;
    tr.pass.x += tr.pass.dir * tr.speed * dt;
    if (tr.pass.x > W + 10 || tr.pass.x + tr.len < -10) tr.pass = null;
    else { const b = trBox(tr); if (shake.t <= 0) quake(0.05, 2); for (const g of guards) if (g.alive && overlap(b, gBox(g))) { g.alive = false; g.fly = { vx: tr.pass.dir * 800, vy: -600, rot: 0 }; }
      for (const t of trash) if (!t.dead && overlap(b, mBox(t))) { t.dead = true; t.fly = { vx: tr.pass.dir * 800, vy: -600, rot: 0 }; } }
  }
}
const nextTrain = tr => tr.period - ((((tr.global ? dayT : roomT) + (tr.offset || 0)) % tr.period) + tr.period) % tr.period;
function syncTrash() { trashCells = new Set(trash.filter(t => !t.dead && !t.air && t.mode === "box").map(t => key(Math.floor(t.x / T), Math.floor((t.y - 1) / T)))); }
function stepTrash(dt) {
  for (const t of trash) {
    if (t.dead) { if (t.fly) { t.fly.vy += P.g * dt; t.x += t.fly.vx * dt; t.y += t.fly.vy * dt; t.fly.rot += dt * 12; } continue; }
    if (t.air) { // spat out by the boss bin: lands as a box (sober) or a monster (drunk)
      t.vy += P.g * dt; t.x += t.vx * dt; t.y += t.vy * dt; const col = Math.floor(t.x / T), fr = Math.floor(t.y / T);
      if (t.vy > 0 && solid(col, fr)) { t.y = fr * T; t.x = (col + 0.5) * T; t.air = false; t.vy = 0; t.mode = world > 0 ? "mon" : "box"; puffs.push({ x: t.x, y: t.y - 10, t: 0.3 }); quake(0.1, 3); }
      if (t.y > H + 80) t.dead = true; continue;
    }
    if (world > 0 && t.mode === "box") { t.mode = "mon"; t.hop = 0; puffs.push({ x: t.x, y: t.y - 20, t: 0.3 }); syncTrash(); }
    if (world === 0 && t.mode === "mon") { // back to a bin, on the nearest free cell
      const col = Math.floor(t.x / T), r = Math.floor((t.y - 1) / T);
      if (solid(col, r + 1) && !solid(col, r) && !overlap(pBox(), tBox(col, r))) { t.x = (col + 0.5) * T; t.y = (r + 1) * T; t.mode = "box"; t.vy = 0; puffs.push({ x: t.x, y: t.y - 20, t: 0.3 }); continue; }
    }
    if (t.mode !== "mon") continue;
    t.hop += dt;
    const r = Math.floor((t.y - 1) / T), under = solid(Math.floor(t.x / T), Math.floor((t.y + 1) / T));
    if (!under) { t.vy = Math.min(t.vy + P.g * dt, 900); t.y += t.vy * dt; const fr = Math.floor(t.y / T); if (solid(Math.floor(t.x / T), fr)) { t.y = fr * T; t.vy = 0; } if (t.y > H + 80) t.dead = true; continue; }
    const ahead = t.x + t.dir * (TRASH.w / 2 + 2), ac = Math.floor(ahead / T);
    const wall = solid(ac, r), edge = !solid(ac, r + 1);
    const body = bodies.some(b => Math.abs(b.y - t.y) < 30 && (b.x - t.x) * t.dir > 0 && Math.abs(b.x - t.x) < BODY.w / 2 + TRASH.w / 2 + 4);
    if (wall || edge || body) t.dir = -t.dir; else t.x += t.dir * TRASH.speed * dt;
  }
  syncTrash();
}
const sBox = s => ({ l: s.x - T / 2 + 4, r: s.x + T / 2 - 4, t: s.y, b: s.y + 24 });
function stepSigns(dt) {
  for (const s of signs) {
    if (s.s === "idle") { if (Math.abs(pl.x - s.x) < T * 0.8 && pl.y - P.h > s.y) { s.s = "warn"; s.t = SIGN.warn; } }
    else if (s.s === "warn") { s.t -= dt; if (s.t <= 0) s.s = "fall"; }
    else if (s.s === "fall") { s.vy += P.g * 1.5 * dt; s.y += s.vy * dt; if (solid(Math.floor(s.x / T), Math.floor((s.y + 24) / T)) || s.y > H) { s.s = "gone"; puffs.push({ x: s.x, y: s.y + 20, t: 0.35, chip: "#f6d35b" }); quake(0.1, 4); } }
  }
}
function stepCrates(dt) {
  if (pl.ground) { const b = pBox(), r = Math.floor((pl.y + 1) / T); for (let x = Math.floor((b.l + 4) / T); x <= Math.floor((b.r - 4) / T); x++) if (ch(x, r) === "C" && !crates.get(key(x, r))) crates.set(key(x, r), { t: CRATE.wait, gone: false }); }
  for (const [k, c] of crates) {
    c.t -= dt;
    if (c.t > 0) continue;
    if (!c.gone) { c.gone = true; c.t = CRATE.back; const [x, r] = k.split(",").map(Number); puffs.push({ x: x * T + T / 2, y: r * T + T / 2, t: 0.3, chip: "#b8925a" }); }
    else { const [x, r] = k.split(",").map(Number); if (!overlap(pBox(), tBox(x, r))) crates.delete(k); }
  }
}
function stepDrinks() {
  const pb = pBox();
  for (const d of drinks) {
    if (d.s === "free" && overlap(pb, { l: d.x - 14, r: d.x + 14, t: d.y - 18, b: d.y + 14 })) { d.s = "follow"; say("調酒！落地才算拿到"); }
    if (d.s === "follow") { d.x += (pl.x - pl.face * 30 - d.x) * 0.2; d.y += (pl.y - P.h - 20 - d.y) * 0.2; if (pl.ground && !pl.launch) { d.s = "got"; got[room.id]++; say("拿到調酒"); } }
  }
}

// ---------- boss: Liao. Told he is long dead, he will not hear it: he turns into the station's things and fights,
// fleeing car by car down the first train. every form sleeps, hard as steel, in the sober world; in the drunk world it
// wakes and opens its weak spot. only a thrown Jimmy hurts it. dying puts you back at the start of the car you were in.
let boss = null; const bossCk = {};
// three cars, three exams of what the day taught: the bin is beaten from above (body as a step, a throw from mid-air),
// the gate only opens while something holds its card reader (a body hidden from his flashlight), the train head is
// reached from the roof of a train it calls (drunk when it leaves, the train runs the other way). then he gets to clock off.
function makeBoss() {
  const o = room.boss; if (!o) return null;
  const b = { phases: o.phases, stun: 0, bags: [], beams: [], lights: [], trs: [], dead: 0, n: 0, wait: true, flee: null, told: false, fin: null };
  const ck = bossCk[room.id] || 0;
  setPhase(b, Math.min(ck, o.phases.length - 1)); if (ck > 0) b.wait = false;
  if (room.chase) {
    b.c1 = bossCk[c1Key()] || "morph";
    if (b.c1 === "chase") b.wait = false;
  }
  if (room.arena) { b.wait = false; b.broadcast = { lit: false, beat: "ready", time: 0, x: 0 }; }
  if (ck >= o.phases.length) { b.hp = 0; b.fin = mkFin(b); } // died after the last hit: straight back to the punch clock
  return b;
}
function setPhase(b, i) { const p = b.phases[i]; Object.assign(b, { ph: i, x: p.x, y: p.y, w: p.w, h: p.h, m: p.mouth, form: p.form, hp: p.hp, rearUp: p.rear || 0, bagT: 1.2, beamT: 2.6, spawnT: 1.2, lightT: 1.5, man: null, trT: p.rail ? 2.4 : 0, lights: [], trs: [] }); }
function mkFin(b) { const c = room.boss.clock; return { cap: { x: b.x - 30, y: b.y + 60, vx: -180, vy: -420, air: true, got: false }, clock: { x: c.x, y: c.y }, nag: 0 }; }
const phase = () => boss.phases[boss.ph];
const hpLeft = () => boss.hp + boss.phases.slice(boss.ph + 1).reduce((n, p) => n + p.hp, 0);
const rear = () => boss.rearUp;
const bossBox = () => ({ l: boss.x, r: boss.x + boss.w, t: boss.y, b: boss.y + boss.h });
const TOP_IN = 40; // a weak spot on top only counts when Jimmy comes in over the rim
const mouthBox = () => boss.form === "man" && boss.man ? headBox() : phase().top ? { l: boss.x + 20, r: boss.x + boss.w - 20, t: boss.y - 80, b: boss.y + TOP_IN } : ({ l: boss.x + boss.m[0], t: boss.y + boss.m[1] - rear(), r: boss.x + boss.m[2], b: boss.y + boss.m[3] - rear() });
const awake = () => world > 0 && boss.stun <= 0 && !boss.dead && !boss.wait && !boss.flee && !boss.fin;
const shut = () => phase().lock && !held; // the gate keeps its flaps closed until someone holds the card reader
const bagBox = g => ({ l: g.x - 18, r: g.x + 18, t: g.y - 34, b: g.y });
const beamBox = m => { const f = room.roof * T; return m.high ? { l: m.x - 14, r: m.x + 14, t: f - 260, b: f - 130 } : { l: m.x - 14, r: m.x + 14, t: f - 40, b: f }; }; // gate arms sit relative to the car floor
const carL = () => Math.floor(boss.x / VW) * VW;
const railOf = () => phase().rail;
const btBox = tr => { const R = railOf(), f = room.roof * T; if (!R) return null; const l = Math.max(tr.x, R.x0), r = Math.min(tr.x + R.len, boss.x); return r - l > 8 ? { l, r, t: f - TRAIN.h, b: f } : null; }; // a called train only exists inside the car
const shaded = b => { const col = Math.floor(b.x / T); for (let r = 1; r < Math.floor((b.y - BODY.h) / T); r++) if (raw(col, r) === "#") return true; return false; }; // under a seat the flashlight cannot see it
function clearAttacks() {
  boss.bags = []; boss.beams = []; boss.lights = []; boss.trs = [];
  for (const t of trash) if (t.boss && !t.dead) { t.dead = true; t.air = false; t.fly = { vx: 260, vy: -560, rot: 0 }; }
  syncTrash();
}
function hitBoss() {
  boss.hp--; boss.stun = 1.6; clearAttacks(); quake(0.6, 16); stop = { t: 0.12 };
  const m = mouthBox(); for (let k = 0; k < 4; k++) puffs.push({ x: (m.l + m.r) / 2, y: m.t + 40 + k * 12, t: 0.5, chip: ["#f0a43a", "#ff6b6b", "#e9e4d8", "#6fa865"][k] });
  for (const b of [...bodies]) recall(b); // a fresh round: every bottle back, every body gone, the world sober again
  for (const b of bottles) { b.taken = b.holds = b.armed = b.locked = false; b.prev = null; }
  grade = 0; world = 0; changes = []; anchor = null;
  pl.launch = null; pl.x = Math.min(pl.x, boss.x - P.w / 2 - 30); pl.vx = -300; pl.vy = -560; pl.carry = -300; pl.ground = false; // knocked back off it
  if (boss.form === "man") { const h = boss.man.head, s = pl.x < h.x ? -1 : 1; pl.x = h.x + s * 70; pl.vx = pl.carry = s * 300; pl.vy = -420; }
  else if (pl.y < boss.y + TOP_IN) { pl.x = boss.x - 120; pl.vx = pl.carry = -260; pl.vy = -300; } // came in over the top: thrown back off the front
  if (boss.hp > 0) say(`打中了！還剩 ${hpLeft()} 下`);
  else if (boss.ph + 1 < boss.phases.length) { boss.flee = { t: 0, from: boss.x, to: boss.phases[boss.ph + 1].x }; say(phase().flee || "它逃進下一節車廂了！"); }
  else { boss.fin = mkFin(boss); bossCk[room.id] = boss.phases.length; say("廖伯倒下了……站務帽掉了下來"); }
}
function stepFin(dt) { // the last beat: carry his cap to the punch clock, and throw yourself at it
  const F = boss.fin, c = F.cap, roof = room.roof * T; F.nag -= dt;
  if (c.air) { c.vy += P.g * dt; c.x += c.vx * dt; c.y += c.vy * dt; if (c.y >= roof) { c.y = roof; c.air = false; c.vx = 0; c.vy = 0; } }
  const pb = pBox();
  if (!c.got && !c.air && overlap(pb, { l: c.x - 26, r: c.x + 26, t: c.y - 30, b: c.y })) { c.got = true; say("撿起廖伯的站務帽。幫他打下班卡！"); }
  const k = F.clock, kb = { l: k.x - 46, r: k.x + 46, t: k.y - 70, b: k.y + 70 };
  if (overlap(pb, kb) && pl.launch) {
    if (c.got) { boss.fin = null; boss.dead = 0.01; boss.punched = true; quake(0.5, 12); stop = { t: 0.2 }; for (let i = 0; i < 6; i++) puffs.push({ x: k.x, y: k.y - 20 + i * 8, t: 0.5, chip: ["#f0a43a", "#e9e4d8"][i % 2] }); say("喀嚓——下班卡打好了"); delete bossCk[room.id]; }
    else if (F.nag <= 0) { F.nag = 1.5; say("要先撿起地上的站務帽"); }
  }
}
// ---------- car 1: the man who will not clock off. sober, he is just an old station man standing with his back to you.
// drunk, Jimmy sees what he has become: a neck that keeps growing, a head that hunts you, and the hand straps along the
// ceiling are his hands. every attack runs warn -> strike -> opening: only when his head has dived and is stuck in the
// floor is the cap on it open to a thrown Jimmy.
const MAN = { idle: 2.0, idleHard: 1.4, aim: 0.8, aimHard: 0.6, dive: 1500, stuck: 1.9, back: 650, hover: 170, follow: 230, ringY: 96, grabY: 400, warn: 0.55, down: 0.45, gap: 0.16 };
const manRest = () => ({ x: boss.x - 6, y: room.roof * T - 250 }); // where his head sits on his shoulders (true form: tall)
const headBox = () => { const h = boss.man.head; return { l: h.x - 34, r: h.x + 34, t: h.y - 34, b: h.y + 30 }; };
const ringXs = () => { const L = carL(); return Array.from({ length: 8 }, (_, i) => L + 100 + i * 155); };
function mkMan() { return { head: { ...manRest(), st: "rest", t: 0, tx: 0, ty: 0 }, rings: ringXs().map(x => ({ x, st: "idle", t: 0, d: 0 })), reveal: 0, wave: 0 }; }
function ringWave(M, hard) { // a wave of hands drops along the ceiling, starting from the end nearest Jimmy's back
  const fromLeft = pl.x > boss.x - VW / 2; M.rings.forEach((r, i) => { const k = fromLeft ? i : M.rings.length - 1 - i; r.st = "wait"; r.t = k * MAN.gap * (hard ? 0.75 : 1); });
  M.wave++; say(M.wave === 1 ? "吊環……在動？" : "");
}
function stepMan(dt) {
  const M = boss.man || (boss.man = mkMan()), H = M.head, roof = room.roof * T, hard = boss.hp < phase().hp, pb = pBox(), inner = { l: pb.l + 4, r: pb.r - 4, t: pb.t + 4, b: pb.b - 2 };
  const ease = (o, x, y, v) => { const dx = x - o.x, dy = y - o.y, d = Math.hypot(dx, dy); if (d <= v * dt) { o.x = x; o.y = y; return true; } o.x += dx / d * v * dt; o.y += dy / d * v * dt; return false; };
  if (world === 0 || boss.flee) { // sober: one, two, three, freeze. he is an old man again, and every hand is a strap
    if (H.st !== "rest") { H.st = "rest"; H.x = manRest().x; H.y = manRest().y; }
    for (const r of M.rings) r.st = "idle";
    if (pl.launch && overlap(pb, { l: boss.x - 24, r: boss.x + 24, t: roof - 110, b: roof })) { pl.vx = -Math.abs(pl.vx) * 0.3; pl.x = boss.x - 50; quake(0.1, 4); say("他看起來只是個普通的老人……醉了才看得到"); }
    return;
  }
  if (M.reveal === 0) { M.reveal = 1; boss.stun = 1.8; quake(0.8, 10); say("……廖伯的脖子，慢慢變長了"); }
  if (boss.stun > 0) { boss.stun -= dt; return; }
  // the hands: wait, warn (the strap shakes), down (grabs at head height), up
  for (const r of M.rings) {
    if (r.st === "idle") continue; r.t -= dt;
    if (r.st === "wait" && r.t <= 0) { r.st = "warn"; r.t = MAN.warn; }
    else if (r.st === "warn" && r.t <= 0) { r.st = "down"; r.t = MAN.down; }
    else if (r.st === "down" && r.t <= 0) { r.st = "up"; r.t = 0.25; }
    else if (r.st === "up" && r.t <= 0) r.st = "idle";
    if (r.st === "down") { const hb = { l: r.x - 20, r: r.x + 20, t: MAN.ringY, b: MAN.grabY };
      if (!pl.launch && overlap(inner, hb)) return die("被吊環的手抓走了");
      for (const b of [...bodies]) if (overlap(bBox(b), hb)) { recall(b); puffs.push({ x: b.x, y: b.y - 10, t: 0.4 }); say("吊環的手把身體抓走了"); } }
  }
  const ringsBusy = M.rings.some(r => r.st !== "idle");
  if (H.st === "rest") { if (ease(H, H.x, MAN.hover, 420)) { H.st = "hover"; H.t = hard ? MAN.idleHard : MAN.idle; ringWave(M, hard); } }
  else if (H.st === "hover") { // it drifts over your head, watching
    const tx = Math.max(carL() + 120, Math.min(carL() + VW - 120, pl.x)); H.x += Math.sign(tx - H.x) * Math.min(Math.abs(tx - H.x), MAN.follow * dt); H.y = MAN.hover + Math.sin(roomT * 3) * 10;
    if (!ringsBusy) H.t -= dt;
    if (H.t <= 0) { H.st = "aim"; H.t = hard ? MAN.aimHard : MAN.aim; H.tx = Math.max(carL() + 60, Math.min(boss.x - 60, pl.x)); H.ty = roof - 30; say(""); }
  } else if (H.st === "aim") { H.t -= dt; if (H.t <= 0) H.st = "dive"; }
  else if (H.st === "dive") { if (ease(H, H.tx, H.ty, MAN.dive)) { H.st = "stuck"; H.t = MAN.stuck; quake(0.35, 10); for (let k = 0; k < 5; k++) puffs.push({ x: H.x - 40 + k * 20, y: roof - 6, t: 0.4 }); } }
  else if (H.st === "stuck") { H.t -= dt; if (H.t <= 0) H.st = "back"; }
  else if (H.st === "back") { if (ease(H, H.x, MAN.hover, MAN.back)) { H.st = "hover"; H.t = hard ? MAN.idleHard : MAN.idle; ringWave(M, hard); if (hard) M.double = true; } }
  const hb = headBox();
  if (H.st === "dive" && !pl.launch && overlap(inner, hb)) return die("被廖伯的頭撞到");
  if (pl.launch && overlap(pb, hb)) {
    if (H.st === "stuck") return hitBoss();
    pl.vx = -pl.vx * 0.3; pl.vy = 200; quake(0.1, 5); say("要等它的頭卡進地板");
  }
}
function drawMan() {
  const now = performance.now() / 1000, roof = room.roof * T, M = boss.man, x = boss.x, drunk = world > 0 && M && M.reveal && !boss.flee;
  // the hand straps: plain straps when sober; drunk, each one ends in a pale hand
  for (const rx of ringXs()) { const r = M && M.rings.find(o => o.x === rx), st = drunk && r ? r.st : "idle", sh = st === "warn" ? Math.sin(now * 60) * 4 : 0;
    let y = MAN.ringY; if (st === "down") y = MAN.grabY; else if (st === "up") y = MAN.ringY + (MAN.grabY - MAN.ringY) * Math.max(0, r.t / 0.25);
    cx.strokeStyle = "#b9c0d0"; cx.lineWidth = 3; cx.beginPath(); cx.moveTo(rx, 40); cx.lineTo(rx + sh, MAN.ringY - 14); cx.stroke();
    if (y > MAN.ringY) { cx.strokeStyle = "#d9d2c3"; cx.lineWidth = 12; cx.beginPath(); cx.moveTo(rx + sh, MAN.ringY); cx.lineTo(rx, y - 18); cx.stroke(); }
    if (drunk) { cx.fillStyle = st === "warn" ? "#ff8a7a" : "#d9d2c3"; cx.beginPath(); cx.ellipse(rx + sh, y, 14, 18, 0, 0, 7); cx.fill(); cx.fillStyle = "#1a1a1a"; for (let k = -1; k <= 1; k++) cx.fillRect(rx + sh + k * 8 - 1, y + 10, 3, 12); }
    else { cx.strokeStyle = "#e9e4d8"; cx.lineWidth = 3; cx.beginPath(); cx.arc(rx, MAN.ringY, 12, 0, 7); cx.stroke(); } }
  if (!drunk || !M) { drawLiao(x, roof, -1, 1); return; } // sober: just Liao, back to you, muttering
  const H = M.head, s = Math.min(1, M.reveal ? 1 - Math.max(0, boss.stun) / 1.8 : 0); // grows during the reveal
  // a body far too tall in a uniform far too long
  cx.fillStyle = "#1f2d4d"; cx.fillRect(x - 13, roof - 60, 10, 60); cx.fillRect(x + 3, roof - 60, 10, 60);
  cx.fillStyle = "#2b3d66"; cx.beginPath(); cx.roundRect(x - 20, roof - 60 - 150 * s - 40, 40, 150 * s + 44, 8); cx.fill();
  cx.fillStyle = "#c9a227"; for (let k = 0; k < 6; k++) cx.fillRect(x - 2, roof - 90 - k * 24 * s, 4, 4);
  const sx = x - 2, sy = roof - 60 - 150 * s - 36; // shoulders; the neck runs from here to wherever the head has gone
  const hx = boss.stun > 0 ? sx + (H.x - sx) * s : H.x, hy = boss.stun > 0 ? sy - 40 * s : H.y;
  cx.strokeStyle = "#cfc6b4"; cx.lineWidth = 16; cx.lineCap = "round"; cx.beginPath(); cx.moveTo(sx, sy); cx.bezierCurveTo(sx, sy - 120, hx + (sx - hx) * 0.3, hy - 160, hx, hy); cx.stroke();
  cx.strokeStyle = "rgba(0,0,0,0.25)"; cx.lineWidth = 2; for (let k = 1; k < 8; k++) { const t = k / 8, bx = sx + (hx - sx) * t, by = sy + (hy - sy) * t - Math.sin(t * Math.PI) * 120; cx.beginPath(); cx.moveTo(bx - 7, by); cx.lineTo(bx + 7, by + 3); cx.stroke(); } // rings of skin
  cx.lineCap = "butt";
  const aim = H.st === "aim", stuck = H.st === "stuck", j = aim ? Math.sin(now * 70) * 3 : 0;
  cx.save(); cx.translate(hx + j, hy); if (stuck) cx.rotate(0.5);
  cx.fillStyle = "#e6dfcf"; cx.beginPath(); cx.ellipse(0, 0, 34, 40, 0, 0, 7); cx.fill();                       // a face too pale, too still
  cx.fillStyle = aim ? "#ff3b2f" : "#111"; cx.beginPath(); cx.ellipse(-12, -4, 7, aim ? 7 : 10, 0, 0, 7); cx.ellipse(12, -4, 7, aim ? 7 : 10, 0, 0, 7); cx.fill();
  cx.strokeStyle = "#111"; cx.lineWidth = 2; cx.beginPath(); cx.moveTo(-12, 22); cx.lineTo(12, 22); cx.stroke(); // a mouth that does not move
  cx.fillStyle = "#9b9b9b"; cx.fillRect(-10, 12, 20, 4);
  if (stuck) { const g = cx.createRadialGradient(0, -38, 4, 0, -38, 60); g.addColorStop(0, "rgba(255,140,70,0.9)"); g.addColorStop(1, "rgba(255,140,70,0)"); cx.fillStyle = g; cx.fillRect(-60, -98, 120, 120); }
  cx.fillStyle = "#1c2847"; cx.fillRect(-28, -50, 56, 14); cx.fillRect(-6, -38, 34, 5); cx.fillStyle = "#c9a227"; cx.fillRect(-6, -48, 12, 8); // his cap
  cx.restore();
  if (aim) { cx.strokeStyle = "rgba(255,59,47,0.5)"; cx.setLineDash([8, 8]); cx.lineWidth = 2; cx.beginPath(); cx.moveTo(hx, hy); cx.lineTo(H.tx, H.ty); cx.stroke(); cx.setLineDash([]); cx.fillStyle = "rgba(255,59,47,0.3)"; cx.beginPath(); cx.ellipse(H.tx, roof - 2, 40, 6, 0, 0, 7); cx.fill(); }
  if (stuck && Math.floor(now * 4) % 2 === 0) { cx.fillStyle = "#ffd27a"; cx.font = "700 22px 'Noto Sans TC', sans-serif"; cx.textAlign = "center"; cx.fillText("現在！", hx, hy - 70); }
}
const CHASE = { rise: 1.8, safe: 1050, v: 240, x0: 250, leap: 2.6 };
const c1Key = () => room.id + ":c1";
function c1Go(k) { boss.c1 = k; bossCk[c1Key()] = k; boss.man = null; } // a new beat, and the checkpoint a retry starts from
function stepMorph(dt) {
  boss.mt = (boss.mt || 0) + dt;
  if (pl.x > VW - 26) pl.x = VW - 26; // the gangway door of the first car stays shut until he has changed
  if (pl.x > CHASE.safe && boss.mt > 0.6) { const n = room.npc; for (let k = 0; k < 8; k++) puffs.push({ x: n.x - 40 + k * 12, y: n.y - 20 - (k % 3) * 40, t: 0.5 }); c1Go("chase"); }
}
function stepChase(dt) {
  const C = room.chase, M = boss.man || (boss.man = { front: C.x0 ?? CHASE.x0, head: { x: 0, y: 0, st: "chase" }, reveal: 0, chase: false, lp: 0 });
  const H = M.head, hy = () => Math.max(160, Math.min(room.roof * T - 200, pl.y - 120)); // his face looms at your height
  if (boss.c1 === "gone") return;
  if (!M.reveal) { M.reveal = 1; boss.stun = CHASE.rise; quake(0.8, 10); H.x = M.front - 60; H.y = hy(); }
  if (pl.x > W - 30) pl.x = W - 30; // the last door opens when he has gone ahead
  if (boss.c1 === "leap") { // he catches up, says 「夠了。」, and jumps over you, on to the next train
    M.lp += dt; const k = Math.min(1, M.lp / 0.5); M.front = M.from + (Math.max(M.from, camX + 260) - M.from) * k * (2 - k); H.x = M.front - 60; H.y = hy();
    if (M.lp >= CHASE.leap) { boss.c1 = "gone"; delete bossCk[c1Key()]; quake(0.5, 10); } return;
  }
  if (boss.stun > 0) { boss.stun -= dt; if (pl.x > VW - 26) pl.x = VW - 26; if (boss.stun <= 0) { M.chase = true; M.reveal = 2; } return; } // the door opens when he starts to move
  M.front += (C.v ?? CHASE.v) * dt; H.x = M.front - 60 + Math.sin(roomT * 2.2) * 10; H.y += (hy() - H.y) * Math.min(1, dt * 3);
  for (const b of [...bodies]) if (b.x < M.front + 20) { recall(b); puffs.push({ x: b.x, y: b.y - 10, t: 0.4 }); } // swallowed
  if (pl.x > C.end) { boss.c1 = "leap"; M.lp = 0; M.from = M.front; M.chase = false; return; }
  if (pl.x - P.w / 2 < M.front) return die("被廖伯追上了");
}
function bubble(s, x, y) { // an in-world speech bubble
  cx.font = "700 30px 'LXGW WenKai TC', 'Noto Sans TC', sans-serif"; const w = cx.measureText(s).width + 40;
  cx.fillStyle = "rgba(244,240,230,0.95)"; cx.beginPath(); cx.roundRect(x - w / 2, y - 28, w, 50, 12); cx.fill();
  cx.beginPath(); cx.moveTo(x - w / 2 + 18, y + 20); cx.lineTo(x - w / 2 + 4, y + 46); cx.lineTo(x - w / 2 + 40, y + 20); cx.fill();
  cx.fillStyle = "#12151f"; cx.textAlign = "center"; cx.fillText(s, x, y + 9);
}
function drawRunHint() { // the only hint of the fight, drawn in the world (boss only mode has no toasts)
  const now = performance.now() / 1000, x = camX + VW / 2, y = 170, s = "快往右逃！"; cx.font = "700 34px 'Noto Sans TC', sans-serif"; const w = cx.measureText(s).width + 120;
  cx.fillStyle = "rgba(18,21,31,0.85)"; cx.beginPath(); cx.roundRect(x - w / 2, y - 36, w, 58, 10); cx.fill(); cx.strokeStyle = "#ff8a7a"; cx.lineWidth = 2; cx.stroke();
  cx.fillStyle = "#ffe9a8"; cx.textAlign = "center"; cx.fillText(s, x - 22, y + 6); cx.fillStyle = Math.floor(now * 6) % 2 ? "#ff8a7a" : "#ffd27a"; cx.fillText("▶▶", x + w / 2 - 50, y + 6);
}
function drawMorph() { // he hunches low and stretches in fits where he stood: harmless, you can run right through him
  const n = room.npc, now = performance.now() / 1000, t = boss.mt || 0, roof = room.roof * T, tw = Math.sin(now * 23) * Math.sin(now * 3.7), fit = Math.max(0, Math.sin(now * 4.3)) ** 6, j = Math.floor(now * 12) % 5 === 0 ? 4 : 0;
  const g = cx.createRadialGradient(n.x, roof - 60, 10, n.x, roof - 60, 150); g.addColorStop(0, `rgba(150,10,20,${0.25 + 0.2 * fit})`); g.addColorStop(1, "rgba(150,10,20,0)"); cx.fillStyle = g; cx.fillRect(n.x - 150, roof - 210, 300, 210);
  const near = Math.abs(pl.x - n.x) < 60;
  cx.save(); cx.globalAlpha = near ? 0.55 : 1; cx.translate(n.x + tw * 3 + j, roof); cx.scale(1 + 0.08 * tw, 0.72 + 0.55 * fit + 0.04 * Math.min(1, t)); drawLiao(0, 0, n.face || -1, 1.001); cx.restore();
  if (fit > 0.3) { cx.strokeStyle = `rgba(216,207,189,${fit})`; cx.lineWidth = 6; cx.lineCap = "round"; for (const k of [-1, 1]) { cx.beginPath(); cx.moveTo(n.x + k * 14, roof - 60); cx.quadraticCurveTo(n.x + k * 60, roof - 50, n.x + k * (50 + 40 * fit), roof - 4); cx.stroke(); } cx.lineCap = "butt"; } // arms too long, for a moment
}
function drawLiaoBig(M, Hd, L, roof, now) { // the true form: a uniform far too big, a neck far too long, a face as big as a door
  const s = M.reveal === 1 && boss.stun > 0 ? Math.max(0.15, 1 - boss.stun / CHASE.rise) : 1, top = roof - 300 * s, bx = L + 40;
  const aim = Hd.st === "aim", stuck = Hd.st === "stuck", chase = Hd.st === "chase" || Hd.st === "rest";
  cx.strokeStyle = "#cfc6b4"; cx.lineCap = "round"; // two long arms dragging on the floor, fingers scraping toward you
  for (const k of [0, 1]) { const sw = Math.sin(now * 5 + k * 2.4) * 22, sx = bx + 70 + k * 24, sy = top + 70, ex = L + 205 + k * 26 + sw, ey = roof - 6;
    cx.lineWidth = 11; cx.beginPath(); cx.moveTo(sx, sy); cx.quadraticCurveTo(sx + 90, sy + 40, ex, ey); cx.stroke();
    cx.lineWidth = 3; for (let f = 0; f < 4; f++) { cx.beginPath(); cx.moveTo(ex, ey); cx.lineTo(ex + 16 + f * 5, ey - 6 + f * 3); cx.stroke(); } }
  cx.lineCap = "butt";
  cx.fillStyle = "#18233d"; cx.beginPath(); cx.moveTo(L - 20, roof); cx.lineTo(L - 20, top + 50); cx.quadraticCurveTo(bx + 10, top - 20, bx + 120, top + 40); cx.lineTo(bx + 150, roof); cx.closePath(); cx.fill();
  cx.fillStyle = "#2b3d66"; cx.beginPath(); cx.moveTo(bx + 60, top + 10); cx.lineTo(bx + 100, top + 40); cx.lineTo(bx + 80, roof); cx.lineTo(bx + 50, roof); cx.closePath(); cx.fill(); // lapel
  cx.fillStyle = "#c9a227"; for (let y = top + 70; y < roof - 20; y += 38) { cx.beginPath(); cx.arc(bx + 70, y, 5, 0, 7); cx.fill(); } cx.fillRect(bx + 80, top + 22, 34, 8); // buttons, epaulette
  const sx = bx + 70, sy = top + 12, hx = s < 1 ? sx + (Hd.x - sx) * s : Hd.x, hy = s < 1 ? sy - 40 + (Hd.y - sy + 40) * s : Hd.y;
  const neckStart = room.arena ? sy - 44 : sy - 160, neckEnd = room.arena ? hy - 60 : hy - 140;
  cx.strokeStyle = "#d8cfbd"; cx.lineWidth = 34; cx.lineCap = "round"; cx.beginPath(); cx.moveTo(sx, sy); cx.bezierCurveTo(sx, neckStart, hx - 120, neckEnd, hx, hy); cx.stroke(); cx.lineCap = "butt";
  cx.strokeStyle = "rgba(60,40,40,0.35)"; cx.lineWidth = 2; for (let k = 1; k < 10; k++) { const t = k / 10, u = 1 - t, nx = u * u * u * sx + 3 * u * u * t * sx + 3 * u * t * t * (hx - 120) + t * t * t * hx, ny = u * u * u * sy + 3 * u * u * t * neckStart + 3 * u * t * t * neckEnd + t * t * t * hy;
    cx.beginPath(); cx.moveTo(nx - 14, ny - 4); cx.quadraticCurveTo(nx, ny + 6, nx + 14, ny - 2); cx.stroke(); } // rings of skin
  const j = aim ? Math.sin(now * 70) * 4 : 0, open = Hd.st === "gasp" ? 1.35 : stuck ? 0.15 : aim ? 1 : 0.35 + 0.35 * Math.abs(Math.sin(now * 5));
  cx.save(); cx.translate(hx + j, hy); if (stuck) cx.rotate(0.35); cx.scale(s, s);
  cx.fillStyle = "#e8e0cf"; cx.beginPath(); cx.ellipse(0, 0, 60, 68, 0, 0, 7); cx.fill(); // a face too pale, too big
  cx.strokeStyle = "rgba(50,35,35,0.4)"; cx.lineWidth = 1.5; for (let i = 0; i < 9; i++) { cx.beginPath(); cx.moveTo(-58 + i * 2, -30 + i * 8); cx.lineTo(-44 + i * 2, -24 + i * 8); cx.stroke(); cx.beginPath(); cx.moveTo(58 - i * 2, -30 + i * 8); cx.lineTo(46 - i * 2, -24 + i * 8); cx.stroke(); } // hatching
  cx.strokeStyle = "rgba(50,35,35,0.5)"; for (const y of [-40, -33, -26]) { cx.beginPath(); cx.moveTo(-30, y); cx.quadraticCurveTo(0, y - 6, 30, y); cx.stroke(); } // wrinkles
  cx.fillStyle = "#0a0a0a"; cx.beginPath(); cx.ellipse(-23, -6, 17, aim ? 11 : 14, 0, 0, 7); cx.ellipse(23, -6, 17, aim ? 11 : 14, 0, 0, 7); cx.fill(); // hollow eyes
  if (aim) { const g = cx.createRadialGradient(0, -6, 4, 0, -6, 70); g.addColorStop(0, "rgba(255,40,30,0.5)"); g.addColorStop(1, "rgba(255,40,30,0)"); cx.fillStyle = g; cx.fillRect(-70, -76, 140, 140); }
  cx.fillStyle = aim ? "#ff3b2f" : "#f2efe6"; cx.beginPath(); cx.arc(-21, -5, aim ? 6 : 2.2, 0, 7); cx.arc(25, -5, aim ? 6 : 2.2, 0, 7); cx.fill(); // pinprick pupils
  cx.strokeStyle = "rgba(50,35,35,0.55)"; cx.beginPath(); cx.moveTo(-36, 10); cx.quadraticCurveTo(-23, 16, -10, 10); cx.moveTo(10, 10); cx.quadraticCurveTo(23, 16, 36, 10); cx.stroke(); // bags under them
  const mh = 6 + 26 * open; cx.fillStyle = "#1a0606"; cx.beginPath(); cx.moveTo(-46, 28); cx.quadraticCurveTo(0, 24 - 4, 46, 28); cx.quadraticCurveTo(0, 28 + mh * 2, -46, 28); cx.fill(); // a mouth far too wide
  cx.fillStyle = "#efe9da"; for (let x = -40; x <= 36; x += 8) { cx.beginPath(); cx.moveTo(x, 27); cx.lineTo(x + 4, 27 + 7); cx.lineTo(x + 8, 27); cx.fill(); const by = 28 + mh * 1.0 - Math.abs(x) * mh / 70; cx.beginPath(); cx.moveTo(x, by + 4); cx.lineTo(x + 4, by - 3); cx.lineTo(x + 8, by + 4); cx.fill(); }
  cx.fillStyle = "#9b9b9b"; cx.fillRect(-20, 18, 40, 5); // the grey moustache, still neat
  cx.fillStyle = "#1c2847"; cx.fillRect(-50, -90, 100, 26); cx.fillRect(-58, -66, 116, 8); cx.fillStyle = "#c9a227"; cx.fillRect(-10, -86, 20, 14); // his cap
  cx.restore();
  if (aim) { cx.strokeStyle = "rgba(255,59,47,0.7)"; cx.setLineDash([10, 8]); cx.lineWidth = 3; cx.beginPath(); cx.moveTo(hx, hy); cx.lineTo(Hd.tx, roof - 40); cx.stroke(); cx.setLineDash([]);
    cx.fillStyle = "rgba(255,59,47,0.35)"; cx.beginPath(); cx.ellipse(Hd.tx, roof - 3, 70, 8, 0, 0, 7); cx.fill();
    if (Math.floor(now * 10) % 2) { cx.fillStyle = "#ff5a4a"; cx.font = "700 34px 'Noto Sans TC', sans-serif"; cx.textAlign = "center"; cx.fillText("吼——！", hx + 40, hy - 100); } }
}
function drawChase() { // the mass that fills the train behind you, his face at your height
  const now = performance.now() / 1000, roof = room.roof * T, M = boss.man; if (!M || boss.c1 === "gone") return;
  const f = M.front, lp = boss.c1 === "leap" ? M.lp : 0, up = lp > 1.2 ? Math.min(1, (lp - 1.2) / 0.5) : 0; // the leap: up and over you, off the top of the screen
  if (up < 1) { cx.save(); cx.translate(up * 520, -up * up * 900);
    const g = cx.createLinearGradient(f - 460, 0, f + 20, 0); g.addColorStop(0, "rgba(30,4,8,0.97)"); g.addColorStop(0.7, "rgba(110,12,20,0.9)"); g.addColorStop(1, "rgba(150,10,20,0)"); cx.fillStyle = g; cx.fillRect(f - 460, 0, 480, ROWS * T);
    cx.strokeStyle = "#cfc6b4"; cx.lineCap = "round"; cx.lineWidth = 8; for (let k = 0; k < 5; k++) { const y = 80 + k * 130 + Math.sin(now * 3 + k) * 20, sw = Math.sin(now * 6 + k * 1.3) * 16; cx.beginPath(); cx.moveTo(f - 30, y); cx.quadraticCurveTo(f + 10, y + 10, f + 14 + sw, y + 26); cx.stroke(); } cx.lineCap = "butt"; // fingers groping at the edge
    drawLiaoBig(M, M.head, f - 250, Math.min(roof, M.head.y + 200), now); cx.restore(); }
  if (lp > 0.5 && lp < 1.45) bubble("夠了。", M.head.x + 150, M.head.y - 120);
  if (!lp && f < camX + 40) { const k = Math.max(0, 1 - (camX - f) / 900), g2 = cx.createLinearGradient(camX, 0, camX + 140, 0); g2.addColorStop(0, `rgba(170,12,24,${0.15 + 0.5 * k * (0.75 + 0.25 * Math.sin(now * 8))})`); g2.addColorStop(1, "rgba(170,12,24,0)"); cx.fillStyle = g2; cx.fillRect(camX, 0, 140, ROWS * T); } // off screen: the edge throbs red, the closer he is the more
}

// Both fights use the same carriage. The second adds one announced sweep across the word platform.
const BROADCAST = { ledgeY: 400, left: 640, right: 880, faceY: 285, warning: 1.05, sweepSpeed: 460 };

function stepBroadcast(dt) {
  const a = boss.broadcast;
  if (!a.lit && world > 0) a.lit = true;
  const onWords = pl.ground && Math.abs(pl.y - BROADCAST.ledgeY) < 1 &&
    a.lit && pl.x >= BROADCAST.left + 6 && pl.x <= BROADCAST.right + P.w / 2;
  if (a.beat === "ready" && onWords && (grade === 2 || bodies.some(b => b.tier === 2))) {
    a.beat = room.arena === "hard" ? "warn" : "open";
    a.time = room.arena === "hard" ? BROADCAST.warning : 6;
  } else if (a.beat === "warn") {
    a.time -= dt;
    if (a.time <= 0) { a.beat = "sweep"; a.x = boss.x - 70; }
  } else if (a.beat === "sweep") {
    a.x -= BROADCAST.sweepSpeed * dt;
    const wave = { l: a.x - 25, r: a.x + 25, t: BROADCAST.ledgeY - 32, b: BROADCAST.ledgeY };
    if (!pl.launch && overlap(pBox(), wave)) return die("被紅字撞到");
    if (wave.r < BROADCAST.left) { a.beat = "open"; a.time = 3; }
  } else if (a.beat === "open" || a.beat === "rest") {
    a.time -= dt;
    if (a.time <= 0) {
      a.beat = a.beat === "open" ? "rest" : "ready";
      a.time = 0.8;
    }
  }

  const face = { l: boss.x - 66, r: boss.x + 60, t: BROADCAST.faceY - 76, b: BROADCAST.faceY + 64 };
  if (overlap(pBox(), face) && pl.launch) {
    if (a.beat === "open" && pl.launch.from.y <= BROADCAST.ledgeY + 2) {
      boss.hp = 0;
      a.beat = "hit";
      boss.dead = 0.01;
      pl.launch = null;
      pl.vx = pl.carry = -200; pl.vy = -260;
      stop = { t: 0.12 };
      quake(0.45, 12);
      say(room.arena === "hard" ? "打中了！廖伯的站務帽飛向打卡機" : "打中了！廖伯抓緊了麥克風");
      return;
    }
    pl.launch = null; pl.vx = pl.carry = -240; pl.vy = -160;
    say(a.beat === "open" ? "從廣播字上把自己丟出去" : "等他喘氣，帽子亮起來再出手");
  }
  // The broadcast desk blocks the floor path through ordinary tile collisions.
}

function drawBroadcastWord(x, y, width, label, danger) {
  cx.fillStyle = danger ? "#7a252f" : "#213938";
  cx.beginPath(); cx.roundRect(x, y, width, 34, 6); cx.fill();
  cx.strokeStyle = danger ? "#ff7866" : "#a6eed0"; cx.lineWidth = 2; cx.stroke();
  cx.fillStyle = danger ? "#ffd4c8" : "#daffe9"; cx.fillRect(x + 4, y, width - 8, 3);
  cx.textAlign = "center"; cx.font = "700 23px 'Microsoft JhengHei', sans-serif";
  cx.fillText(label, x + width / 2, y + 26);
}

function drawBroadcast() {
  const a = boss.broadcast, now = roomT, open = a.beat === "open";
  if (a.lit) {
    const phrase = "末班車進站了";
    for (let i = 0; i < phrase.length; i++)
      drawBroadcastWord(BROADCAST.left + i * T + 1, BROADCAST.ledgeY, T - 2, phrase[i], false);
  }
  if (boss.dead && room.arena === "hard") {
    drawClock();
    drawLiao(boss.x, room.roof * T, -1, 1);
    const t = Math.min(1, boss.dead / 0.75), k = room.boss.clock;
    if (t < 1) drawCap(boss.x + (k.x - boss.x) * t, BROADCAST.faceY + (k.y - BROADCAST.faceY) * t - Math.sin(t * Math.PI) * 75, 1.5);
    else if (!talk) bubble("喀嚓。", k.x - 45, k.y - 100);
    return;
  }
  if (!a.lit) { drawLiao(boss.x, room.roof * T, -1, 2.6); return; }
  const recoil = boss.dead ? Math.sin(Math.min(1, boss.dead / 0.7) * Math.PI) : 0;
  cx.save(); cx.translate(boss.x + recoil * 36, recoil * 12); cx.scale(-1, 1);
  const head = { x: 0, y: BROADCAST.faceY + (open ? -4 : Math.sin(now * 3) * 3), st: open ? "gasp" : "rest" };
  drawLiaoBig({ reveal: 2 }, head, -185, room.roof * T, now);
  cx.restore();
  if (a.beat === "warn") {
    cx.save(); cx.strokeStyle = "#ff9b89"; cx.lineWidth = 3; cx.setLineDash([12, 10]);
    cx.beginPath(); cx.moveTo(BROADCAST.left, BROADCAST.ledgeY - 17); cx.lineTo(boss.x - 70, BROADCAST.ledgeY - 17); cx.stroke(); cx.restore();
    bubble("紅字來了！", boss.x - 148, 196);
  } else if (a.beat === "sweep") {
    drawBroadcastWord(a.x - 25, BROADCAST.ledgeY - 32, 50, "退", true);
  } else if (open) {
    cx.strokeStyle = "#ffe49a"; cx.lineWidth = 4;
    cx.beginPath(); cx.ellipse(boss.x, head.y - 10, 74, 88, 0, 0, Math.PI * 2); cx.stroke();
    bubble("哈……哈……", boss.x - 148, 196);
  }
}

function stepBoss(dt) {
  if (!boss) return;
  if (boss.wait) { // the conversation first; when it ends, he changes
    if (!talk && (!room.talks || seen.has(room.id + ":0"))) { boss.wait = false; boss.stun = 1.4; quake(0.9, 16); for (let k = 0; k < 8; k++) puffs.push({ x: boss.x + 40 + k * 40, y: boss.y + 120 + (k % 3) * 60, t: 0.6 }); say("廖伯不肯承認……他變了！"); }
    return;
  }
  if (boss.dead) {
    boss.dead += dt;
    if (room.arena === "hard" && boss.dead >= 0.75 && !boss.punched) {
      boss.punched = true; quake(0.18, 5);
    }
    if (room.arena === "basic" && boss.dead > 1.3) boss.told = true;
    if (boss.dead > 1.4 && !boss.told) { boss.told = true; talk = { lines: room.boss.after, i: 0, t: 0 }; return; }
    if (boss.told && !talk && !finished) { lastTimes[room.id] = roomT; best[room.id] = Math.min(best[room.id] || Infinity, roomT); delete bossCk[room.id];
      const nx = room.exit.right ? ROOMS.findIndex(o => o.id === room.exit.right) : -1; if (nx >= 0) load(nx, `${room.name}：${roomT.toFixed(1)} 秒`); else finished = true; renderTimes(); }
    return;
  }
  if (room.chase) return boss.c1 === "morph" ? stepMorph(dt) : stepChase(dt);
  if (room.arena) return stepBroadcast(dt);
  if (boss.fin) return stepFin(dt);
  if (boss.flee) { // it runs for the next car; the camera follows Jimmy until it has settled
    boss.flee.t += dt; const k = Math.min(1, boss.flee.t / 1.4);
    boss.x = boss.flee.from + (boss.flee.to - boss.flee.from) * (k * k * (3 - 2 * k)); boss.y = phase().y - Math.sin(k * Math.PI) * 140;
    if (k >= 1) { setPhase(boss, boss.ph + 1); bossCk[room.id] = boss.ph; boss.flee = null; boss.stun = 1.0; }
    return;
  }
  if (phase().form === "man") return stepMan(dt);
  if (boss.stun > 0) boss.stun -= dt;
  const f = phase(), roof = room.roof * T, pb = pBox(), inner = { l: pb.l + 4, r: pb.r - 4, t: pb.t + 4, b: pb.b - 2 };
  // the bin spits out small bins: sober they are boxes you can stand on, drunk they get up and walk at you
  if (f.spawn && awake()) { boss.spawnT -= dt; if (boss.spawnT <= 0) { boss.spawnT = f.spawn; if (trash.filter(t => t.boss && !t.dead).length < 2) { trash.push({ x: boss.x - 10, y: boss.y + boss.h - 40, vx: -(300 + 120 * (boss.n++ % 2)), vy: -300, air: true, mode: "box", dir: -1, hop: 0, boss: true }); quake(0.15, 4); } } }
  for (const t of trash) if (t.boss && t.air && !pl.launch && overlap(inner, mBox(t))) return die("被丟出來的垃圾桶砸到");
  if (awake() && f.bag) { boss.bagT -= dt; if (boss.bagT <= 0) { boss.bagT = f.bag; boss.beamT = Math.max(boss.beamT, 1.1); const lob = !!f.lob; boss.bags.push({ x: boss.x + boss.m[0] - 10, y: lob ? mouthBox().b : roof, vx: lob ? -(f.lobV || 620) : -f.bagV, vy: lob ? -700 : 0, lob, t: 0 }); } }
  if (f.beam && boss.stun <= 0) { boss.beamT -= dt; if (boss.beamT <= 0) { boss.beamT = f.beam; boss.bagT = Math.max(boss.bagT, 1.1); boss.beams.push({ x: boss.x - 10, high: (boss.n++ % 2) === 0 }); } }
  // his flashlight sweeps the car: any body it finds lying about is taken away ("東西不要亂丟")
  if (f.light && awake()) { boss.lightT -= dt; if (boss.lightT <= 0) { boss.lightT = f.light; boss.lights.push({ x: boss.x - 30 }); } }
  for (const L of boss.lights) { L.x -= 620 * dt; for (const b of [...bodies]) if (Math.abs(b.x - L.x) < 50 && !shaded(b)) { recall(b); puffs.push({ x: b.x, y: b.y - 10, t: 0.4 }); say("廖伯：「東西不要亂丟！」身體被沒收了"); } }
  boss.lights = boss.lights.filter(L => L.x > carL());
  // the train head blows its whistle and a train runs through the car: sober it charges out of him at you, drunk it runs the other way, into him
  const R = f.rail;
  if (R && boss.stun <= 0) { boss.trT -= dt; if (boss.trT <= 0) { boss.trT = R.period; const dir = world > 0 ? 1 : -1; boss.trs.push({ dir, x: dir > 0 ? R.x0 - R.len : boss.x, v: dir * R.speed }); quake(0.3, 4); } }
  for (const tr of boss.trs) tr.x += tr.v * dt;
  if (R) boss.trs = boss.trs.filter(tr => tr.dir > 0 ? tr.x < boss.x : tr.x + R.len > R.x0);
  for (const tr of boss.trs) { const b = btBox(tr); if (b && pl.on !== tr && overlap(inner, b)) return die("被廖伯叫來的列車撞到"); }
  for (const g of boss.bags) { g.t += dt; g.x += g.vx * dt; if (g.vy || g.y < roof) { g.vy += P.g * dt; g.y += g.vy * dt; if (g.y >= roof) { g.y = roof; g.vy = 0; g.vx = -f.bagV; } } }
  for (const m of boss.beams) m.x -= 560 * dt;
  boss.bags = boss.bags.filter(g => { if (g.x < -40) return false; if (!g.lob && bodies.some(b => overlap(bagBox(g), bBox(b)))) { puffs.push({ x: g.x, y: g.y - 16, t: 0.35, chip: "#3b3b3b" }); return false; } return true; });
  boss.beams = boss.beams.filter(m => m.x > -40); // they keep going through the cars: no hiding in the one behind
  for (const m of boss.beams) if (overlap(inner, beamBox(m))) return die(m.high ? "撞到柵欄" : "絆到柵欄");
  for (const g of [...boss.bags]) if (overlap(inner, bagBox(g))) { if (pl.launch) { boss.bags.splice(boss.bags.indexOf(g), 1); puffs.push({ x: g.x, y: g.y - 16, t: 0.35, chip: "#3b3b3b" }); } else return die("被垃圾袋砸到"); }
  if (pl.launch && (overlap(pb, mouthBox()) || (f.top && pl.y <= boss.y + TOP_IN && overlap(pb, bossBox())))) { // on top: anything over the rim goes in
    const over = !f.top || pl.y <= boss.y + TOP_IN;
    if (awake() && over && !shut()) return hitBoss();
    if (f.top && pl.y <= boss.y + TOP_IN) { pl.vy = -380; pl.x = Math.min(pl.x, boss.x + 40); pl.vx = -Math.abs(pl.vx) * 0.4; quake(0.12, 6); say(awake() ? "" : "蓋子關著：世界要醉，它才會醒"); return; }
  }
  if (overlap(pb, bossBox())) {
    if (pl.launch) { pl.x = boss.x - P.w / 2 - 1; pl.vx = -Math.abs(pl.vx) * 0.4; quake(0.12, 6);
      say(!awake() ? "它睡著時硬得像鐵：世界要醉，它才會醒" : shut() ? "閘門關著：要有東西壓住刷卡區" : f.top ? "要從上面丟進去" : "要撞進發光的地方"); }
    else return die(awake() ? "被廖伯吞掉了" : "被廖伯壓扁了");
  }
}
function drawFin() {
  const F = boss.fin, now = performance.now() / 1000;
  drawLiao(boss.x + 120, room.roof * T, -1, 1);
  if (F) { const c = F.cap; if (!c.got) drawCap(c.x, c.y, 1.4);
    const k = F.clock; if (Math.floor(now * 3) % 2 === 0) { cx.fillStyle = "#ffd27a"; cx.font = "700 24px 'Noto Sans TC', sans-serif"; cx.textAlign = "center"; cx.fillText(c.got ? "↓ 打卡" : "撿帽子", c.got ? k.x : c.x, c.got ? k.y - 90 : c.y - 50); } }
}
function drawCap(x, y, k) { cx.save(); cx.translate(x, y); cx.scale(k, k); cx.fillStyle = "#1c2847"; cx.fillRect(-15, -14, 30, 10); cx.fillRect(-2, -6, 20, 4); cx.fillStyle = "#c9a227"; cx.fillRect(-4, -12, 8, 5); cx.restore(); }
function drawClock() { // the punch clock on the last car's wall: it stopped knowing his card long ago
  const c = room.boss && room.boss.clock; if (!c) return;
  const lit = boss && boss.fin && boss.fin.cap.got, now = performance.now() / 1000;
  if (lit) { const g = cx.createRadialGradient(c.x, c.y, 10, c.x, c.y, 110); g.addColorStop(0, "rgba(255,210,122,0.45)"); g.addColorStop(1, "rgba(255,210,122,0)"); cx.fillStyle = g; cx.fillRect(c.x - 110, c.y - 110, 220, 220); }
  cx.fillStyle = "#6b6f7c"; cx.beginPath(); cx.roundRect(c.x - 40, c.y - 64, 80, 128, 8); cx.fill();
  cx.fillStyle = "#e9e4d8"; cx.beginPath(); cx.arc(c.x, c.y - 26, 24, 0, 7); cx.fill();
  cx.strokeStyle = "#222"; cx.lineWidth = 3; cx.beginPath(); cx.moveTo(c.x, c.y - 26); cx.lineTo(c.x, c.y - 42); cx.moveTo(c.x, c.y - 26); cx.lineTo(c.x + 12 * Math.cos(now), c.y - 26 + 12 * Math.sin(now)); cx.stroke();
  cx.fillStyle = "#222"; cx.fillRect(c.x - 22, c.y + 14, 44, 6); // card slot
  cx.fillStyle = boss && boss.punched ? "#5fd38a" : "#ff5a4a"; cx.fillRect(c.x - 6, c.y + 32, 12, 8);
  cx.fillStyle = "rgba(233,228,216,0.7)"; cx.font = "700 16px 'Noto Sans TC', sans-serif"; cx.textAlign = "center"; cx.fillText("打卡", c.x, c.y + 60);
}
function drawBoss() {
  if (!boss) return;
  if (room.arena) return drawBroadcast();
  if (room.chase && !boss.wait) {
    if (boss.c1 === "morph") drawMorph(); else drawChase();
    if (boss.c1 === "morph" || (boss.c1 === "chase" && !boss.man?.chase)) drawRunHint();
    return;
  }
  drawClock();
  const L = room.npc;
  if (boss.wait) { if (L) drawLiao(L.x, L.y, L.face || -1, 1); return; }
  if (boss.told || boss.dead || boss.fin) return drawFin();
  if (boss.form === "man") { drawMan(); const tot = boss.phases.reduce((n, p) => n + p.hp, 0), left = hpLeft(); for (let i = 0; i < tot; i++) { cx.fillStyle = i < left ? "#ff6b6b" : "rgba(255,107,107,0.2)"; cx.fillRect(camX + VW / 2 - tot * 23 + i * 46, 18, 36, 10); } return; }
  const now = performance.now() / 1000, a = awake(), b = bossBox(), j = boss.stun > 0 ? Math.sin(now * 80) * 6 : 0, m = mouthBox(), f = phase(), roof = room.roof * T;
  for (const L2 of boss.lights) { // the flashlight: a cone from his eye down to the floor
    const ex = boss.x + 30, ey = boss.y + 110; cx.fillStyle = "rgba(255,240,170,0.16)"; cx.beginPath(); cx.moveTo(ex, ey); cx.lineTo(L2.x - 50, roof); cx.lineTo(L2.x + 50, roof); cx.fill();
    cx.fillStyle = "rgba(255,240,170,0.28)"; cx.fillRect(L2.x - 50, roof - 12, 100, 12); }
  if (f.rail) { // the called trains, and the red light at the end the next one comes from
    const R = f.rail; cx.save(); cx.beginPath(); cx.rect(R.x0, 0, boss.x - R.x0, H); cx.clip();
    for (const tr of boss.trs) drawTrain({ pass: { x: tr.x, dir: tr.dir }, len: R.len, rail: room.roof, roof: true, drunkDir: tr.dir > 0 });
    cx.restore();
    if (boss.stun <= 0 && boss.trT < TRAIN.warn && Math.floor(now * 8) % 2 === 0) { const dir = world > 0 ? 1 : -1, ex = dir > 0 ? R.x0 + 20 : boss.x - 20, y = roof - TRAIN.h / 2;
      cx.fillStyle = "rgba(255,77,58,0.16)"; cx.fillRect(R.x0, roof - TRAIN.h, boss.x - R.x0, TRAIN.h); cx.fillStyle = "#ff4d3a"; cx.beginPath(); cx.arc(ex, y, 12, 0, 7); cx.fill();
      cx.fillStyle = "#ffd2c8"; cx.font = "700 22px 'Noto Sans TC', sans-serif"; cx.textAlign = "center"; cx.fillText(dir > 0 ? "列車 →" : "← 嗶——！", ex + (dir > 0 ? 60 : -70), y + 8); }
  }
  cx.save(); cx.translate(j, 0);
  const dark = a ? "#3a2c4a" : "#4b5263", mid = a ? "#5b3f73" : "#6d7488", lite = a ? "#8a5fae" : "#9aa3b5";
  if (boss.form === "bin") { // a bin as big as a carriage: the lid lifts when it wakes, and the way in is from above
    cx.fillStyle = mid; cx.beginPath(); cx.roundRect(b.l + 10, b.t + 30, boss.w - 20, boss.h - 30, 18); cx.fill();
    cx.fillStyle = dark; for (let x = b.l + 50; x < b.r - 30; x += 56) cx.fillRect(x, b.t + 70, 12, boss.h - 100);
    cx.fillStyle = "#fff"; cx.beginPath(); cx.arc(b.l + 70, b.t + 150, 16, 0, 7); cx.arc(b.l + 130, b.t + 150, 16, 0, 7); cx.fill(); // eyes
    cx.fillStyle = "#111"; cx.beginPath(); cx.arc(b.l + 64, b.t + 152, a ? 7 : 2, 0, 7); cx.arc(b.l + 124, b.t + 152, a ? 7 : 2, 0, 7); cx.fill();
    const lid = a ? 1.1 + Math.sin(now * 6) * 0.1 : 0;
    cx.save(); cx.translate(b.r - 6, b.t + 34); cx.rotate(lid); cx.fillStyle = lite; cx.fillRect(-boss.w + 2, -26, boss.w + 4, 30); cx.fillRect(-boss.w / 2 - 24, -44, 48, 20); cx.restore();
  } else if (boss.form === "gate") { // a ticket gate: its flaps only swing open while the card reader is held
    cx.fillStyle = mid; cx.beginPath(); cx.roundRect(b.l + 30, b.t + 40, boss.w - 60, boss.h - 40, 12); cx.fill();
    cx.fillStyle = dark; cx.fillRect(b.l + 60, b.t + 70, boss.w - 120, 60);
    cx.fillStyle = a ? "#ff5a4a" : "#5fd38a"; cx.fillRect(b.l + boss.w / 2 - 30, b.t + 86, 60, 24);
    cx.fillStyle = "#ffe08a"; cx.beginPath(); cx.arc(b.l + 40, b.t + 110, 14, 0, 7); cx.fill(); // the flashlight eye
  } else { // the head of a train, lamps for eyes; his cap rides on the roof
    cx.fillStyle = "#d9dde6"; cx.beginPath(); cx.roundRect(b.l, b.t + 40 - rear(), boss.w, boss.h - 40 + rear(), [60, 14, 14, 14]); cx.fill();
    cx.fillStyle = a ? "#c2416b" : "#0070bd"; cx.fillRect(b.l, b.t + boss.h - 120, boss.w, 16);
    cx.fillStyle = "#28344d"; cx.fillRect(b.l + 30, b.t + 90, boss.w - 60, 90);
    cx.fillStyle = a ? "#fff2a8" : "#888"; cx.beginPath(); cx.arc(b.l + 40, b.t + boss.h - 60, 16, 0, 7); cx.arc(b.l + 110, b.t + boss.h - 60, 16, 0, 7); cx.fill();
    cx.fillStyle = "#b9c0d0"; cx.fillRect(b.l + boss.w - 60, b.t + 10, 8, 40); // the whistle
  }
  if (a && !shut()) { // the weak spot: only open while the world is drunk
    const g = cx.createRadialGradient((m.l + m.r) / 2, (m.t + m.b) / 2, 10, (m.l + m.r) / 2, (m.t + m.b) / 2, 160); g.addColorStop(0, "rgba(255,140,70,0.95)"); g.addColorStop(1, "rgba(120,20,40,0.95)");
    cx.fillStyle = g;
    if (f.top) { cx.beginPath(); cx.ellipse((m.l + m.r) / 2, boss.y + 34, (m.r - m.l) / 2, 22, 0, 0, 7); cx.fill(); cx.fillStyle = "#ffd27a"; cx.font = "700 26px 'Noto Sans TC', sans-serif"; cx.textAlign = "center"; cx.fillText("↓", (m.l + m.r) / 2, boss.y - 30 + Math.sin(now * 6) * 6); }
    else { cx.beginPath(); cx.roundRect(m.l, m.t, m.r - m.l, m.b - m.t, 24); cx.fill(); cx.fillStyle = "#fff"; for (let y = m.t + 8; y < m.b - 8; y += 22) { cx.beginPath(); cx.moveTo(m.r, y); cx.lineTo(m.r - 18, y + 11); cx.lineTo(m.r, y + 22); cx.fill(); } }
    const cxp = f.top ? (m.l + m.r) / 2 - 35 : m.l + 10, cyp = f.top ? boss.y + 20 : m.t; // his cap stays on whatever he turns into
    cx.fillStyle = "#1c2847"; cx.fillRect(cxp, cyp - 40, 70, 16); cx.fillRect(cxp + 10, cyp - 52, 50, 14); cx.fillStyle = "#c9a227"; cx.fillRect(cxp + 28, cyp - 50, 14, 8);
  } else if (!f.top) {
    cx.fillStyle = "#3b4150"; cx.beginPath(); cx.roundRect(m.l + 10, (m.t + m.b) / 2 - 4, m.r - m.l - 20, 8, 4); cx.fill();
  }
  if (boss.form === "gate") { // the flaps: shut across the weak spot until the reader is held
    const sw = shut() ? 0 : a ? 1.2 + Math.sin(now * 9) * 0.15 : 0.9; cx.fillStyle = lite;
    for (const s of [-1, 1]) { cx.save(); cx.translate(b.l + 14, (s < 0 ? m.t + 14 : m.b - 14)); cx.rotate(s * sw); cx.fillRect(-14, -12, 120, 24); cx.fillStyle = "#ff5a4a"; cx.fillRect(84, -12, 10, 24); cx.fillStyle = lite; cx.restore(); }
    if (shut() && a) { cx.fillStyle = "#ffd27a"; cx.font = "700 22px 'Noto Sans TC', sans-serif"; cx.textAlign = "center"; cx.fillText("請刷卡", b.l + 60, b.t + 20); }
  }
  if (!a) { cx.fillStyle = "rgba(233,228,216,0.6)"; cx.font = "700 28px 'Noto Sans TC', sans-serif"; cx.textAlign = "center"; cx.fillText("Z z", b.l + boss.w / 2, b.t + 10 - Math.sin(now * 2) * 6); }
  if (!boss.flee && f_warn()) { cx.fillStyle = Math.floor(now * 8) % 2 ? "#ff5a4a" : "#ffd27a"; cx.font = "700 30px 'Noto Sans TC', sans-serif"; cx.textAlign = "center"; cx.fillText(boss.n % 2 === 0 ? "高！" : "低！", b.l - 30, boss.n % 2 === 0 ? roof - 200 : roof - 20); }
  cx.restore();
  const tot = boss.phases.reduce((n, p) => n + p.hp, 0), left = hpLeft();
  for (let i = 0; i < tot; i++) { cx.fillStyle = i < left ? "#ff6b6b" : "rgba(255,107,107,0.2)"; cx.fillRect(camX + VW / 2 - tot * 23 + i * 46, 18, 36, 10); }
  for (const g of boss.bags) { const hop = Math.abs(Math.sin(g.t * 8)) * 8; cx.fillStyle = "#2c2c30"; cx.beginPath(); cx.ellipse(g.x, g.y - 16 - hop, 18, 16, 0, 0, 7); cx.fill(); cx.fillStyle = "#555"; cx.fillRect(g.x - 4, g.y - 36 - hop, 8, 6); }
  for (const mb of boss.beams) { const bb = beamBox(mb); cx.fillStyle = "#b9c0d0"; cx.fillRect(bb.l, bb.t, bb.r - bb.l, bb.b - bb.t); cx.fillStyle = "#ff5a4a"; for (let y = bb.t; y < bb.b; y += 16) cx.fillRect(bb.l, y, bb.r - bb.l, 6); }
}
const f_warn = () => phase().beam && boss.stun <= 0 && boss.beamT < 0.7;
function drawScroll() { // riding a train: the tunnel streams past the windows
  const now = performance.now() / 1000;
  cx.fillStyle = "rgba(255,230,170,0.12)"; for (let k = 0; k < 6; k++) { const x = camX + VW - ((now * 900 + k * 260) % (VW + 260)); cx.fillRect(x, 120, 120, 10); }
  cx.fillStyle = "rgba(120,140,190,0.18)"; for (let k = 0; k < 4; k++) { const x = camX + VW - ((now * 1600 + k * 420) % (VW + 420)); cx.fillRect(x, 150, 30, room.roof * T - 300); }
}

// ---------- player
function stepPlayer(dt) {
  const left = keys.has("KeyA") || keys.has("ArrowLeft"), right = keys.has("KeyD") || keys.has("ArrowRight");
  const jumpHeld = keys.has("Space") || keys.has("KeyW") || keys.has("ArrowUp");
  const dir = pl.climbing ? 0 : (right ? 1 : 0) - (left ? 1 : 0); // no steering while climbing out of the shaft
  if (pl.launch) {
    pl.launch.t += dt; pl.launch.spin += dt * (pl.launch.dash && pl.ground ? 0 : 16) * Math.sign(pl.vx || pl.face);
    if (!pl.ground) pl.vx += dir * LAUNCH.steer * dt; // a little air control (none while a ground dash slides)
  } else {
    if (dir) pl.face = dir;
    const f = pl.ground ? floorUnder(pl.x, pl.y) : "";
    // riding a belt, a cart or a train roof: you keep that speed when you jump, and it bleeds away in the air
    if (pl.ground) pl.carry = pl.on ? pl.on.v : f === ">" ? BELT : f === "<" ? -BELT : 0;
    else pl.carry = Math.sign(pl.carry) * Math.max(0, Math.abs(pl.carry) - CARRY_DECAY * dt);
    if (pl.ground && f === "~") { // wine puddle: no brakes, and you only speed up the way you are sliding
      if (!pl.slide) pl.slide = { v: pl.vx };
      if (dir && (pl.slide.v === 0 || Math.sign(dir) === Math.sign(pl.slide.v))) pl.slide.v = Math.max(-SLIDE.max, Math.min(SLIDE.max, pl.slide.v + dir * SLIDE.acc * dt));
      pl.vx = pl.slide.v;
    } else { if (pl.ground) pl.slide = null; pl.vx = dir * P.run + pl.carry; }
  }
  pl.buffer -= dt; pl.coyote -= dt;
  if (!pl.launch && pl.buffer > 0 && (pl.ground || pl.coyote > 0)) { pl.vy = -P.jump; pl.ground = false; pl.coyote = 0; pl.buffer = 0; pl.cut = false; pl.noCut = false; pl.slide = null; }
  if (!jumpHeld && pl.vy < 0 && !pl.noCut) pl.cut = true;
  if (pl.vy >= 0) { pl.noCut = false; pl.climbing = false; }
  const g = pl.launch ? P.g * (pl.launch.t < LAUNCH.lowT ? LAUNCH.lowG : 1) : pl.vy > 0 ? P.g * P.fallMul : pl.cut ? P.g * P.cutMul : P.g;
  pl.vy = Math.min(pl.vy + g * dt, P.maxFall);
  // horizontal
  pl.x += pl.vx * dt;
  if (pl.launch) smash();
  let hit = hitsSolid(pBox());
  if (hit) {
    const tb = tBox(hit.x, hit.r), toLeft = pl.vx ? pl.vx > 0 : pl.x < tb.l + T / 2; pl.x = toLeft ? tb.l - P.w / 2 - 0.01 : tb.r + P.w / 2 + 0.01; // standing still (a warp): out the near side
    if (pl.launch) { pl.vx *= -0.3; quake(0.1, 5); } // thrown into a wall: bounce off it
    if (pl.slide) pl.slide.v = 0;
    pl.carry = 0;
  }
  // vertical
  const prevY = pl.y; pl.y += pl.vy * dt;
  if (pl.launch) smash();
  const wasGround = pl.ground, landing = pl.vy; pl.ground = false; pl.on = null;
  hit = hitsSolid(pBox());
  if (hit) {
    let tb = tBox(hit.x, hit.r);
    const feet = pl.vy > 0 && hitsSolid({ l: pl.x - P.w / 2, r: pl.x + P.w / 2, t: pl.y - 1, b: pl.y }); // only what is under the feet counts as a landing
    if (pl.vy > 0 && (!feet || tBox(feet.x, feet.r).t < prevY - 1)) { pl.y = tb.b + P.h + 0.01; pl.vy = 0; } // stuck in something above (after a warp): out under it, never up through it
    else if (pl.vy > 0) {
      hit = feet; tb = tBox(hit.x, hit.r);
      pl.y = tb.t; pl.ground = true;
      if (hit.c === "S") { // sofa: throws you back up, higher the harder you land
        pl.vy = -Math.min(1150, Math.max(900, landing * 1.2)); pl.ground = false; pl.noCut = true; pl.cut = false; pl.launch = null; quake(0.08, 3);
        return finishStep(wasGround);
      }
    } else { pl.y = tb.b + P.h + 0.01; pl.cut = true; }
    pl.vy = 0;
  }
  if (pl.vy >= 0 && !pl.ground) { // bodies, carts and train roofs are platforms you land on from above
    const tops = [...bodies.map(b => ({ box: bBox(b) })), ...carts.map(c => ({ box: { l: c.x, r: c.x + c.w, t: c.y, b: c.y + 12 }, on: c })), ...trains.filter(t => t.pass && t.roof).map(t => ({ box: trBox(t), on: { v: t.pass.dir * t.speed } })), ...(boss ? boss.trs.map(t => ({ box: btBox(t), on: t })).filter(o => o.box) : [])];
    const pb = pBox();
    for (const o of tops) { const bb = o.box; if (pb.r > bb.l + 4 && pb.l < bb.r - 4 && prevY <= bb.t + 0.5 && pl.y >= bb.t) { pl.y = bb.t; pl.vy = 0; pl.ground = true; pl.on = o.on || null; break; } }
  }
  if (pl.vy >= 0 && !pl.ground) { const top = oneWayTop(pBox(), prevY); if (top !== null) { pl.y = top; pl.vy = 0; pl.ground = true; } }
  finishStep(wasGround);
  // running into (or landing on) a tier-2 body throws you; standing still against it after a warp does nothing until you move into it
  const pb = pBox(); pb.b += 2;
  for (const b of bodies) {
    if (b.cool > 0) b.cool -= dt;
    if (b.tier < 2) continue;
    const touching = overlap(pb, bBox(b));
    const push = pl.launch ? pl.vx : dir; // a belt carrying you along does not count as running into it
    const landed = !b.touching && pl.y <= bBox(b).t + 3; // dropped onto it from above
    const into = landed || push * (b.x - pl.x) > 0 || (b.fresh && push !== 0);
    if (!touching) b.fresh = false;
    if (touching && into && b.cool <= 0 && !stop && (!pl.launch || pl.launch.t > 0.2)) { pl.launch = null; touchLaunch(b); }
    b.touching = touching;
  }
}
function finishStep(wasGround) {
  if (wasGround && !pl.ground && pl.vy >= 0) pl.coyote = 0.08;
  if (!wasGround && pl.ground) { pl.landT = 0.08; pl.climbing = false; if (pl.launch) quake(0.1, 4); }
  if (pl.ground && pl.launch && pl.launch.t > 0.12) {
    // a ground dash slides on, slowing down, and keeps bowling things over until it is back to running speed
    if (pl.launch.dash && Math.abs(pl.vx) > P.run) pl.vx -= Math.sign(pl.vx) * LAUNCH.dashDrag / 120;
    else pl.launch = null;
  }
  pl.animT += 1 / 120; for (const k of ["drinkT", "fartT", "landT"]) pl[k] = Math.max(0, pl[k] - 1 / 120);
}
function stepGuards(dt) {
  for (const g of guards) {
    if (!g.alive) { if (g.fly) { g.fly.vy += P.g * dt; g.x += g.fly.vx * dt; g.y += g.fly.vy * dt; g.fly.rot += dt * 12; } continue; }
    g.t += dt; const k = g.kind;
    const ahead = g.x + g.dir * (k.w / 2 + 2);
    const wall = solid(Math.floor(ahead / T), Math.floor((g.y - 10) / T)) || solid(Math.floor(ahead / T), Math.floor((g.y - k.h + 10) / T));
    const edge = !solid(Math.floor(ahead / T), Math.floor((g.y + 2) / T));
    const body = bodies.some(b => Math.abs(b.y - g.y) < 30 && (b.x - g.x) * g.dir > 0 && Math.abs(b.x - g.x) < BODY.w / 2 + k.w / 2 + 4);
    if (wall || edge || body) g.dir = -g.dir; else g.x += g.dir * k.speed * dt;
    if (!solid(Math.floor(g.x / T), Math.floor((g.y + 2) / T))) { g.vy = Math.min(g.vy + P.g * dt, 900); g.y += g.vy * dt; if (g.y > H + 120) g.alive = false; } else g.vy = 0;
  }
}
function stepBottles() {
  const pb = pBox();
  for (const b of bottles) {
    // Spent a bottle on a fart in the arena? It can be picked up on the next pass.
    if (room.arena && !b.holds && !b.locked && b !== anchor && b !== anchor?.prev) b.taken = false;
    const inside = overlap(pb, { l: b.x - 12, r: b.x + 12, t: b.y - 40, b: b.y });
    if (inside && !b.inside) {
      if (b.holds) { if (b.armed) { const body = bodies.find(o => o.bottle === b); if (body) { recall(body); say("走回酒瓶，收回身體"); } } }
      else if (!b.taken && grade < 2) { b.taken = true; b.prev = grade > 0 ? anchor : null; anchor = b; setGrade(grade + 1); pl.drinkT = 0.5; if (!room.arena) say(grade > 1 ? (isTouch ? "醉 2 瓶：按「身體」放二階身體" : "醉 2 瓶：按 J 放二階身體") : "喝一瓶"); }
    }
    if (!inside && b.inside && b.holds) b.armed = true;
    b.inside = inside;
  }
}
function stepRoom(dt) {
  roomT += dt; dayT += dt;
  for (const [k, tk] of (room.talks || []).entries()) { // a story beat: walking up to it starts a conversation and pauses the world
    const id = room.id + ":" + k;
    if (!seen.has(id) && pl.x >= tk.at && pl.ground) { seen.add(id); talk = { lines: tk.lines, i: 0, t: 0 }; if (tk.face) pl.face = tk.face; pl.vx = 0; keys.clear(); return; }
  }
  tickWorld(dt); updateSensors();
  { const pb = pBox(), inner = { l: pb.l + 6, r: pb.r - 6, t: pb.t + 6, b: pb.b - 6 }; // a shutter coming down on you
    for (let r = Math.floor(inner.t / T); r <= Math.floor(inner.b / T); r++) for (let x = Math.floor(inner.l / T); x <= Math.floor(inner.r / T); x++) if (raw(x, r) === "Z" && ch(x, r) === "Z") return die("被鐵捲門壓到"); }
  stepCarts(dt); stepTrains(dt);
  stepPlayer(dt);
  if (stop) return; // frozen this instant
  stepBottles(); stepCrates(dt); stepSigns(dt); stepDrinks();
  stepGuards(dt); stepTrash(dt);
  { const t0 = roomT; stepBoss(dt); if (roomT < t0 || stop) return; }
  const pb = pBox();
  for (const tr of trains) { const b = trBox(tr); if (b && pl.on?.v !== tr.pass.dir * tr.speed && overlap({ l: pb.l + 4, r: pb.r - 4, t: pb.t + 4, b: pb.b - 2 }, b)) return die("被列車撞到"); }
  if (!pl.launch) {
    if (onGlass({ l: pb.l + 6, r: pb.r - 6, t: pb.t, b: pb.b })) return die("踩到玻璃");
    for (const g of guards) if (g.alive && overlap({ l: pb.l + 4, r: pb.r - 4, t: pb.t + 4, b: pb.b }, gBox(g))) return die(g.kind === GUARD ? "被警衛抓到" : "被轉椅撞到");
    for (const t of trash) if (!t.dead && t.mode === "mon" && overlap({ l: pb.l + 4, r: pb.r - 4, t: pb.t + 4, b: pb.b }, mBox(t))) return die("被垃圾桶怪咬到");
    for (const s of signs) if ((s.s === "fall") && overlap(pb, sBox(s))) return die("被招牌砸到");
  }
  { let hot = false; each("E", (x, r) => { if (overlap(pb, { l: x * T, r: x * T + T, t: r * T + 14, b: r * T + T })) hot = true; }); if (hot) return die("碰到通電的第三軌"); }
  if (pl.y - P.h > H + 20) return die("掉下去了");
  const fr = Math.floor((pl.y - 1) / T), rowOk = !room.exitRows || (fr >= room.exitRows[0] && fr <= room.exitRows[1]); // exitRows: rows the feet may be in
  const exitRight = !room.arena && (!room.chase || boss.c1 === "gone") && pl.x > W - 2 && "right" in room.exit && rowOk && pl.y > 20 && pl.y - P.h < H, exitTop = pl.y < 4 && "top" in room.exit;
  if (exitRight || exitTop) {
    const t = roomT; best[room.id] = Math.min(best[room.id] || Infinity, t); lastTimes[room.id] = t;
    const target = room.exit.right ?? room.exit.top, next = target ? ROOMS.findIndex(o => o.id === target) : -1;
    if (next >= 0) { const keep = { y: pl.y, vx: pl.vx, vy: pl.vy, face: pl.face, launch: pl.launch, carry: pl.carry, ground: pl.ground };
      snapPan(); load(next, `${room.name}：${t.toFixed(1)} 秒`, keep); } else { finished = true; say(""); }
    renderTimes();
  }
  if (pl.x < P.w / 2) pl.x = P.w / 2;
  if (pl.x > W - P.w / 2 && (room.arena || !("right" in room.exit && rowOk))) pl.x = W - P.w / 2;
}
function renderTimes() {
  document.getElementById("times").innerHTML = ROOMS.filter(o => !o.story).map(o => `<span>${o.id.slice(1)} ${o.name}　<b>${lastTimes[o.id] ? lastTimes[o.id].toFixed(1) + " 秒" : "—"}</b>　最快 <b>${best[o.id] ? best[o.id].toFixed(1) + " 秒" : "—"}</b></span>`).join("");
}
function updateBrief() {
  for (const button of document.querySelectorAll?.("[data-encounter]") || []) {
    button.setAttribute("aria-pressed", String(button.dataset.encounter === room.id));
  }
  document.getElementById("roomName").textContent = room.story ? `劇情　${room.name}` : `${room.id.slice(1)}　${room.name}`;
  document.getElementById("roomGoal").textContent = room.brief.goal;
  document.getElementById("roomWhy").textContent = room.brief.why;
  const d = document.getElementById("roomWhy").parentElement; if (d && d.tagName === "DETAILS") d.open = false; // a new room starts with its answer folded away
}

// ---------- drawing
const C = { bg: "#151a28", bgDrunk: "#2a1f1a", tile: "#3a4258", tileTop: "#56607c", drunkTile: "#c9832b", teal: "#48d1bf", glass: "#a9e6f2", paper: "#e9e4d8", dim: "#9aa0b4", amber: "#f0a43a", body: "#8d98b8", coat: "#d98a3d" };
const LINE = ["#e3002c", "#008659", "#f8b61c", "#0070bd", "#c48c31"]; // route-map colours
function drawSprite(im, x, bottom, w, face = 1, alpha = 1, rot = 0) {
  if (!ready(im)) return false;
  const h = w * im.naturalHeight / im.naturalWidth;
  cx.save(); cx.globalAlpha = alpha; cx.translate(x, bottom - h / 2); cx.rotate(rot); cx.scale(face < 0 ? -1 : 1, 1);
  cx.drawImage(im, -w / 2, -h / 2, w, h); cx.restore(); return true;
}
function snapPan() { // remember the last frame of the room being left, to slide it away
  try { const c = document.createElement("canvas"); c.width = cv.width; c.height = cv.height; c.getContext("2d").drawImage(cv, 0, 0); pan = { img: c, t: 0.35 }; } catch (e) { pan = null; }
}
let panBuf = null;
function drawPanned() { // the camera pans from the old room to the new one, like Celeste
  draw(); if (!pan) return;
  try { if (!panBuf) { panBuf = document.createElement("canvas"); panBuf.width = cv.width; panBuf.height = cv.height; }
    const b = panBuf.getContext("2d"); b.clearRect(0, 0, cv.width, cv.height); b.drawImage(cv, 0, 0);
    const k = pan.t / 0.35, w = cv.width; cx.clearRect(0, 0, w, cv.height); cx.drawImage(pan.img, -(1 - k) * w, 0); cx.drawImage(panBuf, k * w, 0); } catch (e) {}
}
function draw() {
  cx.save();
  if (shake.t > 0) cx.translate((Math.random() - 0.5) * shake.m * 2, (Math.random() - 0.5) * shake.m * 2);
  camX = camFix != null ? camFix : boss && !room.chase && !boss.flee && !boss.dead ? Math.floor(boss.x / VW) * VW : Math.max(0, Math.min(W - VW, pl.x - VW / 2)); // a boss fight holds the camera on its car
  cx.translate(-camX, 0);
  cx.fillStyle = world > 0 ? C.bgDrunk : C.bg; cx.fillRect(-20, -20, W + 40, H + 40);
  cx.fillStyle = world > 0 ? "rgba(240,164,58,0.05)" : "rgba(120,140,190,0.05)";
  for (let i = 0; i < 9; i++) cx.fillRect(80 + i * 135, 60, 70, 120);
  if (room.dawn) { const g = cx.createLinearGradient(0, 0, 0, H); g.addColorStop(0, "#f3a86b"); g.addColorStop(0.55, "#6b5a7a"); g.addColorStop(1, "#2a2a3d"); cx.fillStyle = g; cx.fillRect(0, 0, W, H); }
  if (room.scroll && !room.chase) drawScroll();
  drawDecor();
  const now = performance.now() / 1000;
  for (const tr of trains) { // rails, and the warning lights at the end the next train comes from
    const y = tr.rail * T; cx.fillStyle = "#4a4f60"; cx.fillRect(0, y - 4, W, 4); cx.fillStyle = "#2a2e3a"; for (let x = 0; x < W; x += 30) cx.fillRect(x, y - 2, 14, 2);
    const left = nextTrain(tr), dir = world > 0 && tr.drunkDir ? tr.drunkDir : tr.dir;
    if (!shot && !tr.pass && left < TRAIN.warn && Math.floor(now * 8) % 2 === 0) {
      const ex = dir > 0 ? 18 : W - 18; cx.fillStyle = "#ff4d3a"; cx.beginPath(); cx.arc(ex, y - TRAIN.h / 2, 12, 0, 7); cx.fill();
      cx.fillStyle = "rgba(255,77,58,0.18)"; cx.fillRect(0, y - TRAIN.h, W, TRAIN.h);
      cx.fillStyle = "#ffd2c8"; cx.font = "700 22px 'Noto Sans TC', sans-serif"; cx.textAlign = "center"; cx.fillText(dir > 0 ? "列車 →" : "← 列車", ex + (dir > 0 ? 50 : -50), y - TRAIN.h / 2 + 8);
    }
  }
  const x0 = Math.max(0, Math.floor(camX / T) - 1), x1 = Math.min(COLS, x0 + 35);
  for (let r = 0; r < ROWS; r++) for (let x = x0; x < x1; x++) {
    const c = ch(x, r), base = raw(x, r), d = drunkCh(x, r), px = x * T, py = r * T;
    if (room.arena && (base === "台" || r >= room.roof)) continue;
    if (c === "#") {
      const drunkOnly = base !== "#";
      if (room.chase && !drunkOnly) { drawChaseSteel(x, r, px, py); continue; }
      const roof = !drunkOnly && room.arena && r <= 3;
      cx.fillStyle = roof ? (r === 3 ? "#293940" : "#19252e") : drunkOnly ? C.drunkTile : C.tile; cx.fillRect(px, py, T, T);
      if (roof && ch(x, r + 1) !== "#") { cx.fillStyle = "#738285"; cx.fillRect(px, py + T - 4, T, 4); }
      if (ch(x, r - 1) !== "#") { cx.fillStyle = drunkOnly ? "#f3b25a" : C.tileTop; cx.fillRect(px, py, T, 4); }
    } else if (d === "#" || (SWAP.includes(d) && c !== d)) { cx.strokeStyle = "rgba(240,164,58,0.45)"; cx.setLineDash([5, 5]); cx.strokeRect(px + 2, py + 2, T - 4, T - 4); cx.setLineDash([]); }
    if (d === "_" && world > 0) { cx.strokeStyle = "rgba(154,160,180,0.35)"; cx.setLineDash([3, 5]); cx.strokeRect(px + 2, py + 2, T - 4, T - 4); cx.setLineDash([]); }
    if (d === "=") { // the route map on the wall: drunk, its lines become ledges
      const col = LINE[r % LINE.length];
      if (world > 0) { cx.fillStyle = col; cx.fillRect(px, py, T, 8); cx.fillStyle = "#fff"; if (x % 3 === 0) { cx.beginPath(); cx.arc(px + T / 2, py + 4, 5, 0, 7); cx.fill(); } }
      else { cx.globalAlpha = 0.35; cx.fillStyle = col; cx.fillRect(px, py + 2, T, 4); cx.globalAlpha = 1; }
    }
    if (base === "H") { cx.fillStyle = held ? "rgba(72,209,191,0.45)" : "rgba(72,209,191,0.14)"; cx.fillRect(px + 2, py + 2, T - 4, T - 4); cx.strokeStyle = C.teal; cx.lineWidth = 2; cx.setLineDash([4, 4]); cx.strokeRect(px + 3, py + 3, T - 6, T - 6); cx.setLineDash([]); cx.fillStyle = C.teal; cx.fillRect(px + 6, py + T - 6, T - 12, 4); }
    if (base === "G" || base === "g") {
      if (c === base) { cx.fillStyle = base === "G" ? "#2f8f86" : "#3fb8aa"; cx.fillRect(px + (base === "G" ? 6 : 0), py, T - (base === "G" ? 12 : 0), base === "G" ? T : 12); cx.fillStyle = "#7fe6da"; cx.fillRect(px + (base === "G" ? 6 : 0), py, base === "G" ? 4 : T, base === "G" ? T : 3); }
      else { cx.strokeStyle = "rgba(72,209,191,0.4)"; cx.lineWidth = 1.5; cx.setLineDash([3, 5]); cx.strokeRect(px + (base === "G" ? 6 : 1), py + 1, T - (base === "G" ? 12 : 2), base === "G" ? T - 2 : 11); cx.setLineDash([]); }
    }
    if (c === "X") { cx.fillStyle = "#8a5a2b"; cx.fillRect(px + 1, py, T - 2, T); cx.fillStyle = "#6b4220"; cx.fillRect(px + 1, py + 12, T - 2, 3); cx.fillRect(px + 1, py + 27, T - 2, 3); cx.fillStyle = "#b07a40"; cx.fillRect(px + 6, py + 4, 3, 3); cx.fillRect(px + T - 10, py + T - 8, 3, 3); }
    if (c === ">" || c === "<") {
      cx.fillStyle = "#2e3547"; cx.fillRect(px, py, T, T); cx.fillStyle = "#5f7da1"; cx.fillRect(px, py, T, 6);
      const k = c === ">" ? 1 : -1, off = ((now * BELT * k) % 20 + 20) % 20;
      cx.fillStyle = "#9cc2e6"; for (let i = -1; i < 3; i++) cx.fillRect(px + off + i * 20, py + 1, 8, 3);
    }
    if (c === "S") { cx.fillStyle = "#7b3b5e"; cx.beginPath(); cx.roundRect(px + 1, py + 6, T - 2, T - 6, 6); cx.fill(); cx.fillStyle = "#a8567f"; cx.fillRect(px + 3, py + 6, T - 6, 8); }
    if (c === "=" && d !== "=" && !room.arena && base !== "架" && base !== "椅") { cx.fillStyle = "#7d6a55"; cx.fillRect(px, py, T, 6); cx.fillStyle = "#a38a6c"; cx.fillRect(px, py, T, 2); }
    if (base === "E") {
      if (room.chase && r < room.roof && (raw(x-1,r)!=="E" || raw(x+1,r)!=="E")) {
        cx.fillStyle="#445158"; cx.fillRect(px+T/2-2,0,4,py+14);
        cx.fillStyle="#73807c";
        for (let k=0;k<3;k++) cx.fillRect(px+T/2-6,py-8+k*6,12,3);
      }
      cx.fillStyle = "#1b1e28"; cx.fillRect(px, py + 10, T, T - 10);
      cx.fillStyle = "#6d7488"; cx.fillRect(px, py + 10, T, 5);
      cx.fillStyle = "#d9b23a"; cx.fillRect(px, py + 22, T, 6);
      if ((x * 7 + Math.floor(now * 9)) % 23 === 0) { cx.fillStyle = "#bfe8ff"; cx.fillRect(px + 10, py + 14, 3, 8); }
    }
    if (c === "^") { cx.fillStyle = C.glass; for (let k = 0; k < 3; k++) { cx.beginPath(); cx.moveTo(px + 6 + k * 10, py + T); cx.lineTo(px + 11 + k * 10, py + T - 18 - (k % 2) * 6); cx.lineTo(px + 16 + k * 10, py + T); cx.fill(); } }
    if (base === "C") {
      const st = crates.get(key(x, r));
      if (!st || !st.gone) { const j = st ? Math.sin(now * 60) * 2 : 0; cx.fillStyle = "#b8925a"; cx.fillRect(px + 2 + j, py + 2, T - 4, T - 4); cx.fillStyle = "#8f6d3e"; cx.fillRect(px + 2 + j, py + T / 2 - 2, T - 4, 4); cx.fillRect(px + T / 2 - 2 + j, py + 2, 4, T / 2); }
      else { cx.strokeStyle = "rgba(184,146,90,0.35)"; cx.setLineDash([3, 5]); cx.strokeRect(px + 3, py + 3, T - 6, T - 6); cx.setLineDash([]); }
    }
    if (c === "~") { cx.fillStyle = "#3a2a3a"; cx.fillRect(px, py, T, T); cx.fillStyle = "#c2416b"; cx.fillRect(px, py, T, 7); cx.fillStyle = "rgba(255,180,200,0.6)"; cx.fillRect(px + ((now * 40 + x * 13) % 30), py + 1, 8, 2); }
    if (base === "Z") {
      const s = shutPhase(x);
      cx.fillStyle = "#2b2f3c"; cx.fillRect(px + 4, py, T - 8, 3); // the slot it drops from
      if (s.closed) { const hgt = T * s.k; cx.fillStyle = "#7d8596"; cx.fillRect(px + 2, py, T - 4, hgt); cx.fillStyle = "#5b6272"; for (let k = 6; k < hgt; k += 8) cx.fillRect(px + 2, py + k, T - 4, 2); }
      else if (s.warn && Math.floor(now * 10) % 2 === 0) { cx.fillStyle = "rgba(255,80,60,0.35)"; cx.fillRect(px + 2, py, T - 4, T); }
    }
  }
  if (room.chase) {
    // The third rail is dangerous along the full track. Keep its bright live edge visible below the carriage.
    cx.fillStyle = "#444f55"; cx.fillRect(camX - 20, 656, VW + 40, 4);
  }
  if (room.arena) drawCarUnderframe();
  for (const c of carts) { cx.fillStyle = "#9b7b52"; cx.fillRect(c.x, c.y, c.w, 10); cx.fillStyle = "#c9a26d"; cx.fillRect(c.x, c.y, c.w, 3); cx.fillStyle = "#333"; cx.beginPath(); cx.arc(c.x + 10, c.y + 14, 5, 0, 7); cx.arc(c.x + c.w - 10, c.y + 14, 5, 0, 7); cx.fill(); }
  for (const b of bodies) if (b.linked) { // the first bottle is tied to the second one until the body comes back
    const a = b.linked, z = b.bottle; cx.save(); cx.strokeStyle = "rgba(240,164,58,0.55)"; cx.lineWidth = 2; cx.setLineDash([6, 6]); cx.lineDashOffset = -clock * 20;
    cx.beginPath(); cx.moveTo(a.x, a.y - 12); cx.lineTo(z.x, z.y - 12); cx.stroke(); cx.restore();
    cx.strokeStyle = "rgba(240,164,58,0.8)"; cx.lineWidth = 2; cx.strokeRect(a.x - 8, a.y - 22, 16, 10); }
  for (const b of bottles) drawSprite(SPR[b.taken ? "bottle-empty" : "bottle"], b.x, b.y + 2, b.taken ? 18 : 26, 1, b.taken ? 0.45 : 1);
  for (const d of drinks) if (d.s !== "got") { cx.fillStyle = "#ff7ab8"; cx.beginPath(); cx.moveTo(d.x - 11, d.y - 12); cx.lineTo(d.x + 11, d.y - 12); cx.lineTo(d.x, d.y + 2); cx.fill(); cx.fillStyle = "#ddd"; cx.fillRect(d.x - 1, d.y + 2, 2, 9); cx.fillRect(d.x - 6, d.y + 10, 12, 2); }
  for (const s of signs) if (s.s !== "gone") { const j = s.s === "warn" ? Math.sin(now * 70) * 3 : 0; cx.fillStyle = s.s === "warn" ? "#ffe27a" : "#e0b84a"; cx.fillRect(s.x - T / 2 + 3 + j, s.y + 2, T - 6, 22); cx.fillStyle = "#222"; cx.fillRect(s.x - 8 + j, s.y + 9, 16, 4); if (s.s === "idle") { cx.fillStyle = "#666"; cx.fillRect(s.x - 1, s.y - 2, 2, 4); } }
  for (const b of bodies) drawBody(b);
  for (const g of guards) drawGuard(g);
  for (const t of trash) drawTrash(t);
  for (const tr of trains) drawTrain(tr);
  drawBoss();
  if (room.arena || room.chase) drawCarFurniture();
  if (room.npc && !boss) drawLiao(room.npc.x, room.npc.y, room.npc.face || -1, 1);
  if (!shot) drawPlayer();
  for (const p of puffs) {
    if (p.chip) { cx.fillStyle = p.chip; for (let k = 0; k < 6; k++) cx.fillRect(p.x + Math.cos(k * 1.7) * (1 - p.t) * 90, p.y + Math.sin(k * 2.3) * (1 - p.t) * 70 + (1 - p.t) * 60, 6, 6); }
    else { cx.fillStyle = `rgba(233,228,216,${p.t * 1.6})`; cx.beginPath(); cx.arc(p.x, p.y, Math.max(2, 26 - p.t * 40), 0, 7); cx.fill(); }
  }
  cx.restore();
  if (shot) return;
  drawHud();
  drawTalk();
}
// ---------- story: Liao, the night-shift station man, and the things in the station
function drawLiao(x, y, face, k) {
  const now = performance.now() / 1000;
  cx.save(); cx.translate(x, y); cx.scale(k * face, k);
  if (k === 1) { cx.fillStyle = "rgba(255,236,170,0.10)"; cx.beginPath(); cx.moveTo(26, -46); cx.lineTo(170, -10); cx.lineTo(170, 34); cx.fill(); } // flashlight beam
  cx.fillStyle = "#1f2d4d"; cx.fillRect(-13, -34, 10, 34); cx.fillRect(3, -34, 10, 34);             // trousers
  cx.fillStyle = "#2b3d66"; cx.beginPath(); cx.roundRect(-18, -76, 36, 46, 6); cx.fill();            // jacket
  cx.fillStyle = "#c9a227"; cx.fillRect(-2, -72, 4, 4); cx.fillRect(-2, -62, 4, 4); cx.fillRect(-2, -52, 4, 4); // buttons
  cx.fillStyle = "#2b3d66"; cx.fillRect(14, -70, 8, 26); cx.fillStyle = "#e9e4d8"; cx.fillRect(16, -48, 10, 6); cx.fillStyle = "#ffe08a"; cx.fillRect(24, -50, 6, 10); // arm, torch
  cx.fillStyle = "#e3bf98"; cx.beginPath(); cx.arc(0, -90, 14, 0, 7); cx.fill();                    // head
  cx.fillStyle = "#9b9b9b"; cx.fillRect(2, -86, 12, 4);                                                // grey moustache
  cx.fillStyle = "#222"; cx.fillRect(5, -94, 3, 3);                                                    // eye
  cx.fillStyle = "#1c2847"; cx.fillRect(-15, -108, 30, 10); cx.fillRect(-2, -100, 20, 4);              // cap and brim
  cx.fillStyle = "#c9a227"; cx.fillRect(-4, -106, 8, 5);                                               // badge
  cx.restore();
  if (k === 1 && Math.floor(now * 1.5) % 4 === 0) { cx.fillStyle = "rgba(233,228,216,0.5)"; cx.font = "500 16px 'Noto Sans TC', sans-serif"; cx.textAlign = "center"; cx.fillText("…", x, y - 120); }
}
// Door openings are positioned independently of windows, so the furniture never blocks a door.
function drawPassengerBays(left, right, top, floor, doors) {
  const wall = SPR.carriageWall, height = floor - top;
  cx.fillStyle = "#3b5356"; cx.fillRect(left, top, right - left, floor - top);
  if (!ready(wall)) return;
  let wallStart = left;
  for (const [doorL,doorR] of [...doors, [right/T,right/T]]) {
    const end = doorL*T, width = end - wallStart;
    // Use a blank wall panel in a narrow corner. Give larger bays properly proportioned panes.
    const count = Math.ceil(width / 450), bay = count ? width/count : 0;
    for (let n=0; n<count; n++) {
      const x = wallStart+n*bay;
      if (x+bay < camX || x > camX+VW) continue;
      if (bay < 91) {
        cx.drawImage(wall, 0, 0, 40, 540, x, top, bay, height);
        continue;
      }
      const single = bay < 235;
      cx.drawImage(wall, 884, 0, single ? 344 : 736, 540, x, top, bay, height);
      // Each moving reflection is constrained to the glass in its own pane.
      const panes = single ? [[.08,.98]] : [[.07,.49],[.53,.89]];
      for (const [l,r] of panes) {
        const at = ((x*.19 + roomT*330) % 410);
        const a = Math.max(l*bay, r*bay-at), b = Math.min(r*bay,r*bay-at+32);
        if (b>a) {
          cx.fillStyle="rgba(225,188,124,.28)"; cx.fillRect(x+a,top+height*.51,b-a,2.3);
        }
      }
    }
    if (doorR>doorL)
      cx.drawImage(wall, 504, 0, 350, 540, end, top, (doorR-doorL)*T, height);
    wallStart = doorR*T;
  }
  cx.fillStyle = "rgba(16,32,41,.24)"; cx.fillRect(left, top, right - left, floor - top);
}

function drawGangway(x, top, floor) {
  // Rubber bellows and the threshold sit behind the runner.
  const w = 54;
  cx.fillStyle = "#27353a"; cx.fillRect(x - w/2, top, w, floor - top);
  for (let i = -22; i <= 22; i += 8) {
    cx.fillStyle = "#445053"; cx.fillRect(x + i, top + 3, 3, floor - top - 7);
  }
  cx.fillStyle = "#81918a"; cx.fillRect(x - w/2 - 3, top, 3, floor - top);
  cx.fillRect(x + w/2, top, 3, floor - top);
}

function carriageSign(x, y, caption) {
  cx.save();
  cx.font = "bold 17px 'Microsoft JhengHei',sans-serif"; cx.textAlign = "center";
  const w = cx.measureText(caption).width + 24;
  cx.fillStyle = "#324747"; cx.fillRect(x - w/2 - 2, y - 2, w + 4, 29);
  cx.fillStyle = "#192a2e"; cx.fillRect(x - w/2, y, w, 25);
  cx.fillStyle = "#d6c89c"; cx.fillText(caption, x, y + 18); cx.restore();
}

function drawCabBack(floor) {
  const x = 925, width = VW - x, top = 160;
  const paint = cx.createLinearGradient(x, top, VW, floor);
  paint.addColorStop(0, "#566669"); paint.addColorStop(1, "#293f49");
  cx.fillStyle = paint; cx.fillRect(x, top, width, floor - top);
  cx.fillStyle = "#94a6a0"; cx.fillRect(x, top, 6, floor - top);
  cx.fillStyle = "#233338"; cx.fillRect(x + 7, top, 8, floor - top);
  cx.fillStyle = "#25383f"; cx.beginPath(); cx.roundRect(x + 28, top + 49, width - 63, 156, 17); cx.fill();
  const glass = cx.createLinearGradient(x, top + 50, VW, top + 209);
  glass.addColorStop(0, "#42565e"); glass.addColorStop(.6, "#263b47"); glass.addColorStop(1, "#152530");
  cx.fillStyle = glass; cx.beginPath(); cx.roundRect(x + 35, top + 56, width - 78, 139, 12); cx.fill();
  cx.strokeStyle = "#65777a"; cx.lineWidth = 3; cx.beginPath();
  cx.moveTo(x + 52, top + 187); cx.lineTo(x + 93, top + 151); cx.lineTo(x + 136, top + 127); cx.stroke();
  cx.fillStyle = "#485851"; cx.fillRect(x + 29, top + 216, width - 66, 5);
  carriageSign(x + width/2, top + 9, "駕駛室");
}

function drawCarriageWall() {
  const floor = room.roof * T;
  if (room.arena) {
    drawPassengerBays(0, 925, 168, floor, [[1,5]]);
    drawCabBack(floor);
    return;
  }
  const top = floor - 255;
  // Tunnel fixtures slide past the moving train. Crossbeams and wires in the play plane stay crisp.
  const offset=(roomT*520+camX*.45)%400;
  for (let k=-1; k<5; k++) {
    const x=camX+k*400-offset;
    cx.fillStyle="#252e36"; cx.fillRect(x,5,14,H-40);
    cx.fillStyle="#353c3d"; cx.fillRect(x-24,68,64,10);
    cx.fillStyle="#7b735d"; cx.fillRect(x-19,72,54,3);
  }
  for (const {start,end,doors} of room.carBodies) {
    const left = start*T, right = end*T;
    if (right < camX - T || left > camX + VW + T) continue;
    // The metal wall continues behind damaged floor panels. Only a genuine car end exposes the tunnel.
    const exposed = start >= 99 && start < 165;
    const wallTop = exposed ? 280 : top;
    const liningEnd = end === 96 ? 93*T : right;
    if (!exposed) {
      cx.fillStyle = "#3b4e54"; cx.fillRect(left, 200, liningEnd-left, top-200);
      cx.fillStyle = "#46585c"; cx.fillRect(left, 218, liningEnd-left, 20);
      cx.fillStyle = "#596667"; cx.fillRect(left, top-4, liningEnd-left, 4);
    }
    for (let x = left+80; !exposed && x < liningEnd-85; x += 148) {
      cx.fillStyle = "#304248"; for (let k=0;k<9;k++) cx.fillRect(x+k*6, 224, 3, 10);
    }
    drawPassengerBays(left, right, wallTop, floor, doors);
    drawGangway(left + T/2, exposed ? 280 : 200, floor);
    drawGangway(right - T/2, exposed || end === 96 ? 280 : 200, floor);
    // Under a break the floor and its equipment are both missing.
    for (let col=start; col<end; col++) if (raw(col, room.roof) === "#" && ch(col, room.roof) === "#") {
      const x=col*T;
      cx.fillStyle="#253138"; cx.fillRect(x, floor+T, T, 15);
      if (col%5 < 3) {
        cx.fillStyle="#2d3c42"; cx.fillRect(x+1, floor+56, T-2, 23);
        cx.fillStyle="#1e2c34"; cx.fillRect(x+4, floor+63, T-8, 3);
      }
    }
    for (const axle of [start+4,end-5]) {
      if (raw(axle,room.roof) !== "#" || ch(axle,room.roof) !== "#") continue;
      const x = (axle+.5)*T, y = floor+88;
      cx.fillStyle="#17222a"; cx.beginPath(); cx.arc(x,y,27,0,Math.PI*2); cx.fill();
      cx.strokeStyle="#3e5057"; cx.lineWidth=4; cx.stroke();
      cx.fillStyle="#42525a"; cx.beginPath(); cx.arc(x,y,8,0,Math.PI*2); cx.fill();
    }
  }
  // Both hatches are in the actual break in the roof, with their frames on the far wall.
  for (const [col, caption] of [[93,"檢修口 ↑"],[163,"↓ 回車廂"]]) {
    const x=col*T;
    if (x+100<camX || x-120>camX+VW) continue;
    cx.fillStyle="#536468"; cx.fillRect(x-6,233,6,59); cx.fillRect(x+2*T,233,6,59);
    cx.fillStyle="#e2b67b"; cx.fillRect(x-6,234,6,8); cx.fillRect(x+2*T,234,6,8);
    carriageSign(x+T, 307, caption);
  }
  if (camX < VW) carriageSign(607,234,"往車頭  →");
  if (camX + VW > W - 460) carriageSign(W-226,234,"駕駛室  →");
}

function drawChaseSteel(col, row, x, y) {
  const floor = room.roof;
  // Solid ceiling: keep all the space above the aisle closed and visually recess it.
  if (row < 5 && raw(col,0)==="#" && raw(col,4)==="#") {
    cx.fillStyle = row < 4 ? "#19252e" : "#293940"; cx.fillRect(x,y,T,T);
    if (row===4) {
      cx.fillStyle="#34454a"; cx.fillRect(x,y+20,T,5);
      cx.fillStyle="#6a7877"; cx.fillRect(x,y+T-5,T,5);
    }
    return;
  }
  if (row===floor) {
    cx.fillStyle="#3e5054"; cx.fillRect(x,y,T,T);
    cx.fillStyle="#b9b399"; cx.fillRect(x,y,T,4);
    cx.fillStyle="#647371"; cx.fillRect(x,y+12,T,3);
    cx.fillStyle="#27353c"; cx.fillRect(x,y+28,T,12);
    if (col%2===0) { cx.fillStyle="#899592"; cx.fillRect(x+7,y+19,3,3); }
    // Exposed flanges identify the two ends of a torn floor panel.
    for (const side of [-1,1]) if (col+side>=0 && col+side<COLS && ch(col+side,row)!=="#") {
      const edge=side<0?x+1:x+T-9;
      cx.fillStyle="#9c7962"; cx.fillRect(edge,y+4,8,T-5);
      cx.fillStyle="#c8a67e"; cx.fillRect(edge+2,y+8,3,5); cx.fillRect(edge+2,y+24,3,5);
    }
    return;
  }
  // The steel sill at roof level is continuous except over a real hatch or coupling.
  cx.fillStyle="#34464c"; cx.fillRect(x,y,T,T);
  if (row <= 6 && raw(col,row-1)!=="#") {
    cx.fillStyle="#9eaca5"; cx.fillRect(x,y,T,5);
    cx.fillStyle="#5d6e6c"; cx.fillRect(x,y+7,T,5);
  }
  if (ch(col,row+1)!=="#") { cx.fillStyle="#76847d"; cx.fillRect(x,y+T-4,T,4); }
  if (row>=5 && row<floor && ch(col-1,row)!=="#") {
    cx.fillStyle="#677877"; cx.fillRect(x+2,y,3,T);
  }
}

function drawCarFurniture() {
  const floor = room.roof * T;
  for (const f of room.decor) {
    const { x, y, w } = f;
    if (x+w < camX || x > camX+VW) continue;
    if (f.k === "metroSeat" || f.k === "seatBase") {
      if (f.k === "seatBase") {
        cx.fillStyle = "#394d52"; cx.fillRect(x,y,w,floor-y);
        cx.fillStyle = "#577177"; cx.fillRect(x+3,y+9,w-6,12);
        cx.fillStyle = "#28393e"; cx.fillRect(x+4,floor-5,w-8,5);
      }
      // Low, wall-mounted molded seats. The cushion edge is the actual landing surface.
      for (let i = x; i < x + w; i += T) {
        cx.fillStyle = "#213b46"; cx.beginPath(); cx.roundRect(i + 1, y - 37, T - 2, 44, [8,8,3,3]); cx.fill();
        cx.fillStyle = "#407782"; cx.beginPath(); cx.roundRect(i + 4, y - 33, T - 8, 32, 5); cx.fill();
        cx.fillStyle = "#73a5a6"; cx.fillRect(i + 3, y, T - 6, 4);
      }
      if (f.k === "metroSeat") {
        cx.fillStyle = "#55686b"; cx.fillRect(x + 9, y + 7, 8, floor - y - 7); cx.fillRect(x + w - 17, y + 7, 8, floor - y - 7);
      }
      cx.strokeStyle = "#90a29d"; cx.lineWidth = 4; cx.beginPath();
      cx.moveTo(x+4,y+5); cx.lineTo(x+4,y-22); cx.quadraticCurveTo(x+4,y-28,x+12,y-28);
      cx.moveTo(x+w-4,y+5); cx.lineTo(x+w-4,y-22); cx.quadraticCurveTo(x+w-4,y-28,x+w-12,y-28); cx.stroke();
    } else if (f.k === "luggageRack") {
      cx.strokeStyle = "#728b8c"; cx.lineWidth = 4;
      for (const end of [x + 10, x + w - 12]) {
        cx.beginPath(); cx.moveTo(end, y + 3); cx.lineTo(end + 9, y + 25); cx.lineTo(end + 21, y + 3); cx.stroke();
      }
      cx.fillStyle = "#7a9291"; cx.fillRect(x, y, w, 12);
      cx.fillStyle = "#33454c"; for (let i = x + 4; i < x + w - 8; i += 14) cx.fillRect(i, y + 4, 9, 4);
      cx.fillStyle = "#f2c986"; cx.fillRect(x, y, w, 3);
    } else if (f.k === "broadcastDesk") {
      cx.fillStyle = "#263d43"; cx.fillRect(x, y, w, floor - y);
      cx.fillStyle = "#526762"; cx.fillRect(x, y + 9, w, 9);
      cx.fillStyle = "#bcae90"; cx.fillRect(x, y, w, 6);
      for (let i = x + 12; i + 40 < x + w; i += 86) {
        cx.fillStyle = "#20353c"; cx.fillRect(i, y + 29, 72, 65);
        cx.fillStyle = "#425552"; for (let slot = 0; slot < 4; slot++) cx.fillRect(i + 10, y + 40 + slot * 8, 51, 2);
      }
      const sx = x + 12, sy = y - 23;
      cx.fillStyle = "#17252b"; cx.beginPath(); cx.roundRect(sx, sy, 64, 24, 4); cx.fill();
      cx.fillStyle = room.arena === "hard" ? "#ea9272" : "#eac581"; cx.fillRect(sx + 6, sy + 5, 5, 4);
      cx.fillStyle = "#788080"; for (let i=0; i<6; i++) cx.fillRect(sx + 17 + i*6, sy + 6, 2, 12);
    }
  }
}

function drawCarUnderframe() {
  const floor = room.roof * T;
  // A section through the carriage: the visible walking edge is the top of the floor slab.
  cx.fillStyle = "#26343c"; cx.fillRect(0, floor, VW, 26);
  cx.fillStyle = "#c0b297"; cx.fillRect(0, floor, VW, 4);
  cx.fillStyle = "#53656a"; cx.fillRect(0, floor + 17, VW, 4);
  cx.fillStyle = "#141d25"; cx.fillRect(0, floor + 26, VW, H - floor - 26);
  for (const axle of [215, 320, 960, 1065]) {
    cx.fillStyle = "#0c131b"; cx.beginPath(); cx.arc(axle, floor + 70, 37, 0, 7); cx.fill();
    cx.strokeStyle = "#38434b"; cx.lineWidth = 5; cx.stroke();
    cx.fillStyle = "#49525a"; cx.beginPath(); cx.arc(axle, floor + 70, 11, 0, 7); cx.fill();
  }
  cx.fillStyle = "#29353f"; cx.fillRect(0, floor + 107, VW, 7);
}

function drawDecor() {
  if (room.chase || room.arena) drawCarriageWall();
  for (const d of room.decor || []) {
    if (d.k === "gate") { cx.fillStyle = "#6d7488"; cx.fillRect(d.x - 16, d.y - 90, 32, 90); cx.fillStyle = d.open ? "#5fd38a" : "#ff5a4a"; cx.fillRect(d.x - 8, d.y - 82, 16, 8); cx.fillStyle = "#b9c0d0"; cx.fillRect(d.x + 16, d.y - 60, 34, 10); }
    else if (d.k === "seats") { // inside a car: long seats under the windows, poles and hand straps
      const dy = room.roof ? room.roof * T - 560 : 0; cx.save(); cx.translate(0, dy);
      cx.fillStyle = "rgba(20,24,36,0.55)"; for (let x = d.x - 160; x < d.x + 900; x += 180) cx.fillRect(x, 150, 140, 220);
      cx.fillStyle = "#3d5f8f"; cx.fillRect(d.x - 180, 520, 1100, 40); cx.fillStyle = "#2b4468"; cx.fillRect(d.x - 180, 500, 1100, 20);
      cx.fillStyle = "#b9c0d0"; for (let x = d.x - 120; x < d.x + 900; x += 260) cx.fillRect(x, 80, 6, 440);
      cx.strokeStyle = "#b9c0d0"; cx.lineWidth = 3; cx.beginPath(); cx.moveTo(d.x - 180, 100); cx.lineTo(d.x + 920, 100); cx.stroke();
      cx.fillStyle = "#e9e4d8"; for (let x = d.x - 150; x < d.x + 900; x += 60) { cx.fillRect(x, 100, 2, 40); cx.beginPath(); cx.arc(x + 1, 148, 9, 0, 7); cx.strokeStyle = "#e9e4d8"; cx.lineWidth = 3; cx.stroke(); } cx.restore(); }
    else if (d.k === "hat") { cx.fillStyle = "#1c2847"; cx.fillRect(d.x - 22, d.y - 14, 44, 14); cx.fillRect(d.x - 6, d.y - 4, 30, 5); cx.fillStyle = "#c9a227"; cx.fillRect(d.x - 6, d.y - 12, 12, 7); }
    else if (d.k === "bench") { cx.fillStyle = "#7a5a3a"; cx.fillRect(d.x - 60, d.y - 34, 120, 10); cx.fillRect(d.x - 54, d.y - 24, 8, 24); cx.fillRect(d.x + 46, d.y - 24, 8, 24); }
    else if (d.k === "sign") { cx.font = "700 22px 'Noto Sans TC', sans-serif"; const w = cx.measureText(d.text).width + 30; cx.fillStyle = "#123a6b"; cx.fillRect(d.x - w / 2, d.y - 20, w, 38); cx.fillStyle = "#e9e4d8"; cx.textAlign = "center"; cx.fillText(d.text, d.x, d.y + 8); }
    else if (d.k === "train") { cx.fillStyle = "#d9dde6"; cx.beginPath(); cx.roundRect(d.x, d.y - 130, d.w, 120, 14); cx.fill(); cx.fillStyle = "#0070bd"; cx.fillRect(d.x, d.y - 60, d.w, 12); cx.fillStyle = "#ffe9b0"; for (let x = d.x + 30; x < d.x + d.w - 40; x += 70) cx.fillRect(x, d.y - 112, 44, 36); if (d.door) { cx.fillStyle = "#2a2a3d"; cx.fillRect(d.door - 30, d.y - 118, 60, 108); } }
  }
}
function wrapText(t, w) { const out = []; let line = ""; for (const ch of t) { if (cx.measureText(line + ch).width > w) { out.push(line); line = ""; } line += ch; } if (line) out.push(line); return out; }
function drawTalk() {
  if (!talk || talk.i >= talk.lines.length) return;
  const [who, text] = talk.lines[talk.i], x = 60, y = H - 200, w = VW - 120, h = 168;
  cx.fillStyle = "rgba(12,15,24,0.92)"; cx.fillRect(x, y, w, h); cx.strokeStyle = "#48d1bf"; cx.lineWidth = 2; cx.strokeRect(x, y, w, h);
  cx.fillStyle = "#1b2030"; cx.fillRect(x + 16, y + 16, 136, 136);
  cx.save(); cx.beginPath(); cx.rect(x + 16, y + 16, 136, 136); cx.clip();
  if (who === "廖伯") drawLiao(x + 80, y + 240, 1, 1.9);
  else if (who === "吉姆") { if (!drawSprite(SPR.idle && SPR.idle[0], x + 84, y + 230, 230)) { cx.fillStyle = C.coat; cx.fillRect(x + 60, y + 50, 50, 90); } }
  else { cx.fillStyle = "#6d7488"; cx.fillRect(x + 64, y + 40, 40, 112); cx.fillStyle = "#ff5a4a"; cx.fillRect(x + 74, y + 52, 20, 10); }
  cx.restore();
  cx.textAlign = "left"; cx.fillStyle = who === "廖伯" ? "#ffd27a" : who === "吉姆" ? "#f0a43a" : "#9aa0b4"; cx.font = "700 22px 'Noto Sans TC', sans-serif"; cx.fillText(who, x + 172, y + 42);
  cx.fillStyle = C.paper; cx.font = "500 26px 'LXGW WenKai TC', 'Noto Sans TC', sans-serif";
  wrapText(text, w - 200).forEach((l, i) => cx.fillText(l, x + 172, y + 82 + i * 34));
  cx.fillStyle = C.dim; cx.font = "500 15px 'Noto Sans TC', sans-serif"; cx.textAlign = "right"; cx.fillText(`${isTouch ? "點「跳」繼續　「略過」跳過" : "空白鍵 繼續　Esc 跳過"}　${talk.i + 1}/${talk.lines.length}`, x + w - 16, y + h - 14);
}
function drawTrain(tr) {
  const b = trBox(tr); if (!b) return;
  const dir = tr.pass.dir, front = dir > 0 ? b.r : b.l;
  cx.fillStyle = "#d9dde6"; cx.beginPath(); cx.roundRect(b.l, b.t + 6, tr.len, TRAIN.h - 14, 14); cx.fill();
  cx.fillStyle = tr.drunkDir ? "#c2416b" : "#0070bd"; cx.fillRect(b.l, b.t + 70, tr.len, 12);
  cx.fillStyle = "#28344d"; for (let x = b.l + 30; x < b.r - 40; x += 70) cx.fillRect(x, b.t + 22, 44, 36);
  cx.fillStyle = "#9aa3b5"; for (let x = b.l + 280; x < b.r - 40; x += 280) cx.fillRect(x, b.t + 8, 3, TRAIN.h - 18);
  cx.fillStyle = "#333"; for (let x = b.l + 40; x < b.r; x += 140) { cx.beginPath(); cx.arc(x, b.b - 6, 8, 0, 7); cx.fill(); }
  if (tr.roof) { cx.fillStyle = "#aab2c2"; cx.fillRect(b.l + 10, b.t + 4, tr.len - 20, 4); }
  const g = cx.createLinearGradient(front, 0, front + dir * 260, 0); g.addColorStop(0, "rgba(255,240,180,0.45)"); g.addColorStop(1, "rgba(255,240,180,0)");
  cx.fillStyle = g; cx.fillRect(dir > 0 ? front : front - 260, b.t + 30, 260, 60);
  cx.fillStyle = "rgba(255,255,255,0.25)"; for (let k = 0; k < 4; k++) cx.fillRect(dir > 0 ? b.l - 60 - k * 50 : b.r + 20 + k * 50, b.t + 20 + k * 22, 40, 2); // speed lines
}
function drawTrash(t) {
  if (t.dead && !t.fly) return;
  cx.save(); cx.translate(t.x, t.y - TRASH.h / 2);
  if (t.fly) cx.rotate(t.fly.rot);
  const mon = t.mode === "mon" && !t.dead, hop = mon ? -Math.abs(Math.sin(t.hop * 9)) * 10 : 0;
  cx.translate(0, hop);
  cx.fillStyle = mon ? "#4f7a4a" : "#6b7385"; cx.beginPath(); cx.roundRect(-TRASH.w / 2, -TRASH.h / 2 + 6, TRASH.w, TRASH.h - 6, 4); cx.fill();
  cx.fillStyle = mon ? "#6fa865" : "#8d95a8"; cx.fillRect(-TRASH.w / 2 - 3, -TRASH.h / 2 + (mon ? -2 + Math.sin(t.hop * 18) * 3 : 2), TRASH.w + 6, 6);
  if (mon) { cx.fillStyle = "#fff"; cx.beginPath(); cx.arc(-7 * t.dir + t.dir * 4, -4, 5, 0, 7); cx.arc(7 * t.dir + t.dir * 4, -4, 5, 0, 7); cx.fill(); cx.fillStyle = "#111"; cx.beginPath(); cx.arc(-7 * t.dir + t.dir * 6, -4, 2, 0, 7); cx.arc(7 * t.dir + t.dir * 6, -4, 2, 0, 7); cx.fill();
    cx.fillStyle = "#fff"; for (let k = -12; k < 12; k += 6) { cx.beginPath(); cx.moveTo(k, 6); cx.lineTo(k + 3, 12); cx.lineTo(k + 6, 6); cx.fill(); }
    cx.fillStyle = "#4f7a4a"; cx.fillRect(-12, TRASH.h / 2 - 2, 5, 8 + hop * -0.4); cx.fillRect(7, TRASH.h / 2 - 2, 5, 8 + hop * -0.4); }
  else { cx.fillStyle = "#5b6272"; cx.fillRect(-10, -4, 3, 18); cx.fillRect(-1, -4, 3, 18); cx.fillRect(8, -4, 3, 18); }
  cx.restore();
}
function drawBody(b) {
  const bx = bBox(b);
  if (b.tier > 1) {
    const pulse = 0.4 + 0.2 * Math.sin(performance.now() / 140) - (b.cool > 0 ? 0.25 : 0);
    const gr = cx.createRadialGradient(b.x, bx.t + 6, 4, b.x, bx.t + 6, 70);
    gr.addColorStop(0, `rgba(255,110,60,${pulse})`); gr.addColorStop(1, "rgba(255,110,60,0)");
    cx.fillStyle = gr; cx.fillRect(b.x - 70, bx.t - 64, 140, 110);
  }
  if (!drawSprite(SPR.body, b.x, bx.b + 6, 112, b.face, 0.95)) { cx.fillStyle = C.body; cx.fillRect(bx.l, bx.t, BODY.w, BODY.h); }
}
function drawGuard(g) {
  const k = g.kind;
  cx.save(); cx.translate(g.x, g.y - k.h / 2); if (g.fly) cx.rotate(g.fly.rot); cx.globalAlpha = g.alive ? 1 : 0.7;
  if (k === CHAIR) { // office chair rolling back and forth
    cx.fillStyle = "#3b3f52"; cx.fillRect(-16, -22, 8, 24); cx.fillStyle = "#4b5068"; cx.fillRect(-18, -2, 36, 8); cx.fillStyle = "#222"; cx.fillRect(-2, 6, 4, 8); cx.beginPath(); cx.arc(-12, 18, 4, 0, 7); cx.arc(12, 18, 4, 0, 7); cx.fill();
    cx.restore(); return;
  }
  cx.fillStyle = "#3d4f7a"; cx.beginPath(); cx.roundRect(-k.w / 2, -k.h / 2 + 26, k.w, k.h - 26, 6); cx.fill();
  cx.fillStyle = "#e6c39b"; cx.beginPath(); cx.arc(0, -k.h / 2 + 16, 14, 0, 7); cx.fill();
  cx.fillStyle = "#1e2a47"; cx.fillRect(-16, -k.h / 2 - 2, 32, 9);
  cx.fillStyle = "#f6d35b"; cx.fillRect(g.dir > 0 ? 6 : -14, -k.h / 2 + 34, 8, 8);
  if (g.alive) { cx.fillStyle = "rgba(255,240,180,0.10)"; cx.beginPath(); cx.moveTo(g.dir * 10, -k.h / 2 + 18); cx.lineTo(g.dir * 160, -k.h / 2 - 10); cx.lineTo(g.dir * 160, -k.h / 2 + 60); cx.fill(); }
  cx.restore();
}
function pose() {
  if (pl.launch) return ["fall", 0];
  if (pl.drinkT > 0) return ["drink", Math.min(6, Math.floor((0.5 - pl.drinkT) / 0.072))];
  if (pl.fartT > 0) return ["fart", Math.min(7, Math.floor((0.44 - pl.fartT) / 0.055))];
  if (pl.ground && pl.landT > 0) return ["jump", 7];
  if (!pl.ground) return ["jump", pl.vy < -260 ? 1 + (Math.floor(pl.animT / 0.09) % 2) : pl.vy < 220 ? 3 : 5];
  if (Math.abs(pl.vx - (pl.on ? pl.on.v : 0)) > 25) return ["run", Math.floor(pl.animT / 0.067) % 8];
  return ["idle", Math.floor(pl.animT / 0.14) % 3];
}
function drawPlayer() {
  const [anim, f] = pose(), im = SPR[anim] && SPR[anim][f], size = 118;
  cx.save(); cx.translate(pl.x, pl.y);
  if (pl.launch) { cx.translate(0, -P.h / 2); cx.rotate(pl.launch.spin); cx.translate(0, P.h / 2); }
  if (stop && stop.body) { const k = 1 - stop.t / LAUNCH.stop; cx.scale(1 + 0.25 * k, 1 - 0.3 * k); }
  cx.scale(pl.face < 0 ? -1 : 1, 1);
  if (ready(im)) cx.drawImage(im, -size / 2, -size * 0.91, size, size); else { cx.fillStyle = C.coat; cx.fillRect(-P.w / 2, -P.h, P.w, P.h); }
  if (boss && boss.fin && boss.fin.cap.got) drawCap(0, -P.h - 6, 1); // carrying Liao's cap to the punch clock
  cx.restore();
  if (pl.launch) { cx.strokeStyle = "rgba(255,170,90,0.6)"; cx.lineWidth = 3; cx.beginPath(); cx.moveTo(pl.x - pl.vx * 0.05, pl.y - P.h / 2 - pl.vy * 0.05); cx.lineTo(pl.x - pl.vx * 0.14, pl.y - P.h / 2 - pl.vy * 0.14); cx.stroke(); }
  for (let i = 0; i < grade; i++) { cx.fillStyle = "rgba(240,164,58,0.9)"; cx.beginPath(); cx.arc(pl.x - (grade - 1) * 7 + i * 14, pl.y - P.h - 26, 4 + Math.sin(pl.animT * 6), 0, 7); cx.fill(); }
  if (stop && stop.body) { // during the hit-stop, show where you will go
    const d = aimDir(); cx.strokeStyle = "#ffcf7a"; cx.lineWidth = 5; cx.beginPath(); cx.moveTo(pl.x, pl.y - P.h / 2); cx.lineTo(pl.x + d.x * 90, pl.y - P.h / 2 + d.y * 90); cx.stroke();
  }
}
function drawHud() {
  cx.font = "700 26px 'LXGW WenKai TC', 'Noto Sans TC', sans-serif"; cx.textAlign = "left"; cx.fillStyle = C.paper;
  cx.fillText(room.encounterTitle || (room.story ? room.name : `${room.id.slice(1)}　${room.name}`), 56, 86);
  cx.font = "500 18px 'Noto Sans TC', sans-serif"; cx.fillStyle = grade > 0 ? C.amber : C.dim;
  if (!room.arena) cx.fillText(grade > 1 ? "醉 2 瓶　J 放下二階身體" : grade > 0 ? "醉 1 瓶　J 放下身體／再喝一瓶變二階" : (bodies.length ? "清醒　J 收回身體" : "清醒"), 56, 116);
  cx.textAlign = "right"; cx.fillStyle = C.dim; cx.font = "500 18px 'JetBrains Mono', monospace";
  cx.fillText(roomT.toFixed(1) + " s", VW - 56, 86);
  const total = ROOMS.reduce((n, o) => n + (o.tiles.join("").split("*").length - 1), 0), have = Object.values(got).reduce((a, b) => a + b, 0);
  if (total) { cx.font = "500 16px 'Noto Sans TC', sans-serif"; cx.fillStyle = "#ff9ccb"; cx.fillText(`調酒 ${have}`, VW - 56, 140); }
  if (auto) { cx.fillStyle = C.teal; cx.font = "700 18px 'Noto Sans TC', sans-serif"; cx.fillText("自動通關中　P 停止", VW - 56, 116); }
  if (changes.length && !room.arena) {
    const left = Math.max(0, changes[0].at - clock), frac = left / worldDelay;
    cx.fillStyle = "rgba(0,0,0,0.35)"; cx.fillRect(VW / 2 - 160, 52, 320, 8);
    cx.fillStyle = changes[0].g > 0 ? C.amber : C.paper; cx.fillRect(VW / 2 - 160, 52, 320 * frac, 8);
    cx.font = "500 15px 'Noto Sans TC', sans-serif"; cx.textAlign = "center"; cx.fillStyle = C.dim; cx.fillText(changes[0].g > 0 ? "世界快要變醉" : "世界快要變醒", VW / 2, 46);
  }
  if (room.arena && !boss.dead) {
    const a = boss.broadcast;
    let cue = grade === 0 && !bodies.length ? "喝下車門旁的酒" : "踩座椅上行李架，拿第二瓶酒";
    if (a.beat === "warn" || a.beat === "sweep") cue = "跳過紅字";
    else if (a.beat === "open") cue = bodies.some(b => b.tier === 2) ? "往右撞上二階身體，瞄準他的臉" : (isTouch ? "按「身體」，再向右推" : "按 J 留下身體，往右撞上它");
    else if (a.beat === "rest" || grade === 2) cue = a.lit ? "沿著廣播字，走向車頭" : "在行李架上等廣播字出現";
    cx.textAlign = "left"; cx.font = "700 20px 'Microsoft JhengHei', sans-serif"; cx.fillStyle = C.paper;
    cx.fillText(cue, 56, 121);
  }
  if (toastT > 0 && toast) {
    cx.globalAlpha = Math.min(1, toastT * 2); cx.textAlign = "center"; cx.font = "700 22px 'Noto Sans TC', sans-serif";
    const w = cx.measureText(toast).width + 36; cx.fillStyle = "rgba(18,21,31,0.85)"; cx.fillRect(VW / 2 - w / 2, H - 92, w, 40);
    cx.fillStyle = C.paper; cx.fillText(toast, VW / 2, H - 64); cx.globalAlpha = 1;
  }
  if (finished) {
    cx.fillStyle = "rgba(13,16,24,0.86)"; cx.fillRect(0, 0, VW, H); cx.textAlign = "center"; cx.fillStyle = C.paper;
    cx.font = "700 48px 'LXGW WenKai TC', sans-serif"; cx.fillText(room.story ? "第四天　完" : "第四天　試玩完成", VW / 2, H / 2 - 60);
    const sum = ROOMS.filter(o => !o.story).reduce((n, o) => n + (lastTimes[o.id] || 0), 0);
    cx.font = "500 24px 'Noto Sans TC', sans-serif"; cx.fillStyle = C.dim;
    cx.fillText(`關卡合計 ${sum.toFixed(1)} 秒`, VW / 2, H / 2);
    cx.fillText(isTouch ? "按「重來」從頭再玩" : "按 R 從頭再玩", VW / 2, H / 2 + 50);
  }
}

// ---------- auto-play (P): each room's route as walk / wait / tap / jump / when steps
const PLANS = /*PLANS*/;
// ["when", name, keysToHold, arg1, arg2]: hold keys until the condition is true
function cond(n, a, b) {
  const tr = trains[a], tp = tr && tr.pass;
  switch (n) {
    case "apex": return !pl.ground && pl.vy >= 0;
    case "rising": return pl.vy < -100;
    case "ground": return pl.ground;
    case "air": return !pl.ground;
    case "c1": return boss?.c1 === a;
    case "tmchase": return !!boss?.man?.chase;
    case "wordlit": return boss.broadcast.lit;
    case "waveclose": return boss.broadcast.beat === "sweep" && boss.broadcast.x - pl.x < 130;
    case "gasp": return boss.broadcast.beat === "open";
    case "grade0": return grade === 0; case "grade1": return grade === 1; case "grade2": return grade === 2;
    case "world0": return world === 0; case "world1": return world > 0;
    case "held": return held;
    case "launched": return !!pl.launch; case "landed": return !pl.launch && pl.ground;
    case "xgt": return pl.x > a; case "xlt": return pl.x < a; case "ygt": return pl.y > a; case "ylt": return pl.y < a;
    case "vygt": return pl.vy > a;
    case "tgt": return roomT > a;
    case "trainin": return !!tp; case "trainout": return !tp;
    case "trainxgt": return !!tp && tp.x > b; case "trainxlt": return !!tp && tp.x < b;
    case "nextlt": return !tp && nextTrain(tr) < b;
    case "monxgt": return trash[a] && trash[a].x > b; case "monxlt": return trash[a] && trash[a].x < b;
    case "bossawake": return !!boss && awake(); case "bossph": return !!boss && (boss.ph + (boss.flee ? 1 : 0) >= a || !!boss.dead || !!boss.fin); case "bosshp": return !!boss && boss.hp <= a; case "bossready": return !!boss && boss.stun <= 0;
    case "beamsafe": return !boss || (pl.ground && !boss.beams.some(m => m.x > pl.x - 320) && (!phase().beam || boss.beamT > 1.1) && (!phase().lob || (!boss.bags.some(g => g.vy) && boss.bagT > 0.7))); case "beamxlt": return !!boss && boss.beams.some(m => m.x < a); case "nobeam": return !boss || !boss.beams.some(m => m.x < a && m.x > b);
    case "trainR": return !!boss && boss.trs.some(t => t.dir > 0 && t.x + phase().rail.len > a); // a called train running right, its front past a
    case "notrain": return !!boss && !boss.trs.length && boss.trT > a; case "trTlt": return !!boss && boss.trT < a;
    case "fin": return !!boss && (!!boss.fin || !!boss.dead); case "capgot": return !!boss && !!boss.fin && boss.fin.cap.got; case "capdown": return !!boss && !!boss.fin && !boss.fin.cap.air;
    case "headaim": return !!boss && !!boss.man && boss.man.head.st === "aim"; case "headstuck": return !!boss && !!boss.man && boss.man.head.st === "stuck";
    case "ringsafe": return !boss || !boss.man || !boss.man.rings.some(r => r.st !== "idle"); case "hover": return !!boss && !!boss.man && boss.man.head.st === "hover";
    case "nolight": return !boss || !boss.lights.length; case "binsdown": return !boss || (!trash.some(t => t.boss && t.air) && (!phase().spawn || boss.spawnT > 1.3));
    case "cartxgt": return carts[a].x > b; case "cartxlt": return carts[a].x < b;
  }
  throw new Error("unknown cond " + n);
}
function autoTick(dt) {
  const route = PLANS[room.id]; if (!route) return;
  keys.clear();
  const step = route.steps[auto.i];
  if (step) {
    const [kind, a, b] = step, first = auto.t === 0;
    auto.t += dt;
    let done = false;
    if (kind === "wait") done = auto.t >= a;
    else if (kind === "tap") { if (first) pressed.add(a); done = true; }
    else if (kind === "walk") {
      if (first) { auto.dir = a > pl.x ? 1 : -1; auto.lastX = pl.x; auto.still = 0; }
      auto.still = Math.abs(pl.x - auto.lastX) < 0.5 && !pl.climbing ? auto.still + dt : 0; auto.lastX = pl.x;
      done = (auto.dir > 0 ? pl.x >= a : pl.x <= a) || auto.still > 0.4;
      if (!done) { keys.add(auto.dir > 0 ? "KeyD" : "KeyA"); (b || []).forEach(k => keys.add(k)); }
    } else if (kind === "when") { (b || []).forEach(k => keys.add(k)); done = cond(a, step[3], step[4]); }
    else if (kind === "fly") { auto.fly = a; done = true; }
    else if (kind === "until") { if (!cond(a, step[2], step[3])) { auto.i -= step[4]; auto.t = 0; return; } done = true; } // ["until", cond, arg1, arg2, n]: go back n steps until the condition holds
    else if (kind === "jump" || kind === "hold") {
      if (first && kind === "jump") pressed.add("Space");
      if (kind === "jump") keys.add("Space"); a.forEach(k => keys.add(k));
      done = auto.t >= b;
    }
    if (done) { auto.i++; auto.t = 0; }
  }
  if (stop || pl.launch) { keys.clear(); (auto.fly || route.fly).forEach(k => keys.add(k)); } // what to hold while being thrown
  const cur = route.steps[auto.i], aiming = cur && cur[0] === "when" && cur[1] === "launched" && bodies.some(b => b.tier > 1 && Math.abs(b.x - pl.x) < 170); // no hopping while running into the body: it changes the throw
  if (route.dodge && !aiming && boss && pl.ground && !pl.launch && (boss.beams.some(m => !m.high && m.x - pl.x > 20 && m.x - pl.x < 95) || boss.bags.some(g => !g.vy && Math.abs(g.x - pl.x) > 15 && Math.abs(g.x - pl.x) < 85 && (g.x - pl.x) * (keys.has("KeyA") ? -1 : 1) > 0 && g.y > pl.y - 60) && !boss.bags.some(g => g.vy && g.x - pl.x > -60 && g.x - pl.x < 520) || (keys.has("KeyA") || keys.has("KeyD")) && ch(Math.floor((pl.x + (keys.has("KeyA") ? -36 : 36)) / T), Math.floor((pl.y - 1) / T)) === "B" || trash.some(t => t.boss && !t.dead && t.mode === "mon" && Math.abs(t.y - pl.y) < 20 && Math.abs(t.x - pl.x) < 110 && Math.abs(t.x - pl.x) > 30))) { pressed.add("Space"); auto.hop = 0.3; } // hop the low signs, rolling bags and the bins it spat out
  if (auto.hop > 0) { auto.hop -= dt; keys.add("Space"); }
}

// ---------- loop
let acc = 0, last = performance.now(), manual = false;
function input() {
  if (pressed.has("KeyJ") && !stop) placeBody();
  if (pressed.has("KeyK") && !stop) fart();
  if (pressed.has("Space") || pressed.has("KeyW") || pressed.has("ArrowUp")) pl.buffer = 0.12;
}
function update(dt) {
  if (!started) { pressed.clear(); return; }
  if (pressed.has("KeyP")) {
    if (auto) { auto = null; keys.clear(); say("停止自動通關"); }
    else { auto = { i: 0, t: 0 }; if (finished) load(0); else restart(); say("自動通關中，再按 P 停止"); }
    pressed.delete("KeyP");
  }
  if (pressed.has("KeyN") && !auto) { pressed.delete("KeyN"); load((ri + 1) % ROOMS.length, "跳到下一間"); }  // N / B: skip rooms while testing
  if (pressed.has("KeyB") && !auto) { pressed.delete("KeyB"); load((ri + ROOMS.length - 1) % ROOMS.length, "回到上一間"); }
  if (auto && pressed.has("KeyR")) { auto = null; keys.clear(); }
  if (auto && finished) { auto = null; keys.clear(); }
  if (pressed.has("KeyR")) { talk = null; if (finished) load(0, "從頭開始"); else restart("重來這間"); }
  if (talk) { // conversation: Space / Enter / J next line, Esc skips; auto-play reads each line for half a second
    talk.t += dt;
    if (pressed.has("Escape")) talk.i = talk.lines.length;
    else if (auto ? talk.t > 0.5 : ["Space", "Enter", "KeyJ", "KeyW", "ArrowUp"].some(k => pressed.has(k)) && talk.t > 0.15) { talk.i++; talk.t = 0; }
    if (talk.i >= talk.lines.length) { talk = null; keys.clear(); }
    acc = 0; pressed.clear(); toastT -= dt; puffs = puffs.filter(p => (p.t -= dt) > 0); return;
  }
  if (!finished) {
    if (!auto) input();
    if (stop && stop.body) { // hit-stop: the world nearly freezes; a launch fires when it ends
      stop.t -= dt;
      if (stop.t <= 0) { const b = stop.body; stop = null; if (b) { if (auto) { keys.clear(); (auto.fly || PLANS[room.id].fly).forEach(k => keys.add(k)); } launch(b); } }
      acc += dt * (stop ? LAUNCH.stopScale : 0);
    } else acc += dt;
    const step = 1 / 120;
    // auto-play reads and presses keys once per physics step, so a route plays the same at any frame rate
    while (acc >= step) { if (stop && !stop.body) { stop.t -= step; acc -= step; if (stop.t <= 0) stop = null; continue; } /* a smash freeze, counted in physics steps so it is the same at any frame rate */ if (auto) { autoTick(step); input(); pressed.delete("KeyJ"); pressed.delete("KeyK"); } const L = loads; stepRoom(step); pressed.delete("Space"); pressed.delete("KeyW"); pressed.delete("ArrowUp"); acc -= step; if (finished) break; if (loads !== L) { acc = 0; break; } } // a new room starts on a clean frame
  }
  if (shake.t > 0) shake.t -= dt;
  toastT -= dt; puffs = puffs.filter(p => (p.t -= dt) > 0);
  pressed.clear();
}
let drive = false; // __day4.tick() steps the game by hand (frame-exact video recording)
function frame(now) {
  const dt = Math.min(0.05, (now - last) / 1000); last = now;
  if (drive) { requestAnimationFrame(frame); return; }
  if (pan) { pan.t -= dt; if (pan.t <= 0) pan = null; } // the world waits while the camera pans
  else if (!manual) update(dt);
  drawPanned();
  requestAnimationFrame(frame);
}
window.__day4 = {
  get raw() { return { pl, bodies, guards, stop, trains, trash, carts, boss }; },
  get state() { return { auto: !!auto, step: auto ? auto.i : -1, room: room.id, x: pl.x, y: pl.y, grade, world, launched: !!pl.launch, stopped: !!stop, broken: room.broken.size, guards: guards.filter(g => g.alive).length, bodies: bodies.map(b => ({ x: b.x, y: b.y, tier: b.tier })), finished }; },
  get talk() { return talk; }, load, keys, pressed, setPlan(id, r) { PLANS[id] = r; }, start() { started = true; cover.hidden = true; },
  run(sec, hold = [], tap = [], step = 1 / 60) { manual = true; hold.concat(tap).forEach(c => { keys.add(c); pressed.add(c); }); for (let t = 0; t < sec; t += step) { update(step); tap.forEach(c => keys.delete(c)); } hold.forEach(c => keys.delete(c)); draw(); return this.state; },
  live() { manual = false; },
  shot(i, drunk, k = 0) {
    shot = true; load(i); world = drunk ? 1 : 0;
    if (room.arena && drunk) {
      boss.broadcast.lit = true;
      boss.broadcast.beat = room.arena === "hard" ? "sweep" : "open";
      boss.broadcast.x = (BROADCAST.left + BROADCAST.right) / 2;
    }
    trains.forEach(tr => tr.pass = null); talk = null; puffs = []; shake = { t: 0, m: 0 };
    camFix = k * VW; draw(); camFix = null;
    return { cols: COLS, id: room.id, name: room.name, story: !!room.story };
  },
  shotEnd() { shot = false; },
  tick(dt) { drive = true; if (pan) { pan.t -= dt; if (pan.t <= 0) pan = null; } else update(dt); drawPanned(); return { room: room.id, finished, auto: !!auto }; },
  untick() { drive = false; last = performance.now(); },
};
for (const button of document.querySelectorAll?.("[data-encounter]") || []) {
  button.addEventListener("click", () => {
    const i = ROOMS.findIndex(r => r.id === button.dataset.encounter);
    if (i < 0) return;
    auto = null; talk = null; pan = null; acc = 0; keys.clear(); pressed.clear();
    delete bossCk[ROOMS[i].id + ":c1"]; seen.delete(ROOMS[i].id + ":0");
    load(i); started = true; cover.hidden = true; cv.focus();
  });
}
load(0); renderTimes();
(document.fonts ? document.fonts.ready : Promise.resolve()).then(() => requestAnimationFrame(frame));
})();
