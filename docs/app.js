(() => {
  const REPO = "VirtualPadMapper/VirtualPadMapper";
  const FALLBACK_RELEASE_URL = `https://github.com/${REPO}/releases/latest`;

  // 1. Fetch latest GitHub Release tag & .exe asset
  async function loadLatestRelease() {
    const badge = document.getElementById("releaseBadge");
    const heroBtn = document.getElementById("heroDownloadBtn");
    const navBtn = document.getElementById("navDownloadBtn");

    try {
      const res = await fetch(`https://api.github.com/repos/${REPO}/releases/latest`, {
        headers: { Accept: "application/vnd.github+json" }
      });
      if (!res.ok) return;

      const data = await res.json();
      const tag = data.tag_name || "Latest";
      const exeAsset = Array.isArray(data.assets)
        ? data.assets.find(a => /VirtualPadMapper.*\.exe$/i.test(a.name)) || data.assets.find(a => /\.exe$/i.test(a.name))
        : null;

      if (badge) {
        badge.textContent = `${tag} • Windows 10 / 11 • MIT Open Source`;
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

  // 2. Screenshot Gallery Tabs
  const galleryData = {
    mappings: {
      src: "assets/screenshot-mappings.png",
      alt: "VirtualPadMapper Mappings tab screenshot",
      caption: "<strong>Mappings Tab:</strong> Bind physical keys, mouse buttons, or scroll wheel with Press &amp; Hold / Latch On/Off (Toggle) / Rapid Fire (Turbo) modes, Shift layers, and live stick/trigger monitoring."
    },
    controllerMap: {
      src: "assets/screenshot-controller-map.png",
      alt: "VirtualPadMapper Interactive Controller Map screenshot",
      caption: "<strong>Controller Map Tab:</strong> Click any Xbox or DualShock button directly on the visual gamepad diagram (including DualShock Touchpad Click) to bind it."
    },
    mouse: {
      src: "assets/screenshot-mouse-aim.png",
      alt: "VirtualPadMapper Mouse Aim, Deadzones, ADS and Aim Test Pad screenshot",
      caption: "<strong>Mouse Aim &amp; Deadzones Tab:</strong> Tune Anti-Deadzone Boost, Circular/Axial deadzone shape, ADS Multiplier (LT/L2), response curve, and test live on the Aim Test Pad."
    },
    safety: {
      src: "assets/screenshot-safety.png",
      alt: "VirtualPadMapper Safety, Auto-Pause, Tray and HUD tab screenshot",
      caption: "<strong>Safety &amp; Focus Tab:</strong> Configure Auto-Pause on target window focus, emergency stop hotkeys, Ctrl+Alt+Del failsafe, Alt+Tab passthrough, System Tray, and On-Screen HUD."
    },
    combos: {
      src: "assets/screenshot-combos.png",
      alt: "VirtualPadMapper Advanced Combos and Chords tab screenshot",
      caption: "<strong>Combos &amp; Chords (Advanced):</strong> Bind one key or mouse button to simultaneous multi-button chords (e.g. F → LB + RB) or timed millisecond macro sequences."
    },
    controllerInput: {
      src: "assets/screenshot-controller-input.png",
      alt: "VirtualPadMapper Advanced Controller Input tab screenshot",
      caption: "<strong>Controller Input (Advanced):</strong> Drive Windows mouse &amp; keyboard from a physical controller, remap pad-to-pad with deadzone/curves + rumble, or enable DualSense / DualShock gyro aim."
    },
    radialMenu: {
      src: "assets/screenshot-radial-menu.png",
      alt: "VirtualPadMapper Advanced Radial Menu tab screenshot",
      caption: "<strong>Radial Menu (Advanced):</strong> Hold a trigger (e.g. Middle Mouse) to pop up an 8-slice radial wheel around your cursor and trigger gamepad actions on release."
    },
    devices: {
      src: "assets/screenshot-devices.png",
      alt: "VirtualPadMapper Advanced Devices Multi-Device Selection tab screenshot",
      caption: "<strong>Devices (Advanced):</strong> Pick which specific physical Keyboard, Mouse, XInput Controller slot (#1–#4), or HID Gyro Controller drives the profile—or click Detect and press/move that hardware."
    }
  };

  const galleryImg = document.getElementById("galleryImage");
  const galleryCaption = document.getElementById("galleryCaption");
  const zoomGalleryBtn = document.getElementById("zoomGalleryBtn");

  document.querySelectorAll(".gallery-tabs .tab-btn").forEach(btn => {
    btn.addEventListener("click", () => {
      const key = btn.getAttribute("data-tab");
      const item = galleryData[key];
      if (!item || !galleryImg || !galleryCaption) return;

      document.querySelectorAll(".gallery-tabs .tab-btn").forEach(b => b.classList.remove("active"));
      btn.classList.add("active");

      galleryImg.src = item.src;
      galleryImg.alt = item.alt;
      galleryImg.setAttribute("data-lightbox", item.src);
      galleryCaption.innerHTML = item.caption;
    });
  });

  // 3. Lightbox Zoom Modal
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

  // 4. Interactive Anti-Deadzone Visualizer
  const canvas = document.getElementById("deadzoneCanvas");
  const antiSlider = document.getElementById("antiDeadzoneSlider");
  const antiValue = document.getElementById("antiDeadzoneValue");
  const curveSlider = document.getElementById("curveSlider");
  const curveValue = document.getElementById("curveValue");
  const rawReadout = document.getElementById("rawReadout");
  const boostedReadout = document.getElementById("boostedReadout");

  let shape = "circular";
  let rawX = 0.14;
  let rawY = 0.08;

  function computeBoosted(nx, ny, anti, curve, dzShape) {
    if (dzShape === "circular") {
      const mag = Math.hypot(nx, ny);
      if (mag < 1e-5) return [0, 0];
      const clamped = Math.min(1, mag);
      const curved = Math.pow(clamped, curve);
      const boosted = Math.min(1, anti + curved * (1 - anti));
      const scale = boosted / mag;
      return [
        Math.max(-1, Math.min(1, nx * scale)),
        Math.max(-1, Math.min(1, ny * scale))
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

    return [axial(nx), axial(ny)];
  }

  function drawDeadzoneDemo() {
    if (!canvas) return;
    const ctx = canvas.getContext("2d");
    if (!ctx) return;

    const w = canvas.width;
    const h = canvas.height;
    const cx = w / 2;
    const cy = h / 2;
    const radius = 128;

    const anti = Number(antiSlider?.value || 18) / 100;
    const curve = Number(curveSlider?.value || 1);
    const [bx, by] = computeBoosted(rawX, rawY, anti, curve, shape);

    if (antiValue) antiValue.textContent = `${Math.round(anti * 100)}%`;
    if (curveValue) curveValue.textContent = curve.toFixed(2);
    if (rawReadout) rawReadout.textContent = `X: ${rawX.toFixed(2)}  Y: ${rawY.toFixed(2)}`;
    if (boostedReadout) boostedReadout.textContent = `X: ${bx.toFixed(2)}  Y: ${by.toFixed(2)}`;

    ctx.clearRect(0, 0, w, h);

    // Outer circle
    ctx.beginPath();
    ctx.arc(cx, cy, radius, 0, Math.PI * 2);
    ctx.fillStyle = "#0d1118";
    ctx.fill();
    ctx.lineWidth = 2;
    ctx.strokeStyle = "#2d3748";
    ctx.stroke();

    // Crosshairs
    ctx.beginPath();
    ctx.moveTo(cx, cy - radius + 6);
    ctx.lineTo(cx, cy + radius - 6);
    ctx.moveTo(cx - radius + 6, cy);
    ctx.lineTo(cx + radius - 6, cy);
    ctx.strokeStyle = "#1e293b";
    ctx.lineWidth = 1;
    ctx.stroke();

    // Deadzone region
    const dzPx = anti * radius;
    if (dzPx > 1) {
      ctx.save();
      ctx.fillStyle = "rgba(56, 189, 248, 0.14)";
      ctx.strokeStyle = "#38bdf8";
      ctx.lineWidth = 1.5;
      ctx.setLineDash([5, 4]);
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

    // Raw stick dot (gray)
    const rxPx = cx + rawX * radius;
    const ryPx = cy - rawY * radius;
    ctx.beginPath();
    ctx.arc(rxPx, ryPx, 6, 0, Math.PI * 2);
    ctx.fillStyle = "#64748b";
    ctx.fill();

    // Boosted stick dot (green)
    const bxPx = cx + bx * radius;
    const byPx = cy - by * radius;

    ctx.beginPath();
    ctx.moveTo(rxPx, ryPx);
    ctx.lineTo(bxPx, byPx);
    ctx.strokeStyle = "rgba(34, 197, 94, 0.45)";
    ctx.lineWidth = 1.5;
    ctx.stroke();

    ctx.beginPath();
    ctx.arc(bxPx, byPx, 8, 0, Math.PI * 2);
    ctx.fillStyle = "#22c55e";
    ctx.fill();
    ctx.lineWidth = 2;
    ctx.strokeStyle = "#ffffff";
    ctx.stroke();
  }

  function updateFromPointer(evt) {
    if (!canvas) return;
    const rect = canvas.getBoundingClientRect();
    const radius = 128;
    const scaleX = canvas.width / rect.width;
    const scaleY = canvas.height / rect.height;
    const px = (evt.clientX - rect.left) * scaleX - canvas.width / 2;
    const py = (evt.clientY - rect.top) * scaleY - canvas.height / 2;

    let nx = px / radius;
    let ny = -py / radius;
    const mag = Math.hypot(nx, ny);
    if (mag > 1) {
      nx /= mag;
      ny /= mag;
    }
    rawX = nx;
    rawY = ny;
    drawDeadzoneDemo();
  }

  canvas?.addEventListener("pointermove", updateFromPointer);
  canvas?.addEventListener("pointerdown", updateFromPointer);
  antiSlider?.addEventListener("input", drawDeadzoneDemo);
  curveSlider?.addEventListener("input", drawDeadzoneDemo);

  document.querySelectorAll("[data-shape]").forEach(btn => {
    btn.addEventListener("click", () => {
      shape = btn.getAttribute("data-shape") || "circular";
      document.querySelectorAll("[data-shape]").forEach(b => b.classList.remove("active"));
      btn.classList.add("active");
      drawDeadzoneDemo();
    });
  });

  // 5. FAQ Accordion
  document.querySelectorAll(".faq-q").forEach(btn => {
    btn.addEventListener("click", () => {
      btn.parentElement?.classList.toggle("open");
    });
  });

  // 6. Copy Code Buttons
  document.querySelectorAll(".copy-btn").forEach(btn => {
    btn.addEventListener("click", async () => {
      const code = btn.parentElement?.querySelector("code")?.textContent || "";
      try {
        await navigator.clipboard.writeText(code);
        const orig = btn.textContent;
        btn.textContent = "Copied!";
        setTimeout(() => { btn.textContent = orig; }, 1500);
      } catch {
        // Ignore clipboard denial.
      }
    });
  });

  loadLatestRelease();
  drawDeadzoneDemo();
})();
