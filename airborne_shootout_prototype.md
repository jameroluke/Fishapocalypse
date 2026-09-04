# Prototype Specification: Airborne Shootout

**Project:** Precision Arcade Fishing  
**Target Build:** PC and Mobile WebGL  
**Document Version:** 1.0  

---

## Executive Overview

The airborne shootout begins after the reel reaches the water surface. Every caught fish and snagged soft hazard is launched high into the air, and the player uses a precision pistol to eliminate fish before they fall back into the water.

The camera prioritizes the unresolved fish closest to the water. It continuously re-evaluates that priority and smoothly transfers focus whenever another unresolved fish becomes closer to the surface. Soft hazards may remain airborne, but they never keep the shootout active after every fish has been resolved.

---

## Shootout Flow

```text
Surface Launch
      |
      v
Launch caught fish and soft hazards
      |
      v
Select unresolved fish closest to water
      |
      +---- no fish remain ----> Restore camera ----> End shootout
      |
      v
Track selected fish and accept pistol input
      |
      +---- fish eliminated or escaped ----> Select next fish
```

1. Capture the camera position that was active immediately before the shootout.
2. Launch every caught fish and soft hazard. Hard obstacles remain underwater and are not part of the shootout.
3. Build the required target set from fish only.
4. Select the unresolved airborne fish with the smallest vertical distance above the water surface.
5. Continuously re-evaluate all eligible fish and transfer to a new target whenever it becomes closest to the surface.
6. Re-evaluate immediately when a fish is eliminated or crosses the water surface and escapes.
7. When no unresolved fish remain, stop accepting shots, restore the camera, and complete the run.

If no fish were caught, the shootout completes immediately after launch. Any launched soft hazards are cleaned up through the normal run-reset and pooling lifecycle.

---

## Airborne Launch

- Launch caught fish and soft hazards from the surface as dynamic 2D physics objects.
- Preserve horizontal launch spread and weight-based variation, but enforce a minimum upward launch strong enough to create a very high arc.
- Use an initial tuning target of at least two full camera view-heights above the water. With the current orthographic camera size of `5`, this is approximately `20` world units of vertical travel.
- Keep launch height, horizontal spread, gravity, and angular velocity Inspector-tunable.
- A heavy haul must not reduce launch velocity to zero or prevent the minimum shootout arc.
- Reconfigure existing pooled collectibles for airborne physics; do not instantiate replacement fish or hazards during the transition.

---

## Fish Targeting and Camera

### Target Selection

- A valid camera target must be a living, unresolved `Fish` above the water surface.
- "Closest to the water" means the fish with the smallest positive vertical distance from the configured surface height.
- Resolve equal-distance ties using original launch order so selection is deterministic.
- Select a target when the shootout starts and continuously re-evaluate eligible fish during the shootout.
- Transfer focus whenever another fish has a smaller positive vertical distance from the surface.
- Soft hazards are never camera targets and are excluded from the required-target count.

### Camera Behavior

- Capture the camera's exact pre-shootout position before assigning a fish target.
- Follow only the selected fish's vertical position. Preserve the original camera X position, Z depth, rotation, and projection settings.
- Use smooth damping for target acquisition and transfers so the view does not snap between fish.
- Smoothly transfer whenever another eligible fish becomes closest, including after elimination or escape.
- When the shootout ends, smoothly return to the captured pre-shootout position before handing control back to the normal run flow.
- Ensure the regular hook-follow camera and shootout camera do not write to the camera transform simultaneously.

---

## Pistol and Ammunition

| Property | Specification |
| :--- | :--- |
| Weapon | Pistol |
| Magazine | 7 rounds |
| Reserve ammunition | Unlimited |
| Fire mode | Semi-automatic; one shot per press or tap |
| Reload | Automatic when the magazine reaches zero |
| Targeting | One target per bullet |
| Spread, piercing, splash | None |

- A held pointer must not produce automatic fire. The player must release and press again for each shot.
- Disable firing while reloading and after the shootout has entered its completion sequence.
- Pistol damage and reload duration remain Inspector-tunable.
- Damaging a fish does not give it special focus; camera priority always follows the eligible fish closest to the surface.
- A bullet resolves at most one hit. Overlapping targets use the foremost valid collider under the crosshair.
- Shooting a fish applies pistol damage and awards its configured reward only when the fish is eliminated.
- Shooting a soft hazard applies its existing cash penalty. Soft hazards do not need to be destroyed to finish the shootout.
- A fish that reaches the water before elimination escapes and awards no reward.

---

## Input and Crosshair

Use the Input System Package (New) exclusively.

### PC

- Read aim position from `Fishing/PointerPosition`.
- Position the crosshair at the mouse pointer.
- Fire one pistol round from `Fishing/PointerPress` when the left mouse button is pressed.

### Mobile

- Read the active touch position through `Fishing/PointerPosition`.
- Move the crosshair to the tap position and fire one round through `Fishing/PointerPress`.
- Apply a small configurable hit-tolerance radius around the tap to compensate for finger occlusion.
- Do not require a separate fire button or drag-to-aim control.

### Crosshair Presentation

- Show the crosshair only during `AirborneShootout`.
- Keep it visually small and unobtrusive while remaining readable at different WebGL resolutions.
- Scale it in screen space so camera movement and world scale do not change its apparent size.
- Hide it while the shootout is inactive and once completion begins.

---

## Completion Rules

A fish is resolved when either:

1. Its HP reaches zero and it is eliminated.
2. It crosses the water surface while still alive and escapes.

The shootout completes when the unresolved fish count reaches zero.

- Eliminating the final fish ends the shootout even if soft hazards remain airborne.
- Escaping fish are removed from the required target set.
- A soft-hazard-only haul completes immediately.
- Remaining soft hazards must not receive camera focus or delay camera restoration.
- Disable shot processing as soon as completion begins so duplicate inputs cannot award rewards or trigger completion twice.
- Emit shootout completion exactly once, restore the camera, then reset or advance the run.

---

## Runtime Integration Guidance

- Extend `FishingAirborneShootoutController` to own the unresolved-fish set, current camera target, ammunition state, reload state, shot processing, escape detection, and one-time completion signal.
- Continue using `FishingCollectible.Kind` to distinguish fish from soft hazards. Add or connect fish HP, damage, elimination, escape, and reward state without changing soft-hazard classification.
- Give `FishingCameraFollow` an explicit shootout-follow mode that captures its original position, follows the selected fish vertically, supports target transfer, and restores its original position on completion.
- Reuse the existing `Fishing/PointerPosition` and `Fishing/PointerPress` actions for mouse and primary-touch input. Gate the shootout input controller to `FishingPhase.AirborneShootout`.
- Expose current rounds, magazine capacity, reload progress, current target, remaining fish count, and shootout-active state as read-only data for HUD and tests.
- Route final cleanup through `FishingRunController.PrepareRun()` or the eventual post-run transition so `FishingCollectible.ResetCollection()` runs before pooled objects are released.
- Never destroy caught pooled fish or hazards during normal shootout completion.

---

## HUD Requirements

- Display the small crosshair at the active mouse or touch position.
- Display pistol ammunition as `current / 7`.
- Show a concise reload indicator while the pistol is unavailable.
- Retain fish health indicators and existing soft-hazard warning feedback.
- Do not show the crosshair or shootout ammunition outside the airborne phase.

---

## Acceptance Scenarios

1. **High launch:** A light or maximum-weight valid haul still reaches the configured minimum airborne apex.
2. **Initial target:** The camera selects the unresolved fish closest to the water, ignoring all soft hazards.
3. **Continuous priority:** Whenever another eligible fish becomes closer to the water, camera focus transfers to it and continues re-evaluating further changes.
4. **Elimination transfer:** Reducing the selected fish to zero HP transfers the camera to the next closest fish.
5. **Escape transfer:** A selected fish crossing the water alive is marked escaped and transfers focus without granting a reward.
6. **Fish-only completion:** Eliminating the final fish completes the shootout while airborne soft hazards remain.
7. **No-fish completion:** A haul containing only soft hazards enters and completes the shootout without waiting on them.
8. **Camera restoration:** Completion restores the captured camera position and leaves no competing camera follower active.
9. **Pistol magazine:** Seven valid presses consume seven rounds, the eighth cannot fire during reload, and the magazine refills afterward.
10. **Semi-automatic input:** Holding mouse or touch produces only one shot; another shot requires a new press.
11. **Cross-platform aim:** Mouse clicks and mobile taps resolve against the corresponding crosshair position, including mobile hit tolerance.
12. **Single-target shot:** One bullet never damages multiple overlapping fish or hazards.
13. **Pool lifecycle:** Completion resets airborne state and returns eligible fish and hazards to their pools without normal-path destruction.
14. **One-time completion:** Simultaneous final-hit and water-crossing events cannot complete or reward the shootout more than once.
