# GAME DESIGN DOCUMENT

## Project: Precision Arcade Fishing (Working Title) - Version 2.1
**Genre:** Arcade / Precision / Action
**Platform:** WebGL (PC & Mobile Web)
**Target Loop:** Hunt · Reel · Shootout · Upgrade

---

## 1. EXECUTIVE OVERVIEW
A fast-paced fishing arcade game where players dive deep to haul in as many fish as possible while navigating hazard-strewn waters.
Hitting hard obstacles triggers an early reel-in, flinging both fish and snagged ocean trash into the sky.
During the airborne shootout phase, fish have health bars and escape timers — players must balance precision aiming to destroy trash-shielded fish while dealing enough damage before the catch falls back into the ocean.

---

## 2. CORE MECHANICS & GAME LOOP

1. **Descent**
   - Steer lure down
   - Thread through rocks
   - Hit fish to collect
   - Snag trash hazards

2. **Reel**
   - Line limit reached OR hit hard obstacle (Rock / Mine / Reef)
   - Auto-pull to surface

3. **Shootout**
   - Fish + Trash flung up

4. **Shop**
   - Spend earnings on upgrades:
     - Fish HP → Cash
     - Line Depth
     - Weapon DPS
     - Precision Guns
     - Rewarded Ads

### 2.1 Phase Breakdown
- **Phase 1: Descent (The Hunt & Threading)**
  Steer the hook downward through narrow obstacle gaps at continuous descent speed. Touching fish hooks them without stopping descent. Touching soft trash (paper, plastic, cans) snags onto the line without ending the dive, acting as airborne shields during Phase 3. Hitting hard obstacles (rocks, reefs, mines) or reaching max line depth instantly halts descent.

- **Phase 2: Reel-In**
  The hook zips back to the surface automatically at high speed, carrying all hooked fish and snagged trash.

- **Phase 3: Shootout (Airborne Health & Damage)**
  All items are launched into the air. Fish feature individual health pools (HP). Depleting a fish's HP before it hits the water triggers an explosion yielding cash. Escaped fish yield nothing. Shooting trash deducts cash penalties.

---

## 3. ENTITY & HEALTH MATRIX

| Entity              | Category     | Airborne Behavior        | HP Range     | Shooting Result                  |
|---------------------|-------------|--------------------------|--------------|----------------------------------|
| Small Fish          | Target      | Quick, high arc          | 10 - 25 HP   | +$ Standard Cash                 |
| Medium Fish         | Target      | Medium predictable arc   | 50 - 100 HP  | ++$ Medium Cash                  |
| Armored / Rare Fish | Target      | Heavy arc, short air time| 200 - 500 HP | +++$$$ Large Cash                |
| Paper / Plastic     | Soft Hazard | Slow-fluttering descent  | 1 HP         | -$ Cash Penalty                  |
| Tin Cans / Tires    | Soft Hazard | Fast vertical drop       | 50 HP        | --$ Heavy Multi-Hit Penalty      |
| Rocks / Mines / Reefs| Hard Hazard| Fixed / Slow float       | N/A          | Triggers Reel Phase              |

---

## 4. WEAPON CATEGORIES & DPS BALANCING

**Take Note** : All of the Weapons has unlimited magazine but they still need to reload if they ran out of bullets
### Precise / Low DPS
**Pistol / Revolver**
- 7 bullets
- Single-target focus
- Minimal trash risk
- High crit/headshot damage
- Ideal for picking fish out of dense trash clouds

### Spread / High DPS
**Shotgun / Uzi**
- 2 Bullets
- High burst DPS
- High risk of collateral trash hits
- Melts high-HP fish clusters
- Requires careful positioning

### Special / Utility
**Sniper / Laser**
- No need to reload
- Extreme single-hit damage
- Pierces trash without triggering cash penalty
- Air-juggles fish on impact
- Slow fire rate

---

## 5. REWARDED AD MONETIZATION SYSTEM

| Ad Placement       | Trigger Moment                                | Player Reward                                         | Limitation                |
|--------------------|-----------------------------------------------|------------------------------------------------------|---------------------------|
| Line Repair        | Accidental hard obstacle collision            | Destroys obstacle, repairs line, resumes dive        | Max 1 per run             |
| Second Chance      | High-value fish escapes (<20% HP left)        | 5s "Air Thruster" jet to re-launch escaped boss fish | Max 1 per run             |
| Double Payout      | Post-run results summary screen               | Doubles total net cash earned ($2x multiplier)       | Max 3-5 per day           |
| Gear Test-Drive    | In-game Harbor Shop screen                    | Unlocks locked high-tier gun/line for 3 runs         | Cooldown: 1 hour          |
| Eco-Ammo Shield    | Pre-Dive / Boat Deck screen                   | Trash hits cause $0 penalty during Shootout          | Lasts 1 dive run          |

---

## 6. UI & HUD LAYOUT PROPOSAL

### 6.1 HUD Element Breakdown
- **Top Status Bar:** Displays depth, fish capacity, run cash, ammo/weapon status.
- **Control Overlays (Mobile):** Semi-transparent Left/Right touch zones during descent. Tap-to-shoot during airborne shootout.
- **Airborne HP Indicators:** Floating health bar above each fish. Color shifts Green → Yellow → Red. Flash animation when damaged.
- **Trash Warning Reticle:** Red lock-on indicator flashes when cursor hovers over trash.

---

## 7. TECHNICAL SPECIFICATIONS & CONTROLS

| Action             | Mobile Web (Touch)                           | PC WebGL (Keyboard / Mouse)         |
|--------------------|-----------------------------------------------|-------------------------------------|
| Descent Steering   | On-screen Left/Right touch zones or Drag      | A / D or Arrow Keys                 |
| Airborne Shooting  | Tap target directly (Hold for Auto-fire)      | Left-Click target / Hold for Auto-fire |

### 7.1 WebGL Guidelines
- **Sprite & Object Pooling:** Pre-allocate fish, trash, bullet, and particle pools to prevent stutter.
- **Audio Context Handling:** Suspend AudioContext and pause physics during rewarded ad playback.
- **Mobile Auto-Aim Assist:** Small tap-radius tolerance to compensate for finger occlusion.
