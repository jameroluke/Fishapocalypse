# System Specification: Fish Bucks Currency

**Project:** Precision Arcade Fishing

**Target Build:** PC and Mobile WebGL

**Document Version:** 1.0

**Currency Name:** Fish Bucks (`FB`)

---

## Executive Overview

Fish Bucks are the game's single, whole-number currency. Players earn Fish Bucks by eliminating fish during the airborne shootout, protect those earnings by avoiding soft hazards, settle the completed run into a persistent wallet, and spend the wallet balance on permanent Harbor Shop upgrades.

This specification separates the minimal cash behavior that exists in the current prototype from the target economy. Wallet persistence, run settlement, purchases, economy UI, and rewarded-ad modifiers described as **Target** or **Planned** are not implemented today.

---

## Currency Terminology

| Term | Definition |
| :--- | :--- |
| Fish Bucks | Player-facing name of the currency. Display as `1,250 FB`; do not use a dollar sign. |
| Run balance | Nonnegative Fish Bucks earned during the current run. It is temporary and never spends directly in the shop. |
| Wallet balance | Persistent Fish Bucks available for Harbor Shop purchases. |
| Settlement | The one-time transfer of a completed run's final payout into the wallet. |
| Reward | A positive run-balance transaction caused by eliminating a fish. |
| Penalty | A negative run-balance transaction caused by hitting a soft hazard. |
| Payout modifier | An optional effect applied after the run balance is finalized but before settlement. |

All balances, rewards, penalties, prices, and multipliers resolve to integers. UI uses thousands separators and the `FB` suffix.

---

## Economy Lifecycle

```text
Start Run (run balance = 0)
        |
        v
Earn fish rewards / incur hazard penalties
        |
        v
Resolve every fish and complete the run
        |
        v
Show results and choose any eligible payout modifier
        |
        v
Settle exactly once into the persistent wallet
        |
        v
Save wallet -> enter Harbor Shop -> purchase upgrades
```

- A newly cast run always starts at `0 FB` without changing the wallet.
- Rewards and penalties change only the run balance while gameplay is active.
- The results screen captures the final run balance before the run is reset.
- Settlement occurs once after results and any eligible payout choice are finalized.
- Starting another run, leaving the results flow, quitting, or being interrupted before settlement forfeits the unsettled run balance. The wallet remains unchanged.
- A settled run cannot be settled again, including after a retry, duplicate callback, scene reload, or save reload.

---

## Current Prototype Behavior

The current code calls the currency **cash**. These details describe the implementation as of this document version; they are not the target wallet contract.

| Current area | Implemented behavior |
| :--- | :--- |
| Run tracking | `FishingRunController.RunCash` begins at zero and resets in `PrepareRun()`. |
| Total tracking | `FishingRunController.TotalCash` receives the same immediate deltas and survives `PrepareRun()`, but only while the controller instance remains alive. |
| Mutation | `ApplyShootoutCash(int)` accepts an unrestricted signed delta and updates both current balances. Neither balance is floored at zero. |
| Notification | `RunCashChanged` publishes the run balance after a mutation and after a run reset. There is no total-balance event. |
| Fish reward | `FishingAirborneShootoutController` awards `FishingCollectible.FishReward` only on the eliminating hit. Damage and escapes award nothing. |
| Hazard penalty | Every shot that hits an airborne soft hazard subtracts `SoftHazardCashPenalty`. The same hazard can be penalized repeatedly while the shootout remains active. |
| Completion | `ShootoutCompleted` is emitted, then `PrepareRun()` synchronously resets run cash. A results flow must capture the balance before this reset or change the lifecycle. |
| Persistence and spending | No save/load path, wallet service, shop, purchase API, or upgrade ownership exists. |
| UI | The GDD proposes a cash display, but the current scene and HUD scripts do not render one. |

The eight authored Small Fry and Medium Swimmer prefabs currently use `1` HP and a `10` cash reward. The four authored soft-hazard prefabs rely on the script's default penalty rather than distinct content tuning. Armored and Rare fish are future content. The target values below therefore require later prefab or data-asset changes.

---

## Target Transaction Rules

### Fish Rewards

- Eliminating a fish adds its configured reward to the run balance exactly once.
- Damaging a fish without eliminating it awards nothing.
- A fish that reaches the water alive escapes and awards nothing.
- Duplicate elimination, collision, or completion callbacks cannot issue another reward.

### Soft-Hazard Penalties

- Every valid shot that hits a soft hazard subtracts that hazard's configured penalty.
- Repeated valid hits on the same airborne hazard apply repeated penalties while the shootout remains active.
- After every penalty, set the run balance to `max(0, current balance - penalty)`.
- Penalties never reduce the wallet, create debt, or carry into another run.
- When penalty protection is active, valid hazard hits apply an effective delta of zero but may still display protected-hit feedback.

### Settlement

Use the following target calculation:

```text
base payout    = max(0, final run balance)
settled payout = base payout * payout multiplier
new wallet     = previous wallet + settled payout
```

- The normal payout multiplier is `1`; Double Payout uses `2`.
- Because all values are integers, settlement requires no rounding.
- Settlement and its save commit are one logical operation identified by a unique run ID.
- Record the settled run ID with the resulting wallet balance so a duplicate request is rejected without changing the wallet.
- Wallet overflow must be checked before committing. A rejected settlement leaves both the wallet and save unchanged and surfaces an error rather than wrapping the integer value.

---

## Initial Reward and Penalty Tuning

### Fish Rewards

| Fish | Reward |
| :--- | ---: |
| Small Fry A | 10 FB |
| Small Fry B | 15 FB |
| Small Fry C | 20 FB |
| Small Fry D | 25 FB |
| Small Fry E | 25 FB |
| Medium Swimmer A | 50 FB |
| Medium Swimmer B | 75 FB |
| Medium Swimmer C | 100 FB |
| Future Armored Fish | 250 FB |
| Future Rare Fish | 600 FB |

### Soft-Hazard Penalties

| Soft hazard | Penalty per hit |
| :--- | ---: |
| Paper Scrap | -50 FB |
| Plastic Bag | -50 FB |
| Tin Can | -150 FB |
| Old Tire | -150 FB |

These are exact initial targets, not the current serialized prefab values. Economy values must live in Inspector-editable or data-driven configuration rather than hard-coded gameplay branches.

---

## Harbor Shop

The prototype price curve targets several meaningful purchases over approximately 8-12 normal runs. It is not intended to let a player complete the entire catalog in that window.

### Line Depth

| Tier | Maximum depth | Price |
| ---: | ---: | ---: |
| 0 | 300 | Owned by default |
| 1 | 350 | 400 FB |
| 2 | 400 | 800 FB |
| 3 | 450 | 1,400 FB |
| 4 | 500 | 2,200 FB |

### Hook Capacity

| Tier | Fish capacity | Price |
| ---: | ---: | ---: |
| 0 | 10 | Owned by default |
| 1 | 12 | 350 FB |
| 2 | 14 | 750 FB |
| 3 | 16 | 1,300 FB |
| 4 | 20 | 2,200 FB |

Soft hazards remain excluded from fish-capacity consumption, matching the current collection rules.

### Pistol Damage

| Tier | Damage per shot | Price |
| ---: | ---: | ---: |
| 0 | 1 | Owned by default |
| 1 | 2 | 500 FB |
| 2 | 3 | 1,100 FB |
| 3 | 4 | 2,000 FB |

### Pistol Reload Time

| Tier | Reload time | Price |
| ---: | ---: | ---: |
| 0 | 1.00 seconds | Owned by default |
| 1 | 0.85 seconds | 300 FB |
| 2 | 0.70 seconds | 700 FB |
| 3 | 0.55 seconds | 1,300 FB |

### Precision Weapon Unlocks

| Unlock order | Weapon | Price |
| ---: | :--- | ---: |
| 0 | Pistol | Owned by default |
| 1 | Revolver | 1,500 FB |
| 2 | Sniper | 3,500 FB |

Weapon behavior and combat statistics beyond the price and unlock order belong in a separate weapon specification.

### Purchase Rules

- Upgrade tiers and weapon unlocks must be purchased in the listed order.
- Purchases are permanent for the local save profile.
- A purchase succeeds only when the prerequisite is owned, the item is not already owned, and the wallet contains at least the exact price.
- A successful purchase deducts the price, grants ownership, and atomically saves both changes before reporting success.
- Spending an exact wallet balance is valid and leaves `0 FB`.
- Insufficient funds, a missing prerequisite, a duplicate purchase, an unknown product ID, or a save failure changes neither balance nor ownership.
- Prices and upgrade effects are configuration data keyed by stable product IDs; display names are not save keys.

---

## Local Persistence

The target system uses a versioned local save suitable for desktop and WebGL. Cloud synchronization and account recovery are outside this prototype.

The saved currency state contains at least:

```text
version
walletBalance
lastSettledRunId
lineDepthTier
hookCapacityTier
pistolDamageTier
pistolReloadTier
unlockedWeaponIds
```

- `walletBalance` is a nonnegative integer.
- Tier values must match an available configured tier; weapon IDs must match known stable IDs.
- Do not persist an active run ledger. Closing or reloading before settlement forfeits that run.
- Settlement and purchases write a complete validated snapshot in one commit rather than saving fields independently.
- Keep a last-known-good snapshot. If the primary snapshot is missing or invalid, load the backup.
- If both snapshots are invalid, initialize `0 FB`, the four tier-zero upgrades, and the default Pistol unlock; report the recovery through logging or diagnostics.
- Save migrations operate by version and must preserve valid wallet value and ownership whenever a compatible mapping exists.

---

## Rewarded-Ad Hooks (Planned, Not Implemented)

### Double Payout

- Offered on the post-run results screen before settlement.
- Changes the settlement multiplier from `1` to `2` for that completed run only.
- Applies once to the final nonnegative run balance; it does not multiply individual reward events.
- The monetization system owns availability, playback success, cooldowns, and the GDD's proposed daily-use limit.
- A failed, cancelled, or unavailable ad leaves the multiplier at `1`.

### Penalty Protection

- Activated before a run and consumed for exactly that run.
- Makes every soft-hazard penalty zero without changing hit detection or other hazard behavior.
- The monetization system owns entitlement grant, activation, consumption, and availability.
- The protection state clears when the run completes or is abandoned.

Core currency logic accepts validated modifier state but does not request, display, or verify ads itself.

---

## HUD and Results Presentation

### In-Run HUD

- Show the current run balance in the top status area as `### FB`.
- Briefly show signed transaction feedback at the affected target: green `+25 FB`, red `-50 FB`, or protected feedback when a penalty is suppressed.
- Never show a negative run balance.
- Do not present the wallet as though it is changing during gameplay.

### Results Screen

- Show earned rewards, hazard penalties, the final run balance, active payout multiplier, and settled payout as separate values.
- Offer Double Payout, when eligible, before settlement.
- Disable further payout choices as soon as settlement begins.
- On successful settlement, animate the settled payout into the wallet once, then enable navigation to the Harbor Shop or next run.
- On settlement failure, retain the results state and offer a safe retry using the same run ID.

### Harbor Shop

- Show wallet balance and formatted item prices in `FB`.
- Clearly distinguish owned, available, locked-by-prerequisite, and unaffordable products.
- Refresh the wallet and ownership presentation only from successful wallet/shop events.

---

## Proposed Runtime Interfaces

Names are guidance for the later implementation; no interfaces in this section exist today.

### Run Ledger

The run ledger owns only temporary run state:

- Read-only current balance and transaction history.
- `RunBalanceChanged` notification carrying the new balance and applied transaction.
- Typed reward and penalty operations with a transaction reason, source ID, requested delta, and actual delta after the zero floor.
- One-time fish reward protection based on a stable fish/run source ID.
- Reset/start, abandon, and finalize operations with explicit run IDs.
- A finalized ledger is immutable and supplies the settlement summary.

### Wallet and Shop

The wallet owns persistent spendable state:

- Read-only wallet balance and `WalletBalanceChanged` notification.
- Affordability queries that do not mutate state.
- Idempotent settlement using the finalized ledger, payout multiplier, and run ID.
- Atomic purchase using a stable product ID, configured price, prerequisite, and ownership grant.
- Structured success or failure results so UI never infers success from a balance value alone.

### Transaction Reasons

At minimum, transactions distinguish `FishElimination`, `SoftHazardPenalty`, `RunSettlement`, and `ShopPurchase`. Debug and analytics output should include the reason, source/product ID, requested amount, applied amount, and resulting balance without making analytics delivery part of the transaction's success path.

---

## Runtime Integration Guidance

- Replace `TotalCash` as an implicit wallet with a dedicated persistent wallet owner.
- Change shootout reward and penalty calls to target the run ledger only; the shootout must not write to the wallet.
- Decouple shootout completion from immediate `PrepareRun()` long enough to capture results, choose modifiers, and settle safely.
- Keep fish rewards, hazard penalties, shop prices, upgrade effects, IDs, and tier prerequisites in validated Unity data assets or serialized configuration.
- Expose independent run-balance and wallet-balance events so HUD, results, and shop UI subscribe to the correct state.
- Use checked integer arithmetic for transaction, multiplier, and wallet calculations.
- Keep save serialization behind a storage adapter so desktop and WebGL can share the wallet contract while using platform-appropriate local storage.

---

## Acceptance Scenarios

1. **Single fish reward:** Eliminating Small Fry C adds exactly `20 FB` to a zero run balance and cannot reward again.
2. **Damage without elimination:** A nonlethal fish hit changes neither the run balance nor wallet.
3. **Escape:** A fish that crosses back into the water alive awards `0 FB`.
4. **Reward accumulation:** Eliminating fish worth `30 FB` and `20 FB` produces a `50 FB` run balance while the wallet remains unchanged.
5. **Repeated hazard hits:** Two unprotected hits on Paper Scrap deduct `50 FB` each, subject to the zero floor.
6. **Zero floor:** A `150 FB` penalty applied to a `75 FB` run balance results in `0 FB`, not `-75 FB`, and does not touch the wallet.
7. **Normal settlement:** A completed `125 FB` run settles `125 FB` into the wallet exactly once.
8. **Duplicate settlement:** Repeating settlement with the same run ID changes neither wallet nor save.
9. **Abandoned run:** Leaving before settlement discards the run balance and preserves the wallet.
10. **Double Payout:** An eligible completed run with `125 FB` settles exactly `250 FB`; the modifier cannot be applied twice.
11. **Failed ad:** Cancelling or failing Double Payout settles the base `125 FB` when the player continues normally.
12. **Penalty protection:** Protected soft-hazard hits apply `0 FB` penalties for one run, and normal penalties resume on the next run.
13. **Successful purchase:** Buying the first reload upgrade with `300 FB` leaves `0 FB`, grants tier 1, and persists both results.
14. **Insufficient funds:** Attempting a `400 FB` purchase with `399 FB` changes neither balance nor ownership.
15. **Tier prerequisite:** Tier 2 cannot be purchased before tier 1 even when the wallet can afford it.
16. **Duplicate purchase:** Repurchasing an owned tier or weapon is rejected without a deduction.
17. **Save reload:** Wallet balance, tiers, weapon unlocks, and the last settled run ID survive a game or browser restart.
18. **Corrupted primary save:** A corrupt primary snapshot loads the last-known-good backup without granting or losing transactions beyond that snapshot.
19. **No valid save:** When both snapshots are invalid, the system restores the documented zero-balance defaults and reports recovery.
20. **Save failure:** A failed settlement or purchase commit reports failure and exposes no partial balance or ownership change.
21. **Overflow protection:** A reward, multiplier, or settlement that exceeds the supported integer range is rejected without wrapping or corrupting saved state.
22. **Independent UI events:** Run transactions refresh only run presentation; successful settlement and purchases refresh wallet presentation.

---

## Out of Scope for This Specification

- Real-money purchases or premium currency.
- Cloud accounts, cross-device synchronization, and competitive anti-cheat.
- Ad-provider integration, entitlement verification, and daily-limit implementation.
- Detailed weapon combat behavior beyond unlock order and price.
- Final visual art, animation, audio, and localization content.
