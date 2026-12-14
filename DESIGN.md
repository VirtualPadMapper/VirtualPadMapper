# VirtualPadMapper Design System — Hardware Remapping Studio

## Identity & Aesthetic Direction
A **Matte-Obsidian Hardware Remapping Studio** inspired by physical audio/input routing consoles and the WPF `HardwareStudio.xaml` theme. The interface treats virtual controller routing as a precision desktop instrument rather than a generic SaaS template.

## Color Tokens

### Surfaces & Neutrals
| Token | Hex | Role |
|---|---|---|
| `--bg-canvas` | `#0D0D0F` | Primary matte-obsidian page canvas |
| `--bg-rail` | `#121215` | Studio navigation rail, top bar, secondary strips |
| `--bg-surface` | `#16161A` | Primary chassis panels & datasheet containers |
| `--bg-elevated` | `#1E1E24` | Interactive controls, keycaps, hover states |
| `--bg-hover` | `#26262E` | Control hover surface |
| `--border-subtle` | `#24242B` | Chassis hairlines & table dividers |
| `--border-strong` | `#34343E` | Interactive control borders |

### Typography Colors
| Token | Hex | Role |
|---|---|---|
| `--text-primary` | `#F4F4F6` | Headings, values, active labels |
| `--text-secondary` | `#A1A1AA` | Body copy, descriptions |
| `--text-muted` | `#71717A` | Metadata, table sublabels |

### Hardware LED Accents
| Token | Hex | Role |
|---|---|---|
| `--accent-amber` | `#F59E0B` | Primary action CTA, active indicators, selection highlight |
| `--accent-amber-bright` | `#FBBF24` | Hotkey readouts, active sliders, focus rings |
| `--accent-amber-soft` | `rgba(245, 158, 11, 0.14)` | Subtle amber status fill |
| `--accent-xbox` | `#10B981` | Xbox pad mode & compensated stick output |
| `--accent-ps` | `#3B82F6` | DualShock pad mode |
| `--accent-danger` | `#EF4444` | Destructive / driver alert states |

## Typography
- **Display:** `Archivo` (`600`, `700`, self-hosted `.woff2`), tight tracking (`-0.025em`) on primary headings.
- **UI Body:** `"Segoe UI Variable Text", "Segoe UI", system-ui, sans-serif` matching the Windows WPF shell (`65–72ch` body measure).
- **Telemetry & Keycaps:** `JetBrains Mono` (`500`, `600`, self-hosted `.woff2`) with `font-variant-numeric: tabular-nums` on live coordinates, frequencies, and matrix values.

## Layout & Elevation Rules
- **Single-Declaration Elevation:** Chassis containers use crisp `1px solid var(--border-subtle)` borders with zero drop shadows; only the floating studio preview frame / lightbox carries an offset shadow (`0 20px 48px rgba(0, 0, 0, 0.65)`).
- **No AI-Slop Patterns:**
  - No eyebrow/kicker labels above section headings.
  - No uniform icon+heading+text card grids (`cards-grid`) or nested cards.
  - No gradient text, neon radial background blobs, zero-offset colored glows, or one-sided accent bars.
  - No inline keycap wrapping (`white-space: nowrap` on inline `<code>` keycaps).
