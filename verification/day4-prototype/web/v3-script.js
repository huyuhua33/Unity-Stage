(() => {
const ROOMS = /*ROOMS*/;
// Jimmy and the Day 3 props, downscaled from the Unity project's own art (Assets/Art/Characters/Protagonist, Assets/Art/Day3/Objects)
const SPR_SRC = /*SPRITES*/;
const SPR = {};
for (const [k, v] of Object.entries(SPR_SRC)) SPR[k] = Array.isArray(v) ? v.map(src => Object.assign(new Image(), { src })) : Object.assign(new Image(), { src: v });
const ready = i => i && i.complete && i.naturalWidth;

const T = 40, COLS = 32, ROWS = 18, W = COLS * T, H = ROWS * T, U = 64; // 1 Unity unit = 64 px
const P = { w: 44, h: 72, run: 5.78125 * U, jump: 10.3125 * U, airJump: 11.5 * U, fart: 8.75 * U, g: 31.25 * U, fallMul: 1.5, cutMul: 2.4, maxFall: 16 * U };
const BODY = { w: 84, h: 22 };
// tier-2 launch: a short hit-stop on contact, then Jimmy is thrown; the direction is whatever you are holding
const LAUNCH = { speed: 1150, lowG: 0.4, lowT: 0.35, stop: 0.1, stopScale: 0.05, cool: 0.5, steer: 900, dashDrag: 1700 };
const GUARD = { w: 40, h: 100, speed: 120 };
const BELT = 160;
let worldDelay = 0.8;

const cv = document.getElementById("game"), cx = cv.getContext("2d");
const keys = new Set(), pressed = new Set();
const GAME_KEYS = ["KeyA","KeyD","ArrowLeft","ArrowRight","ArrowUp","ArrowDown","KeyW","KeyS","Space","KeyJ","KeyK","KeyR","KeyP"];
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
for (const [id, d] of [["d08", 0.8], ["d3", 3]]) document.getElementById(id).addEventListener("click", () => {
  worldDelay = d; document.getElementById("d08").setAttribute("aria-pressed", d === 0.8); document.getElementById("d3").setAttribute("aria-pressed", d === 3); restart("延遲改成 " + d + " 秒"); cv.focus();
});

const BRIEF = {
  "L4-1": { goal: "接著 3-20：吉姆從左下的豎井爬上來。右邊是大坑，對面的高台很高，後面還有一面木板牆。", why: "身體放在哪裡就固定在哪裡，半空也一樣。連喝兩瓶，在坑邊跳起來，到最高點按 J：二階身體掛在半空。回到酒瓶後再跑過去跳進身體，按住 W + D，從高處被丟上高台、撞穿木板。從地面丟是上不去的。" },
  "L4-2": { goal: "前面有一道只在喝醉時存在的牆，牆後是坑和高台，出口在高台更上面一階。", why: "先過兩瓶酒、把二階身體放在第三瓶的右邊（放下後你清醒，0.8 秒後牆消失）。被拉回酒瓶後往前跑，順路喝第三瓶，撞上身體按住 W + D：要在牆重新出現前飛過去。落在高台上，用剩下那一瓶跳起來放屁，上到出口。" },
  "L4-3": { goal: "你在右邊。左邊的矮走廊地板是往右的輸送帶，裡面有兩個警衛；走廊最左邊是感應區和一瓶酒。出口在你頭上那一層，被感應門擋住。", why: "放二階身體，撞上去按住 S + A 貼地衝，逆著輸送帶撞飛警衛到最左邊。喝那瓶酒，在感應區留一階身體，門開了。順著輸送帶衝回來，再撞同一個二階身體一次，這次按住 W，被丟上樓。" },
  "L4-4": { goal: "整間是大坑，出口在最右邊的高台。半空中前後掛著兩瓶酒。", why: "放二階身體，按住 W + D 斜飛出去。飛行途中會連喝到兩瓶：喝到第二瓶就按 J，在半空再放一個二階身體，馬上按住 D 再被丟一次，飛到高台。一次飛行到不了。" },
  "L4-5": { goal: "大坑中間只有一張沙發。出口前的橋要半空中的感應區有東西才會出現。半空中掛著一瓶酒。", why: "放二階身體，按住 W + D 飛出去。途中喝到那瓶酒，飛進感應區的瞬間按 J：一階身體掛在感應區裡，橋出現，你被拉回半空中的酒瓶。先不要按方向，直直掉到沙發上，彈起來再按住 D，落在橋上。" },
};

// ---------- state
let room, ri = 0, pl, bottles, bodies, guards, grade, world, changes, clock, anchor, toast, toastT, roomT, best = {}, finished, puffs, suppressed, stop, shake, lastTimes = {}, held = false, sensSolid = new Set();
function load(i, msg) {
  ri = i; room = ROOMS[i]; room.broken = new Set();
  bottles = []; guards = []; let spawn;
  room.tiles.forEach((row, r) => [...row].forEach((c, x) => {
    if (c === "D") bottles.push({ x: (x + 0.5) * T, y: (r + 1) * T, taken: false, holds: false, armed: false, inside: false });
    if (c === "P") spawn = { x: (x + 0.5) * T, y: (r + 1) * T };
    if (c === "R") guards.push({ x: (x + 0.5) * T, y: (r + 1) * T, dir: -1, vy: 0, alive: true, t: 0 });
  }));
  pl = { x: spawn.x, y: spawn.y, vx: 0, vy: 0, face: 1, ground: false, coyote: 0, buffer: 0, cut: false, noCut: false, animT: 0, drinkT: 0, fartT: 0, landT: 0, launch: null };
  if (room.climb) { pl.x = room.climb * T; pl.y = 15 * T + 30; pl.vy = -760; pl.noCut = true; pl.climbing = true; } // climbs up out of the 3-20 shaft
  bodies = []; grade = 0; world = 0; changes = []; clock = 0; anchor = null; roomT = 0; finished = false; puffs = []; suppressed = new Set(); stop = null; shake = { t: 0, m: 0 };
  held = false; sensSolid = new Set(); updateSensors();
  if (auto) { auto.i = 0; auto.t = 0; auto.fly = null; }
  updateBrief(); say(msg || (room.id === "L4-1" ? "第四天　天快亮了" : ""));
}
function restart(msg) { load(ri, msg); }
function say(m) { toast = m; toastT = m ? 2 : 0; }
function quake(t, m) { if (m >= shake.m || shake.t <= 0) shake = { t, m }; }

// ---------- tiles
const raw = (x, r) => (r < 0 || r >= ROWS || x < 0 || x >= COLS) ? (r < 0 ? "#" : ".") : room.broken.has(x + "," + r) ? "." : room.tiles[r][x];
const drunkCh = (x, r) => room.drunk && r >= 0 && r < ROWS && x >= 0 && x < COLS ? room.drunk[r][x] : ".";
// what is at a cell right now: drunk overlay '#' adds ground while drunk, '_' takes it away while drunk
function ch(x, r) {
  const d = drunkCh(x, r);
  if (world > 0 && d === "#" && !suppressed.has(x + "," + r)) return "#";
  if (world > 0 && d === "_") return ".";
  const c = raw(x, r);
  if (c === "G" || c === "g") return sensSolid.has(x + "," + r) ? c : "."; // sensor door / bridge
  return c;
}
const SOLID = "#X><SGg";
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
const gBox = g => ({ l: g.x - GUARD.w / 2, r: g.x + GUARD.w / 2, t: g.y - GUARD.h, b: g.y });
const tBox = (x, r) => ({ l: x * T, r: x * T + T, t: r * T, b: r * T + T });
function hitsSolid(box) {
  for (let r = Math.floor(box.t / T); r <= Math.floor((box.b - 0.01) / T); r++)
    for (let x = Math.floor(box.l / T); x <= Math.floor((box.r - 0.01) / T); x++) if (solid(x, r)) return { x, r, c: ch(x, r) };
  return null;
}
// sensor zones (H): held by Jimmy, a settled body or a guard. A door (G) is a wall until held; a bridge (g) only exists while held.
// neither turns solid on top of Jimmy: it waits until he has stepped out
function updateSensors() {
  const boxes = [pBox(), ...bodies.filter(b => !b.falling).map(bBox), ...guards.filter(g => g.alive).map(gBox)];
  held = false;
  room.tiles.forEach((row, r) => [...row].forEach((c, x) => { if (c === "H" && boxes.some(b => overlap(b, tBox(x, r)))) held = true; }));
  const pb = pBox();
  room.tiles.forEach((row, r) => [...row].forEach((c, x) => {
    if (c !== "G" && c !== "g") return;
    const k = x + "," + r, want = c === "G" ? !held : held;
    if (!want) sensSolid.delete(k); else if (!sensSolid.has(k) && !overlap(pb, tBox(x, r))) sensSolid.add(k);
  }));
}
const floorUnder = (x, y) => ch(Math.floor(x / T), Math.floor((y + 1) / T));
function each(c, fn) { room.tiles.forEach((row, r) => [...row].forEach((k, x) => { if (k === c && !room.broken.has(x + "," + r)) fn(x, r); })); }
function onGlass(box) {
  let found = false;
  each("^", (x, r) => { if (overlap(box, { l: x * T + 12, r: x * T + T - 12, t: r * T + T - 24, b: r * T + T })) found = true; });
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
      for (let r = 0; r < ROWS; r++) for (let x = 0; x < COLS; x++) if (drunkCh(x, r) === "#" && overlap(b, tBox(x, r))) suppressed.add(x + "," + r);
    }
  }
  if (suppressed.size) { const b = pBox(); for (const k of [...suppressed]) { const [x, r] = k.split(",").map(Number); if (!overlap(b, tBox(x, r))) suppressed.delete(k); } }
}

// ---------- bodies
function warpTo(b) { puffs.push({ x: pl.x, y: pl.y - 36, t: 0.3 }); pl.x = b.x; pl.y = b.y; pl.vx = pl.vy = 0; pl.launch = null; b.inside = false; puffs.push({ x: pl.x, y: pl.y - 36, t: 0.3 }); }
function recall(body, why) {
  bodies.splice(bodies.indexOf(body), 1);
  body.bottle.holds = false; body.bottle.armed = false; body.bottle.taken = false; // day 4: recalling gives the bottle back
  if (body.linked) { body.linked.taken = false; body.linked.locked = false; } // tier 2: the first bottle refills with it
  if (why) say(why);
}
function placeBody() {
  if (grade > 0) {
    if (!anchor || anchor.holds) return;
    if (room.zone && grade > 1 && (pl.x < room.zone[0] || pl.x > room.zone[1])) { say("二階身體要放在發亮的放置區"); return; }
    const b = anchor, tier = grade;
    const body = { x: pl.x, y: pl.y, bottle: b, face: pl.face, tier, cool: 0, vy: 0, falling: false, touching: true, linked: tier > 1 ? b.prev : null };
    if (body.linked) body.linked.locked = true; b.prev = null;
    bodies.push(body);
    b.holds = true; b.armed = false; anchor = null; setGrade(0); warpTo(b); b.inside = true;
    body.fresh = overlap(pBox(), bBox(body)); // warped back onto it: any step fires it
    say(tier > 1 ? "二階身體：撞上去就被丟出去" : "身體留在原地");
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
function stepBody(body, dt) {
  if (body.cool > 0) body.cool -= dt;
  return; // every body stays exactly where it was left, even in mid-air; nothing carries it
  const box = bBox(body), below = { l: box.l + 6, r: box.r - 6, t: box.b, b: box.b + 2 };
  const supported = hitsSolid(below) || oneWayTop(below, body.y) !== null;
  if (supported && !body.falling) {
    // a body on a belt rides it until a wall stops it
    const f = floorUnder(body.x, body.y), v = f === ">" ? BELT : f === "<" ? -BELT : 0;
    if (v) { body.x += v * dt; if (hitsSolid(bBox(body))) body.x -= v * dt; }
    return;
  }
  body.falling = true; body.vy = Math.min(body.vy + P.g * dt, 900);
  const prev = body.y; body.y += body.vy * dt;
  const hit = hitsSolid(bBox(body)), top = hit ? hit.r * T : oneWayTop(bBox(body), prev);
  if (top !== null && body.vy > 0) { body.y = top; body.vy = 0; body.falling = false; }
  if (body.y > H + 40) recall(body, "身體掉下去了，酒還你");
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
  pl.vx = d.x * LAUNCH.speed; pl.vy = d.y * LAUNCH.speed; pl.y -= 2; pl.ground = false; pl.buffer = 0; pl.coyote = 0;
  pl.launch = { t: 0, from: body, spin: 0, dash: d.y > -0.1 }; quake(0.22, 9);
  puffs.push({ x: pl.x, y: pl.y - 20, t: 0.4 }); puffs.push({ x: body.x, y: body.y - 10, t: 0.3 });
}
// a thrown Jimmy breaks boards and glass and bowls guards over; each hit freezes the frame for a beat
function smash() {
  const box = pBox(); let hit = 0;
  for (let r = Math.floor(box.t / T); r <= Math.floor((box.b - 0.01) / T); r++)
    for (let x = Math.floor(box.l / T); x <= Math.floor((box.r - 0.01) / T); x++) {
      const c = raw(x, r);
      if (c === "X" || c === "^") { room.broken.add(x + "," + r); puffs.push({ x: x * T + T / 2, y: r * T + T / 2, t: 0.35, chip: c === "X" ? "#b07a40" : "#c9eef6" }); hit++; }
    }
  for (const g of guards) if (g.alive && overlap(box, gBox(g))) { g.alive = false; g.fly = { vx: Math.sign(pl.vx || 1) * 700, vy: -650, rot: 0 }; hit += 2; }
  if (hit) {
    pl.vx *= 0.96; quake(0.16, 7);
    if (roomT - (pl.launch.lastSmash ?? -1) > 0.2) stop = stop || { t: 0.03 }; // one freeze per burst, chips carry the rest
    pl.launch.lastSmash = roomT;
  }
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
    pl.vx = dir * P.run;
    const f = pl.ground ? floorUnder(pl.x, pl.y) : "";
    if (f === ">") pl.vx += BELT; else if (f === "<") pl.vx -= BELT;
  }
  pl.buffer -= dt; pl.coyote -= dt;
  if (!pl.launch && pl.buffer > 0 && (pl.ground || pl.coyote > 0)) { pl.vy = -P.jump; pl.ground = false; pl.coyote = 0; pl.buffer = 0; pl.cut = false; pl.noCut = false; }
  if (!jumpHeld && pl.vy < 0 && !pl.noCut) pl.cut = true;
  if (pl.vy >= 0) { pl.noCut = false; pl.climbing = false; }
  const g = pl.launch ? P.g * (pl.launch.t < LAUNCH.lowT ? LAUNCH.lowG : 1) : pl.vy > 0 ? P.g * P.fallMul : pl.cut ? P.g * P.cutMul : P.g;
  pl.vy = Math.min(pl.vy + g * dt, P.maxFall);
  // horizontal
  pl.x += pl.vx * dt;
  if (pl.launch) smash();
  let hit = hitsSolid(pBox());
  if (hit) {
    const tb = tBox(hit.x, hit.r); pl.x = pl.vx > 0 ? tb.l - P.w / 2 - 0.01 : tb.r + P.w / 2 + 0.01;
    if (pl.launch) { pl.vx *= -0.3; quake(0.1, 5); } // thrown into a wall: bounce off it
  }
  // vertical
  const prevY = pl.y; pl.y += pl.vy * dt;
  if (pl.launch) smash();
  const wasGround = pl.ground, landing = pl.vy; pl.ground = false;
  hit = hitsSolid(pBox());
  if (hit) {
    const tb = tBox(hit.x, hit.r);
    if (pl.vy > 0) {
      pl.y = tb.t; pl.ground = true;
      if (hit.c === "S") { // sofa: throws you back up, higher the harder you land
        pl.vy = -Math.min(1150, Math.max(900, landing * 1.2)); pl.ground = false; pl.noCut = true; pl.cut = false; pl.launch = null; quake(0.08, 3);
        return finishStep(wasGround);
      }
    } else { pl.y = tb.b + P.h + 0.01; pl.cut = true; }
    pl.vy = 0;
  }
  if (pl.vy >= 0 && !pl.ground) for (const b of bodies) if (!b.falling) { // bodies are one-way platforms
    const bb = bBox(b), pb = pBox();
    if (pb.r > bb.l + 4 && pb.l < bb.r - 4 && prevY <= bb.t + 0.5 && pl.y >= bb.t) { pl.y = bb.t; pl.vy = 0; pl.ground = true; }
  }
  if (pl.vy >= 0 && !pl.ground) { const top = oneWayTop(pBox(), prevY); if (top !== null) { pl.y = top; pl.vy = 0; pl.ground = true; } }
  finishStep(wasGround);
  // running into (or landing on) a tier-2 body throws you; standing still against it after a warp does nothing until you move into it
  const pb = pBox(); pb.b += 2;
  for (const b of bodies) {
    if (b.tier < 2) continue;
    const touching = !b.falling && overlap(pb, bBox(b));
    const push = pl.launch ? pl.vx : dir; // a belt carrying you along does not count as running into it
    const landed = !b.touching && pl.y <= bBox(b).t + 3; // dropped onto it from above
    const into = landed || push * (b.x - pl.x) > 0 || (b.fresh && push !== 0); // landing on it, running into it, or stepping off a fresh one; a body sliding into you from behind does nothing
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
    g.t += dt;
    const ahead = g.x + g.dir * (GUARD.w / 2 + 2);
    const wall = solid(Math.floor(ahead / T), Math.floor((g.y - 10) / T)) || solid(Math.floor(ahead / T), Math.floor((g.y - GUARD.h + 10) / T));
    const edge = !solid(Math.floor(ahead / T), Math.floor((g.y + 2) / T));
    const body = bodies.some(b => !b.falling && Math.abs(b.y - g.y) < 30 && (b.x - g.x) * g.dir > 0 && Math.abs(b.x - g.x) < BODY.w / 2 + GUARD.w / 2 + 4);
    if (wall || edge || body) g.dir = -g.dir; else g.x += g.dir * GUARD.speed * dt;
  }
}
function stepBottles() {
  const pb = pBox();
  for (const b of bottles) {
    const inside = overlap(pb, { l: b.x - 12, r: b.x + 12, t: b.y - 40, b: b.y });
    if (inside && !b.inside) {
      if (b.holds) { if (b.armed) { const body = bodies.find(o => o.bottle === b); if (body) { recall(body); say("走回酒瓶，收回身體"); } } }
      else if (!b.taken && grade < 2) { b.taken = true; b.prev = grade > 0 ? anchor : null; anchor = b; setGrade(grade + 1); pl.drinkT = 0.5; say(grade > 1 ? "醉 2 瓶：按 J 放二階身體" : "喝一瓶"); }
    }
    if (!inside && b.inside && b.holds) b.armed = true;
    b.inside = inside;
  }
}
function stepRoom(dt) {
  roomT += dt;
  tickWorld(dt); updateSensors();
  stepPlayer(dt);
  if (stop) return; // frozen this instant
  stepBottles();
  for (const b of [...bodies]) stepBody(b, dt);
  stepGuards(dt);
  const pb = pBox();
  if (!pl.launch) {
    if (onGlass({ l: pb.l + 6, r: pb.r - 6, t: pb.t, b: pb.b })) return restart("踩到玻璃，重來這間");
    for (const g of guards) if (g.alive && overlap({ l: pb.l + 4, r: pb.r - 4, t: pb.t + 4, b: pb.b }, gBox(g))) return restart("被保全抓到，重來這間");
  }
  if (pl.y - P.h > H + 20) return restart("掉下去了，重來這間");
  const exitRight = pl.x > W - 2 && "right" in room.exit, exitTop = pl.y < 4 && "top" in room.exit;
  if (exitRight || exitTop) {
    const t = roomT; best[room.id] = Math.min(best[room.id] || Infinity, t); lastTimes[room.id] = t;
    const target = room.exit.right ?? room.exit.top, next = target ? ROOMS.findIndex(o => o.id === target) : -1;
    if (next >= 0) load(next, `${room.name}：${t.toFixed(1)} 秒`); else { finished = true; say(""); }
    renderTimes();
  }
  if (pl.x < P.w / 2) pl.x = P.w / 2;
}
function renderTimes() {
  document.getElementById("times").innerHTML = ROOMS.map(o => `<span>${o.id.slice(1)} ${o.name}　這次 <b>${lastTimes[o.id] ? lastTimes[o.id].toFixed(1) + " 秒" : "—"}</b>　最快 <b>${best[o.id] ? best[o.id].toFixed(1) + " 秒" : "—"}</b></span>`).join("");
}
function updateBrief() {
  document.getElementById("roomName").textContent = `${room.id.slice(1)}　${room.name}`;
  document.getElementById("roomGoal").textContent = BRIEF[room.id].goal;
  document.getElementById("roomWhy").textContent = BRIEF[room.id].why;
}

// ---------- drawing
const C = { bg: "#151a28", bgDrunk: "#2a1f1a", tile: "#3a4258", tileTop: "#56607c", drunkTile: "#c9832b", teal: "#48d1bf", glass: "#a9e6f2", paper: "#e9e4d8", dim: "#9aa0b4", amber: "#f0a43a", body: "#8d98b8", coat: "#d98a3d" };
function drawSprite(im, x, bottom, w, face = 1, alpha = 1, rot = 0) {
  if (!ready(im)) return false;
  const h = w * im.naturalHeight / im.naturalWidth;
  cx.save(); cx.globalAlpha = alpha; cx.translate(x, bottom - h / 2); cx.rotate(rot); cx.scale(face < 0 ? -1 : 1, 1);
  cx.drawImage(im, -w / 2, -h / 2, w, h); cx.restore(); return true;
}
function draw() {
  cx.save();
  if (shake.t > 0) cx.translate((Math.random() - 0.5) * shake.m * 2, (Math.random() - 0.5) * shake.m * 2);
  cx.fillStyle = world > 0 ? C.bgDrunk : C.bg; cx.fillRect(-20, -20, W + 40, H + 40);
  cx.fillStyle = world > 0 ? "rgba(240,164,58,0.05)" : "rgba(120,140,190,0.05)";
  for (let i = 0; i < 9; i++) cx.fillRect(80 + i * 135, 60, 70, 120);
  const now = performance.now() / 1000;
  for (let r = 0; r < ROWS; r++) for (let x = 0; x < COLS; x++) {
    const c = ch(x, r), base = raw(x, r), d = drunkCh(x, r), px = x * T, py = r * T;
    if (c === "#") {
      const drunkOnly = base !== "#";
      cx.fillStyle = drunkOnly ? C.drunkTile : C.tile; cx.fillRect(px, py, T, T);
      if (ch(x, r - 1) !== "#") { cx.fillStyle = drunkOnly ? "#f3b25a" : C.tileTop; cx.fillRect(px, py, T, 4); }
    } else if (d === "#") { cx.strokeStyle = "rgba(240,164,58,0.45)"; cx.setLineDash([5, 5]); cx.strokeRect(px + 2, py + 2, T - 4, T - 4); cx.setLineDash([]); }
    if (d === "_" && world > 0) { cx.strokeStyle = "rgba(154,160,180,0.35)"; cx.setLineDash([3, 5]); cx.strokeRect(px + 2, py + 2, T - 4, T - 4); cx.setLineDash([]); }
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
    if (c === "=") { cx.fillStyle = "#7d6a55"; cx.fillRect(px, py, T, 6); cx.fillStyle = "#a38a6c"; cx.fillRect(px, py, T, 2); }
    if (c === "^") { cx.fillStyle = C.glass; for (let k = 0; k < 3; k++) { cx.beginPath(); cx.moveTo(px + 6 + k * 10, py + T); cx.lineTo(px + 11 + k * 10, py + T - 18 - (k % 2) * 6); cx.lineTo(px + 16 + k * 10, py + T); cx.fill(); } }
  }
  if (room.zone) { // tier-2 bodies can only be put down here
    const [zl, zr] = room.zone, zy = bottles.length ? bottles[0].y : 0, on = grade > 1;
    cx.fillStyle = on ? "rgba(240,164,58,0.22)" : "rgba(240,164,58,0.08)"; cx.fillRect(zl, zy - 80, zr - zl, 80);
    cx.strokeStyle = on ? "rgba(240,164,58,0.9)" : "rgba(240,164,58,0.35)"; cx.lineWidth = 2; cx.setLineDash([8, 6]); cx.strokeRect(zl, zy - 80, zr - zl, 80); cx.setLineDash([]);
  }
  for (const b of bodies) if (b.linked) { // the first bottle is tied to the second one until the body comes back
    const a = b.linked, z = b.bottle; cx.save(); cx.strokeStyle = "rgba(240,164,58,0.55)"; cx.lineWidth = 2; cx.setLineDash([6, 6]); cx.lineDashOffset = -clock * 20;
    cx.beginPath(); cx.moveTo(a.x, a.y - 12); cx.lineTo(z.x, z.y - 12); cx.stroke(); cx.restore();
    cx.strokeStyle = "rgba(240,164,58,0.8)"; cx.lineWidth = 2; cx.strokeRect(a.x - 8, a.y - 22, 16, 10); }
  for (const b of bottles) drawSprite(SPR[b.taken ? "bottle-empty" : "bottle"], b.x, b.y + 2, b.taken ? 18 : 26, 1, b.taken ? 0.45 : 1);
  for (const b of bodies) drawBody(b);
  for (const g of guards) drawGuard(g);
  drawPlayer();
  for (const p of puffs) {
    if (p.chip) { cx.fillStyle = p.chip; for (let k = 0; k < 6; k++) cx.fillRect(p.x + Math.cos(k * 1.7) * (1 - p.t) * 90, p.y + Math.sin(k * 2.3) * (1 - p.t) * 70 + (1 - p.t) * 60, 6, 6); }
    else { cx.fillStyle = `rgba(233,228,216,${p.t * 1.6})`; cx.beginPath(); cx.arc(p.x, p.y, Math.max(2, 26 - p.t * 40), 0, 7); cx.fill(); }
  }
  cx.restore();
  drawHud();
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
  const b = gBox(g);
  cx.save(); cx.translate(g.x, g.y - GUARD.h / 2); if (g.fly) cx.rotate(g.fly.rot); cx.globalAlpha = g.alive ? 1 : 0.7;
  cx.fillStyle = "#3d4f7a"; cx.beginPath(); cx.roundRect(-GUARD.w / 2, -GUARD.h / 2 + 26, GUARD.w, GUARD.h - 26, 6); cx.fill();
  cx.fillStyle = "#e6c39b"; cx.beginPath(); cx.arc(0, -GUARD.h / 2 + 16, 14, 0, 7); cx.fill();
  cx.fillStyle = "#1e2a47"; cx.fillRect(-16, -GUARD.h / 2 - 2, 32, 9);
  cx.fillStyle = "#f6d35b"; cx.fillRect(g.dir > 0 ? 6 : -14, -GUARD.h / 2 + 34, 8, 8);
  if (g.alive) { cx.fillStyle = "rgba(255,240,180,0.10)"; cx.beginPath(); cx.moveTo(g.dir * 10, -GUARD.h / 2 + 18); cx.lineTo(g.dir * 160, -GUARD.h / 2 - 10); cx.lineTo(g.dir * 160, -GUARD.h / 2 + 60); cx.fill(); }
  cx.restore();
}
function pose() {
  if (pl.launch) return ["fall", 0];
  if (pl.drinkT > 0) return ["drink", Math.min(6, Math.floor((0.5 - pl.drinkT) / 0.072))];
  if (pl.fartT > 0) return ["fart", Math.min(7, Math.floor((0.44 - pl.fartT) / 0.055))];
  if (pl.ground && pl.landT > 0) return ["jump", 7];
  if (!pl.ground) return ["jump", pl.vy < -260 ? 1 + (Math.floor(pl.animT / 0.09) % 2) : pl.vy < 220 ? 3 : 5];
  if (Math.abs(pl.vx) > 25) return ["run", Math.floor(pl.animT / 0.067) % 8];
  return ["idle", Math.floor(pl.animT / 0.14) % 3];
}
function drawPlayer() {
  const [anim, f] = pose(), im = SPR[anim] && SPR[anim][f], size = 118;
  cx.save(); cx.translate(pl.x, pl.y);
  if (pl.launch) { cx.translate(0, -P.h / 2); cx.rotate(pl.launch.spin); cx.translate(0, P.h / 2); }
  if (stop && stop.body) { const k = 1 - stop.t / LAUNCH.stop; cx.scale(1 + 0.25 * k, 1 - 0.3 * k); }
  cx.scale(pl.face < 0 ? -1 : 1, 1);
  if (ready(im)) cx.drawImage(im, -size / 2, -size * 0.91, size, size); else { cx.fillStyle = C.coat; cx.fillRect(-P.w / 2, -P.h, P.w, P.h); }
  cx.restore();
  if (pl.launch) { cx.strokeStyle = "rgba(255,170,90,0.6)"; cx.lineWidth = 3; cx.beginPath(); cx.moveTo(pl.x - pl.vx * 0.05, pl.y - P.h / 2 - pl.vy * 0.05); cx.lineTo(pl.x - pl.vx * 0.14, pl.y - P.h / 2 - pl.vy * 0.14); cx.stroke(); }
  for (let i = 0; i < grade; i++) { cx.fillStyle = "rgba(240,164,58,0.9)"; cx.beginPath(); cx.arc(pl.x - (grade - 1) * 7 + i * 14, pl.y - P.h - 26, 4 + Math.sin(pl.animT * 6), 0, 7); cx.fill(); }
  if (stop && stop.body) { // during the hit-stop, show where you will go
    const d = aimDir(); cx.strokeStyle = "#ffcf7a"; cx.lineWidth = 5; cx.beginPath(); cx.moveTo(pl.x, pl.y - P.h / 2); cx.lineTo(pl.x + d.x * 90, pl.y - P.h / 2 + d.y * 90); cx.stroke();
  }
}
function drawHud() {
  cx.font = "700 26px 'LXGW WenKai TC', 'Noto Sans TC', sans-serif"; cx.textAlign = "left"; cx.fillStyle = C.paper;
  cx.fillText(`${room.id.slice(1)}　${room.name}`, 56, 86);
  cx.font = "500 18px 'Noto Sans TC', sans-serif"; cx.fillStyle = grade > 0 ? C.amber : C.dim;
  cx.fillText(grade > 1 ? "醉 2 瓶　J 放下二階身體" : grade > 0 ? "醉 1 瓶　再喝一瓶就能放二階身體" : (bodies.length ? "清醒　J 收回身體" : "清醒"), 56, 116);
  cx.textAlign = "right"; cx.fillStyle = C.dim; cx.font = "500 18px 'JetBrains Mono', monospace";
  cx.fillText(roomT.toFixed(1) + " s", W - 56, 86);
  if (auto) { cx.fillStyle = C.teal; cx.font = "700 18px 'Noto Sans TC', sans-serif"; cx.fillText("自動通關中　P 停止", W - 56, 116); }
  if (changes.length) {
    const left = Math.max(0, changes[0].at - clock), frac = left / worldDelay;
    cx.fillStyle = "rgba(0,0,0,0.35)"; cx.fillRect(W / 2 - 160, 52, 320, 8);
    cx.fillStyle = changes[0].g > 0 ? C.amber : C.paper; cx.fillRect(W / 2 - 160, 52, 320 * frac, 8);
  }
  if (toastT > 0 && toast) {
    cx.globalAlpha = Math.min(1, toastT * 2); cx.textAlign = "center"; cx.font = "700 22px 'Noto Sans TC', sans-serif";
    const w = cx.measureText(toast).width + 36; cx.fillStyle = "rgba(18,21,31,0.85)"; cx.fillRect(W / 2 - w / 2, H - 92, w, 40);
    cx.fillStyle = C.paper; cx.fillText(toast, W / 2, H - 64); cx.globalAlpha = 1;
  }
  if (finished) {
    cx.fillStyle = "rgba(13,16,24,0.82)"; cx.fillRect(0, 0, W, H); cx.textAlign = "center"; cx.fillStyle = C.paper;
    cx.font = "700 48px 'LXGW WenKai TC', sans-serif"; cx.fillText("試玩完成", W / 2, H / 2 - 30);
    cx.font = "500 22px 'Noto Sans TC', sans-serif"; cx.fillStyle = C.dim;
    cx.fillText(ROOMS.map(o => `${o.name} ${lastTimes[o.id] ? lastTimes[o.id].toFixed(1) : "—"} 秒`).join("　　"), W / 2, H / 2 + 20);
    cx.fillText("按 R 從頭再玩", W / 2, H / 2 + 60);
  }
}

// ---------- auto-play (P): each room's route as walk / wait / tap / jump steps
const PLANS = /*PLANS*/;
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
    } else if (kind === "when") { (b || []).forEach(k => keys.add(k)); done = a === "apex" ? !pl.ground && pl.vy >= 0 : a === "rising" ? pl.vy < -100 : a === "grade1" ? grade === 1 : a === "grade2" ? grade === 2 : a === "held" ? held : a === "xgt" ? pl.x > step[3] : a === "xlt" ? pl.x < step[3] : true; }
    else if (kind === "fly") { auto.fly = a; done = true; }
    else if (kind === "jump" || kind === "hold") {
      if (first && kind === "jump") pressed.add("Space");
      if (kind === "jump") keys.add("Space"); a.forEach(k => keys.add(k));
      done = auto.t >= b;
    }
    if (done) { auto.i++; auto.t = 0; }
  }
  if (stop || pl.launch) { keys.clear(); (auto.fly || route.fly).forEach(k => keys.add(k)); } // what to hold while being thrown
}

// ---------- loop
let acc = 0, last = performance.now(), manual = false;
function update(dt) {
  if (!started) { pressed.clear(); return; }
  if (pressed.has("KeyP")) {
    if (auto) { auto = null; keys.clear(); say("停止自動通關"); }
    else { auto = { i: 0, t: 0 }; if (finished) load(0); else restart(); say("自動通關中，再按 P 停止"); }
    pressed.delete("KeyP");
  }
  if (auto && pressed.has("KeyR")) { auto = null; keys.clear(); }
  if (auto && !finished) autoTick(dt);
  if (auto && finished) { auto = null; keys.clear(); }
  if (pressed.has("KeyR")) { if (finished) load(0, "從頭開始"); else restart("重來這間"); }
  if (!finished) {
    if (pressed.has("KeyJ") && !stop) placeBody();
    if (pressed.has("KeyK") && !stop) fart();
    if (pressed.has("Space") || pressed.has("KeyW") || pressed.has("ArrowUp")) pl.buffer = 0.12;
    if (stop) { // hit-stop: the world nearly freezes; a launch fires when it ends
      stop.t -= dt;
      if (stop.t <= 0) { const b = stop.body; stop = null; if (b) launch(b); }
      acc += dt * (stop && stop.body ? LAUNCH.stopScale : 0);
    } else acc += dt;
    const step = 1 / 120;
    while (acc >= step) { if (stop && !stop.body) { acc = 0; break; } stepRoom(step); pressed.delete("Space"); pressed.delete("KeyW"); pressed.delete("ArrowUp"); acc -= step; if (finished) break; }
  }
  if (shake.t > 0) shake.t -= dt;
  toastT -= dt; puffs = puffs.filter(p => (p.t -= dt) > 0);
  pressed.clear();
}
function frame(now) {
  const dt = Math.min(0.05, (now - last) / 1000); last = now;
  if (!manual) update(dt);
  draw();
  requestAnimationFrame(frame);
}
window.__day4 = {
  get raw() { return { pl, bodies, guards, stop }; },
  get state() { return { auto: !!auto, step: auto ? auto.i : -1, room: room.id, x: pl.x, y: pl.y, grade, world, launched: !!pl.launch, stopped: !!stop, broken: room.broken.size, guards: guards.filter(g => g.alive).length, bodies: bodies.map(b => ({ x: b.x, y: b.y, tier: b.tier })), finished }; },
  load, keys, pressed, start() { started = true; cover.hidden = true; },
  run(sec, hold = [], tap = [], step = 1 / 60) { manual = true; hold.concat(tap).forEach(c => { keys.add(c); pressed.add(c); }); for (let t = 0; t < sec; t += step) { update(step); tap.forEach(c => keys.delete(c)); } hold.forEach(c => keys.delete(c)); draw(); return this.state; },
  live() { manual = false; },
};
load(0); renderTimes();
(document.fonts ? document.fonts.ready : Promise.resolve()).then(() => requestAnimationFrame(frame));
})();
