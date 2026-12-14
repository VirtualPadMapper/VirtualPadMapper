(() => {
  const REPO = "VirtualPadMapper/VirtualPadMapper";
  const FALLBACK_TAG = "v1.5.0";
  const FALLBACK_RELEASE_URL = `https://github.com/${REPO}/releases/download/${FALLBACK_TAG}/VirtualPadMapper-win-x64.exe`;

  // 1. Fetch latest GitHub Release tag & .exe asset
  async function loadLatestRelease() {
    const badge = document.getElementById("releaseBadge");
    const heroBtn = document.getElementById("heroDownloadBtn");
    const navBtn = document.getElementById("navDownloadBtn");
    const workbenchTitle = document.getElementById("workbenchTitle");
    const footerVersion = document.getElementById("footerVersion");

    try {
      const res = await fetch(`https://api.github.com/repos/${REPO}/releases/latest`, {
        headers: { Accept: "application/vnd.github+json" }
      });
      if (!res.ok) return;

      const data = await res.json();
      const tag = data.tag_name || FALLBACK_TAG;
      const exeAsset = Array.isArray(data.assets)
        ? data.assets.find(a => /VirtualPadMapper.*\.exe$/i.test(a.name)) || data.assets.find(a => /\.exe$/i.test(a.name))
        : null;

      if (badge) {
        badge.textContent = `${tag} • Windows 10 / 11 x64 • MIT Open Source`;
      }
      if (workbenchTitle) {
        workbenchTitle.textContent = `VirtualPadMapper ${tag} — Hardware Remapping Studio`;
      }
      if (footerVersion) {
        footerVersion.textContent = `VirtualPadMapper ${tag} • Open Source under the MIT License`;
      }

      const url = exeAsset?.browser_download_url || data.html_url || FALLBACK_RELEASE_URL;
      if (heroBtn) {
        heroBtn.href = url;
        heroBtn.textContent = `Download ${tag} (.exe)`;
      }
      if (navBtn) {
        navBtn.href = url;
        navBtn.textContent = `Download ${tag}`;
      }
    } catch {
      // Keep fallback links silently when offline or rate-limited.
    }
  }

  // 2. Studio Workbench Rail Navigation
  const galleryData = {
    mappings: {
      path: "WORKBENCH / BASIC / MAPPINGS",
      src: "assets/screenshot-mappings.png",
      alt: "VirtualPadMapper Hardware Studio Mappings view",
      caption: "<strong>Mappings:</strong> Bind keys, mouse buttons, or scroll wheel with Press &amp; Hold, Latch On/Off, or Rapid Fire (Turbo), Copy/Delete profiles, F1–F8 quick-switch, and live telemetry."
    },
    controllerMap: {
      path: "WORKBENCH / BASIC / CONTROLLER MAP",
      src: "assets/screenshot-controller-map.png",
      alt: "VirtualPadMapper Ergonomic Controller Map view",
      caption: "<strong>Controller Map:</strong> Ergonomic Xbox &amp; DualShock silhouette—click any button, bumper, trigger, stick, or DualShock Touchpad to capture a key, mouse button, or scroll wheel."
    },
    mouse: {
      path: "WORKBENCH / BASIC / MOUSE AIM",
      src: "assets/screenshot-mouse-aim.png",
      alt: "VirtualPadMapper Mouse Aim, Anti-Deadzone, ADS, and Aim Test Pad view",
      caption: "<strong>Mouse Aim:</strong> Tune Anti-Deadzone Boost, Circular/Axial shaping, and LT/L2 ADS Multiplier via sliders, exact manual numeric boxes, or draggable curve handles on the Aim Test Pad."
    },
    safety: {
      path: "WORKBENCH / BASIC / SAFETY & FOCUS",
      src: "assets/screenshot-safety.png",
      alt: "VirtualPadMapper Safety, Auto-Pause, Tray and HUD view",
      caption: "<strong>Safety &amp; Focus:</strong> Configure Auto-Pause on target window focus, global Start Hotkey (Ctrl+Alt+Home while idle), Stop Hotkey (Ctrl+Alt+End), Ctrl+Alt+Del failsafe, System Tray, and HUD."
    },
    combos: {
      path: "WORKBENCH / ADVANCED / COMBOS & CHORDS",
      src: "assets/screenshot-combos.png",
      alt: "VirtualPadMapper Advanced Combos and Chords view",
      caption: "<strong>Combos &amp; Chords (Advanced):</strong> Bind one trigger to simultaneous multi-button chords (e.g. F → LB + RB) or timed millisecond macro sequences."
    },
    controllerInput: {
      path: "WORKBENCH / ADVANCED / CONTROLLER INPUT",
      src: "assets/screenshot-controller-input.png",
      alt: "VirtualPadMapper Advanced Controller Input view",
      caption: "<strong>Controller Input (Advanced):</strong> Drive Windows mouse &amp; keyboard from a physical pad, remap pad-to-pad with curves + rumble, or enable DualSense / DualShock gyro aim."
    },
    radialMenu: {
      path: "WORKBENCH / ADVANCED / RADIAL MENU",
      src: "assets/screenshot-radial-menu.png",
      alt: "VirtualPadMapper Advanced Radial Menu view",
      caption: "<strong>Radial Menu (Advanced):</strong> Hold a trigger (e.g. Middle Mouse) to summon an 8-slice radial wheel around your cursor and emit gamepad actions on release."
    },
    devices: {
      path: "WORKBENCH / ADVANCED / DEVICES",
      src: "assets/screenshot-devices.png",
      alt: "VirtualPadMapper Advanced Multi-Device Selection view",
      caption: "<strong>Devices (Advanced):</strong> Choose which specific physical Keyboard, Mouse, XInput slot (#1–#4), or HID Gyro Controller drives the profile—or click Detect and press/move that hardware."
    }
  };

  const galleryImg = document.getElementById("galleryImage");
  const galleryCaption = document.getElementById("galleryCaption");
  const workbenchPath = document.getElementById("workbenchPath");
  const zoomGalleryBtn = document.getElementById("zoomGalleryBtn");

  document.querySelectorAll(".rail-btn[data-tab]").forEach(btn => {
    btn.addEventListener("click", () => {
      const key = btn.getAttribute("data-tab");
      const item = galleryData[key];
      if (!item || !galleryImg || !galleryCaption) return;

      document.querySelectorAll(".rail-btn[data-tab]").forEach(b => b.classList.remove("active"));
      btn.classList.add("active");

      galleryImg.src = item.src;
      galleryImg.alt = item.alt;
      galleryImg.setAttribute("data-lightbox", item.src);
      galleryCaption.innerHTML = item.caption;
      if (workbenchPath) workbenchPath.textContent = item.path;
    });
  });

  // 3. Lightbox Zoom
  const lightbox = document.getElementById("lightbox");
  const lightboxImg = document.getElementById("lightboxImg");
  const lightboxClose = document.getElementById("lightboxClose");

  function openLightbox(src) {
    if (!lightbox || !lightboxImg || !src) return;
    lightboxImg.src = src;
    lightbox.classList.add("open");
    lightbox.setAttribute("aria-hidden", "false");
  }

  function closeLightbox() {
    if (!lightbox) return;
    lightbox.classList.remove("open");
    lightbox.setAttribute("aria-hidden", "true");
  }

  document.querySelectorAll("[data-lightbox]").forEach(el => {
    el.addEventListener("click", () => openLightbox(el.getAttribute("data-lightbox")));
  });

  if (zoomGalleryBtn && galleryImg) {
    zoomGalleryBtn.addEventListener("click", () => openLightbox(galleryImg.src));
  }

  lightboxClose?.addEventListener("click", closeLightbox);
  lightbox?.addEventListener("click", e => {
    if (e.target === lightbox) closeLightbox();
  });
  document.addEventListener("keydown", e => {
    if (e.key === "Escape") closeLightbox();
  });

  // 4. Signal Lab: Dual-Canvas Analog Scope + Transfer Curve
  const stickCanvas = document.getElementById("deadzoneCanvas");
  const curveCanvas = document.getElementById("curveCanvas");
  const antiSlider = document.getElementById("antiDeadzoneSlider");
  const antiValue = document.getElementById("antiDeadzoneValue");
  const curveSlider = document.getElementById("curveSlider");
  const curveValue = document.getElementById("curveValue");
  const rawReadout = document.getElementById("rawReadout");
  const boostedReadout = document.getElementById("boostedReadout");
  const magReadout = document.getElementById("magReadout");
  const scopeShapeTag = document.getElementById("scopeShapeTag");
  const adsBadge = document.getElementById("adsBadge");
  const adsSimBtn = document.getElementById("adsSimBtn");

  let shape = "circular";
  let adsActive = false;
  let rawX = 0.16;
  let rawY = 0.09;
  let curveDragTarget = null; // "floor" | "midpoint" | null

  function computeBoosted(nx, ny, anti, curve, dzShape, adsMult) {
    const sx = nx * adsMult;
    const sy = ny * adsMult;

    if (dzShape === "circular") {
      const mag = Math.hypot(sx, sy);
      if (mag < 1e-5) return [0, 0];
      const clamped = Math.min(1, mag);
      const curved = Math.pow(clamped, curve);
      const boosted = Math.min(1, anti + curved * (1 - anti));
      const scale = boosted / mag;
      return [
        Math.max(-1, Math.min(1, sx * scale)),
        Math.max(-1, Math.min(1, sy * scale))
      ];
    }

    function axial(v) {
      const abs = Math.abs(v);
      if (abs < 1e-5) return 0;
      const clamped = Math.min(1, abs);
      const curved = Math.pow(clamped, curve);
      const boosted = Math.min(1, anti + curved * (1 - anti));
      return Math.sign(v) * boosted;
    }

    return [axial(sx), axial(sy)];
  }

  function drawStickScope(anti, curve, adsMult, bx, by) {
    if (!stickCanvas) return;
    const ctx = stickCanvas.getContext("2d");
    if (!ctx) return;

    const w = stickCanvas.width;
    const h = stickCanvas.height;
    const cx = w / 2;
    const cy = h / 2;
    const radius = 112;

    ctx.clearRect(0, 0, w, h);

    ctx.beginPath();
    ctx.arc(cx, cy, radius, 0, Math.PI * 2);
    ctx.fillStyle = "#121215";
    ctx.fill();
    ctx.lineWidth = 1.5;
    ctx.strokeStyle = "#34343e";
    ctx.stroke();

    ctx.beginPath();
    ctx.moveTo(cx, cy - radius + 6);
    ctx.lineTo(cx, cy + radius - 6);
    ctx.moveTo(cx - radius + 6, cy);
    ctx.lineTo(cx + radius - 6, cy);
    ctx.strokeStyle = "#24242b";
    ctx.lineWidth = 1;
    ctx.stroke();

    const dzPx = anti * radius;
    if (dzPx > 1) {
      ctx.save();
      ctx.fillStyle = "rgba(245, 158, 11, 0.14)";
      ctx.strokeStyle = "#f59e0b";
      ctx.lineWidth = 1.4;
      ctx.setLineDash([4, 3]);
      if (shape === "circular") {
        ctx.beginPath();
        ctx.arc(cx, cy, dzPx, 0, Math.PI * 2);
        ctx.fill();
        ctx.stroke();
      } else {
        ctx.beginPath();
        ctx.rect(cx - dzPx, cy - dzPx, dzPx * 2, dzPx * 2);
        ctx.fill();
        ctx.stroke();
      }
      ctx.restore();
    }

    const rxPx = cx + rawX * radius;
    const ryPx = cy - rawY * radius;
    const bxPx = cx + bx * radius;
    const byPx = cy - by * radius;

    ctx.beginPath();
    ctx.moveTo(rxPx, ryPx);
    ctx.lineTo(bxPx, byPx);
    ctx.strokeStyle = "rgba(16, 185, 129, 0.55)";
    ctx.lineWidth = 1.5;
    ctx.stroke();

    ctx.beginPath();
    ctx.arc(rxPx, ryPx, 5, 0, Math.PI * 2);
    ctx.fillStyle = "#71717a";
    ctx.fill();

    ctx.beginPath();
    ctx.arc(bxPx, byPx, 7, 0, Math.PI * 2);
    ctx.fillStyle = "#10b981";
    ctx.fill();
    ctx.lineWidth = 2;
    ctx.strokeStyle = "#f4f4f6";
    ctx.stroke();
  }

  function drawTransferCurve(anti, curve, adsMult, bx, by) {
    if (!curveCanvas) return;
    const ctx = curveCanvas.getContext("2d");
    if (!ctx) return;

    const w = curveCanvas.width;
    const h = curveCanvas.height;
    const pad = 22;
    const plotW = w - pad * 2;
    const plotH = h - pad * 2;

    ctx.clearRect(0, 0, w, h);

    ctx.fillStyle = "#121215";
    ctx.fillRect(pad, pad, plotW, plotH);

    // Subtle reference grid (4x4)
    ctx.strokeStyle = "#24242b";
    ctx.lineWidth = 1;
    for (let i = 0; i <= 4; i++) {
      const gx = pad + (plotW * i) / 4;
      const gy = pad + (plotH * i) / 4;
      ctx.beginPath();
      ctx.moveTo(gx, pad);
      ctx.lineTo(gx, pad + plotH);
      ctx.moveTo(pad, gy);
      ctx.lineTo(pad + plotW, gy);
      ctx.stroke();
    }

    // Anti-deadzone band
    if (anti > 0.005) {
      const bandH = anti * plotH;
      ctx.fillStyle = "rgba(245, 158, 11, 0.14)";
      ctx.fillRect(pad, pad + plotH - bandH, plotW, bandH);
    }

    // 1:1 linear baseline
    ctx.save();
    ctx.setLineDash([4, 4]);
    ctx.strokeStyle = "#52525b";
    ctx.lineWidth = 1.2;
    ctx.beginPath();
    ctx.moveTo(pad, pad + plotH);
    ctx.lineTo(pad + plotW, pad);
    ctx.stroke();
    ctx.restore();

    // Active response curve
    ctx.strokeStyle = "#fbbf24";
    ctx.lineWidth = 2.2;
    ctx.beginPath();
    const samples = 48;
    for (let i = 0; i <= samples; i++) {
      const t = i / samples;
      const scaled = Math.min(1, t * adsMult);
      const out = scaled < 1e-4 ? 0 : Math.min(1, anti + Math.pow(scaled, curve) * (1 - anti));
      const x = pad + t * plotW;
      const y = pad + plotH - out * plotH;
      if (i === 0) ctx.moveTo(x, y);
      else ctx.lineTo(x, y);
    }
    ctx.stroke();

    // Live operating point marker
    const rawMag = Math.min(1, Math.hypot(rawX, rawY));
    const outMag = Math.min(1, Math.hypot(bx, by));
    const mx = pad + rawMag * plotW;
    const my = pad + plotH - outMag * plotH;

    ctx.beginPath();
    ctx.arc(mx, my, 5.5, 0, Math.PI * 2);
    ctx.fillStyle = "#10b981";
    ctx.fill();
    ctx.lineWidth = 1.8;
    ctx.strokeStyle = "#f4f4f6";
    ctx.stroke();

    // Draggable Anti-Deadzone floor handle (left edge)
    const floorY = Math.max(pad + 6, Math.min(pad + plotH - 6, pad + plotH - anti * plotH));
    const floorDragging = curveDragTarget === "floor";
    ctx.beginPath();
    ctx.arc(pad + 6, floorY, floorDragging ? 6.5 : 5.5, 0, Math.PI * 2);
    ctx.fillStyle = floorDragging ? "#fbbf24" : "#16161a";
    ctx.fill();
    ctx.lineWidth = 2;
    ctx.strokeStyle = "#f59e0b";
    ctx.stroke();

    // Draggable Response Curve midpoint handle (x = 0.5)
    const midScaled = Math.min(1, 0.5 * adsMult);
    const midOut = Math.min(1, anti + Math.pow(midScaled, curve) * (1 - anti));
    const midX = pad + plotW * 0.5;
    const midY = Math.max(pad + 6, Math.min(pad + plotH - 6, pad + plotH - midOut * plotH));
    const curveDragging = curveDragTarget === "midpoint";
    ctx.beginPath();
    ctx.arc(midX, midY, curveDragging ? 7 : 6, 0, Math.PI * 2);
    ctx.fillStyle = curveDragging ? "#fbbf24" : "#f59e0b";
    ctx.fill();
    ctx.lineWidth = 1.8;
    ctx.strokeStyle = "#f4f4f6";
    ctx.stroke();
  }

  function renderSignalLab() {
    const anti = Number(antiSlider?.value || 18) / 100;
    const curve = Number(curveSlider?.value || 1);
    const adsMult = adsActive ? 0.60 : 1.0;
    const [bx, by] = computeBoosted(rawX, rawY, anti, curve, shape, adsMult);
    const outMag = Math.min(1, Math.hypot(bx, by));

    if (antiValue) antiValue.textContent = `${Math.round(anti * 100)}%`;
    if (curveValue) curveValue.textContent = curve.toFixed(2);
    if (rawReadout) rawReadout.textContent = `${rawX.toFixed(2)}, ${rawY.toFixed(2)}`;
    if (boostedReadout) boostedReadout.textContent = `${bx.toFixed(2)}, ${by.toFixed(2)}`;
    if (magReadout) magReadout.textContent = `${Math.round(outMag * 100)}%`;
    if (scopeShapeTag) scopeShapeTag.textContent = shape === "circular" ? "Circular" : "Axial";
    if (adsBadge) adsBadge.textContent = adsActive ? "ADS 0.60x" : "1.00x";

    drawStickScope(anti, curve, adsMult, bx, by);
    drawTransferCurve(anti, curve, adsMult, bx, by);
  }

  function updateFromPointer(evt) {
    if (!stickCanvas) return;
    const rect = stickCanvas.getBoundingClientRect();
    const radius = 112;
    const scaleX = stickCanvas.width / rect.width;
    const scaleY = stickCanvas.height / rect.height;
    const px = (evt.clientX - rect.left) * scaleX - stickCanvas.width / 2;
    const py = (evt.clientY - rect.top) * scaleY - stickCanvas.height / 2;

    let nx = px / radius;
    let ny = -py / radius;
    const mag = Math.hypot(nx, ny);
    if (mag > 1) {
      nx /= mag;
      ny /= mag;
    }
    rawX = nx;
    rawY = ny;
    renderSignalLab();
  }

  stickCanvas?.addEventListener("pointermove", updateFromPointer);
  stickCanvas?.addEventListener("pointerdown", updateFromPointer);

  function applyCurveCanvasDrag(evt) {
    if (!curveCanvas || !curveDragTarget) return;
    const rect = curveCanvas.getBoundingClientRect();
    const scaleY = curveCanvas.height / rect.height;
    const pad = 22;
    const plotH = curveCanvas.height - pad * 2;
    const py = (evt.clientY - rect.top) * scaleY;
    const yNorm = Math.max(0, Math.min(1, 1 - (py - pad) / plotH));

    if (curveDragTarget === "floor" && antiSlider) {
      const nextPct = Math.round(Math.max(0, Math.min(45, yNorm * 100)));
      antiSlider.value = String(nextPct);
      renderSignalLab();
    } else if (curveDragTarget === "midpoint" && curveSlider) {
      const anti = Number(antiSlider?.value || 18) / 100;
      const span = Math.max(0.05, 1 - anti);
      const t = Math.max(0.05, Math.min(0.95, (yNorm - anti) / span));
      const nextCurve = Math.max(0.5, Math.min(2.5, Math.round((Math.log(t) / Math.log(0.5)) * 20) / 20));
      curveSlider.value = nextCurve.toFixed(2);
      renderSignalLab();
    }
  }

  curveCanvas?.addEventListener("pointerdown", evt => {
    if (!curveCanvas) return;
    const rect = curveCanvas.getBoundingClientRect();
    const scaleX = curveCanvas.width / rect.width;
    const scaleY = curveCanvas.height / rect.height;
    const px = (evt.clientX - rect.left) * scaleX;
    const py = (evt.clientY - rect.top) * scaleY;
    const pad = 22;
    const plotW = curveCanvas.width - pad * 2;
    const plotH = curveCanvas.height - pad * 2;
    const anti = Number(antiSlider?.value || 18) / 100;
    const floorY = pad + plotH - anti * plotH;
    const distToFloor = Math.hypot(px - (pad + 6), py - floorY);

    curveDragTarget = (distToFloor <= 22 || px < pad + plotW * 0.22) ? "floor" : "midpoint";
    curveCanvas.setPointerCapture?.(evt.pointerId);
    applyCurveCanvasDrag(evt);
  });

  curveCanvas?.addEventListener("pointermove", evt => {
    if (!curveDragTarget) return;
    applyCurveCanvasDrag(evt);
  });

  function stopCurveDrag() {
    if (!curveDragTarget) return;
    curveDragTarget = null;
    renderSignalLab();
  }

  curveCanvas?.addEventListener("pointerup", stopCurveDrag);
  curveCanvas?.addEventListener("pointercancel", stopCurveDrag);

  antiSlider?.addEventListener("input", renderSignalLab);
  curveSlider?.addEventListener("input", renderSignalLab);

  document.querySelectorAll("[data-shape]").forEach(btn => {
    btn.addEventListener("click", () => {
      shape = btn.getAttribute("data-shape") || "circular";
      document.querySelectorAll("[data-shape]").forEach(b => b.classList.remove("active"));
      btn.classList.add("active");
      renderSignalLab();
    });
  });

  adsSimBtn?.addEventListener("click", () => {
    adsActive = !adsActive;
    adsSimBtn.classList.toggle("active", adsActive);
    renderSignalLab();
  });

  // 5. Copy Code Buttons
  document.querySelectorAll(".copy-btn").forEach(btn => {
    btn.addEventListener("click", async () => {
      const code = btn.parentElement?.querySelector("code")?.textContent || "";
      try {
        await navigator.clipboard.writeText(code);
        const orig = btn.textContent;
        btn.textContent = "Copied";
        setTimeout(() => { btn.textContent = orig; }, 1500);
      } catch {
        // Ignore clipboard denial.
      }
    });
  });

  loadLatestRelease();
  renderSignalLab();
})();
