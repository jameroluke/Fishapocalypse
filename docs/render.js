/* Canvas presentation for the portrait browser build. */
window.FishView = (canvas) => {
  "use strict";

  const width = 540;
  const height = 960;
  const pixelsPerMeter = 48;
  const backgroundWidth = 12.4 * pixelsPerMeter;
  const backgroundLeft = (width - backgroundWidth) / 2;
  const edgeBlend = 1.5 * pixelsPerMeter;
  const framesPerSprite = 6;
  const context = canvas.getContext("2d", { alpha: false });
  const images = {};
  const rows = {
    fish: ["small_fry_a", "small_fry_b", "small_fry_c", "small_fry_d", "small_fry_e",
      "medium_swimmer_a", "medium_swimmer_b", "medium_swimmer_c"],
    obstacles: ["old_tire", "paper_scrap", "plastic_bag", "tin_can", "naval_mine",
      "reef_wall", "rock_shelf"],
  };
  const atlas = new Map();
  const waterTints = {
    level_01: "rgba(30, 186, 238, .16)",
    level_02: "rgba(5, 100, 140, .22)",
    level_03: "rgba(11, 31, 85, .38)",
  };

  const ready = Promise.all([
    loadImage("sky", makeLoop),
    loadImage("underwater", makeLoop),
    loadImage("surface", fadeSurfaceEdges),
    loadImage("hook"),
    loadImage("fish", readAtlas),
    loadImage("obstacles", readAtlas),
  ]);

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

  function readAtlas(image, name) {
    const cell = image.width / framesPerSprite;
    const sheet = buffer(image.width, image.height);
    const pixelsContext = sheet.getContext("2d", { willReadFrequently: true });
    let pixels;
    try {
      pixelsContext.drawImage(image, 0, 0);
      pixels = pixelsContext.getImageData(0, 0, sheet.width, sheet.height).data;
    } catch {
      // A local file may disallow reading back pixels. The atlas still draws normally.
    }

    rows[name].forEach((key, row) => {
      const frameY = row * cell;
      let left = cell;
      let right = 0;
      let top = cell;
      let bottom = 0;
      if (pixels) {
        for (let y = 0; y < cell; y++) {
          for (let x = 0; x < image.width; x++) {
            const alpha = pixels[((frameY + y) * image.width + x) * 4 + 3];
            if (alpha < 24) continue;
            const frameX = x % cell;
            left = Math.min(left, frameX);
            right = Math.max(right, frameX + 1);
            top = Math.min(top, y);
            bottom = Math.max(bottom, y + 1);
          }
        }
      }
      const hasBounds = right > left && bottom > top;
      atlas.set(key, {
        image,
        cell,
        frameY,
        spanX: hasBounds ? right - left : cell * 0.8,
        spanY: hasBounds ? bottom - top : cell * 0.8,
        centerX: hasBounds ? (left + right) / 2 : cell / 2,
        centerY: hasBounds ? (top + bottom) / 2 : cell / 2,
        fps: name === "fish" ? 10 : (key === "reef_wall" || key === "rock_shelf") ? 4 : 6,
      });
    });
    return image;
  }

  function draw(scene) {
    const surfaceY = screenY(0, scene);
    context.setTransform(canvas.width / width, 0, 0, canvas.height / height, 0, 0);
    drawBackground(scene, surfaceY);
    const hookVisible = scene.hookVisible ?? (
      scene.phase === "harbor" || scene.phase === "descend" || scene.phase === "reel"
    );

    if (hookVisible) drawLine(scene, surfaceY);
    for (const item of scene.encounters) drawEncounter(item, scene);
    if (hookVisible) drawHook(scene);
    if (scene.highlight) drawHighlight(scene.highlight, scene);
    if (scene.aim) drawAim(scene.aim, scene);
    for (const effect of scene.effects) drawEffect(effect, scene);
  }

  function screenX(x) {
    return width / 2 + x * pixelsPerMeter;
  }

  function screenY(depth, scene) {
    return height / 2 + (depth - scene.camera) * pixelsPerMeter;
  }

  function drawBackground(scene, surfaceY) {
    const waterStart = Math.max(0, Math.min(height, surfaceY));
    const surface = images.surface;
    const surfaceHeight = backgroundWidth * (surface ? surface.height / surface.width : 1672 / 941);
    const top = surfaceY - surfaceHeight * (1 - 0.795);
    const bottom = top + surfaceHeight;
    context.fillStyle = "#2e96dc";
    context.fillRect(0, 0, width, waterStart);
    context.fillStyle = "#07314f";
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
    context.strokeStyle = "rgba(6, 29, 40, .8)";
    context.lineWidth = 4.5;
    context.stroke();
    context.strokeStyle = "#d8bd8f";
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
      context.font = "bold 24px system-ui, sans-serif";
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
