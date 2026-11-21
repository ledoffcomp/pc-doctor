---
name: Field Diagnostic Utility
colors:
  surface: '#10141a'
  surface-dim: '#10141a'
  surface-bright: '#353940'
  surface-container-lowest: '#0a0e14'
  surface-container-low: '#181c22'
  surface-container: '#1c2026'
  surface-container-high: '#262a31'
  surface-container-highest: '#31353c'
  on-surface: '#dfe2eb'
  on-surface-variant: '#bbc9cf'
  inverse-surface: '#dfe2eb'
  inverse-on-surface: '#2d3137'
  outline: '#859399'
  outline-variant: '#3c494e'
  surface-tint: '#47d6ff'
  primary: '#a5e7ff'
  on-primary: '#003543'
  primary-container: '#00d2ff'
  on-primary-container: '#00566a'
  inverse-primary: '#00677f'
  secondary: '#a8c8ff'
  on-secondary: '#003061'
  secondary-container: '#3491ff'
  on-secondary-container: '#002955'
  tertiary: '#69f6b9'
  on-tertiary: '#003824'
  tertiary-container: '#48d99e'
  on-tertiary-container: '#005b3d'
  error: '#ffb4ab'
  on-error: '#690005'
  error-container: '#93000a'
  on-error-container: '#ffdad6'
  primary-fixed: '#b6ebff'
  primary-fixed-dim: '#47d6ff'
  on-primary-fixed: '#001f28'
  on-primary-fixed-variant: '#004e60'
  secondary-fixed: '#d5e3ff'
  secondary-fixed-dim: '#a8c8ff'
  on-secondary-fixed: '#001b3c'
  on-secondary-fixed-variant: '#004689'
  tertiary-fixed: '#6ffbbe'
  tertiary-fixed-dim: '#4edea3'
  on-tertiary-fixed: '#002113'
  on-tertiary-fixed-variant: '#005236'
  background: '#10141a'
  on-background: '#dfe2eb'
  surface-variant: '#31353c'
typography:
  headline-lg:
    fontFamily: Inter
    fontSize: 24px
    fontWeight: '600'
    lineHeight: 32px
    letterSpacing: -0.015em
  headline-md:
    fontFamily: Inter
    fontSize: 18px
    fontWeight: '600'
    lineHeight: 24px
    letterSpacing: -0.01em
  headline-sm:
    fontFamily: Inter
    fontSize: 15px
    fontWeight: '600'
    lineHeight: 20px
  body-lg:
    fontFamily: Inter
    fontSize: 14px
    fontWeight: '400'
    lineHeight: 20px
  body-md:
    fontFamily: Inter
    fontSize: 13px
    fontWeight: '400'
    lineHeight: 18px
  body-sm:
    fontFamily: Inter
    fontSize: 12px
    fontWeight: '400'
    lineHeight: 16px
  label-lg:
    fontFamily: JetBrains Mono
    fontSize: 13px
    fontWeight: '500'
    lineHeight: 18px
    letterSpacing: 0.02em
  label-md:
    fontFamily: JetBrains Mono
    fontSize: 11px
    fontWeight: '500'
    lineHeight: 16px
    letterSpacing: 0.04em
  label-sm:
    fontFamily: JetBrains Mono
    fontSize: 10px
    fontWeight: '500'
    lineHeight: 14px
    letterSpacing: 0.05em
rounded:
  sm: 0.125rem
  DEFAULT: 0.25rem
  md: 0.375rem
  lg: 0.5rem
  xl: 0.75rem
  full: 9999px
spacing:
  gutter: 0.75rem
  margin: 1rem
  space-xs: 0.25rem
  space-sm: 0.375rem
  space-md: 0.75rem
  space-lg: 1rem
  space-xl: 1.5rem
---

## Brand & Style

This design system targets field IT engineers, sysadmins, and hardware technicians operating in rapid-response troubleshooting environments. The emotional posture is calculated, vigilant, and surgically precise: it must communicate absolute hardware telemetry authority without cognitive drag or aesthetic frivolity.

The aesthetic fuses modern WinUI 3 desktop paradigms with Raycast-grade keyboard ergonomics and industrial telemetry visualization. It rejects decorative skeuomorphism in favor of high-density precision engineering: deep charcoal slate canvases, razor-thin translucent borders, vibrant electric status accents, and monospaced data alignment. Every micro-surface feels milled from dark computational substrate, built for readability under high stress, server rack glare, and complex triage loops.

## Colors

The palette operates in strict dark-mode priority, using luminance gating to separate operational noise from critical diagnostic alerts.

- **Primary Canvas & Surfaces**: Base desktop background rests on `#0F1319` (Obsidian Canvas), stepping up to `#171E28` for primary panels, inspector rails, and cards. Deep modal layers and inset controls utilize `#121820`.
- **Structural Outlines**: Panels, cell dividers, and inset wells rely on crisp sub-pixel dividers tinted to `#263345` with subtle alpha transitions for hovering states (`#384B66`).
- **Telemetry & Core Accents**: Primary interaction highlights, active gauges, and telemetry streams use `#00D2FF` (Electric Cyan) blended with `#0088FF` (Cobalt Signal) for stateful focus rings, progress fills, and selected segment tracks.
- **Diagnostic Status Matrix**:
  - **Healthy / Nominal**: `#10B981` (Emerald Green) at full luminance against low-saturation backgrounds.
  - **Warning / Degraded / Pending**: `#F59E0B` (Amber Beacon) for non-critical driver mismatch, throttle limits, or queued checks.
  - **Critical / Threat / Hardware Fail**: `#EF4444` (Coral Red) for SMART failure, malware signatures, and thermal overshoots.
  - **Muted Text & Indicators**: Foreground copy spans `#F1F5F9` (Primary telemetry label), `#94A3B8` (Secondary sensor metadata), and `#475569` (Inactive units and tick marks).

## Typography

Typography prioritizes tabular scanning speed, fixed-width coordinate precision, and compact vertical cadence. 

- **UI Shell & Primary Controls (`Inter`)**: Used for titles, pane navigators, interactive command buttons, and instructional content. Geometric consistency ensures legibility at 12–14px desktop densities.
- **Telemetry, Metrics & Identifiers (`JetBrains Mono`)**: Mandated for all hardware metrics, hex addresses, MAC/IP registers, system uptime counters, log timestamps, and sensor values. The fixed-width character box eliminates jitter during real-time 1-second refresh cycles.
- **Case Rules**: Section tags, hardware spec labels (e.g., `CORE_0_TEMP`, `PCIe x16`), and system status pills strictly use uppercase `label-sm` or `label-md` with positive tracking for rapid visual indexing.

## Layout & Spacing

The layout model is architectured for 1080p to 4K desktop environments, prioritizing an uncompromising high-density fixed modular grid.

- **Workspace Architecture**: Fixed three-pane ergonomic command shell:
  - Left Utility Rail: 240px fixed width (collapsible to 56px icon mode for compact field tablets).
  - Main Telemetry Canvas: Dynamic multi-column responsive grid (4, 6, or 12 units depending on display resolution).
  - Inspector / Action Drawer: 320px contextual docking pane for real-time trace inspection and command execution logs.
- **Grid & Alignment**: Standard 12px gutter system. Component interiors employ a strict 4px/8px micro-grid to preserve compact alignment between label headers, monospaced values, and segmented progress bars.
- **Form Factor Adaptations**: On standard field laptops (1366x768 to 1920x1080), grid panels snap into two-column tiles; 4K field stations expand into a 4-pane multi-monitor diagnostic dashboard with static margins.

## Elevation & Depth

Visual hierarchy does not rely on ambient blur-heavy drop shadows, which induce rendering overhead and perceptual vagueness in data-dense utilities. Instead, it employs **Tonal Layering with Sub-Pixel Border Insets**:

- **Layer 0 (Canvas Base)**: `#0F1319` — The viewport backdrop.
- **Layer 1 (Card & Module Shells)**: `#171E28` resting flush against the canvas, enclosed with a crisp 1px solid border (`#263345`).
- **Layer 2 (Inset Wells & Sensor Meters)**: `#121820` with a 1px inside border (`#1B2430`) to visually recess active telemetry streams, graphs, and command inputs into the panel.
- **Layer 3 (Floating Command Palette / Modals)**: `#1A222E` overlay with an acute 1px border (`#3B4E66`) accompanied by a tight, directional ambient drop shadow: `0 8px 24px rgba(0, 0, 0, 0.65), 0 2px 4px rgba(0, 0, 0, 0.4)`.
- **Active State Illumination**: Interactive focus rings and critical alerts emit a 1px inner glow (`box-shadow: inset 0 0 0 1px #00D2FF` or `#EF4444`) to direct focus without shifting layouts.

## Shapes

The design system enforces a precision-engineered geometry (`roundedness: 1`), keeping elements crisp, mechanical, and grounded.

- **Base Surfaces & Data Tiles**: 4px (`0.25rem`) border radius on all metric tiles, diagnostic modules, input containers, and button controls.
- **Nested Containers (`rounded-lg`)**: 8px (`0.5rem`) on top-level floating modals, context flyouts, and command runner dialogs.
- **Pills & Status Indicators**: High-contrast status badges, hardware state dots, and segment progress ticks maintain a 2px to 4px radius to preserve angular technical rigor, avoiding soft circular radii that dilute industrial clarity.

## Components

### Buttons & Action Triggers
- **Primary Action (Execute/Fix)**: Solid `#00D2FF` fill with `#0F1319` high-contrast bold typography. On hover: `#38DDF8` with subtle forward glow. Active: scale 0.99 with `#0088FF` shift.
- **Secondary (Triage / Trace)**: Surface `#171E28`, 1px border `#263345`, text `#F1F5F9`. Hover creates a border transition to `#00D2FF` with zero layout shifting.
- **Destructive (Purge / Terminate)**: Surface transparent with 1px border `#EF4444` and text `#EF4444`. Hover fills surface with `rgba(239, 68, 68, 0.12)`.
- **Keyboard Shortcuts**: Every action button displays an inline keyboard accelerator chip (e.g., `F5`, `Ctrl+Shift+K`) using `JetBrains Mono` at `label-sm` with a darkened `#121820` container.

### Status Badges & System Chips
- Compact pills (20px fixed height) composed of a 6px static or pulsing LED dot, accompanied by uppercase `JetBrains Mono` status text.
- **Healthy**: Border `rgba(16, 185, 129, 0.3)`, background `rgba(16, 185, 129, 0.08)`, text `#10B981`.
- **Warning**: Border `rgba(245, 158, 11, 0.3)`, background `rgba(245, 158, 11, 0.08)`, text `#F59E0B`.
- **Threat/Error**: Border `rgba(239, 68, 68, 0.4)`, background `rgba(239, 68, 68, 0.12)`, text `#EF4444`.

### Segmented Progress Bars & Telemetry Gauges
- Replaces traditional fluid continuous progress bars with a 10- or 20-segment block matrix (e.g., CPU load, VRAM, NVMe health).
- Inactive segments: `#1E2836`. Active segments: color-coded to thresholds (0–70% Cyan `#00D2FF`, 71–89% Amber `#F59E0B`, 90%+ Red `#EF4444`).
- Segment gaps: strict 2px divider interval.

### Telemetry Cards & Metric Panels
- Panel header features module label (`label-sm`), current running frequency or clock, and a micro icon.
- Panel body displays dominant metric in `headline-lg` (`JetBrains Mono`), accompanied by a sub-line sparkline SVG or delta difference indicator (`+2.4%`).
- Edge dividers use solid `#263345` with zero margin waste.

### Data Tables & Process Lists
- Alternating rows avoid striped fills; instead, rows separate via 1px `#1A2433` borders with instant `#1E293B` hover tracking.
- Columns are strictly aligned: Text left-aligned (`Inter`), numeric/telemetry metrics right-aligned (`JetBrains Mono`), and health states centered.
- Active process rows display real-time read/write/kill hotkeys on row hover.

### Inputs & Diagnostic Search Bars
- Inset canvas `#121820`, 1px border `#263345`, height 32px.
- Left-side fixed monospace prefix prompt (`>_` or search glyph).
- Focus state: border turns to `#00D2FF` with zero offset outline and text set to `#F1F5F9`.