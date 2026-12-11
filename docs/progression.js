(() => {
  "use strict";

  const saveKey = "Fishapocalypse.Web.Progress.v1";
  const maxWallet = 2147483647;
  const retiredLineDepthPrices = [400, 800, 1400, 2200];
  const tutorialSteps = Object.freeze([
    "FishingFish", "FishingSoftHazard", "FishingHardObstacle", "ShootoutFish", "ShootoutHazard"
  ]);
  const shallowObstacles = ["paper_scrap", "plastic_bag", "tin_can", "rock_shelf"];
  const reefObstacles = [...shallowObstacles, "old_tire", "reef_wall"];

  // Map and shop values based on FishingRunConfig.asset and FishingEconomyCatalog.asset.
  const maps = Object.freeze([
    {
      id: "level_01", name: "Shallow Waters", difficulty: "Easy", difficultyColor: "#6ee72d",
      depth: 100, fishHealth: Object.freeze({ fragile: 1, small: 1, medium: 1, sturdy: 1, premium: 2 }),
      obstaclesPer100: 8, requires: "",
      maxDepthBonus: 0, floorBonus: 0, tint: "rgba(30,186,238,.557)", obstacles: Object.freeze(shallowObstacles)
    },
    {
      id: "level_02", name: "Deep Reef", difficulty: "Medium", difficultyColor: "#feb926",
      depth: 200, fishHealth: Object.freeze({ fragile: 1, small: 2, medium: 2, sturdy: 3, premium: 3 }),
      obstaclesPer100: 12, requires: "level_01",
      maxDepthBonus: 1600, floorBonus: 600, tint: "rgba(5,100,140,.525)", obstacles: Object.freeze(reefObstacles)
    },
    {
      id: "level_03", name: "Abyssal Trench", difficulty: "Hard", difficultyColor: "#ca3037",
      depth: 300, fishHealth: Object.freeze({ fragile: 2, small: 2, medium: 3, sturdy: 3, premium: 4 }),
      obstaclesPer100: 16, requires: "level_02",
      maxDepthBonus: 3000, floorBonus: 600, tint: "rgba(11,31,85,.690)", obstacles: Object.freeze([...reefObstacles, "naval_mine"])
    }
  ].map(Object.freeze));

  const categories = {
    hook: [
      { id: "reel_distance", label: "Reel Distance", unit: "m", values: [100, 150, 200, 250, 300], prices: [0, 400, 800, 1400, 2200] },
      { id: "hook_capacity", label: "Hook Capacity", unit: "", values: [30, 35, 40, 45, 50], prices: [0, 350, 750, 1300, 2200] }
    ],
    pistol: [
      { id: "pistol_damage", label: "Pistol Damage", unit: "", values: [1, 2, 3, 4], prices: [0, 500, 1100, 2000] },
      { id: "pistol_reload", label: "Pistol Reload", unit: "s", values: [1, .85, .7, .55], prices: [0, 300, 700, 1300] }
    ],
    shotgun: [
      { id: "shotgun_damage", label: "Shotgun Damage", unit: "", values: [1, 2, 3, 4], prices: [0, 600, 1300, 2400] },
      { id: "shotgun_spread", label: "Shotgun Spread", unit: "", values: [1.5, 1.8, 2.1, 2.5], prices: [0, 400, 900, 1700] },
      { id: "shotgun_capacity", label: "Shotgun Shells", unit: "", values: [2, 3, 4, 5], prices: [0, 700, 1500, 2600] },
      { id: "shotgun_reload", label: "Shotgun Reload", unit: "s", values: [1.5, 1.25, 1, .75], prices: [0, 350, 800, 1500] }
    ],
    laser: [
      { id: "laser_damage", label: "Laser Damage", unit: "", values: [1, 2, 3, 4], prices: [0, 800, 1700, 3000] },
      { id: "laser_radius", label: "Laser Radius", unit: "", values: [.35, .55, .8, 1.1], prices: [0, 600, 1300, 2400] },
      { id: "laser_fire_interval", label: "Laser Tick Interval", unit: "s", values: [.2, .16, .12, .08], prices: [0, 700, 1500, 2700] }
    ]
  };
  const weapons = Object.freeze({ pistol: "Pistol", shotgun: "Shotgun", laser: "Laser" });
  const demoPack = Object.freeze({ bucks: 1000, price: "$0.99" });
  const unlocks = {
    pistol: { price: 0, requires: "" },
    shotgun: { price: 1500, requires: "pistol" },
    laser: { price: 3500, requires: "shotgun" }
  };
  const upgrades = new Map();
  const products = new Map();
  for (const [tab, entries] of Object.entries(categories)) {
    for (const entry of entries) {
      upgrades.set(entry.id, entry);
      entry.prices.forEach((price, tier) => {
        products.set(`${entry.id}_${tier}`, { tab, upgrade: entry.id, price, tier });
      });
    }
  }
  for (const [weapon, { price, requires }] of Object.entries(unlocks)) {
    products.set(`weapon_${weapon}`, { weapon, price, requires });
  }

  let storage;
  let initialSave;
  try {
    storage = globalThis.localStorage;
    initialSave = storage?.getItem(saveKey);
  } catch {
    storage = undefined;
  }

  function readSave(snapshot) {
    let save;
    try {
      save = JSON.parse(snapshot ?? "null");
    } catch {
      // The game can start with defaults when the saved data is damaged.
    }
    let wallet = Number.isInteger(save?.wallet) && save.wallet >= 0 && save.wallet <= maxWallet ? save.wallet : 0;
    let savedTiers = save?.tiers;
    let migrate = false;
    if (Object.hasOwn(savedTiers ?? {}, "line_depth")) {
      const { line_depth: retiredTier, ...remainingTiers } = savedTiers;
      if (Number.isInteger(retiredTier) && retiredTier > 0 && retiredTier <= retiredLineDepthPrices.length) {
        const refund = retiredLineDepthPrices.slice(0, retiredTier).reduce((total, price) => total + price, 0);
        wallet = Math.min(maxWallet, wallet + refund);
      }
      savedTiers = remainingTiers;
      migrate = true;
    }
    const unlocked = ["pistol"];
    for (const weapon of ["shotgun", "laser"]) {
      if (Array.isArray(save?.unlocked) && save.unlocked.includes(weapon) && unlocked.includes(unlocks[weapon].requires)) {
        unlocked.push(weapon);
      }
    }
    const tiers = {};
    for (const [tab, entries] of Object.entries(categories)) {
      if (tab !== "hook" && !unlocked.includes(tab)) continue;
      for (const { id, values } of entries) {
        const tier = savedTiers?.[id];
        if (Number.isInteger(tier) && tier > 0 && tier < values.length) tiers[id] = tier;
      }
    }
    const completed = Array.isArray(save?.completedMaps) ? maps.filter(map => save.completedMaps.includes(map.id)) : [];
    const deepestCompleted = completed.reduce((depth, map) => Math.max(depth, map.depth), 0);
    const requiredTier = upgrades.get("reel_distance").values.findIndex(distance => distance >= deepestCompleted);
    if (requiredTier > (tiers.reel_distance ?? 0)) {
      tiers.reel_distance = requiredTier;
      savedTiers = { ...savedTiers, reel_distance: requiredTier };
      migrate = true;
    }
    // Store the earned range and any retired-tier refund in the same save.
    if (migrate) writeSave({ ...save, wallet, tiers: savedTiers }, snapshot);
    return {
      wallet, unlocked, tiers,
      weapon: unlocked.includes(save?.weapon) ? save.weapon : "pistol",
      allMapsUnlocked: save?.allMapsUnlocked === true,
      completedMaps: completed.map(map => map.id),
      tutorial: tutorialSteps.filter(step => Array.isArray(save?.tutorial) && save.tutorial.includes(step)),
      lastSettledRun: typeof save?.lastSettledRun === "string" ? save.lastSettledRun : ""
    };
  }

  let state = readSave(initialSave);
  const settledRuns = new Set(state.lastSettledRun ? [state.lastSettledRun] : []);

  globalThis.addEventListener?.("storage", event => {
    if (storage && event.key === saveKey && event.storageArea === storage) {
      state = readSave(event.newValue);
      if (state.lastSettledRun) settledRuns.add(state.lastSettledRun);
      else settledRuns.clear();
    }
  });

  function writeSave(save, expectedSnapshot) {
    try {
      if (storage && (expectedSnapshot === undefined || storage.getItem(saveKey) === expectedSnapshot)) {
        storage.setItem(saveKey, JSON.stringify(save));
      }
    } catch {
      // Keep the current session playable when the browser blocks persistence.
      storage = undefined;
    }
  }

  function commit(changes) {
    state = { ...state, ...changes };
    writeSave(state);
  }

  const ownedTier = id => state.tiers[id] ?? 0;
  const effect = id => upgrades.get(id).values[ownedTier(id)];
  const isUnlocked = weapon => state.unlocked.includes(weapon);
  const isMapCompleted = id => state.completedMaps.includes(id);

  function isMapUnlocked(id) {
    const map = maps.find(entry => entry.id === id);
    return Boolean(map && (state.allMapsUnlocked || !map.requires || isMapCompleted(map.requires) || isMapCompleted(id)));
  }

  function unlockAllMaps() {
    commit({ allMapsUnlocked: true });
  }

  function completeMap(id) {
    if (!isMapUnlocked(id)) return false;
    if (!isMapCompleted(id)) commit({ completedMaps: [...state.completedMaps, id] });
    return true;
  }

  function stats(weapon = state.weapon) {
    const hook = { reelDistance: effect("reel_distance"), capacity: effect("hook_capacity") };
    if (weapon === "shotgun") {
      const radius = effect("shotgun_spread");
      return { ...hook, damage: effect("shotgun_damage"), reload: effect("shotgun_reload"),
        ammo: effect("shotgun_capacity"), radius, spread: radius, interval: 0.35 };
    }
    if (weapon === "laser") {
      return { ...hook, damage: effect("laser_damage"), reload: 0, ammo: 0,
        radius: effect("laser_radius"), spread: 0, interval: effect("laser_fire_interval") };
    }
    return { ...hook, damage: effect("pistol_damage"), reload: effect("pistol_reload"),
      ammo: 7, radius: 0, spread: 0, interval: 0 };
  }

  function shop(tab) {
    if (!Object.hasOwn(categories, tab)) return [];
    if (tab !== "hook" && !isUnlocked(tab)) {
      const { price, requires } = unlocks[tab];
      const prerequisite = isUnlocked(requires);
      return [{
        id: `weapon_${tab}`, label: weapons[tab], weapon: tab, tier: 0, maxTier: 0,
        value: null, nextValue: null, unit: "", price, maxed: false,
        available: prerequisite && state.wallet >= price,
        reason: !prerequisite ? `Unlock ${weapons[requires]} first.` : state.wallet < price ? "Not enough Fish Bucks." : ""
      }];
    }
    return categories[tab].map(({ id, label, unit, values, prices }) => {
      const tier = ownedTier(id);
      const maxTier = values.length - 1;
      const maxed = tier === maxTier;
      const price = maxed ? null : prices[tier + 1];
      return {
        id: maxed ? null : `${id}_${tier + 1}`, label, unit, tier, maxTier, price, maxed,
        value: values[tier], nextValue: maxed ? null : values[tier + 1],
        available: !maxed && state.wallet >= price,
        reason: !maxed && state.wallet < price ? "Not enough Fish Bucks." : ""
      };
    });
  }

  const reject = message => ({ ok: false, message, wallet: state.wallet });

  function buy(id) {
    const product = products.get(id);
    if (!product) return reject("Unknown Harbor Shop product.");
    const { tab, upgrade, tier, weapon, price, requires } = product;
    if (weapon ? isUnlocked(weapon) : ownedTier(upgrade) >= tier) return reject("This product is already owned.");
    if (weapon ? !isUnlocked(requires) : (tab !== "hook" && !isUnlocked(tab)) || ownedTier(upgrade) + 1 !== tier) {
      return reject("Purchase the previous item first.");
    }
    if (state.wallet < price) return reject("Not enough Fish Bucks.");
    const wallet = state.wallet - price;
    if (weapon) commit({ wallet, unlocked: [...state.unlocked, weapon] });
    else commit({ wallet, tiers: { ...state.tiers, [upgrade]: tier } });
    return { ok: true, price, wallet, message: "" };
  }

  function equip(weapon) {
    if (!isUnlocked(weapon)) return false;
    if (weapon !== state.weapon) commit({ weapon });
    return true;
  }

  function grantBucks(amount) {
    if (!Number.isSafeInteger(amount) || amount <= 0) return reject("Enter a positive whole number of Fish Bucks.");
    const wallet = state.wallet + amount;
    if (wallet > maxWallet) return reject("Your wallet is full.");
    commit({ wallet });
    return { ok: true, wallet, message: "" };
  }

  function buyDemoPack() {
    return grantBucks(demoPack.bucks);
  }

  function unlockAllUpgrades() {
    const tiers = Object.fromEntries([...upgrades].map(([id, { values }]) => [id, values.length - 1]));
    commit({ unlocked: Object.keys(weapons), tiers });
  }

  function resetProgress() {
    settledRuns.clear();
    commit(readSave());
  }

  function settle(run, multiplier = 1) {
    const { id, balance } = run ?? {};
    if (typeof id !== "string" || !id.trim() || !Number.isInteger(balance) || balance < 0) {
      return reject("A finalized run is required.");
    }
    if (multiplier !== 1 && multiplier !== 2) return reject("Payout multiplier must be 1 or 2.");
    if (settledRuns.has(id)) return reject("This run was already collected.");
    const payout = balance * multiplier;
    const wallet = state.wallet + payout;
    if (wallet > maxWallet) return reject("This payout exceeds the supported wallet balance.");
    commit({ wallet, lastSettledRun: id });
    settledRuns.add(id);
    return { ok: true, payout, wallet, message: "" };
  }

  function completeTutorial(step) {
    if (step === undefined && state.tutorial.length !== tutorialSteps.length) {
      commit({ tutorial: [...tutorialSteps] });
    }
    else if (tutorialSteps.includes(step) && !state.tutorial.includes(step)) {
      commit({ tutorial: [...state.tutorial, step] });
    }
  }

  globalThis.FishProgress = Object.freeze({
    maps, weapons, tutorialSteps, demoPack, buyDemoPack,
    unlockAllMaps, grantBucks, unlockAllUpgrades, resetProgress,
    get wallet() { return state.wallet; },
    get weapon() { return state.weapon; },
    get tutorialSeen() { return state.tutorial.length === tutorialSteps.length; },
    get persistent() { return Boolean(storage); },
    hasTutorialStep: step => state.tutorial.includes(step),
    completeTutorial, isUnlocked, isMapCompleted, isMapUnlocked, completeMap, stats, shop, buy, equip, settle
  });
})();
