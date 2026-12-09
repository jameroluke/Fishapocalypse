/* Canvas presentation for the portrait browser build. */
window.FishView = (canvas) => {
  "use strict";

  const width = 540;
  const height = 960;
  const pixelsPerMeter = 48;
  const backgroundWidth = 12.4 * pixelsPerMeter;
  const backgroundLeft = (width - backgroundWidth) / 2;
  const edgeBlend = 1.5 * pixelsPerMeter;
  const surfaceHorizon = 0.607;
  const harborWaterline = height * 0.48;
  const framesPerSprite = 6;
  const maxBackingScale = 2;
  const context = canvas.getContext("2d", { alpha: false });
  const images = {};
  let renderedScene = null;
  // Each row records its sprite key, center, and visible size in 256 px frames.
  // Keep the measured bounds here so file:// and hosted builds use the same scale.
  const rows = {
    fish: [
      ["small_fry_a", 128, 128.5, 204, 163],
      ["small_fry_b", 128, 127, 204, 176],
      ["small_fry_c", 128, 127.5, 202, 189],
      ["small_fry_d", 128, 128.5, 204, 87],
      ["small_fry_e", 128, 127.5, 204, 159],
      ["medium_swimmer_a", 128, 129, 204, 166],
      ["medium_swimmer_b", 128, 128, 204, 190],
      ["medium_swimmer_c", 128, 128, 204, 132],
    ],
    obstacles: [
      ["old_tire", 127.5, 128, 205, 190],
      ["paper_scrap", 127.5, 128.5, 205, 175],
      ["plastic_bag", 128.5, 128, 185, 208],
      ["tin_can", 128, 128, 144, 206],
      ["naval_mine", 128, 128, 204, 198],
      ["reef_wall", 128, 128.5, 204, 171],
      ["rock_shelf", 128, 128.5, 204, 105],
    ],
  };
  const atlas = new Map();
  const waterTints = {
    level_01: "rgba(47, 207, 199, .13)",
    level_02: "rgba(16, 79, 118, .23)",
    level_03: "rgba(27, 42, 94, .39)",
  };

  const ready = Promise.all([
    loadImage("sky", makeLoop),
    loadImage("underwater", makeLoop),
    loadImage("surface", fadeSurfaceEdges),
    loadImage("harbor-boat"),
    loadImage("hook"),
    loadImage("fish", registerAtlas),
    loadImage("obstacles", registerAtlas),
  ]);

  new ResizeObserver(resizeCanvas).observe(canvas);
  window.addEventListener("resize", resizeCanvas);

  function resizeCanvas() {
    const displayWidth = Math.round(canvas.getBoundingClientRect().width * window.devicePixelRatio);
    const backingWidth = Math.max(width, Math.min(displayWidth, width * maxBackingScale));
    if (canvas.width === backingWidth) return;
    canvas.width = backingWidth;
    canvas.height = Math.round(height * backingWidth / width);
    if (renderedScene) draw(renderedScene);
  }

  function loadImage(name, prepare = (image) => image) {
    return new Promise((resolve) => {
      const image = new Image();
      image.onload = () => {
        try {
          images[name] = prepare(image, name);
        } catch {
          images[name] = image;
        }
        resolve();
      };
      image.onerror = () => resolve();
      image.src = "media/" + name + ".webp";
    });
  }

  function buffer(w, h) {
    const frame = document.createElement("canvas");
    frame.width = w;
    frame.height = h;
    return frame;
  }

  function makeLoop(image) {
    const overlap = Math.max(1, Math.round(image.height * 0.08));
    const period = image.height - overlap;
    const tile = buffer(image.width, period);
    const seam = buffer(image.width, overlap);
    const seamContext = seam.getContext("2d");
    seamContext.drawImage(image, 0, 0);
    seamContext.globalCompositeOperation = "destination-in";
    const fade = seamContext.createLinearGradient(0, 0, 0, overlap);
    fade.addColorStop(0, "transparent");
    fade.addColorStop(1, "#fff");
    seamContext.fillStyle = fade;
    seamContext.fillRect(0, 0, seam.width, seam.height);

    const tileContext = tile.getContext("2d");
    tileContext.drawImage(image, 0, -overlap);
    tileContext.drawImage(seam, 0, period - overlap);
    return tile;
  }

  function fadeSurfaceEdges(image) {
    const surface = buffer(image.width, image.height);
    const surfaceContext = surface.getContext("2d");
    surfaceContext.drawImage(image, 0, 0);
    surfaceContext.globalCompositeOperation = "destination-in";
    const fade = surfaceContext.createLinearGradient(0, 0, 0, surface.height);
    const margin = (edgeBlend / backgroundWidth) * (surface.width / surface.height);
    fade.addColorStop(0, "transparent");
    fade.addColorStop(margin, "#fff");
    fade.addColorStop(1 - margin, "#fff");
    fade.addColorStop(1, "transparent");
    surfaceContext.fillStyle = fade;
    surfaceContext.fillRect(0, 0, surface.width, surface.height);
    return surface;
  }

  function registerAtlas(image, name) {
    const cell = image.width / framesPerSprite;
    rows[name].forEach(([key, centerX, centerY, spanX, spanY], row) => {
      atlas.set(key, {
        image,
        cell,
        frameY: row * cell,
        spanX,
        spanY,
        centerX,
        centerY,
        fps: name === "fish" ? 10 : (key === "reef_wall" || key === "rock_shelf") ? 4 : 6,
      });
    });
    return image;
  }

  function draw(scene) {
    renderedScene = scene;
    const harbor = scene.phase === "harbor";
    const surfaceY = harbor ? harborWaterline : screenY(0, scene);
    context.setTransform(canvas.width / width, 0, 0, canvas.height / height, 0, 0);
    drawBackground(scene, surfaceY);
    if (harbor && images["harbor-boat"]) drawHarborBoat(images["harbor-boat"], surfaceY);
    const hookVisible = scene.hookVisible ?? (
      scene.phase === "harbor" || scene.phase === "descend" || scene.phase === "reel"
    );

    if (hookVisible) drawLine(scene, surfaceY);
    for (const item of scene.encounters) drawEncounter(item, scene);
    if (hookVisible) drawHook(scene);
    if (scene.highlight) drawHighlight(scene.highlight, scene);
    if (scene.aim) drawAim(scene.aim, scene);
    for (const effect of scene.effects) drawEffect(effect, scene);
    if (scene.debug) drawHitboxes(scene, hookVisible);
  }

  function screenX(x) {
    return width / 2 + x * pixelsPerMeter;
  }

  function screenY(depth, scene) {
    return height / 2 + (depth - scene.camera) * pixelsPerMeter;
  }

  function drawHitboxes(scene, hookVisible) {
    if (scene.phase !== "descend" && scene.phase !== "reel" && scene.phase !== "shoot") return;
    context.save();
    context.lineWidth = 2;
    for (const item of scene.encounters) {
      const target = (scene.phase === "descend" && item.state === "swim") ||
        (scene.phase === "shoot" && item.state === "airborne" && item.d < 0);
      if (!target) continue;
      const y = screenY(item.d, scene);
      const margin = Math.max(item.hitX, item.hitY) * pixelsPerMeter;
      if (y < -margin || y > height + margin) continue;
      context.strokeStyle = item.kind === "fish" ? "#a4ffdb" : "#ff967f";
      context.beginPath();
      context.ellipse(screenX(item.x), y, item.hitX * pixelsPerMeter, item.hitY * pixelsPerMeter,
        item.angle, 0, 2 * Math.PI);
      context.stroke();
    }
    if (hookVisible) {
      context.strokeStyle = "#fff0b3";
      context.beginPath();
      context.arc(screenX(scene.hookX), screenY(scene.depth, scene), scene.hookRadius * pixelsPerMeter, 0, 2 * Math.PI);
      context.stroke();
    }
    context.restore();
  }

  function drawBackground(scene, surfaceY) {
    const waterStart = Math.max(0, Math.min(height, surfaceY));
    const surface = images.surface;
    const surfaceHeight = surface ? backgroundWidth * surface.height / surface.width : backgroundWidth;
    const top = surfaceY - surfaceHeight * surfaceHorizon;
    const bottom = top + surfaceHeight;
    context.fillStyle = "#fa905e";
    context.fillRect(0, 0, width, waterStart);
    context.fillStyle = "#0d6091";
    context.fillRect(0, waterStart, width, height - waterStart);
    drawLoop(images.sky, top, 0, Math.min(height, top + edgeBlend));
    drawLoop(images.underwater, bottom, Math.max(0, bottom - edgeBlend), height);
    if (surface && top < height && bottom > 0) {
      context.drawImage(surface, backgroundLeft, top, backgroundWidth, surfaceHeight);
    }

    const tint = waterTints[scene.map?.id];
    if (tint && waterStart < height && scene.phase !== "harbor") {
      const fade = context.createLinearGradient(0, surfaceY, 0, surfaceY + 2 * edgeBlend);
      fade.addColorStop(0, "transparent");
      fade.addColorStop(1, tint);
      context.fillStyle = fade;
      context.fillRect(0, waterStart, width, height - waterStart);
    }
  }

  function drawHarborBoat(boat, surfaceY) {
    const boatWidth = 320;
    const boatHeight = boatWidth * boat.height / boat.width;
    const keel = surfaceY + 16;
    context.save();
    context.strokeStyle = "#b9faf3a8";
    context.lineWidth = 2.5;
    context.beginPath();
    context.ellipse(width / 2, keel, 165, 13, 0, 0, Math.PI * 2);
    context.stroke();
    context.drawImage(boat, (width - boatWidth) / 2, keel - boatHeight, boatWidth, boatHeight);
    context.restore();
  }

  function drawLoop(tile, anchor, from, to) {
    if (!tile || from >= to) return;
    const tileHeight = backgroundWidth * tile.height / tile.width;
    const firstY = anchor + Math.floor((from - anchor) / tileHeight) * tileHeight;
    context.save();
    context.beginPath();
    context.rect(0, from, width, to - from);
    context.clip();
    for (let y = firstY; y < to; y += tileHeight) {
      context.drawImage(tile, backgroundLeft, y, backgroundWidth, tileHeight + 0.5);
    }
    context.restore();
  }

  function drawLine(scene, surfaceY) {
    const anchor = screenX(scene.surfaceX ?? 0);
    const endX = screenX(scene.hookX);
    const endY = screenY(scene.depth, scene) - 16;
    if (endY < -24 || surfaceY > height + 32) return;
    context.save();
    context.lineCap = "round";
    context.beginPath();
    context.moveTo(anchor, surfaceY);
    context.lineTo(endX, endY);
    context.strokeStyle = "#27546c";
    context.lineWidth = 4.5;
    context.stroke();
    context.strokeStyle = "#fff0bd";
    context.lineWidth = 2.2;
    context.stroke();
    if (surfaceY >= 0 && surfaceY <= height && scene.phase !== "harbor") {
      context.beginPath();
      context.ellipse(anchor, surfaceY, 12 + Math.sin(scene.time * 3) * 2, 3.5, 0, 0, 2 * Math.PI);
      context.strokeStyle = "rgba(201, 246, 252, .64)";
      context.lineWidth = 1.2;
      context.stroke();
    }
    context.restore();
  }

  function drawHook(scene) {
    const x = screenX(scene.hookX);
    const y = screenY(scene.depth, scene);
    if (y < -35 || y > height + 35) return;
    const hook = images.hook;
    if (hook) {
      const size = 55;
      const scale = size / Math.max(hook.width, hook.height);
      context.drawImage(hook, x - hook.width * scale / 2, y - hook.height * scale / 2,
        hook.width * scale, hook.height * scale);
      return;
    }
    context.save();
    context.translate(x, y);
    context.strokeStyle = "#dce4dc";
    context.lineWidth = 4;
    context.lineCap = "round";
    context.beginPath();
    context.moveTo(0, -20);
    context.lineTo(0, 14);
    context.moveTo(-17, 3);
    context.quadraticCurveTo(-20, 20, 0, 13);
    context.quadraticCurveTo(20, 20, 17, 3);
    context.moveTo(0, 14);
    context.quadraticCurveTo(7, 22, 8, 7);
    context.stroke();
    context.restore();
  }

  function drawEncounter(item, scene) {
    if (item.state === "gone") return;
    const x = screenX(item.x);
    const y = screenY(item.d, scene);
    const size = item.state === "caught" ? 0.7 : 1;
    const w = size * item.width * pixelsPerMeter;
    const h = size * item.height * pixelsPerMeter;
    const extent = Math.max(w, h);
    if (y < -extent || y > height + extent) return;
    const sprite = atlas.get(item.sprite);
    context.save();
    context.translate(x, y);
    context.rotate(item.angle || 0);
    context.scale(item.facing < 0 ? -1 : 1, 1);
    if (sprite) {
      const frame = ((item.frame ?? Math.floor(scene.time * sprite.fps))
        % framesPerSprite + framesPerSprite) % framesPerSprite;
      const ratio = Math.min(w / sprite.spanX, h / sprite.spanY);
      context.drawImage(sprite.image, frame * sprite.cell, sprite.frameY, sprite.cell, sprite.cell,
        -sprite.centerX * ratio, -sprite.centerY * ratio, sprite.cell * ratio, sprite.cell * ratio);
    } else {
      drawFallbackItem(item, w, h);
    }
    context.restore();
    if (item.state === "airborne" && item.kind === "fish" && item.maxHp > 1) {
      drawHealth(item.hp, item.maxHp, x, y - h / 2 - 8);
    }
  }

  function drawFallbackItem(item, w, h) {
    if (item.kind === "fish") {
      context.fillStyle = "#fdad5e";
      context.beginPath();
      context.ellipse(0, 0, w / 3, h / 2, 0, 0, Math.PI * 2);
      context.moveTo(-w * 0.22, 0);
      context.lineTo(-w / 2, -h / 2);
      context.lineTo(-w / 2, h / 2);
      context.closePath();
      context.fill();
      context.fillStyle = "#173353";
      context.beginPath();
      context.arc(w * 0.19, -h * 0.12, 2.3, 0, Math.PI * 2);
      context.fill();
      return;
    }

    context.fillStyle = item.kind === "trash" ? "#d2c594" : "#415873";
    context.beginPath();
    context.roundRect(-w / 2, -h / 2, w, h, Math.min(7, h / 4));
    context.fill();
  }

  function drawHealth(health, maxHealth, x, y) {
    const barWidth = 29;
    context.fillStyle = "#143248";
    context.fillRect(x - barWidth / 2 - 1, y - 1, barWidth + 2, 5);
    context.fillStyle = "#e99f39";
    context.fillRect(x - barWidth / 2, y, barWidth * health / maxHealth, 3);
  }

  function drawHighlight(item, scene) {
    const x = screenX(item.x);
    const y = screenY(item.d, scene);
    const radius = Math.max(item.width, item.height) * pixelsPerMeter / 2 + 12;
    context.save();
    context.lineWidth = 2.5;
    context.strokeStyle = "#ffe186";
    context.shadowColor = "#fdb75a";
    context.shadowBlur = 10;
    context.setLineDash([8, 6]);
    context.beginPath();
    context.arc(x, y, radius, 0, Math.PI * 2);
    context.stroke();
    context.restore();
  }

  function drawAim(aim, scene) {
    const x = screenX(aim.x);
    const y = screenY(aim.d, scene);
    context.save();
    if (aim.laser) {
      context.strokeStyle = "rgba(119, 252, 214, .66)";
      context.lineWidth = 2;
      context.beginPath();
      context.moveTo(width / 2, height);
      context.lineTo(x, y);
      context.stroke();
    }

    const radius = aim.radius > 0 ? Math.max(10, aim.radius * pixelsPerMeter) : 10;
    context.beginPath();
    context.arc(x, y, radius, 0, Math.PI * 2);
    for (let i = 0; i < 4; i++) {
      const angle = i * Math.PI / 2;
      const ux = Math.cos(angle);
      const uy = Math.sin(angle);
      context.moveTo(x + ux * (radius - 3), y + uy * (radius - 3));
      context.lineTo(x + ux * (radius + 5), y + uy * (radius + 5));
    }
    context.strokeStyle = "#142b43";
    context.lineWidth = 3.2;
    context.stroke();
    context.strokeStyle = aim.laser ? "#a5ffdf" : "#fff4c9";
    context.lineWidth = 1.35;
    context.stroke();
    context.restore();
  }

  function drawEffect(effect, scene) {
    const x = screenX(effect.x);
    const y = screenY(effect.d, scene);
    context.save();
    context.globalAlpha = Math.max(0, 1 - effect.age);
    if (effect.text) {
      context.font = "900 24px 'Trebuchet MS', system-ui, sans-serif";
      context.textAlign = "center";
      context.lineJoin = "round";
      context.lineWidth = 4;
      context.strokeStyle = "#142237";
      context.fillStyle = effect.color ?? "#ffe18c";
      const offset = 15 + effect.age * 44;
      context.strokeText(effect.text, x, y - offset);
      context.fillText(effect.text, x, y - offset);
    } else {
      context.strokeStyle = effect.color ?? "#fff4ce";
      context.lineWidth = 2;
      context.beginPath();
      context.arc(x, y, 5 + effect.age * 35, 0, Math.PI * 2);
      context.stroke();
    }
    context.restore();
  }

  return { draw, ready };
};
