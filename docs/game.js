(() => {
  "use strict";

  const progress = FishProgress;
  const byId = (id) => document.getElementById(id);
  const canvas = byId("ocean");
  const view = FishView(canvas);
  const scale = 48;
  const worldEdge = 270 / scale;
  const steerLimit = worldEdge - 0.5;
  const lineSpeed = 3;
  const reelSpeed = 30;
  const steerSpeed = 6;
  const hookRadius = 0.34;
  const fishSize = 1.35;
  const obstacleSize = 1.3;
  const shotgunTargetsPerShell = 4;
  const laserTargetsPerPulse = 2;
  const depthBonusCurve = 1.5;
  const maxBonusPerEarnedBuck = 5;
  const demoAdSeconds = 3;
  const debugGrant = 1000;
  const gravity = 9.81 * 0.45;
  const harborCamera = -3.3;
  const clamp = (value, min, max) => Math.max(min, Math.min(max, value));
  const rand = (min, max) => min + Math.random() * (max - min);
  const pick = (list) => list[Math.floor(Math.random() * list.length)];
  const ease = (t) => t * t * (3 - 2 * t);
  const fb = (value) => `${value.toLocaleString()} FB`;
  const debugDialog = byId("debug-menu");
  const adDialog = byId("demo-ad");
  const purchaseDialog = byId("demo-purchase");

  // Sprite, reward, swim speed, typical weight in kg, and health type.
  const fish = [
    ["small_fry_a", 10, 0.8, 0.3, "fragile"],
    ["small_fry_b", 15, 1, 0.4, "fragile"],
    ["small_fry_c", 20, 1.2, 0.5, "small"],
    ["small_fry_d", 25, 0.9, 0.6, "small"],
    ["small_fry_e", 25, 1.1, 0.7, "small"],
    ["medium_swimmer_a", 50, 1.6, 1.25, "medium"],
    ["medium_swimmer_b", 75, 2, 1.5, "sturdy"],
    ["medium_swimmer_c", 100, 2.4, 1.75, "premium"],
  ];
  // Display extents and browser collision radii, in metres.
  const obstacles = {
    paper_scrap: ["trash", 1.0, 0.7, 0.41, 0.1, 50],
    plastic_bag: ["trash", 1.02, 1.12, 0.47, 0.2, 50],
    tin_can: ["trash", 0.95, 1.07, 0.41, 0.8, 150],
    old_tire: ["trash", 1.3, 1.12, 0.56, 2, 150],
    rock_shelf: ["obstacle", 2.95, 1.55, 0.71, 0, 0],
    reef_wall: ["obstacle", 2.45, 2.06, 0.93, 0, 0],
    naval_mine: ["obstacle", 1.52, 1.52, 0.67, 0, 0],
  };

  const weapons = { pistol: "Pistol", shotgun: "Shotgun", laser: "Laser" };
  const tabs = { hook: "Hook", ...weapons };
  const lessons = {
    catch: ["Catch fish", "Drag left or right to catch fish. You can also use A / D or the arrow keys."],
    trash: ["Avoid trash", "Trash gets caught on your line. Steer around it."],
    obstacle: ["Watch out", "Rocks and mines end your dive early."],
    shoot: ["Shoot fish", "Tap or click the highlighted fish. Earn Fish Bucks when its health runs out."],
    hazard: ["Avoid hazards", "Shooting airborne trash costs Fish Bucks."],
  };
  const tutorialSteps = {
    catch: "FishingFish", trash: "FishingSoftHazard", obstacle: "FishingHardObstacle",
    shoot: "ShootoutFish", hazard: "ShootoutHazard",
  };
  const scene = {
    phase: "harbor", time: 0, depth: 0, camera: harborCamera, hookX: 0, hookRadius,
    hookVisible: false, encounters: [], effects: [], aim: null, target: null, highlight: null, debug: false,
    map: progress.maps[0],
  };

  const keys = new Set();
  let pointer = null;
  let pointerId = null;
  let screen = "harbor";
  let selectedMap = progress.maps[0];
  let shopTab = "hook";
  let run = null;
  let lesson = null;
  let renderRequest = 0;
  let lastFrame = 0;
  let debugFrameMs = 0;
  let nextDebugUpdate = 0;
  let gamepadCast = false;
  let adTimer = 0;
  let muted = false;
  try { muted = localStorage.getItem("fishapocalypse-audio-muted") === "true"; } catch {}
  let audio;
  let music;
  let soundBuffer;
  let audioRequest;
  const sounds = {
    cast: [0, 0.325], catch: [0.345, 0.47], hazard: [0.835, 0.365], reel: [1.22, 0.248],
    splash: [1.488, 0.445], pistol: [1.953, 0.122], shotgun: [2.095, 0.246], laser: [2.361, 0.082],
    reload: [2.463, 0.285], coins: [2.768, 0.42], results: [3.208, 0.865],
  };

  function enableSound() {
    if (muted) return;
    if (!music) {
      music = new Audio("media/undertow.webm");
      music.loop = true;
      music.volume = 0.25;
    }
    if (music.paused) music.play().catch(() => {});
    if (!window.AudioContext) return;
    audio ??= new AudioContext();
    if (audio.state !== "running") audio.resume().catch(() => {});
    if (location.protocol !== "file:") audioRequest ??= loadSounds();
  }

  async function loadSounds() {
    try {
      const response = await fetch("media/sounds.wav");
      if (response.ok) soundBuffer = await audio.decodeAudioData(await response.arrayBuffer());
    } catch {}
  }

  function play(name) {
    if (muted || audio?.state !== "running") return;
    const volume = audio.createGain();
    volume.gain.value = name === "laser" ? 0.18 : 0.36;
    volume.connect(audio.destination);
    if (soundBuffer) {
      const sample = audio.createBufferSource();
      sample.buffer = soundBuffer;
      sample.connect(volume);
      sample.start(0, ...sounds[name]);
      return;
    }
    const tone = audio.createOscillator();
    const now = audio.currentTime;
    const high = name === "catch" || name === "coins" || name === "results";
    tone.type = high ? "sine" : "triangle";
    tone.frequency.setValueAtTime(high ? 490 : 200, now);
    tone.frequency.exponentialRampToValueAtTime(high ? 740 : 65, now + 0.085);
    volume.gain.exponentialRampToValueAtTime(0.001, now + 0.095);
    tone.connect(volume);
    tone.start();
    tone.stop(now + 0.1);
  }

  function setSoundLabel() {
    byId("sound").textContent = muted ? "Sound off" : "Sound on";
    byId("sound").setAttribute("aria-pressed", String(!muted));
  }

  function show(name) {
    screen = name;
    for (const id of ["harbor", "maps", "shop", "hud", "results"]) byId(id).hidden = id !== name;
    byId("wallet").textContent = fb(progress.wallet);
    if (name !== "hud") canvas.style.cursor = "";
    // Hidden screens can leave focus on the body. Give keyboard players a usable starting point.
    if (name !== "hud" && !debugDialog.open && document.activeElement !== document.body) {
      byId(name).querySelector("button:not([disabled])")?.focus({ preventScroll: true });
    }
  }

  function button(className, text, onClick) {
    const element = document.createElement("button");
    element.type = "button";
    element.className = className;
    element.textContent = text;
    element.addEventListener("click", onClick);
    return element;
  }

  function clearControls() {
    if (pointerId !== null && canvas.hasPointerCapture(pointerId)) canvas.releasePointerCapture(pointerId);
    pointerId = null;
    pointer = null;
    keys.clear();
    if (run) run.laserHeld = false;
  }

  function showHarbor() {
    clearControls();
    dismissLesson();
    run = null;
    scene.phase = "harbor";
    scene.camera = harborCamera;
    scene.hookVisible = false;
    scene.encounters = [];
    scene.effects = [];
    scene.highlight = null;
    scene.aim = null;
    scene.target = null;
    const buttons = Object.entries(weapons).map(([id, label]) => {
      const control = button("weapon", "", () => {
        if (progress.equip(id)) {
          showHarbor();
          byId("weapons").querySelector(`[data-weapon="${id}"]`).focus();
        }
      });
      const icon = new Image();
      icon.src = `media/${id}.webp`;
      icon.alt = "";
      const caption = document.createElement("span");
      caption.textContent = label;
      control.append(icon, caption);
      control.dataset.weapon = id;
      control.disabled = !progress.isUnlocked(id);
      control.setAttribute("aria-pressed", String(progress.weapon === id));
      if (control.disabled) {
        const status = document.createElement("small");
        status.textContent = "Locked";
        control.append(status);
      }
      return control;
    });
    byId("weapons").replaceChildren(...buttons);
    show("harbor");
    scheduleFrame();
  }

  function showMaps() {
    if (!progress.isMapUnlocked(selectedMap.id)) selectedMap = progress.maps[0];
    const { reelDistance } = progress.stats();
    const cards = progress.maps.map((map, index) => {
      const available = progress.isMapUnlocked(map.id);
      const card = button("map", "", () => {
        selectedMap = map;
        for (const item of byId("map-list").children) {
          item.setAttribute("aria-pressed", String(item === card));
        }
      });
      card.disabled = !available;
      card.setAttribute("aria-pressed", String(map.id === selectedMap.id));
      const logo = new Image(144, 144);
      logo.src = `media/${map.id}-logo.png`;
      logo.alt = "";
      const details = document.createElement("span");
      const name = document.createElement("strong");
      name.textContent = map.name;
      const detail = document.createElement("small");
      detail.textContent = `Level ${index + 1} · ${map.difficulty} · ${map.depth} m`;
      details.append(name, detail);
      if (!available) {
        const requirement = document.createElement("small");
        requirement.textContent = `Complete ${progress.maps[index - 1].name}`;
        details.append(requirement);
      } else if (reelDistance < map.depth) {
        const range = document.createElement("small");
        range.textContent = `Reel reaches ${reelDistance} m · Upgrade in shop`;
        details.append(range);
      } else if (map.maxDepthBonus > 0) {
        const bonus = document.createElement("small");
        bonus.textContent = `Up to ${fb(map.maxDepthBonus)} depth bonus`;
        details.append(bonus);
      }
      card.append(logo, details);
      if (!available || progress.isMapCompleted(map.id)) {
        const badge = document.createElement("span");
        badge.className = "badge";
        badge.textContent = available ? "Completed" : "Locked";
        card.append(badge);
      }
      return card;
    });
    byId("map-list").replaceChildren(...cards);
    show("maps");
  }

  function showShop(message = "") {
    const categories = Object.entries(tabs).map(([id, label]) => {
      const control = button("", label, () => {
        shopTab = id;
        showShop();
        byId("shop-tabs").querySelector(`[data-tab="${id}"]`).focus();
      });
      control.dataset.tab = id;
      control.setAttribute("aria-pressed", String(id === shopTab));
      return control;
    });
    byId("shop-tabs").replaceChildren(...categories);
    byId("products").replaceChildren(...progress.shop(shopTab).map((product) => {
      const row = document.createElement("div");
      row.className = "product";
      const detail = document.createElement("div");
      const label = document.createElement("strong");
      label.textContent = product.label;
      const stats = document.createElement("small");
      const format = (value) => `${value}${product.unit ? ` ${product.unit}` : ""}`;
      stats.textContent = product.value == null
        ? (product.reason || "Unlock this weapon")
        : product.maxed ? format(product.value) : `${format(product.value)} → ${format(product.nextValue)}`;
      detail.append(label, stats);
      const buy = button("buy", product.maxed ? "Maxed" : fb(product.price), () => {
        const result = progress.buy(product.id);
        showShop(result.message || (result.ok ? "Purchased" : "Purchase unavailable"));
        (byId("products").querySelector(`[data-product="${product.id}"]:not(:disabled)`) ||
          byId("shop-tabs").querySelector('[aria-pressed="true"]')).focus();
        if (result.ok) play("coins");
      });
      buy.dataset.product = product.id;
      buy.disabled = !product.available || product.maxed || progress.wallet < product.price;
      row.append(detail, buy);
      return row;
    }));
    byId("shop-message").textContent = message;
    show("shop");
  }

  function openDemoPurchase() {
    if (screen !== "shop" || purchaseDialog.open) return;
    byId("demo-pack-amount").textContent = fb(progress.demoPack.bucks);
    byId("demo-pack-price").textContent = `${progress.demoPack.price} demo price`;
    byId("purchase-message").textContent = "";
    purchaseDialog.showModal();
  }

  function confirmDemoPurchase() {
    if (screen !== "shop" || !purchaseDialog.open) return;
    const result = progress.buyDemoPack();
    if (!result.ok) {
      byId("purchase-message").textContent = result.message;
      return;
    }
    purchaseDialog.close();
    showShop(`Added ${fb(progress.demoPack.bucks)} to your wallet.`);
    byId("open-purchase").focus({ preventScroll: true });
    play("coins");
  }

  function makeFish(sprite, reward, speed, weight, healthType, d) {
    const medium = reward >= 50;
    const maxHp = scene.map.fishHealth[healthType];
    const width = (medium ? 1.77 : 1.38) * fishSize;
    const xLimit = worldEdge - width / 2 - 0.24;
    return {
      sprite, reward, speed, weight, d, kind: "fish", state: "swim",
      width, height: (medium ? 1.08 : 0.8) * fishSize, hitX: (medium ? 0.76 : 0.62) * fishSize,
      hitY: (medium ? 0.43 : 0.34) * fishSize, x: rand(-xLimit, xLimit),
      facing: Math.random() < 0.5 ? -1 : 1, angle: rand(-0.17, 0.17), hp: maxHp, maxHp,
    };
  }

  function planEncounters() {
    const encounters = [];
    const maxDepth = run.depthLimit;
    for (let d = 1.5; d < maxDepth; d += rand(1.25, 2.25)) {
      encounters.push(makeFish(...pick(fish), d));
    }
    // Leave a clear start and end, and space each obstacle into a separate depth slot.
    for (let start = 0; start < maxDepth; start += 100) {
      const segmentEnd = Math.min(start + 100, maxDepth);
      const first = Math.max(start, 8);
      const last = Math.min(segmentEnd, maxDepth - 5);
      const quota = Math.ceil((segmentEnd - start) * scene.map.obstaclesPer100 / 100);
      const slot = (last - first) / quota;
      if (slot < 1) continue;
      for (let i = 0; i < quota; i++) {
        const sprite = pick(scene.map.obstacles);
        const [kind, baseWidth, baseHeight, baseHitY, weight, penalty] = obstacles[sprite];
        const width = baseWidth * obstacleSize;
        const height = baseHeight * obstacleSize;
        const angle = rand(-0.15, 0.15);
        const halfWidth = (width * Math.cos(angle) + height * Math.abs(Math.sin(angle))) / 2;
        const available = steerLimit - halfWidth;
        const blockedSide = (i % 2 ? -1 : 1) * run.obstacleSide;
        const x = rand(i % 3 === 1 ? -0.5 : 0.5, available) * blockedSide;
        encounters.push({
          sprite, kind, width, height, hitX: width * 0.46, hitY: baseHitY * obstacleSize, weight, penalty, x,
          d: first + (i + rand(0.4, 0.6)) * slot, facing: blockedSide, angle, state: "swim",
        });
      }
    }
    return encounters.sort((a, b) => a.d - b.d);
  }

  function startRun() {
    if (screen !== "maps" || !progress.isMapUnlocked(selectedMap.id)) return;
    enableSound();
    const stats = progress.stats();
    run = {
      id: globalThis.crypto?.randomUUID?.() ?? `${Date.now()}-${Math.random()}`,
      stats, depthLimit: Math.min(stats.reelDistance, selectedMap.depth),
      weapon: progress.weapon, caught: [], count: 0, trash: 0, shot: 0,
      balance: 0, rewards: 0, penalties: 0, deepest: 0, reachedBottom: false,
      reload: 0, nextShot: 0, seconds: 0, obstacleSide: Math.random() < 0.5 ? -1 : 1,
      settled: false, multiplier: 1,
    };
    scene.phase = "descend";
    scene.depth = 0;
    scene.hookX = 0;
    scene.hookVisible = true;
    scene.map = selectedMap;
    scene.encounters = planEncounters();
    scene.effects = [];
    scene.camera = harborCamera;
    scene.target = null;
    scene.highlight = null;
    scene.aim = null;
    byId("debug-status").hidden = !scene.debug;
    debugFrameMs = 0;
    nextDebugUpdate = 0;
    show("hud");
    syncHud();
    play("cast");
    scheduleFrame();
  }

  function near(item, x, d, radius = 0) {
    const dx = x - item.x;
    const dy = d - item.d;
    const cos = Math.cos(item.angle);
    const sin = Math.sin(item.angle);
    const localX = (dx * cos + dy * sin) / (item.hitX + radius);
    const localY = (dy * cos - dx * sin) / (item.hitY + radius);
    return localX * localX + localY * localY <= 1;
  }

  function beginReel(reason) {
    scene.phase = "reel";
    run.reelReason = reason;
    run.reelElapsed = 0;
    run.reelStartX = scene.hookX;
    run.reelOffset = scene.camera - scene.depth;
    run.reelCenter = Math.max(0.016, Math.min(0.35, scene.depth / reelSpeed));
    play(reason === "Line damaged" ? "hazard" : "reel");
  }

  function showLesson(id, item) {
    lesson = id;
    scene.highlight = item;
    const panel = byId("lesson");
    panel.classList.toggle("above-target", 480 + (item.d - scene.camera) * scale > 580);
    panel.setAttribute("aria-modal", String(id !== "shoot"));
    byId("lesson-title").textContent = lessons[id][0];
    byId("lesson-text").textContent = lessons[id][1];
    byId("lesson-next").hidden = id === "shoot";
    panel.hidden = false;
    byId("sound").disabled = true;
    if (id !== "shoot") byId("lesson-next").focus({ preventScroll: true });
  }

  function lessonSeen(id) {
    return progress.hasTutorialStep(tutorialSteps[id]);
  }

  function finishLesson() {
    if (!lesson) return;
    progress.completeTutorial(tutorialSteps[lesson]);
    dismissLesson();
  }

  function dismissLesson() {
    if (!lesson) return;
    lesson = null;
    scene.highlight = null;
    byId("lesson").hidden = true;
    byId("sound").disabled = false;
    if (document.activeElement === byId("lesson-next")) document.activeElement.blur();
  }

  function moveFish(dt) {
    for (const item of scene.encounters) {
      if (item.kind !== "fish" || item.state !== "swim" || Math.abs(item.d - scene.camera) > 14) continue;
      const limit = worldEdge - item.width / 2 - 0.24;
      item.x += item.speed * item.facing * dt;
      if (Math.abs(item.x) > limit) {
        item.x = clamp(item.x, -limit, limit);
        item.facing *= -1;
      }
    }
  }

  function descend(dt, gamepad) {
    const steering = pointerId !== null && pointer
      ? clamp((pointer.x - scene.hookX) / 1.25, -1, 1)
      : Number(keys.has("ArrowRight") || keys.has("KeyD")) - Number(keys.has("ArrowLeft") || keys.has("KeyA")) ||
        ((Math.abs(gamepad?.axes[0] || 0) > 0.17) ? gamepad.axes[0] : 0);
    scene.hookX = clamp(scene.hookX + dt * steerSpeed * steering, -steerLimit, steerLimit);
    scene.depth = Math.min(run.depthLimit, scene.depth + dt * lineSpeed);
    run.deepest = scene.depth;
    scene.camera += (Math.max(harborCamera, scene.depth + 1.5) - scene.camera) * (1 - Math.exp(-dt / 0.12));
    moveFish(dt);
    if (!progress.tutorialSeen) {
      for (const [kind, id] of [["fish", "catch"], ["trash", "trash"], ["obstacle", "obstacle"]]) {
        if (lessonSeen(id)) continue;
        const item = scene.encounters.find((entry) => entry.kind === kind && entry.state === "swim" &&
          entry.d >= scene.depth + 0.9 && entry.d <= scene.depth + 4);
        if (item) { showLesson(id, item); return; }
      }
    }

    for (const item of scene.encounters) {
      if (item.state !== "swim" || Math.abs(scene.depth - item.d) > Math.max(item.hitX, item.hitY) + hookRadius ||
          !near(item, scene.hookX, scene.depth, hookRadius)) continue;
      if (item.kind === "obstacle") { beginReel("Line damaged"); return; }
      if (item.kind === "fish" && run.count >= run.stats.capacity) continue;
      item.state = "caught";
      run.caught.push(item);
      if (item.kind === "fish") run.count++;
      else run.trash++;
      play(item.kind === "fish" ? "catch" : "hazard");
    }
    if (scene.depth === run.depthLimit) {
      run.reachedBottom = run.depthLimit === scene.map.depth;
      beginReel(run.reachedBottom ? "Bottom reached" : "Reel limit reached");
    }
  }

  function launch() {
    scene.phase = "shoot";
    scene.hookVisible = false;
    scene.encounters = run.caught;
    run.ammo = run.stats.ammo;
    run.launchElapsed = 0;
    run.cameraOffset = 0;
    scene.target = null;
    scene.encounters.forEach((item, index, items) => {
      const spread = items.length > 1 ? 2 * index / (items.length - 1) - 1 : 0;
      item.x = spread * 0.65;
      item.d = 0.15 + Math.abs(spread) * 0.14;
      item.vx = spread * 2.5;
      const tossWeight = item.kind === "fish" ? item.weight * rand(0.94, 1.06) : item.weight;
      item.vd = -Math.max(35 * (1 - tossWeight / 50), Math.sqrt(2 * gravity * 20));
      item.spin = (index % 2 ? 1 : -1) * Math.PI / 2;
      item.state = "airborne";
    });
    run.laserHeld = false;
    pointerId = null;
    play("splash");
    if (run.count === 0) run.finishIn = 0.48;
  }

  function reel(dt) {
    run.reelElapsed += dt;
    scene.depth = Math.max(0, scene.depth - dt * reelSpeed);
    scene.hookX = run.reelStartX * (1 - ease(clamp(run.reelElapsed / run.reelCenter, 0, 1)));
    scene.camera = scene.depth + run.reelOffset * (1 - ease(clamp(run.reelElapsed / 0.35, 0, 1)));
    moveFish(dt);
    if (scene.depth === 0) launch();
  }

  function updateCatch() {
    run.caught.forEach((item, index) => {
      const side = index % 2 ? 1 : -1;
      const row = Math.floor(index / 2);
      const hanging = scene.phase === "reel";
      const spacing = item.kind === "fish" ? fishSize : obstacleSize;
      item.x = scene.hookX + side * ((0.3 + 0.075 * row) * spacing + (hanging ? 0.08 * Math.sin(scene.time * 5 + row) : 0));
      item.d = scene.depth + spacing * (hanging ? 0.42 + row * 0.22 : -0.3 - row * 0.12);
    });
  }

  function feedback(item, text, color) {
    scene.effects.push({ x: item.x, d: item.d, age: 0, text, color });
  }

  function hit(item) {
    if (item.kind === "trash") {
      const laser = run.weapon === "laser";
      if (laser && item.laserPenaltyPaid) return;
      const applied = Math.min(item.penalty, run.balance);
      if (laser && applied > 0) item.laserPenaltyPaid = true;
      run.balance -= applied;
      run.penalties += applied;
      feedback(item, `−${applied} FB`, "#ffb99b");
      play("hazard");
      return;
    }
    item.hp -= run.stats.damage;
    if (item.hp > 0) {
      feedback(item, `−${run.stats.damage} HP`, "#fff3b0");
      return;
    }
    item.state = "gone";
    run.balance += item.reward;
    run.rewards += item.reward;
    run.shot++;
    feedback(item, `+${item.reward} FB`, "#ffe376");
    play("coins");
  }

  function worldDepth(position) {
    return scene.camera + position.d;
  }

  function fire(position, guided = null) {
    if (scene.phase !== "shoot" || run.finishIn != null || run.reload > 0 || run.seconds < run.nextShot) return false;
    // The next shootout frame may not have processed the final fish yet.
    if (!scene.encounters.some((item) => item.kind === "fish" && item.state === "airborne")) return false;
    const laser = run.weapon === "laser";
    if (run.stats.interval > 0) run.nextShot = run.seconds + run.stats.interval;
    if (!laser && --run.ammo === 0) run.reload = run.stats.reload;
    play(run.weapon);
    const d = guided ? guided.d : worldDepth(position);
    const x = guided ? guided.x : position.x;
    scene.effects.push({ x, d, age: 0, text: "", color: "#fff3b1" });
    if (guided) { hit(guided); return true; }
    const tolerance = run.weapon === "pistol" && position.touch ? 0.44 : run.stats.radius;
    const targets = scene.encounters.filter((item) => item.state === "airborne" &&
      item.d < 0 && !(laser && item.laserPenaltyPaid) && near(item, x, d, tolerance));
    const nearestFirst = (a, b) => Math.hypot(a.x - x, a.d - d) - Math.hypot(b.x - x, b.d - d);
    if (run.weapon === "pistol") {
      const target = targets.sort(nearestFirst)[0];
      if (target) hit(target);
    } else {
      const maxTargets = laser ? laserTargetsPerPulse : shotgunTargetsPerShell;
      const hits = targets.sort(nearestFirst).slice(0, maxTargets);
      // Apply rewards before penalties so the zero floor applies to the whole shot.
      hits.sort((a, b) => Number(a.kind === "trash") - Number(b.kind === "trash")).forEach(hit);
    }
    return true;
  }

  function shootout(dt) {
    if (run.finishIn != null) {
      run.finishIn -= dt;
      if (run.finishIn <= 0) showResults();
      return;
    }
    run.launchElapsed += dt;
    if (run.reload > 0) {
      run.reload = Math.max(0, run.reload - dt);
      if (run.reload === 0) { run.ammo = run.stats.ammo; play("reload"); }
    }

    let closest = null;
    for (const item of scene.encounters) {
      if (item.state !== "airborne") continue;
      item.vd += gravity * dt;
      item.d += item.vd * dt;
      item.x += item.vx * dt;
      item.angle += item.spin * dt;
      const limit = worldEdge - Math.max(item.width, item.height) / 2 - 0.15;
      if (Math.abs(item.x) > limit) { item.x = clamp(item.x, -limit, limit); item.vx *= -0.75; }
      if (item.d >= 0 && item.vd > 0) { item.state = "gone"; continue; }
      if (item.kind === "fish" && item.d < 0 && (!closest || item.d > closest.d)) closest = item;
    }

    if (!scene.encounters.some((item) => item.kind === "fish" && item.state === "airborne")) {
      run.finishIn = 0.55;
      scene.target = null;
      scene.aim = null;
      return;
    }

    if (closest) {
      if (closest !== scene.target) {
        run.cameraOffset = scene.camera - closest.d;
        run.followElapsed = 0;
      }
      run.followElapsed += dt;
      scene.camera = closest.d + run.cameraOffset * (1 - ease(clamp(run.followElapsed / 0.2, 0, 1)));
    }
    scene.target = closest;
    canvas.style.cursor = pointer && !pointer.touch ? "none" : "";
    scene.aim = pointer && run.launchElapsed > 0.14 ? {
      x: pointer.x, d: worldDepth(pointer), radius: run.stats.radius, laser: run.laserHeld,
    } : null;

    if (closest && run.launchElapsed >= 0.22 && !progress.tutorialSeen) {
      const trash = scene.encounters.find((item) => item.kind === "trash" && item.state === "airborne" &&
        item.d < 0 && Math.abs(item.d - scene.camera) < 7);
      if (trash && !lessonSeen("hazard")) { showLesson("hazard", trash); return; }
      if (!lessonSeen("shoot") && run.reload === 0) { showLesson("shoot", closest); return; }
    }
    if (run.laserHeld && pointer) fire(pointer);
  }

  function canReelEarly() {
    return screen === "hud" && scene.phase === "descend" && !lesson && !debugDialog.open &&
      run.count >= run.stats.capacity;
  }

  function syncHud() {
    const shooting = scene.phase === "shoot";
    const reeling = scene.phase === "reel";
    const reelButton = byId("reel-in");
    const hideReel = !canReelEarly();
    if (reelButton.hidden !== hideReel) reelButton.hidden = hideReel;
    const count = shooting
      ? scene.encounters.filter((item) => item.kind === "fish" && item.state === "airborne").length
      : run.count;
    const values = {
      "depth-label": shooting ? "Target altitude" : "Depth",
      depth: shooting ? (scene.target ? `${(-scene.target.d).toFixed(1)} m` : "—") :
        `${Math.floor(scene.depth)} / ${run.depthLimit} m`,
      "catch-label": shooting ? "Fish left" : "Catch",
      catch: shooting ? String(count) : `${count} / ${run.stats.capacity}`,
      earnings: fb(run.balance),
      phase: shooting ? `${weapons[run.weapon]} · ${run.weapon === "laser" ? "Unlimited" :
        run.reload > 0 ? "Reloading…" : run.seconds < run.nextShot ? "Cycling…" : `${run.ammo} / ${run.stats.ammo}`}` :
        reeling ? "Reeling in" : "Descending",
      hint: shooting ? (run.weapon === "laser" ? "Hold to fire · Avoid trash" : "Shoot fish · Avoid trash") :
        reeling ? run.reelReason : run.count >= run.stats.capacity ? "Hook full · Reel in or keep diving" :
        run.trash ? `${run.trash} trash caught · Steer around debris` : "Drag or use A / D to steer",
    };
    for (const [id, value] of Object.entries(values)) {
      const label = byId(id);
      if (label.textContent !== value) label.textContent = value;
    }
  }

  function showResults() {
    scene.phase = "results";
    scene.hookVisible = false;
    scene.camera = harborCamera;
    scene.encounters = [];
    scene.effects = [];
    scene.target = null;
    scene.aim = null;
    const depthFraction = clamp(run.deepest / scene.map.depth, 0, 1);
    const depthBonus = Math.min(
      Math.floor(scene.map.maxDepthBonus * depthFraction ** depthBonusCurve),
      run.balance * maxBonusPerEarnedBuck,
    );
    const floorBonus = run.reachedBottom ? scene.map.floorBonus : 0;
    run.balance += depthBonus + floorBonus;
    const nextMap = progress.maps.find((map) => map.requires === scene.map.id && !progress.isMapUnlocked(map.id));
    if (run.reachedBottom) progress.completeMap(scene.map.id);
    const reachedReelLimit = run.deepest === run.depthLimit && run.depthLimit < scene.map.depth;
    byId("result-map").textContent = run.reachedBottom
      ? `${scene.map.name} completed${nextMap ? ` · ${nextMap.name} unlocked` : ""}`
      : `${scene.map.name} · ${Math.floor(run.deepest)} / ${scene.map.depth} m${reachedReelLimit ? " · Upgrade Reel Distance in the Harbor Shop" : ""}`;
    byId("result-caught").textContent = run.count;
    byId("result-shot").textContent = run.shot;
    byId("result-rewards").textContent = fb(run.rewards);
    byId("result-penalties").textContent = `−${fb(run.penalties)}`;
    byId("result-depth-bonus-row").hidden = depthBonus === 0;
    byId("result-depth-bonus").textContent = fb(depthBonus);
    byId("result-floor-bonus-row").hidden = floorBonus === 0;
    byId("result-floor-bonus").textContent = fb(floorBonus);
    byId("result-payout").textContent = fb(run.balance);
    byId("result-message").textContent = "";
    byId("watch-ad").hidden = run.balance <= 0;
    byId("watch-ad").disabled = false;
    byId("watch-ad").textContent = "Watch demo ad · 2× payout";
    byId("settle").textContent = "Settle payout";
    byId("settle").disabled = false;
    byId("next-run").disabled = true;
    show("results");
    byId("settle").focus({ preventScroll: true });
    play("results");
  }

  function watchDemoAd() {
    if (screen !== "results" || run.settled || run.balance <= 0 || run.multiplier !== 1 || adTimer) return;
    const started = performance.now();
    const bar = byId("ad-progress");
    const remaining = byId("ad-remaining");
    bar.max = demoAdSeconds;
    bar.value = 0;
    remaining.textContent = `${demoAdSeconds}s remaining`;
    adDialog.showModal();
    adTimer = setInterval(() => {
      if (!adDialog.open) return;
      const elapsed = Math.min(demoAdSeconds, (performance.now() - started) / 1000);
      bar.value = elapsed;
      const label = `${Math.ceil(demoAdSeconds - elapsed)}s remaining`;
      if (remaining.textContent !== label) remaining.textContent = label;
      if (elapsed < demoAdSeconds) return;
      run.multiplier = 2;
      adDialog.close();
      byId("result-payout").textContent = fb(run.balance * run.multiplier);
      byId("result-message").textContent = "Double payout unlocked.";
      byId("watch-ad").disabled = true;
      byId("watch-ad").textContent = "2× payout unlocked";
      byId("settle").focus({ preventScroll: true });
    }, 100);
  }

  function settle() {
    if (screen !== "results" || run.settled || adDialog.open) return;
    const result = progress.settle({
      id: run.id, mapId: scene.map.id, balance: run.balance, reachedBottom: run.reachedBottom,
    }, run.multiplier);
    byId("result-message").textContent = result.message || "";
    if (!result.ok) return;
    run.settled = true;
    byId("watch-ad").hidden = true;
    byId("settle").disabled = true;
    byId("settle").textContent = "Payout settled";
    byId("next-run").disabled = false;
    byId("next-run").focus();
    byId("wallet").textContent = fb(progress.wallet);
    if (run.balance > 0) play("coins");
  }

  function showDebugReset(confirming) {
    byId("debug-title").textContent = confirming ? "Reset progress?" : "Debug options";
    byId("debug-options").hidden = confirming;
    byId("debug-confirm").hidden = !confirming;
    byId("debug-reset-run").hidden = !run || run.settled;
    byId("debug-message").textContent = "";
  }

  function openDebug() {
    if (debugDialog.open || adDialog.open || purchaseDialog.open) return;
    clearControls();
    scene.aim = null;
    canvas.style.cursor = "";
    showDebugReset(false);
    debugDialog.showModal();
  }

  function refreshDebugProgress(message) {
    if (screen === "harbor") showHarbor();
    else if (screen === "maps") showMaps();
    else if (screen === "shop") showShop();
    else byId("wallet").textContent = fb(progress.wallet);
    byId("debug-message").textContent = message;
  }

  function frame(now) {
    renderRequest = 0;
    const elapsed = lastFrame ? now - lastFrame : 0;
    const dt = Math.min(elapsed / 1000, 0.034);
    lastFrame = now;
    const gamepad = navigator.getGamepads?.()[0];
    const castPressed = Boolean(gamepad?.buttons[0]?.pressed);
    if (screen === "harbor" && !debugDialog.open && castPressed && !gamepadCast) showMaps();
    gamepadCast = castPressed;

    if (screen === "hud" && !lesson && !debugDialog.open) {
      run.seconds += dt;
      scene.time += dt;
      for (const effect of scene.effects) effect.age += dt;
      scene.effects = scene.effects.filter((effect) => effect.age < 0.8);
      if (scene.phase === "descend") descend(dt, gamepad);
      else if (scene.phase === "reel") reel(dt);
      else if (scene.phase === "shoot") shootout(dt);
      if (scene.phase === "descend" || scene.phase === "reel") updateCatch();
      if (screen === "hud") syncHud();
    }
    if (scene.debug && screen === "hud") {
      if (elapsed > 0) debugFrameMs = debugFrameMs ? debugFrameMs * 0.9 + elapsed * 0.1 : elapsed;
      if (now >= nextDebugUpdate) {
        const fps = debugFrameMs ? `${Math.round(1000 / debugFrameMs)} FPS` : "Measuring FPS";
        const hook = scene.hookVisible ? ` · Hook X ${scene.hookX.toFixed(1)} m` : "";
        byId("debug-status").textContent = `Hitboxes · ${fps}${hook}`;
        nextDebugUpdate = now + 250;
      }
    }
    view.draw(scene);
    if (screen === "hud" || screen === "harbor") scheduleFrame();
    else lastFrame = 0;
  }

  function scheduleFrame() {
    if (!renderRequest) renderRequest = requestAnimationFrame(frame);
  }

  function canvasPoint(event) {
    const rect = canvas.getBoundingClientRect();
    return {
      x: ((event.clientX - rect.left) / rect.width * 540 - 270) / scale,
      d: ((event.clientY - rect.top) / rect.height * 960 - 480) / scale,
      touch: event.pointerType !== "mouse",
    };
  }

  canvas.addEventListener("pointerdown", (event) => {
    if (screen !== "hud" || debugDialog.open || pointerId !== null || (event.pointerType === "mouse" && event.button !== 0)) return;
    pointer = canvasPoint(event);
    if (lesson) {
      const item = scene.highlight;
      if (lesson === "shoot" && near(item, pointer.x, worldDepth(pointer), 0.6) && fire(pointer, item)) finishLesson();
      return;
    }
    pointerId = event.pointerId;
    canvas.setPointerCapture(pointerId);
    if (scene.phase === "shoot") {
      run.laserHeld = run.weapon === "laser";
      fire(pointer);
    }
  });

  canvas.addEventListener("pointermove", (event) => {
    if ((pointerId === null && event.pointerType === "mouse") || pointerId === event.pointerId) pointer = canvasPoint(event);
  });
  canvas.addEventListener("pointerleave", () => { if (pointerId === null) pointer = null; });

  function releasePointer(event) {
    if (pointerId !== event.pointerId) return;
    pointerId = null;
    if (event.pointerType !== "mouse") pointer = null;
    if (run) run.laserHeld = false;
  }

  for (const event of ["pointerup", "pointercancel", "lostpointercapture"]) canvas.addEventListener(event, releasePointer);
  window.addEventListener("keydown", (event) => {
    if (debugDialog.open) return;
    if (["ArrowLeft", "ArrowRight", "KeyA", "KeyD"].includes(event.code) && screen === "hud") {
      event.preventDefault();
      keys.add(event.code);
    }
    if (event.code === "Escape" && !purchaseDialog.open && ["shop", "maps"].includes(screen)) showHarbor();
    if (event.code === "Space" && screen === "harbor" && !event.repeat && event.target === document.body) {
      event.preventDefault();
      showMaps();
    }
  });
  window.addEventListener("keyup", (event) => keys.delete(event.code));
  window.addEventListener("blur", clearControls);

  byId("select-map").addEventListener("click", showMaps);
  byId("dive").addEventListener("click", startRun);
  byId("open-shop").addEventListener("click", () => { shopTab = "hook"; showShop(); });
  byId("open-purchase").addEventListener("click", openDemoPurchase);
  byId("confirm-purchase").addEventListener("click", confirmDemoPurchase);
  for (const back of document.querySelectorAll("[data-back]")) back.addEventListener("click", showHarbor);
  byId("watch-ad").addEventListener("click", watchDemoAd);
  adDialog.addEventListener("close", () => {
    clearInterval(adTimer);
    adTimer = 0;
  });
  byId("settle").addEventListener("click", settle);
  byId("next-run").addEventListener("click", showHarbor);
  byId("reel-in").addEventListener("click", () => {
    if (!canReelEarly()) return;
    clearControls();
    beginReel("Reeled in early");
    syncHud();
  });
  byId("lesson-next").addEventListener("click", finishLesson);
  byId("debug").addEventListener("click", openDebug);
  byId("debug-unlock-maps").addEventListener("click", () => {
    progress.unlockAllMaps();
    refreshDebugProgress("All maps unlocked.");
  });
  byId("debug-give-coins").addEventListener("click", () => {
    const result = progress.grantBucks(debugGrant);
    refreshDebugProgress(result.ok ? `Added ${fb(debugGrant)} to your wallet.` : result.message);
  });
  byId("debug-unlock-upgrades").addEventListener("click", () => {
    progress.unlockAllUpgrades();
    refreshDebugProgress(screen === "hud" ? "All weapons and upgrades available on your next run." : "All weapons and upgrades unlocked.");
  });
  byId("debug-skip-tutorial").addEventListener("click", () => {
    progress.completeTutorial();
    dismissLesson();
    byId("debug-message").textContent = "Tutorial skipped.";
  });
  byId("debug-diagnostics").addEventListener("click", (event) => {
    scene.debug = !scene.debug;
    event.currentTarget.setAttribute("aria-pressed", String(scene.debug));
    byId("debug").dataset.diagnostics = String(scene.debug);
    byId("debug-status").hidden = !scene.debug;
    nextDebugUpdate = 0;
    debugFrameMs = 0;
  });
  byId("debug-reset").addEventListener("click", () => {
    showDebugReset(true);
    byId("debug-cancel-reset").focus();
  });
  byId("debug-cancel-reset").addEventListener("click", () => {
    showDebugReset(false);
    byId("debug-reset").focus();
  });
  byId("debug-confirm-reset").addEventListener("click", () => {
    progress.resetProgress();
    selectedMap = progress.maps[0];
    showHarbor();
    showDebugReset(false);
    byId("debug-message").textContent = "Progress reset.";
    byId("debug-close").focus();
  });
  byId("sound").addEventListener("click", () => {
    muted = !muted;
    try { localStorage.setItem("fishapocalypse-audio-muted", String(muted)); } catch {}
    setSoundLabel();
    if (muted) music?.pause();
    else enableSound();
  });
  document.addEventListener("pointerdown", enableSound, { once: true });
  view.ready.then(scheduleFrame);
  setSoundLabel();
  showHarbor();
})();
