#!/usr/bin/env python3
"""Supplies balance simulation for the first ~6 km (DESIGN.md 4.2, 4.3, 6, 14.1).

Reads the real tuning numbers from C# code and .asset YAML in this repo and
records, for every number, the file:line it came from (--sources, and in the
JSON output). What no file decides -- how much of a region a player actually
explores, how often they walk into an enemy, how well they shoot -- lives in
the ARCHETYPES table below and is printed as MODEL assumptions; only a human
playtest can check those.

Run:  python Tools/balance/supplies.py [--seeds 800] [--set KEY=VALUE ...]
      [--json out.json] [--quiet]
"""
import argparse
import json
import math
import random
import re
import statistics
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
KINDS = ["Ammo", "Bandage", "Battery", "Stone", "Flare", "Chalk"]  # SupplyKind order


def _read(rel):
    p = ROOT / rel
    if not p.exists():
        return None, []
    return p, p.read_text(encoding="utf-8", errors="replace").splitlines()


class Nums:
    """Parsed tuning values with provenance: key -> (value, file, line)."""

    def __init__(self):
        self.v = {}
        self.src = {}

    def put(self, key, value, rel, lineno):
        self.v[key] = value
        self.src[key] = f"{rel}:{lineno}"

    def get(self, key, default=None):
        return self.v.get(key, default)

    def find(self, key, rel, pattern, cast=float, group=1, required=True):
        p, lines = _read(rel)
        if p is None:
            if required:
                raise SystemExit(f"missing file {rel}")
            return None
        rx = re.compile(pattern)
        for i, line in enumerate(lines, 1):
            m = rx.search(line)
            if m:
                self.put(key, cast(m.group(group)), rel, i)
                return self.v[key]
        if required:
            raise SystemExit(f"pattern not found for {key} in {rel}: {pattern}")
        return None

    def find_asset(self, key, rel, field, cast=float, required=True):
        return self.find(key, rel, rf"^\s*{re.escape(field)}:\s*(-?[\d.]+)\s*$",
                         cast=cast, required=required)


def parse_numbers():
    n = Nums()
    # --- Loot weights (SupplyKind order: Ammo, Bandage, Battery, Stone, Flare, Chalk)
    p, lines = _read("Assets/_Project/Scripts/Items/LootTable.cs")
    for i, line in enumerate(lines, 1):
        m = re.search(r"s_weights\s*=\s*\{([^}]+)\}", line)
        if m:
            w = [int(x) for x in m.group(1).split(",")]
            for kind, val in zip(KINDS, w):
                n.put(f"weights.{kind.lower()}", val,
                      "Assets/_Project/Scripts/Items/LootTable.cs", i)
            break
    # --- Supplies caps and pack sizes
    S = "Assets/_Project/Scripts/Items/Supplies.cs"
    n.find("max_stones", S, r"MaxStones\s*=\s*(\d+)", int)
    n.find("stones_per_find", S, r"StonesPerFind\s*=\s*(\d+)", int)
    n.find("max_flares", S, r"MaxFlares\s*=\s*(\d+)", int)
    n.find("chalk_per_stick", S, r"ChalkPerStick\s*=\s*(\d+)", int)
    n.find("max_chalk", S, r"MaxChalk\s*=\s*(\d+)", int)
    n.find("bandage_cap", S, r"Bandages < (\d+)", int)
    # bandage cap is written as literal 3 in Restore() too; Take() line is the source above
    n.find("ammo_pack", S, r"ammo\.AddReserve\((\d+)\)", int)
    n.find("ammo_reserve_cap", S, r"ammo\.Reserve <= (\d+)", int)
    n.find("bandage_heal", S, r"health\.Heal\(([\d.]+)f\)", float)
    n.find("chalk_take_slack", S, r"Chalk <= MaxChalk - (\d+)", int)
    # --- Flashlight battery
    F = "Assets/_Project/Scripts/Items/Flashlight.cs"
    n.find("cell_seconds", F, r"CellSeconds\s*=\s*(\d+)", float)
    n.find("battery_cap_cells", F, r"Remaining > (\d+) \* CellSeconds", float)
    # --- Pistol: asset wins over code defaults (asset is what Resources.Load returns)
    A = "Assets/_Project/Resources/Weapons/PistolConfig.asset"
    C = "Assets/_Project/Scripts/Weapons/PistolConfig.cs"
    PA = ROOT / A
    if PA.exists():
        n.find_asset("magazine_size", A, "_magazineSize", int)
        n.find_asset("starting_reserve", A, "_startingReserve", int)
        n.find_asset("pistol_min_damage", A, "_minDamage", float)
        n.find_asset("pistol_max_damage", A, "_maxDamage", float)
        n.find_asset("melee_damage", A, "_meleeDamage", float)
    else:
        n.find("magazine_size", C, r"_magazineSize\s*=\s*(\d+)", int)
        n.find("starting_reserve", C, r"_startingReserve\s*=\s*(\d+)", int)
        n.find("pistol_min_damage", C, r"_minDamage\s*=\s*([\d.]+)f", float)
        n.find("pistol_max_damage", C, r"_maxDamage\s*=\s*([\d.]+)f", float)
        n.find("melee_damage", C, r"_meleeDamage\s*=\s*([\d.]+)f", float)
    n.find("head_mult", "Assets/_Project/Scripts/Enemies/EnemyConfig.cs",
           r"_headMultiplier\s*=\s*([\d.]+)f", float)
    # --- Enemies: Lost & Hunter assets, Cultist runtime tuning
    EA = "Assets/_Project/Resources/Enemies/EnemyConfig.asset"
    HA = "Assets/_Project/Resources/Enemies/HunterConfig.asset"
    n.find_asset("lost_count", EA, "_count", int)
    n.find_asset("lost_health", EA, "_maxHealth", float)
    n.find_asset("hunter_count", HA, "_count", int)
    n.find_asset("hunter_health", HA, "_maxHealth", float)
    # attack damages: two EnemyAttackMove entries in each asset (min/max pairs in order)
    for tag, rel in (("lost", EA), ("hunter", HA)):
        p, lines = _read(rel)
        mins, maxs = [], []
        for i, line in enumerate(lines, 1):
            m = re.search(r"_minDamage:\s*([\d.]+)", line)
            if m:
                mins.append((float(m.group(1)), i))
            m = re.search(r"_maxDamage:\s*([\d.]+)", line)
            if m:
                maxs.append((float(m.group(1)), i))
        for j, ((lo, li), (hi, _)) in enumerate(zip(mins, maxs)):
            n.put(f"{tag}_attack{j}_min", lo, rel, li)
            n.put(f"{tag}_attack{j}_max", hi, rel, li)
    n.find("cultist_health", "Assets/_Project/Scripts/Cultists/CultistLook.cs",
           r"_maxHealth\\\":(\d+)", float)
    CR = "Assets/_Project/Scripts/Cultists/CultistRules.cs"
    n.find("cultist_min_group", CR, r"MinGroup\s*=\s*(\d+)", int)
    n.find("cultist_max_group", CR, r"MaxGroup\s*=\s*(\d+)", int)
    n.find("captured_ammo_fraction", CR, r"taken = \(loaded \+ reserve\) / (\d+)", int)
    # health strength scaling with region depth
    LP = "Assets/_Project/Scripts/Enemies/LostPopulation.cs"
    n.find("lost_target_cap", LP, r"Mathf\.Min\((\d+), baseline", int)
    n.find("strength_per_depth", LP, r"\* ([\d.]+)f;", float)
    n.find("strength_depth_cap", LP, r"Clamp\(depth, 0, (\d+)\) \* 0.03", int)
    # --- Player
    n.find("player_max_health", "Assets/_Project/Scripts/Player/PlayerHealthSettings.cs",
           r"_maxHealth\s*=\s*([\d.]+)f", float)
    PM = "Assets/_Project/Scripts/Player/PlayerMovementSettings.cs"
    n.find("walk_speed", PM, r"_walkSpeed\s*=\s*([\d.]+)f", float)
    n.find("sprint_speed", PM, r"_sprintSpeed\s*=\s*([\d.]+)f", float)
    n.find("sprint_duration", PM, r"_sprintDuration\s*=\s*([\d.]+)f", float)
    # --- Region generation
    RS = "Assets/_Project/Scripts/Maze/Generation/RegionSettings.cs"
    n.find("nodes_x", RS, r"_nodesX\s*=\s*(\d+)", int)
    n.find("min_chambers", RS, r"_minChambers\s*=\s*(\d+)", int)
    n.find("max_chambers", RS, r"_maxChambers\s*=\s*(\d+)", int)
    n.find("dead_end_removal", RS, r"_deadEndRemovalRatio\s*=\s*([\d.]+)f", float)
    n.find("enemy_spawn_count", RS, r"_enemySpawnCount\s*=\s*(\d+)", int)
    n.find("loot_dead_end_ratio", RS, r"_lootDeadEndRatio\s*=\s*([\d.]+)f", float)
    n.find("newest_pick_ratio", RS, r"_newestPickRatio\s*=\s*([\d.]+)f", float)
    MM = "Assets/_Project/Scripts/Maze/Generation/MazeMetrics.cs"
    n.find("cell_size", MM, r"CellSize\s*=\s*([\d.]+)f", float)
    n.find("wall_thickness", MM, r"WallThickness\s*=\s*([\d.]+)f", float)
    n.put("node_pitch", n.get("cell_size") + n.get("wall_thickness"),
          "Assets/_Project/Scripts/Maze/Generation/MazeMetrics.cs", 19)
    n.put("region_size_m", n.get("nodes_x") * n.get("node_pitch"),
          "Assets/_Project/Scripts/Maze/Generation/RegionSettings.cs", 17)
    n.find("max_hideouts", "Assets/_Project/Scripts/Maze/Generation/PopulationPlanner.cs",
           r"MaxHideouts\s*=\s*(\d+)", int)
    # chamber kinds cycle includes Camp (1 of 5 kinds)
    n.put("camp_chamber_share", 0.2,
          "Assets/_Project/Scripts/Maze/Generation/ChamberPlacer.cs", 21)
    # camp crate stacks: always one (line 465), plus a second with chance 0.5
    n.put("camp_stacks_base", 1, "Assets/_Project/Scripts/Maze/Decoration/Props/ChamberDresser.cs", 465)
    p, lines = _read("Assets/_Project/Scripts/Maze/Decoration/Props/ChamberDresser.cs")
    for i, line in enumerate(lines, 1):
        if "CrateStack();" in line and i > 460:
            n.put("camp_second_stack_chance", 0.5,
                  "Assets/_Project/Scripts/Maze/Decoration/Props/ChamberDresser.cs", i - 1)
            break
    # --- Trade
    TS = "Assets/_Project/Scripts/Trade/TraderSites.cs"
    n.find("trader_chance", TS, r"Chance\s*=\s*([\d.]+)f", float)
    TO = "Assets/_Project/Scripts/Trade/TradeOffers.cs"
    n.find("deals_per_trader", TO, r"DealsPerTrader\s*=\s*(\d+)", int)
    n.find("rounds_per_deal", TO, r"RoundsPerDeal\s*=\s*(\d+)", int)
    # --- Hideout rest, vignettes, bleeding, flare, day
    n.find("hideout_heal", "Assets/_Project/Scripts/Hideouts/HideoutRestRules.cs",
           r"HealAmount\s*=\s*([\d.]+)f", float)
    VF = "Assets/_Project/Scripts/Vignettes/VignetteField.cs"
    n.find("vignette_ammo_rounds", VF, r"AmmoRounds\s*=\s*(\d+)", int)
    n.find("vignette_ammo_cap", VF, r"AmmoCap\s*=\s*(\d+)", int)
    n.put("vignette_ammo_share", 0.2,
          "Assets/_Project/Scripts/Vignettes/VignetteCatalog.cs", 43)
    n.put("vignette_second_chance", 0.5,
          "Assets/_Project/Scripts/Vignettes/VignetteSites.cs", 24)
    BW = "Assets/_Project/Scripts/Combat/BloodWound.cs"
    n.find("clot_seconds", BW, r"ClotTime\s*=\s*([\d.]+)f", float)
    n.find("flare_burn_seconds", "Assets/_Project/Scripts/Items/FlareModel.cs",
           r"BurnSeconds\s*=\s*([\d.]+)f", float)
    n.find("day_length", "Assets/_Project/Scripts/Environment/DayCycle.cs",
           r"DefaultDayLengthSeconds\s*=\s*([\d.]+)f", float)
    n.find("max_enemies", "Assets/_Project/Scripts/Enemies/EnemyBootstrap.cs",
           r"MaxEnemies\s*=\s*(\d+)", int)
    # LandMap shares
    LM = "Assets/_Project/Scripts/Core/LandMap.cs"
    n.find("row1_overgrown_share", LM, r"RowOneOvergrownShare\s*=\s*([\d.]+)f", float)
    n.find("forest_marsh_share", LM, r"ForestMarshShare\s*=\s*([\d.]+)f", float)
    p, lines = _read(LM)
    for i, line in enumerate(lines, 1):
        for key, pat in [
            ("rows46_deadforest_share", r"roll < ([\d.]+)f \? LandKind\.DeadForest : LandKind\.HunterQuarter"),
            ("rows79_hunter_share", r"roll < ([\d.]+)f \? LandKind\.HunterQuarter : LandKind\.Popielisko"),
            ("rows1115_blade_share", r"roll < ([\d.]+)f\s*$"),
        ]:
            m = re.search(pat, line)
            if m and key not in n.v:
                try:
                    n.put(key, float(m.group(1)), LM, i)
                except ValueError:
                    pass
    # EnemySpotScale per land (default from LandProfile.cs)
    n.find("enemy_scale_default", "Assets/_Project/Scripts/Maze/Lands/LandProfile.cs",
           r"EnemySpotScale \{ get; set; \} = ([\d.]+)f", float)
    LP2 = "Assets/_Project/Scripts/Maze/Lands/LandProfiles.cs"
    p, lines = _read(LP2)
    bounds = []
    for i, line in enumerate(lines, 1):
        m = re.search(r"public static readonly LandProfile (\w+)", line)
        if m:
            bounds.append((i, m.group(1)))
    bounds.append((len(lines) + 1, "END"))
    for (start, name), (end, _) in zip(bounds, bounds[1:]):
        for i in range(start, end):
            m = re.search(r"EnemySpotScale\s*=\s*([\d.]+)f", lines[i - 1])
            if m:
                n.put(f"enemy_scale.{name.lower()}", float(m.group(1)), LP2, i)
                break
    # Cultist region chance by depth row
    for i, line in enumerate(_read(CR)[1], 1):
        m = re.search(r"depth == MinDepth \? ([\d.]+)f : depth == MinDepth \+ 1 \? ([\d.]+)f : ([\d.]+)f", line)
        if m:
            n.put("cultist_chance_row2", float(m.group(1)), CR, i)
            n.put("cultist_chance_row3", float(m.group(2)), CR, i)
            n.put("cultist_chance_row4p", float(m.group(3)), CR, i)
            break
    n.find("cultist_day_walker_share", CR, r"DayWalkerShare\s*=\s*([\d.]+)f", float)
    n.find("cultist_min_depth", CR, r"MinDepth\s*=\s*(\d+)", int)
    # darkness schedule breakpoints (time, darkness) from DayKey rows
    keys = []
    p, lines = _read("Assets/_Project/Scripts/Environment/DayCycle.cs")
    for i, line in enumerate(lines, 1):
        if "new DayKey(" in line:
            head = re.search(r"new DayKey\(([\d.]+)f,", line)
            tail = re.findall(r"(-?[\d.]+)f", line.split("),")[0])
            # trailing numeric fields: bright sun glow moon dark stars fog beacon exposure
            if head and len(tail) >= 9:
                keys.append((float(head.group(1)), float(tail[-5])))
    n.v["_darkness_keys"] = keys
    n.src["_darkness_keys"] = "Assets/_Project/Scripts/Environment/DayCycle.cs:56"
    # trade offer costs (TradeOffers.Fill formulas, depth = region row)
    n.put("trade_stone_base", 2, "Assets/_Project/Scripts/Trade/TradeOffers.cs", 59)
    n.put("trade_stone_per_depth_div", 3, "Assets/_Project/Scripts/Trade/TradeOffers.cs", 59)
    n.put("trade_flare_cost_deep", 2, "Assets/_Project/Scripts/Trade/TradeOffers.cs", 60)
    n.put("trade_flare_cost_deep_from", 6, "Assets/_Project/Scripts/Trade/TradeOffers.cs", 60)
    n.put("trade_chalk_base", 10, "Assets/_Project/Scripts/Trade/TradeOffers.cs", 61)
    n.put("trade_chalk_per_depth", 2, "Assets/_Project/Scripts/Trade/TradeOffers.cs", 61)
    return n


# ---------------------------------------------------------------------------
# MODEL assumptions (not in the game files; only a human playtest can check).
# Loot spots per region: a growing-tree maze on 64x64 nodes with
# newestPickRatio 0.85 (RegionSettings.cs:31) ends near ~780 dead ends before
# loops (offline estimate, AgentScripts/muse30/deadend_estimate.py); chambers
# take ~10% of nodes, loop carving keeps ~62% of dead ends
# (DeadEndRemovalRatio 0.35, RegionSettings.cs:37), loot takes 60% of those
# (RegionSettings.cs:45) minus hideout/enemy overlaps -> ~250 spots/region.
# ---------------------------------------------------------------------------
MODEL = {
    "loot_spots_region": 250.0,
    "route_detour": 1.75,        # walked path length / straight region depth
    "contact_rate": 0.16,        # contacts per enemy spawn spot on the route
    "start_day_t": 0.20,         # dawn, the game start (DayCycle.cs:60)
}

ARCHETYPES = {
    "careful": dict(
        visit_loot=0.10, visit_camp=0.70, visit_vignette=0.80, trader_use=0.85,
        stealth=0.45, gun_prob=0.35, flee_prob=0.85, hit_prob=0.72, head_prob=0.18,
        exposure=0.80, contacts_factor=0.65, noise_join=0.10, flare_prob=0.30,
        bandage_below=65, rest_below=70, rest_prob=0.80, hideout_pass=0.50,
        lamp_dark=0.55, speed=3.1, explore_seconds=16.0),
    "average": dict(
        visit_loot=0.06, visit_camp=0.50, visit_vignette=0.55, trader_use=0.60,
        stealth=0.25, gun_prob=0.60, flee_prob=0.80, hit_prob=0.55, head_prob=0.10,
        exposure=1.05, contacts_factor=1.00, noise_join=0.18, flare_prob=0.15,
        bandage_below=50, rest_below=60, rest_prob=0.50, hideout_pass=0.30,
        lamp_dark=0.30, speed=3.5, explore_seconds=12.0),
    "aggressive": dict(
        visit_loot=0.035, visit_camp=0.35, visit_vignette=0.35, trader_use=0.35,
        stealth=0.08, gun_prob=0.90, flee_prob=0.75, hit_prob=0.42, head_prob=0.06,
        exposure=1.35, contacts_factor=1.30, noise_join=0.30, flare_prob=0.20,
        bandage_below=35, rest_below=50, rest_prob=0.20, hideout_pass=0.15,
        lamp_dark=0.08, speed=4.3, explore_seconds=8.0),
}

LAND_SCALE_KEY = {
    "overgrown": "enemy_scale_default", "marsh": "enemy_scale_default",
    "deadforest": "enemy_scale.deadforest", "hunterquarter": "enemy_scale.hunterquarter",
    "popielisko": "enemy_scale.popielisko", "blademury": "enemy_scale.blademury",
    "glebia": "enemy_scale.glebia",
}
# MODEL: hunter share of contacts by land (hunters camp at fires in the loaded area)
HUNTER_SHARE = {"overgrown": 0.0, "marsh": 0.10, "deadforest": 0.25,
                "hunterquarter": 0.75, "popielisko": 0.30, "blademury": 0.20,
                "glebia": 0.40}


def poisson(rng, lam):
    if lam <= 0:
        return 0
    if lam > 30:  # normal approximation for the tails we never hit here
        return max(0, round(rng.gauss(lam, math.sqrt(lam))))
    L = math.exp(-lam)
    k, p = 0, 1.0
    while True:
        p *= rng.random()
        if p <= L:
            return k
        k += 1


def darkness_at(keys, t):
    t %= 1.0
    pts = keys + [(keys[0][0] + 1.0, keys[0][1])]
    for (t0, d0), (t1, d1) in zip(pts, pts[1:]):
        if t0 <= t <= t1:
            f = 0.0 if t1 == t0 else (t - t0) / (t1 - t0)
            return d0 + (d1 - d0) * f
    return pts[-1][1]


def land_dist(row, n):
    """(land, share) list for a region row, mirroring LandMap.Of probabilities."""
    if row <= 0:
        return [("overgrown", 1.0)]
    if row == 1:
        s = n.get("row1_overgrown_share", 0.25)
        return [("overgrown", s), ("marsh", 1 - s)]
    if row <= 3:
        s = n.get("forest_marsh_share", 0.3)
        return [("marsh", s), ("deadforest", 1 - s)]
    if row <= 6:
        s = n.get("rows46_deadforest_share", 0.22)
        return [("deadforest", s), ("hunterquarter", 1 - s)]
    if row <= 9:
        s = n.get("rows79_hunter_share", 0.25)
        return [("hunterquarter", s), ("popielisko", 1 - s)]
    if row == 10:
        return [("popielisko", 1 / 3), ("hunterquarter", 1 / 3), ("deadforest", 1 / 3)]
    # rows 11..15 (to ~6 km)
    s = n.get("rows1115_blade_share", 0.55)
    rest = (1 - s) / 3
    return [("blademury", s), ("popielisko", rest), ("hunterquarter", rest),
            ("deadforest", rest)]


def draw_land(rng, row, n):
    x = rng.random()
    acc = 0.0
    for land, share in land_dist(row, n):
        acc += share
        if x < acc:
            return land
    return land_dist(row, n)[-1][0]


class State:
    def __init__(self, n, arch_name, arch, model):
        self.n = n
        self.arch_name = arch_name
        self.arch = arch
        self.model = model
        self.hp = float(n.get("player_max_health", 100.0))
        self.max_hp = self.hp
        # loaded + reserve as one pool (reload is instant at this scale); the
        # magazine only gates the melee fallback timing, noted in the report.
        self.ammo = int(n.get("magazine_size", 8)) + int(n.get("starting_reserve", 8))
        self.bandages = 0
        self.battery = float(n.get("cell_seconds", 300.0))  # Remaining starts full cell
        self.stones = 0
        self.flares = 0
        self.chalk = 0
        self.time = 0.0
        self.day_t = model["start_day_t"]
        self.bleeding_until = -1.0
        self.last_capture = -1e9
        self.dead = False
        self.stats = dict(fights=0, survived=0, shots=0, hits_taken=0,
                          damage_taken=0.0, bandages_used=0, flares_used=0,
                          captures=0, dark_unlit=0.0, pickups=0)

    @property
    def bleeding(self):
        return self.time < self.bleeding_until

    def darkness(self):
        return darkness_at(self.n.v["_darkness_keys"], self.day_t)

    def advance(self, seconds):
        """Advance game time in chunks; drain the lamp per policy, count dark time."""
        left = float(seconds)
        day_len = self.n.get("day_length", 1800.0)
        cell = self.n.get("cell_seconds", 300.0)
        while left > 0:
            step = min(45.0, left)
            self.time += step
            self.day_t = (self.day_t + step / day_len) % 1.0
            dark = self.darkness()
            if dark >= self.arch["lamp_dark"]:
                if self.battery > 0:
                    self.battery = max(0.0, self.battery - step)
                elif dark >= 0.5:
                    self.stats["dark_unlit"] += step
            left -= step
        if self.battery > 2 * cell:  # cannot happen; cap enforced on pickup
            self.battery = 2 * cell

    def take(self, kind):
        """Mirror Supplies.Take() caps exactly. Returns True if it fit."""
        n = self.n
        if kind == "Ammo":
            # pool model: the game caps loose reserve at 14 (+2 a pack); the pool
            # (loaded+reserve) therefore caps at 14 + magazine_size.
            cap_pool = n.get("ammo_reserve_cap", 14) + n.get("magazine_size", 8)
            if self.ammo < cap_pool:
                self.ammo += int(n.get("ammo_pack", 2))
                return True
            return False
        if kind == "Bandage":
            if self.bandages < int(n.get("bandage_cap", 3)):
                self.bandages += 1
                return True
            return False
        if kind == "Battery":
            cell = float(n.get("cell_seconds", 300.0))
            if self.battery <= float(n.get("battery_cap_cells", 2)) * cell:
                self.battery += cell
                return True
            return False
        if kind == "Stone":
            if self.stones < int(n.get("max_stones", 6)):
                self.stones = min(int(n.get("max_stones", 6)),
                                   self.stones + int(n.get("stones_per_find", 2)))
                return True
            return False
        if kind == "Flare":
            if self.flares < int(n.get("max_flares", 3)):
                self.flares += 1
                return True
            return False
        if kind == "Chalk":
            if self.chalk <= int(n.get("max_chalk", 60)) - int(n.get("chalk_take_slack", 10)):
                self.chalk = min(int(n.get("max_chalk", 60)),
                                 self.chalk + int(n.get("chalk_per_stick", 25)))
                return True
            return False
        return False

    def bandage_if_needed(self, hard=False):
        n = self.n
        while self.bandages > 0 and self.hp < self.max_hp:
            want = self.hp < self.arch["bandage_below"] or hard
            if not want:
                break
            self.bandages -= 1
            self.stats["bandages_used"] += 1
            self.hp = min(self.max_hp, self.hp + float(n.get("bandage_heal", 40.0)))
            self.bleeding_until = -1.0
            self.advance(2.0)  # HoldDuration
            if self.hp >= self.arch["bandage_below"]:
                break

    def snapshot(self, depth_km):
        return dict(depth_km=depth_km, alive=not self.dead, ammo=self.ammo,
                    bandages=self.bandages, battery_min=self.battery / 60.0,
                    flares=self.flares, stones=self.stones, chalk=self.chalk,
                    hp=self.hp, time_h=self.time / 3600.0)


def enemy_attack_damage(rng, n, tag):
    a = rng.randrange(2)
    lo = n.get(f"{tag}_attack{a}_min", 12.0)
    hi = n.get(f"{tag}_attack{a}_max", 16.0 if a == 0 else 22.0)
    return rng.uniform(lo, hi)


def resolve_contact(rng, st, faction, row):
    """One contact (group). Mutates state; returns outcome string."""
    n, arch = st.n, st.arch
    tag = {"lost": "lost", "hunter": "hunter", "cultist": "lost"}[faction]
    base_hp = {"lost": n.get("lost_health", 100.0), "hunter": n.get("hunter_health", 110.0),
               "cultist": n.get("cultist_health", 95.0)}[faction]
    strength = 1.0 + min(row, int(n.get("strength_depth_cap", 8))) * float(n.get("strength_per_depth", 0.03))
    if faction == "lost":
        group = 1 + (1 if rng.random() < 0.15 else 0)
    elif faction == "hunter":
        group = 2
    else:
        span = 3 if row >= int(n.get("cultist_min_depth", 2)) + 2 else 2
        gsize = int(n.get("cultist_min_group", 3)) + rng.randrange(span)
        group = 3 if gsize >= 5 else 2  # ChasersFor()
    # flare first (Lost fear it; hunters are drawn to it instead)
    if st.flares > 0 and rng.random() < arch["flare_prob"]:
        st.flares -= 1
        st.stats["flares_used"] += 1
        st.advance(3.0)
        if faction == "lost" and rng.random() < 0.55:
            return "flare_avoided"
        if faction == "cultist" and rng.random() < 0.30:
            return "flare_avoided"
        if faction == "hunter" and rng.random() < 0.60:
            group += 1
    if rng.random() < arch["stealth"]:
        return "avoided"
    st.stats["fights"] += 1
    hp0 = st.hp
    unlit_dark = st.darkness() >= 0.5 and st.battery <= 0
    hit_mult = 0.65 if unlit_dark else 1.0
    if rng.random() >= arch["gun_prob"]:
        # flee: sprint 6 m/s vs chase 4.4 (Lost) / 5.0 (Hunter) / 4.0 (Cultist);
        # only the opening seconds in reach can land blows.
        esc = arch["flee_prob"] - (0.15 if faction == "hunter" else 0.0)
        base_lam = {"lost": 0.30, "hunter": 0.70, "cultist": 0.35}[faction]
        lam = base_lam * arch["exposure"] * (1 + 0.3 * (group - 1))
        for _ in range(poisson(rng, lam)):
            dmg = enemy_attack_damage(rng, n, tag)
            st.hp -= dmg
            st.stats["hits_taken"] += 1
            st.stats["damage_taken"] += dmg
        st.advance(6.0)
        if st.hp <= 0:
            st.dead = True
            return "died_fleeing"
        if rng.random() < esc:
            st.stats["survived"] += 1
            if st.hp < hp0:
                st.bleeding_until = st.time + float(n.get("clot_seconds", 360.0))
            return "fled"
        if faction == "cultist" and st.time - st.last_capture >= 300.0 and rng.random() < 0.35:
            return do_capture(rng, st)
        # cornered: desperate melee, heavy damage, then break away wounded
        lam = 1.2 * arch["exposure"] * group
        for _ in range(poisson(rng, lam)):
            dmg = enemy_attack_damage(rng, n, tag)
            st.hp -= dmg
            st.stats["hits_taken"] += 1
            st.stats["damage_taken"] += dmg
        st.advance(8.0)
        if st.hp <= 0:
            st.dead = True
            return "died_cornered"
        st.bleeding_until = st.time + float(n.get("clot_seconds", 360.0))
        st.stats["survived"] += 1
        return "cornered_escape"
    # gun fight, enemy by enemy; gunfire may draw one more
    queue = [base_hp * strength] * group
    lam_hits = 0.0
    joined = False
    idx = 0
    while idx < len(queue):
        ehp = queue[idx]
        idx += 1
        shots_here = 0
        while ehp > 0:
            if st.ammo <= 0:
                melee_hits = math.ceil(ehp / float(n.get("melee_damage", 25.0)))
                lam_hits += melee_hits * 0.35 * arch["exposure"]
                ehp = 0
                break
            st.ammo -= 1
            st.stats["shots"] += 1
            shots_here += 1
            if rng.random() < arch["hit_prob"] * hit_mult:
                dmg = rng.uniform(float(n.get("pistol_min_damage", 40.0)),
                                  float(n.get("pistol_max_damage", 55.0)))
                if rng.random() < arch["head_prob"]:
                    dmg *= float(n.get("head_mult", 3.0))
                ehp -= dmg
        # MODEL grounded in the swing cycle (~1.4 s: duration + cooldown in the
        # assets): while the player backpedals and fires, an enemy is in reach
        # only part of the fight, so landed blows stay well under one per enemy
        # for a mobile shooter; standing ground (exposure) raises it.
        lam_hits += shots_here * 0.07 * arch["exposure"] + 0.18 * arch["exposure"]
        if not joined and rng.random() < arch["noise_join"]:
            joined = True
            queue.append(base_hp * strength)
        if st.ammo <= 0 and idx < len(queue):
            # out of rounds with enemies left: melee through the rest at a price
            lam_hits += sum(math.ceil(h / float(n.get("melee_damage", 25.0))) for h in queue[idx:]) * 0.35 * arch["exposure"]
            break
    for _ in range(poisson(rng, lam_hits)):
        dmg = enemy_attack_damage(rng, n, tag)
        st.hp -= dmg
        st.stats["hits_taken"] += 1
        st.stats["damage_taken"] += dmg
    st.advance(4.0 + 1.5 * group)
    if st.hp <= 0:
        st.dead = True
        return "died_gunfight"
    if st.hp < hp0:
        st.bleeding_until = st.time + float(n.get("clot_seconds", 360.0))
    st.stats["survived"] += 1
    return "won_gunfight"


def do_capture(rng, st):
    # CultistRules.AmmoAfterCapture: floor(total/2) taken (pool approx: reserve first
    # changes nothing about the total kept); battery emptied; health unchanged.
    kept = st.ammo - st.ammo // 2
    st.ammo = kept
    st.battery = 0.0
    st.last_capture = st.time
    st.stats["captures"] += 1
    st.advance(6.0)
    st.stats["survived"] += 1
    return "captured"


def do_capture_or_fail(rng, st, faction):
    if faction == "cultist" and st.time - st.last_capture >= 300.0 and rng.random() < 0.25:
        return do_capture(rng, st)
    return "won_gunfight"


def loot_roll(rng, n):
    w = [float(n.get(f"weights.{k.lower()}", 0)) for k in KINDS]
    total = sum(w)
    x = rng.random() * total
    acc = 0.0
    for kind, weight in zip(KINDS, w):
        acc += weight
        if x < acc:
            return kind
    return "Stone"


def trader_deals(rng, st, row):
    n, arch = st.n, st.arch
    if row <= 0 or rng.random() >= float(n.get("trader_chance", 0.6)):
        return
    if rng.random() >= arch["trader_use"]:
        return
    deals = int(n.get("deals_per_trader", 3))
    stone_cost = min(int(n.get("max_stones", 6)),
                     int(n.get("trade_stone_base", 2)) + row // int(n.get("trade_stone_per_depth_div", 3)))
    flare_cost = int(n.get("trade_flare_cost_deep", 2)) if row >= int(n.get("trade_flare_cost_deep_from", 6)) \
        else 1
    chalk_cost = min(int(n.get("max_chalk", 60)),
                     int(n.get("trade_chalk_base", 10)) + int(n.get("trade_chalk_per_depth", 2)) * row)
    rounds = int(n.get("rounds_per_deal", 2))
    for _ in range(deals):
        if st.bandages < 2 and st.flares >= flare_cost + 1 and st.take("Bandage"):
            st.flares -= flare_cost
            continue
        if st.ammo < 6 and st.stones >= stone_cost + 2 and st.take("Ammo"):
            st.stones -= stone_cost
            continue
        if st.ammo < 4 and st.chalk >= chalk_cost + 10 and st.take("Ammo"):
            st.chalk -= chalk_cost
            continue
        break


def simulate_run(rng, n, arch_name, arch, model):
    st = State(n, arch_name, arch, model)
    region_m = float(n.get("region_size_m", 384.0))
    weights_total = sum(float(n.get(f"weights.{k.lower()}", 0)) for k in KINDS)
    snaps = []
    rows_total = int(math.ceil(6000.0 / region_m))  # rows 0..15 cover 6.14 km
    for row in range(rows_total):
        if st.dead:
            break
        land = draw_land(rng, row, n)
        scale = float(n.get(LAND_SCALE_KEY[land], 1.0))
        # --- travel the route (half before loot, half after: lamp drain timing)
        path_time = region_m * model["route_detour"] / arch["speed"]
        st.advance(path_time * 0.5)
        # --- loot spots visited (dead ends)
        visited = poisson(rng, model["loot_spots_region"] * arch["visit_loot"])
        for _ in range(visited):
            if st.take(loot_roll(rng, n)):
                st.stats["pickups"] += 1
        st.advance(visited * arch["explore_seconds"] * 0.5)
        # --- camp chambers: crate stacks are loot spots (one pickup per stack)
        chambers = (int(n.get("min_chambers", 18)) + int(n.get("max_chambers", 26))) / 2
        camps = poisson(rng, chambers * float(n.get("camp_chamber_share", 0.2)) * arch["visit_camp"])
        stacks = camps + sum(1 for _ in range(camps)
                              if rng.random() < float(n.get("camp_second_stack_chance", 0.5)))
        if row == 0 and rng.random() < 0.5:  # start chamber crate, DressStart
            stacks += 1
        for _ in range(stacks):
            if st.take(loot_roll(rng, n)):
                st.stats["pickups"] += 1
        st.advance(stacks * 6.0)
        # --- vignettes: 1 + Bern(second) sites; one kind in five carries +2 ammo
        vig = 1 + (1 if rng.random() < float(n.get("vignette_second_chance", 0.5)) else 0)
        if rng.random() < arch["visit_vignette"]:
            for _ in range(vig):
                if rng.random() < float(n.get("vignette_ammo_share", 0.2)):
                    cap_pool = int(n.get("vignette_ammo_cap", 14)) + int(n.get("magazine_size", 8))
                    if st.ammo < cap_pool:
                        st.ammo += int(n.get("vignette_ammo_rounds", 2))
        # --- trader
        trader_deals(rng, st, row)
        # --- hideout rest (once per visit: +18 HP and dawn, then a checkpoint)
        if rng.random() < arch["hideout_pass"] and st.hp < arch["rest_below"] \
                and rng.random() < arch["rest_prob"]:
            st.hp = min(st.max_hp, st.hp + float(n.get("hideout_heal", 18.0)))
            st.day_t = model["start_day_t"]
            st.advance(20.0)
        # --- contacts
        spots = int(round(float(n.get("enemy_spawn_count", 16)) * scale))
        lam = spots * model["contact_rate"] * arch["contacts_factor"]
        if st.bleeding:
            lam += 0.30  # MODEL: blood trail draws trackers (BloodWound, DESIGN 4.3)
        contacts = min(6, poisson(rng, lam))
        hunter_share = HUNTER_SHARE[land]
        for _ in range(contacts):
            if st.dead:
                break
            faction = "hunter" if rng.random() < hunter_share else "lost"
            resolve_contact(rng, st, faction, row)
            if not st.dead:
                st.bandage_if_needed()
        # --- cultist procession contact (rows >= MinDepth, mostly night)
        if not st.dead and row >= int(n.get("cultist_min_depth", 2)):
            ch = n.get("cultist_chance_row2", 0.5)
            if row == 3:
                ch = n.get("cultist_chance_row3", 0.6)
            elif row >= 4:
                ch = n.get("cultist_chance_row4p", 0.7)
            if rng.random() < float(ch):
                walks = st.darkness() >= 0.3 or rng.random() < float(n.get("cultist_day_walker_share", 0.15))
                if walks and rng.random() < 0.45 * arch["contacts_factor"]:
                    resolve_contact(rng, st, "cultist", row)
                    if not st.dead:
                        st.bandage_if_needed()
        st.advance(path_time * 0.5 + visited * arch["explore_seconds"] * 0.5)
        if not st.dead:
            st.bandage_if_needed()
        snaps.append(st.snapshot((row + 1) * region_m / 1000.0))
    return st, snaps


def aggregate(runs):
    """runs: list of (state, snaps). Returns per-km rows + summary."""
    out = []
    max_row = max((len(s) for _, s in runs), default=0)
    for km in range(1, 7):
        # first snapshot whose depth >= km
        vals = []
        alive = 0
        for st, snaps in runs:
            snap = next((s for s in snaps if s["depth_km"] >= km - 1e-9), None)
            if snap and snap["alive"]:
                alive += 1
                vals.append(snap)
        def med(key):
            return statistics.median([v[key] for v in vals]) if vals else float("nan")
        def frac0(pred):
            return (sum(1 for v in vals if pred(v)) / len(vals)) if vals else float("nan")
        out.append(dict(
            km=km, alive_pct=100.0 * alive / len(runs),
            ammo_med=med("ammo"), band_med=med("bandages"),
            batt_med=med("battery_min"), flare_med=med("flares"),
            hp_med=med("hp"), time_med=med("time_h"),
            p_no_ammo=frac0(lambda v: v["ammo"] <= 0),
            p_no_band=frac0(lambda v: v["bandages"] <= 0),
            p_no_batt=frac0(lambda v: v["battery_min"] <= 0.01),
            p_no_flare=frac0(lambda v: v["flares"] <= 0)))
    fights = sum(st.stats["fights"] for st, _ in runs)
    survived = sum(st.stats["survived"] for st, _ in runs)
    shots = sum(st.stats["shots"] for st, _ in runs)
    dmg = sum(st.stats["damage_taken"] for st, _ in runs)
    summary = dict(
        fights=fights, fight_survival=(survived / fights if fights else float("nan")),
        shots_per_run=shots / len(runs), dmg_per_run=dmg / len(runs),
        captures_per_run=sum(st.stats["captures"] for st, _ in runs) / len(runs),
        bandages_used_per_run=sum(st.stats["bandages_used"] for st, _ in runs) / len(runs),
        dark_unlit_min_per_run=sum(st.stats["dark_unlit"] for st, _ in runs) / len(runs) / 60.0,
        pickups_per_run=sum(st.stats["pickups"] for st, _ in runs) / len(runs))
    return out, summary


def fmt(x, nd=0):
    if x is None or (isinstance(x, float) and math.isnan(x)):
        return "—"
    return f"{x:.{nd}f}"


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--seeds", type=int, default=800)
    ap.add_argument("--base-seed", type=int, default=20261213)
    ap.add_argument("--set", action="append", default=[],
                    metavar="KEY=VALUE",
                    help="override a parsed number or MODEL/archetype field, e.g. "
                         "weights.ammo=24, loot_spots_region=380, average.hit_prob=0.6")
    ap.add_argument("--json", default=None)
    ap.add_argument("--quiet", action="store_true")
    args = ap.parse_args(argv)

    n = parse_numbers()
    model = dict(MODEL)
    archs = {k: dict(v) for k, v in ARCHETYPES.items()}
    overrides = []
    for item in args.set:
        key, _, raw = item.partition("=")
        try:
            val = float(raw)
            if val == int(val) and "." not in raw:
                val = int(val)
        except ValueError:
            raise SystemExit(f"bad --set value: {item}")
        if key in n.v:
            n.v[key] = val
            overrides.append((key, val))
        elif key in model:
            model[key] = float(val)
            overrides.append((key, val))
        elif "." in key:
            a, f = key.split(".", 1)
            if a in archs and f in archs[a]:
                archs[a][f] = float(val)
                overrides.append((key, val))
            else:
                raise SystemExit(f"unknown --set key: {key}")
        else:
            raise SystemExit(f"unknown --set key: {key}")

    results = {}
    all_runs = {}
    for ai, (name, arch) in enumerate(archs.items()):
        runs = []
        for i in range(args.seeds):
            rng = random.Random(args.base_seed + ai * 1000003 + i)
            runs.append(simulate_run(rng, n, name, arch, model))
        rows, summary = aggregate(runs)
        results[name] = dict(per_km=rows, summary=summary)
        all_runs[name] = runs
        if not args.quiet:
            print(f"\n### {name}  (seeds={args.seeds})")
            print("| km | żyje % | naboje med. | P(0 nab.) | bandaże med. | P(0 band.) "
                  "| bateria med. min | P(0 bat.) | flary med. | P(0 flar) | HP med. | czas med. h |")
            print("|---|---|---|---|---|---|---|---|---|---|---|---|")
            for r in rows:
                print(f"| {r['km']} | {fmt(r['alive_pct'],1)} | {fmt(r['ammo_med'])} | "
                      f"{fmt(100*r['p_no_ammo'],1)} | {fmt(r['band_med'])} | {fmt(100*r['p_no_band'],1)} | "
                      f"{fmt(r['batt_med'],1)} | {fmt(100*r['p_no_batt'],1)} | {fmt(r['flare_med'])} | "
                      f"{fmt(100*r['p_no_flare'],1)} | {fmt(r['hp_med'])} | {fmt(r['time_med'],2)} |")
            s = summary
            print(f"\nWalki/bieg: {s['fights']/args.seeds:.1f}; przeżycie walki: {fmt(100*s['fight_survival'],1)}%; "
                  f"strzały/bieg: {s['shots_per_run']:.1f}; obrażenia/bieg: {s['dmg_per_run']:.0f}; "
                  f"bandaże zużyte/bieg: {s['bandages_used_per_run']:.1f}; "
                  f"wzięcia żywcem/bieg: {s['captures_per_run']:.2f}; "
                  f"ciemność bez latarki/bieg: {s['dark_unlit_min_per_run']:.0f} min; "
                  f"zebrane pickupy/bieg: {s['pickups_per_run']:.0f}.")

    if not args.quiet:
        print("\n## Źródła liczb (plik:linia)")
        for key in sorted(n.v):
            if key.startswith("_"):
                continue
            print(f"- `{key}` = {n.v[key]}  ({n.src.get(key, '?')})")
        print(f"- `_darkness_keys` = {n.v.get('_darkness_keys')}  ({n.src.get('_darkness_keys', '?')})")
        print("\n## MODEL (założenia, nie z plików gry)")
        for k, v in model.items():
            print(f"- `{k}` = {v}")
        for name, arch in archs.items():
            print(f"- archetyp `{name}`: " + ", ".join(f"{k}={v}" for k, v in arch.items()))
        if overrides:
            print("\n## Nadpisania --set")
            for k, v in overrides:
                print(f"- `{k}` = {v}")

    if args.json:
        payload = dict(
            seeds=args.seeds, base_seed=args.base_seed,
            numbers={k: n.v[k] for k in n.v if not k.startswith("_")},
            sources=dict(n.src), model=model, archetypes=archs,
            overrides=overrides, results=results)
        Path(args.json).write_text(json.dumps(payload, indent=1, ensure_ascii=False),
                                   encoding="utf-8")
    return 0


if __name__ == "__main__":
    sys.exit(main())



