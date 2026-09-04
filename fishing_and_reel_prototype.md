# Prototype Specification: Fishing Descent & Reel Mechanics

**Project:** Precision Arcade Fishing  
**Target Build:** WebGL Technical Prototype (Phased Implementation)  
**Document Version:** 1.1  

---

## Executive Overview
This document outlines the step-by-step development phases for prototyping the core underwater fishing mechanics: **Descent Phase** (steering, fish hooking, and trash hazards) and **Reel-In Phase** (auto-retrieval and surface launching).

The goal of this prototype is to establish responsive player movement, collision detection, and transition logic before integrating the airborne shootout phase.

---

## Phase Breakdown & Mechanics

```
┌─────────────────────────────────────────────────────────────────────────┐
│                        CORE PROTOTYPE FLOW                              │
│                                                                         │
│  [ Phase 1: Pre-Dive ] ──► [ Phase 2: Controlled Descent ]             │
│                                     │                                   │
│                                     ├──► Hit Hard Obstacle / Max Depth │
│                                     ▼                                   │
│  [ Phase 4: Surface Launch ] ◄── [ Phase 3: Fast Reel-In ]             │
└─────────────────────────────────────────────────────────────────────────┘
```

---

### Phase 1: Pre-Dive & Line Setup
*Objective: Prepare line variables and initial physics setup prior to drop.*

- **Mechanics & Parameters:**
  - `MaxLineDepth`: Defines maximum depth capacity (e.g., $100\text{m} - 500\text{m}$).
  - `LineSpeed`: Base downward velocity ($m/s$).
  - `HorizontalSpeed`: Lateral movement speed ($m/s$).
  - `HookCapacity`: Maximum number of fish that can be hooked simultaneously (e.g., $10$ slots).
- **Player Input:**
  - Press `Spacebar` (PC) or Tap `Cast Button` (Mobile) to drop the hook.

---

### Phase 2: Controlled Descent Phase
*Objective: Steer the hook downward, collect fish, and avoid or snag hazards.*

- **Movement Controls:**
  - **Horizontal Steering:** `A / D` or `Left / Right Arrow Keys` (Touch/Drag on Mobile).
- **Collision Rules:**
  - **Fish Collision:** Touching a fish hooks it instantly without halting descent. Adds fish to current catch list ($Count + 1$).
  - **Soft Trash Hazards (Paper / Plastic / Cans):**
    - Snags onto the hook/line without interrupting downward movement.
    - Attached trash acts as target-blocking shields during the airborne shootout phase.
  - **Hard Obstacles (Rocks / Reefs / Naval Mines):**
    - Instant trigger: Halts descent immediately, damages line, and forces an early **Phase 3 (Reel-In)** transition.
  - **Depth Boundary:** Reaching `MaxLineDepth` automatically triggers **Phase 3**.

---

### Phase 3: Fast Reel-In Phase
*Objective: Retrieve hooked items safely and return to the surface at high velocity.*

- **Mechanics:**
  - Hook flips $180^\circ$ vertically and retracts back toward $Y = 0$ (Surface).
  - Velocity increases by $2.5\times$ compared to descent speed for fast pacing.
  - Camera follows hook upwards smoothly with subtle line-tension screenshake.
- **Controls during Reel:**
  - Steering control is disabled during default reel-in to simplify transition.
- **End Condition:**
  - Reaching surface level ($Y \ge 0$) triggers **Phase 4**.

---

### Phase 4: Surface Transition & Airborne Launch
*Objective: Transfer underwater haul into the airborne shootout engine state.*

- **Mechanics:**
  - Upon reaching $Y = 0$, compute exit velocity vectors based on attached weight:
    $$\vec{V}_{launch} = \vec{V}_{base} \times \left(1 - \frac{\text{Total Weight}}{\text{Max Line Capacity}}\right)$$
  - Instantiate physics rigidbodies for all hooked fish and soft trash.
  - Launch entities upward into parabolic airborne trajectories.
  - Hand over control state to **Airborne Shootout System**.

---

## Prototype UI Overlay Layout

```
+-------------------------------------------------------------------------+
| [DEPTH: 184m / 300m]   [HOOK CATCH: 8/15]   [HAZARDS SNAGGED: 2]        |
+-------------------------------------------------------------------------+
|                                                                         |
|                                ( HOOK )                                 |
|                                   │                                     |
|                    ┌──────────────┴──────────────┐                      |
|                 [FISH]                        [TRASH]                   |
|                                                                         |
|          [ROCK]                                     [REEF]              |
|                                                                         |
+-------------------------------------------------------------------------+
| [ < STEER LEFT ]                            [ STEER RIGHT > ]           |
+-------------------------------------------------------------------------+
```

---

## Data Model & Configuration Tables

### Fish Mechanics Data
| Fish Type | Weight | Movement Pattern | Spawn Depth Range | Catch Value |
| :--- | :--- | :--- | :--- | :--- |
| **Small Fry** | $0.5\text{ kg}$ | Static / Slow Drift | $0\text{m} - 50\text{m}$ | $\$10 - \$25$ |
| **Medium Swimmer** | $1.5\text{ kg}$ | Horizontal Patrol Lines | $40\text{m} - 150\text{m}$ | $\$50 - \$100$ |
| **Armored / Deep Boss** | $5.0\text{ kg}$ | Erratic S-Curve | $150\text{m}+$ | $\$250 - \$600$ |

### Hazard Properties Data
| Hazard Type | Category | Collision Consequence | Airborne Effect |
| :--- | :--- | :--- | :--- |
| **Plastic Bag / Paper** | Soft Hazard | Snags on line; descent continues | Shields fish; Shooting yields $-\$50$ |
| **Tin Can / Tire** | Soft Hazard | Snags on line; descent continues | Heavy shield; Shooting yields $-\$150$ |
| **Rock / Mine / Reef** | Hard Hazard | **Triggers immediate Reel-In Phase** | None (Remains underwater) |

---

## Technical & Architecture Implementation Notes

1. **Object Pooling:**
   - Pre-instantiate pool of $100+$ fish entities and hazard props underwater to avoid memory allocations during fast scrolling.
2. **2D Rigidbody Physics:**
   - Use `Kinematic` movement for hook during descent for crisp, deterministic player control.
   - Switch hooked items to `Dynamic` rigidbodies upon crossing $Y = 0$ surface line to allow natural gravity arcs.
3. **Camera Motion:**
   - Implement vertical orthographic camera tracking with smooth damping (`SmoothDamp` / lerp) anchored to hook $Y$ position.
