# Fishapocalypse — Map / Level System

**Version:** 1.0  
**Scope:** Initial release — 3 levels  
**Status:** Proposed design and starting balance values

## 1. Overview

The map system divides Fishapocalypse into three underwater levels. Each successive level takes the player deeper into the ocean, increases the durability of fish, and introduces a greater number of obstacles. The core gameplay loop, controls, and existing weapon mechanics remain consistent across all maps.

The first level introduces the player to the core mechanics, the second increases the difficulty, and the third tests the player's ability to navigate hazards and defeat tougher fish.

## 2. Design Goals

- Provide a clear sense of progression through increasingly deep underwater environments.
- Increase difficulty through fish health and obstacle density rather than changing the core controls.
- Give each level a distinct visual identity while reusing existing fish, obstacle, and background assets where possible.
- Keep the initial implementation limited to three maps, with a data-driven structure that supports additional maps later.

## 3. Level Progression

| Property | Level 1 — Shallow Waters | Level 2 — Deep Reef | Level 3 — Abyssal Trench |
| --- | --- | --- | --- |
| Difficulty | Easy | Medium | Hard |
| Maximum depth | 100 m | 200 m | 300 m |
| Fish health multiplier | 1.0× | 1.5× | 2.0× |
| Obstacles per 100 m | 8 | 12 | 16 |
| Total obstacles per descent | 8 | 24 | 48 |
| Background | Bright blue water | Dark blue reef | Dark navy / deep-sea trench |
| Unlock requirement | Available by default | Complete Level 1 | Complete Level 2 |

All maps start at 0 m and extend to their respective maximum depths. Each level is a separate playable map, not an additional segment of the previous level.

The values above are proposed starting values for playtesting. They may be adjusted independently without changing the progression rules.

## 4. Map Descriptions

### 4.1 Level 1 — Shallow Waters

**Purpose:** Introduce the player to underwater navigation, fish encounters, and obstacle avoidance.

- Maximum depth: 100 m.
- Fish use their normal base health.
- Spawn 8 obstacles across the descent.
- Use simple obstacles such as floating debris, small rocks, and seaweed.
- Provide wide, readable gaps between obstacles.
- Use a bright blue background with high visibility.
- Available from the beginning of the game.

### 4.2 Level 2 — Deep Reef

**Purpose:** Increase the challenge by requiring longer descents, more careful navigation, and more damage to defeat fish.

- Maximum depth: 200 m.
- Fish have 150% of their normal base health.
- Spawn 12 obstacles per 100 m, for a total of 24.
- Reuse Level 1 obstacles and introduce larger rocks or reef formations as assets become available.
- Use staggered obstacle placements that require more frequent movement.
- Use a darker blue or teal reef-themed background.
- Unlock after completing Level 1.

### 4.3 Level 3 — Abyssal Trench

**Purpose:** Deliver the hardest challenge in the initial release through the longest descent, toughest fish, and highest obstacle density.

- Maximum depth: 300 m.
- Fish have 200% of their normal base health.
- Spawn 16 obstacles per 100 m, for a total of 48.
- Reuse earlier obstacles and introduce larger debris or rock formations as assets become available.
- Use closer obstacle spacing and more varied placement while preserving at least one safe route.
- Use a dark navy underwater background with clearly visible gameplay objects.
- Unlock after completing Level 2.

## 5. Depth System

Depth is the vertical distance traveled below the surface during the descent. The active map determines the maximum depth that can be reached.

- Reset depth to 0 m at the start of each new run.
- Update the displayed depth as the player progresses downward.
- Clamp the current depth to the selected map's maximum depth.
- Reaching maximum depth satisfies the map's depth objective and triggers the existing end-of-descent or next gameplay phase.
- If the existing gameplay loop includes a return or shooting phase, retain that phase before marking the run complete.
- Use the existing depth-to-world-unit conversion, or define one shared conversion if it does not yet exist.

A background can tile vertically to cover the full map length without requiring a unique texture for every depth. Use smooth transitions where environmental layers change.

## 6. Fish Difficulty System

Each fish type retains its own base health and existing behavior. The selected map applies a health multiplier when a fish is spawned.

```text
Fish Max Health = max(1, ceil(Base Fish Health × Map Fish Health Multiplier))
```

Example values:

| Example fish | Base health | Level 1 | Level 2 | Level 3 |
| --- | ---: | ---: | ---: | ---: |
| Small fish | 20 HP | 20 HP | 30 HP | 40 HP |
| Medium fish | 50 HP | 50 HP | 75 HP | 100 HP |
| Large fish | 100 HP | 100 HP | 150 HP | 200 HP |

These fish categories and base health values are illustrative, not requirements for new fish types. Use the game's actual fish data in implementation.

### Scaling Rules

- Apply the multiplier once when initializing a fish for a run; do not modify its base data or multiply health again during gameplay.
- Initialize current health to the scaled maximum health.
- Keep weapon damage and fish movement behavior unchanged by the map system for the initial release.
- Keep existing fish spawn rates and species rules unless playtesting shows that changes are needed.
- The map health multiplier applies consistently to every fish type using its base health.

## 7. Obstacle System

Obstacle difficulty is controlled primarily by the number of obstacles placed within each 100 m depth segment.

```text
Total Obstacles = ceil(Maximum Depth / 100 × Obstacles Per 100 m)
```

For the initial three maps, every depth segment is exactly 100 m. The total represents unique obstacles generated for the descent, not the number that must be active on screen at once.

### Spawn Rules

1. Divide the map into 100 m depth segments.
2. Generate the configured number of unique obstacles in each segment using valid spawn locations.
3. Reserve safe clearance near the starting point and maximum-depth transition.
4. Randomize obstacle position and type within the permitted spawn area.
5. Prevent obstacle overlap and ensure a continuous navigable route with clearance based on the player's or hook's collision size and movement capabilities.
6. Retry invalid placements with a bounded retry count; if a valid placement cannot be found, skip that obstacle rather than generating an impassable layout.
7. Activate obstacles as they approach the visible gameplay area. Use object pooling where practical.
8. Preserve obstacle positions and state during a return phase if that phase traverses the same map; do not spawn an additional full set of obstacles on the return.

The configured count is a target; safety and navigability take priority. Obstacles retain their existing collision effects. This system does not introduce new damage, instant-death, or special hazard mechanics.

## 8. Map Selection and Unlocking

The map selection screen displays exactly three level entries in the initial release.

Each entry should show:

- Level number and map name.
- Map preview or background thumbnail.
- Maximum depth and difficulty label.
- Locked, unlocked, or completed status.

### Progression Rules

- Level 1 is unlocked for new players.
- A level is completed when the player reaches its maximum depth and successfully finishes the existing run-completion conditions.
- Completing Level 1 unlocks Level 2; completing Level 2 unlocks Level 3.
- A failed or abandoned run does not unlock the next level.
- Completed levels remain playable and previously unlocked levels remain unlocked.
- Completing Level 3 marks all initial maps as completed. No fourth map is available in this release.
- Save completion and unlock progress using the existing player save system. No separate currency or purchase is required to unlock maps.

## 9. Map Data Configuration

Store each map as a separate configuration entry. The runtime reads the selected configuration instead of using hard-coded level-specific rules.

Example engine-independent JSON configuration:

```json
[
  {
    "id": "level_01",
    "name": "Shallow Waters",
    "difficulty": "Easy",
    "maxDepthMeters": 100,
    "fishHealthMultiplier": 1.0,
    "obstaclesPer100Meters": 8,
    "backgroundId": "shallow_waters",
    "obstaclePoolId": "shallow_obstacles",
    "requiredCompletedMapId": null
  },
  {
    "id": "level_02",
    "name": "Deep Reef",
    "difficulty": "Medium",
    "maxDepthMeters": 200,
    "fishHealthMultiplier": 1.5,
    "obstaclesPer100Meters": 12,
    "backgroundId": "deep_reef",
    "obstaclePoolId": "reef_obstacles",
    "requiredCompletedMapId": "level_01"
  },
  {
    "id": "level_03",
    "name": "Abyssal Trench",
    "difficulty": "Hard",
    "maxDepthMeters": 300,
    "fishHealthMultiplier": 2.0,
    "obstaclesPer100Meters": 16,
    "backgroundId": "abyssal_trench",
    "obstaclePoolId": "abyssal_obstacles",
    "requiredCompletedMapId": "level_02"
  }
]
```

The background and obstacle pool IDs are proposed asset references. They may point to reused or newly created assets. Derive total obstacle count from depth and density rather than maintaining a redundant configuration field.

## 10. Gameplay Flow

```mermaid
flowchart TD
    A[Map Selection] --> B[Select Unlocked Map]
    B --> C[Load Map Configuration]
    C --> D[Initialize Depth, Fish and Obstacles]
    D --> E[Play Existing Descent Gameplay]
    E --> F{Maximum Depth Reached?}
    F -->|No, run continues| E
    F -->|Yes| G[Complete Remaining Gameplay Phases]
    E -->|Run failed or abandoned| H[No New Unlock]
    G --> I{Run Successful?}
    I -->|No| H
    I -->|Yes| J[Save Map Completion]
    J --> K[Unlock Next Map If Available]
    K --> L[Results / Map Selection]
    H --> L
```

## 11. Acceptance Criteria

- [ ] Exactly three maps are selectable, with only Level 1 unlocked on a new save.
- [ ] Map depth limits are 100 m, 200 m, and 300 m respectively.
- [ ] Identical fish types spawn with health multipliers of 1.0, 1.5, and 2.0 respectively.
- [ ] The obstacle generator targets 8, 24, and 48 total obstacles respectively, with safe spacing and a valid navigation route.
- [ ] Restarting a run resets depth, fish health, and obstacle state without compounding multipliers.
- [ ] Reaching maximum depth triggers the existing next gameplay phase and does not bypass other run-completion requirements.
- [ ] Completing a map unlocks the next map and persists the result after restarting the game.
- [ ] Failed or abandoned runs do not unlock additional maps.
- [ ] Players can replay previously unlocked maps.
- [ ] Completing the third map does not unlock a nonexistent fourth map.
- [ ] Backgrounds cover the full depth of each map without visible vertical tiling seams.

## 12. Scope and Balancing Notes

The initial release includes only the three maps defined above. Boss encounters, additional game modes, branching map paths, new weapons, and dedicated map currencies are outside this system's scope.

The map names, numerical depth limits, health multipliers, obstacle counts, environmental themes, and sequential unlocking rules are proposed design decisions. They should be validated against the existing gameplay implementation and tuned through playtesting. In particular, increasing both depth and obstacle density results in a much larger total number of obstacles in later maps; monitor run duration, navigation difficulty, and fish time-to-defeat before finalizing the values.
