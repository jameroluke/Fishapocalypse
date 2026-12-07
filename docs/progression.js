(() => {
  "use strict";

  const saveKey = "Fishapocalypse.Web.Progress.v1";
  const maxWallet = 2147483647;
  const tutorialSteps = Object.freeze([
    "FishingFish", "FishingSoftHazard", "FishingHardObstacle", "ShootoutFish", "ShootoutHazard"
  ]);
  const shallowObstacles = ["paper_scrap", "plastic_bag", "tin_can", "rock_shelf"];
  const reefObstacles = [...shallowObstacles, "old_tire", "reef_wall"];

  // Map and shop values from Assets/Config/FishingRunConfig.asset and FishingEconomyCatalog.asset.
  const maps = Object.freeze([
    {
      id: "level_01", name: "Shallow Waters", difficulty: "Easy", difficultyColor: "#6ee72d",
      depth: 100, healthMultiplier: 1, obstaclesPer100: 8, requires: "",
      tint: "rgba(30,186,238,.557)", obstacles: Object.freeze(shallowObstacles)
    },
    {
      id: "level_02", name: "Deep Reef", difficulty: "Medium", difficultyColor: "#feb926",
      depth: 200, healthMultiplier: 1.5, obstaclesPer100: 12, requires: "level_01",
      tint: "rgba(5,100,140,.525)", obstacles: Object.freeze(reefObstacles)
    },
    {
      id: "level_03", name: "Abyssal Trench", difficulty: "Hard", difficultyColor: "#ca3037",
      depth: 300, healthMultiplier: 2, obstaclesPer100: 16, requires: "level_02",
      tint: "rgba(11,31,85,.690)", obstacles: Object.freeze([...reefObstacles, "naval_mine"])
    }
  ].map(Object.freeze));

  const categories = {
    hook: [
      { id: "line_depth", label: "Line Depth", unit: "m", values: [300, 350, 400, 450, 500], prices: [0, 400, 800, 1400, 2200] },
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
      save = JSON.parse(snapshot);
    } catch {
      // The game can start with defaults when the saved data is damaged.
    }
    const wallet = Number.isInteger(save?.wallet) && save.wallet >= 0 && save.wallet <= maxWallet ? save.wallet : 0;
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
        const tier = save?.tiers?.[id];
        if (Number.isInteger(tier) && tier > 0 && tier < values.length) tiers[id] = tier;
      }
    }
    return {
      wallet, unlocked, tiers,
      weapon: unlocked.includes(save?.weapon) ? save.weapon : "pistol",
      completedMaps: maps.filter(map => Array.isArray(save?.completedMaps) && save.completedMaps.includes(map.id)).map(map => map.id),
      tutorial: tutorialSteps.filter(step => Array.isArray(save?.tutorial) && save.tutorial.includes(step)),
      lastSettledRun: typeof save?.lastSettledRun === "string" ? save.lastSettledRun : ""
    };
  }

  let state = readSave(initialSave);
  const settledRuns = new Set([state.lastSettledRun]);

  globalThis.addEventListener?.("storage", event => {
    if (storage && event.key === saveKey && event.storageArea === storage) {
      state = readSave(event.newValue);
      settledRuns.add(state.lastSettledRun);
    }
  });

  function commit(changes) {
    state = { ...state, ...changes };
    try {
      storage?.setItem(saveKey, JSON.stringify(state));
    } catch {
      // Keep the current session playable when the browser blocks persistence.
      storage = undefined;
    }
  }

  const ownedTier = id => state.tiers[id] ?? 0;
  const effect = id => upgrades.get(id).values[ownedTier(id)];
  const isUnlocked = weapon => state.unlocked.includes(weapon);
  const isMapCompleted = id => state.completedMaps.includes(id);

  function isMapUnlocked(id) {
    const map = maps.find(entry => entry.id === id);
    return Boolean(map && (!map.requires || isMapCompleted(map.requires) || isMapCompleted(id)));
  }

  function completeMap(id) {
    if (!isMapUnlocked(id)) return false;
    if (!isMapCompleted(id)) commit({ completedMaps: [...state.completedMaps, id] });
    return true;
  }

  function stats(weapon = state.weapon) {
    const hook = { maxDepth: effect("line_depth"), capacity: effect("hook_capacity") };
    if (weapon === "shotgun") {
      const radius = effect("shotgun_spread");
      return { ...hook, damage: effect("shotgun_damage"), reload: effect("shotgun_reload"),
        ammo: effect("shotgun_capacity"), radius, spread: radius, interval: 0 };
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

  function buyDemoPack() {
    const wallet = state.wallet + demoPack.bucks;
    if (wallet > maxWallet) return reject("Your wallet is full.");
    commit({ wallet });
    return { ok: true, wallet };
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
    get wallet() { return state.wallet; },
    get weapon() { return state.weapon; },
    get tutorialSeen() { return state.tutorial.length === tutorialSteps.length; },
    get persistent() { return Boolean(storage); },
    hasTutorialStep: step => state.tutorial.includes(step),
    completeTutorial, isUnlocked, isMapCompleted, isMapUnlocked, completeMap, stats, shop, buy, equip, settle
  });
})();
