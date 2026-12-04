# Balance & Pacing

Target: meaningful progress in the first minutes, mid-tier coops and automation around **10–15 min**, and a **first Prestige in about 20–30 min** of typical play.

## How it is measured

`PacingSimulator` (`Assets/Scripts/Progression/PacingSimulator.cs`) plays a fresh farm with the real game code at 10 ticks/s.

**How the bot buys:** every few seconds it buys the move with the best *time-to-afford + payback*. It considers chickens, coops, stages, managers, cartons, upgrades, and composite "chicken + the stage upgrades needed to move its eggs" moves. It also buys an affordable item if that item pays back before the ideal item could be afforded.

**Other behaviour:** it taps the busiest stage, delivers orders, and buys grain when it is cheap. It never watches ads and never spends Gems.

The bot plays close to optimally, so real players should land a few minutes *after* its numbers. The casual profile is the closest match to a typical player.

| Profile | Behaviour | Early Bird | Collector Mgr | Jumbo Speckled | Golden Crest | **First Prestige** |
|---|---|---|---|---|---|---|
| Active | 2 taps/s, decisions every 2 s | 5m37s | 10m25s | 14m19s | 17m10s | **17m40s** |
| Mixed | engaged 5 min, then checks every 20 s | 5m40s | 11m28s | 13m48s | 18m21s | **19m26s** |
| Idle | 3-min burst, then checks every 45 s | 6m46s | 13m31s | 18m01s | 21m46s | **23m09s** |
| Casual | checks once a minute, barely taps | 8m01s | 15m01s | 19m01s | 23m02s | **24m23s** |

Income grows roughly 2x every 2 minutes: about $4/s at 1 min, $50–100/s at 8 min, $500–800/s at 13 min, and $5–25K/s at Prestige.

**Later runs** (mixed bot that spends tokens on estates and the cheapest upgrades): 24m → 17m → 10m → 5.5m → 4m → 3m → about 2m. Ascension becomes possible at about the 15th Prestige (6 required + 1,500 lifetime tokens), roughly 85 minutes of total play.

Lifetime tokens keep growing but slow down: from run 25 to run 32 the per-run growth falls from x2.0 to x1.3. The test `Income_Prestige_Upgrades_Stack_Additively_So_Tokens_Cannot_Snowball` guards this.

The EditMode test `PacingTests.First_Prestige_Lands_In_The_Target_Window` fails if Casual leaves 20–30 min or Active leaves 14–25 min.

## Key formulas

* Chicken cost: `base × growth^owned × ChickenCost`. Buying N uses the geometric series `BigDouble.GeometricSeriesCost`; MAX uses `BigDouble.MaxAffordable`.
* Breed output: `layRate × owned × 2^milestones × LayRate × (Well-Fed 1.5) × (boost 2)`. Milestones are at 25, 50, 100, 150, 200, 250, 300, 400, 500, 750 and 1000.
* Egg value: `eggValue × (1 + golden% × 9 + exotic% × 49)`. At the stall it is multiplied by `carton × EggValue × AllIncome`.
* Stage capacity: `base × 1.25^level × 2^(level/25)`. Upgrade cost: `base × 1.45^level`. Without a manager a stage runs at 50%.
* Flow = `min(lay, collect, pack, sell × eggsPerCarton)`, and income = `flow × saleValuePerEgg`.
* Prestige Tokens = `⌊10 × (runCash / $3M)^0.5 × TokenGain⌋`. Each lifetime token gives +2% All Income.
* Income Prestige upgrades (Heirloom Recipes, Golden Feed, the three line upgrades, Orchard Market) stack **additively**: level L gives `1 + L × bonus`, e.g. +50% Egg Value per level.
* Ascension Shards = `⌊3 × (lifetimeTokens / 1500)^0.5 × ShardGain⌋`. Each lifetime shard gives +10% All Income.

## Tuning knobs (in order of impact)

1. `BalanceConfig.prestigeThreshold` ($3M) shifts the first Prestige directly; doubling it adds about 2 minutes.
2. Breed `chickenCostGrowth` (1.13–1.17) and `eggValue` set each tier's payback. Keep a new tier's first chicken at a 30–60 s payback.
3. Breed `coopUnlockCost` sets *when* each tier arrives: Early Bird $600, Jumbo $20K, Golden $400K, Phoenix $4M.
4. Stage `upgradeCostGrowth` (1.45) and `managerCost` ($2.5K / $15K / $60K) set how much the egg line taxes growth and when automation lands.
5. `prestigeTokenScale` and `incomeBonusPerLifetimeToken` set how much faster later runs become.

After any change, run **Golden Coop → Run Pacing Report** and the EditMode tests.

## Design notes from calibration

* **Stage capacities are staggered on purpose.** In an earlier tune all three stages started at the same throughput, so upgrading any single stage changed nothing, which is a frustrating dead end for players. Capacities now differ, and the Farm tab always names the current bottleneck.
* **Tier values were cut.** Early Bird originally paid back in about 15 s and Jumbo eggs were worth $45. The result was about 40x growth every 2 minutes and a first Prestige at about 6 minutes.
* **Taps were cut.** Tap strength is 1 s of full stage capacity. At 2 s, a fast tapper got roughly 8x throughput.
* **Income Prestige upgrades stack additively.** At first they multiplied per level (x1.5 Egg Value per level) while their token cost grew only x1.6 per level. Tokens scale with the square root of run cash, so each level paid for itself faster than it cost. From about run 14 this snowballed to 22K, then 4.4M, then 24.6B tokens per run. With linear stacking, income from upgrades grows with the logarithm of tokens spent, and the loop settles into slowing, roughly polynomial growth.
