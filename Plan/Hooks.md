# Hooks 使用笔记 —— More Enchantments

> 本文档记录本 Mod 开发过程中**实际使用过**的游戏 Hook 与配套 API，供后续开发查阅与复用。
> **维护约定：每次开发新功能（附魔/遗物/事件/补丁等）时，把新用到的 Hook 补充进本文档。**
>
> - Hook 全量清单见反编译源码 `D:\Program Files\Godot\WorkPlace\STS2-0.115.0\MegaCrit.Sts2.Core.Models\AbstractModel.cs`（约 100+ 个 `public virtual` 方法）。
> - 附魔专属钩子见 `MegaCrit.Sts2.Core.Models\EnchantmentModel.cs`。
> - 触发顺序细节参考 skill 文档 `.agents/skills/sts2-ritsulib-modding/references/hook-order.md`。

---

## 0. Hook 触发机制基础（必读）

1. **Hook 来源**：所有模型（卡牌/附魔/遗物/能力……）的 Hook 都是 `AbstractModel` 的虚方法，直接 `override` 即可生效，无需手动注册。
2. **附魔的 Hook 生效条件**：`EnchantmentModel.ShouldReceiveCombatHooks => Card?.ShouldReceiveCombatHooks`，而卡牌侧为 `Pile?.IsCombatPile ?? false`——**附魔挂在的卡牌必须处于战斗牌堆（手牌/抽牌堆/弃牌堆/消耗堆/打出堆）中，Hook 才会触发**。
3. **战斗卡是牌组卡的克隆体**：战斗开始时 `Player.PopulateCombatState` 用 `CombatState.CloneCard(deckCard)` 生成克隆（`card.DeckVersion` 指回牌组卡）。推论：
   - **Per-combat 状态用普通字段即可**（如计数器）：牌组卡上的字段永远是初始值，克隆时通过浅拷贝带过去，每场战斗自动"归零"。本场战斗中对克隆体的修改（数值、关键词、费用）不会影响牌组。
   - 需要永久生效的修改必须显式作用于 `DeckVersion`。
4. **`OnEnchant` 的执行时机**（对实现"附魔时修改卡牌"至关重要）：
   - `CardCmd.Enchant<T>`（附魔时）→ `EnchantInternal` + `ModifyCard()` → 执行 `OnEnchant`；
   - **克隆时不重放** `OnEnchant`：`DeepCloneFields` 只克隆费用/关键词/动态变量等状态并 `EnchantInternal`（不调 `ModifyCard`）；
   - 降级（`DowngradeInternal`）与读档（`FromSerializable`）会先重置卡牌状态、再重放 `OnEnchant`——**不会重复叠加**。
   - 结论：`OnEnchant` 里可以安全地做"+1 费用"这类幂等性依赖单次执行的修改。
5. **多人注意**：任何带 `Player` 参数的 Hook 都要先判断 `player != Card.Owner`（或对应 Owner）再执行，参考原版遗物 `Bookmark`。

---

## 1. 已使用 Hook 总览

| Hook | 定义于 | 使用位置 | 用途 |
| --- | --- | --- | --- |
| `CanEnchantCardType(CardType)` | EnchantmentModel | Heavy/Stick/BurntOut/Weakening/Serrated/Poisoned/Cursed/Catalyze | 按卡牌类型限制附着 |
| `CanEnchant(CardModel)` | EnchantmentModel | Resilience/BurntOut/SetUp | 按卡牌属性限制附着 |
| `OnEnchant()` | EnchantmentModel | Resilience/Heavy/BurntOut/Bottled/SetUp | 附魔应用时修改卡牌（关键词/费用） |
| `OnPlay(choiceContext, cardPlay)` | EnchantmentModel | Tactics/Reaction/Weakening/Serrated/Sacrifice/Electric/Forge/Catalyze | 卡牌打出时触发 |
| `ShouldStartAtBottomOfDrawPile` | EnchantmentModel | SetUp | 战斗首回合抽牌前将卡牌移至抽牌堆底部 |
| `EnchantDamageMultiplicative(decimal, ValueProp)` | EnchantmentModel | Heavy | 伤害乘算修改 |
| `EnchantPlayCount(int)` | EnchantmentModel | BurntOut | 修改打出次数（重放） |
| `ShowAmount` / `HasExtraCardText` | EnchantmentModel | 全部 | 数值角标 / 追加卡牌文本开关 |
| `DisplayAmount` | EnchantmentModel | Stick | 角标显示值覆写（实时倒数剩余次数） |
| `ExtraHoverTips` | EnchantmentModel | Resilience/BurntOut/Weakening/Serrated/Tactics/Reaction/Poisoned/Sacrifice/Cursed/Electric/Forge/Bottled | 额外悬停提示 |
| `AfterFlush(choiceContext, player, flushed, retained)` | AbstractModel | Resilience | 回合结束弃牌/保留结算后 |
| `AfterCardDrawn(choiceContext, card, fromHandDraw)` | AbstractModel | Pandora/Cupid | 任意卡牌被抽到时（过滤 card == Card 即"抽到本卡"，参考卡牌 KinglyPunch） |
| `AfterCardPlayed(choiceContext, cardPlay)` | AbstractModel | Stick/HyperLink/TickTock/LilacAndHawthorn | 任意卡牌打出后（计数/连锁触发/每回合首次检测） |
| `BeforeCardPlayed(cardPlay)` | AbstractModel | SteelSwordAndSilverSword | 任意卡牌打出前（无 choiceContext；打出前附魔本次结算即生效，参考遗物 PaelsEye） |
| `AfterPlayerTurnStart(choiceContext, player)` | AbstractModel | LilacAndHawthorn/SteelSwordAndSilverSword | 玩家回合开始（遗物侧"每回合"标记/计数复位点，需过滤 player == Owner） |
| `AfterDamageGiven(choiceContext, dealer, result, props, target, cardSource)` | AbstractModel | Poisoned/Cursed/Greedy | 任意模型造成伤害后（按 cardSource 过滤本牌；点金用 result.UnblockedDamage 获得等量金币） |
| `EnchantDamageAdditive(decimal, ValueProp)` | EnchantmentModel | Greedy | 伤害加算修改（返回增量，默认 0） |
| `ShouldTakeExtraTurn(Player)` / `AfterTakingExtraTurn(Player)` | RelicModel | OldPocketWatch | 额外回合判定/结算（参考遗物 PaelsEye） |
| `ShouldDie(Creature)` / `ShouldDieLate(Creature)` / `AfterPreventingDeath(Creature)` | AbstractModel | Substitute | 死亡拦截与复活（原版两段式：先 ShouldDie 段〔瓶中精灵〕、后 ShouldDieLate 段〔蜥蜴尾巴〕） |
| `BeforeHandDraw(player, choiceContext, combatState)` | AbstractModel | FlyBack | 回合抽牌前（卡牌上回合打出过则回手，参考卡牌 Bolas） |
| `AfterPlayerTurnStart(choiceContext, player)` | AbstractModel | LilacAndHawthorn/SteelSwordAndSilverSword/FruitCake | 玩家回合抽牌结束后（CombatManager 回合流程：BeforeHandDraw → Draw → AfterPlayerTurnStart） |
| `BeforeCardRemoved(card)` | AbstractModel | JadePendant | 牌组卡牌移除前（牌组侧广播，遗物刷新失效显示用） |
| `ShowCounter` / `DisplayAmount` / `InvokeDisplayAmountChanged()` | RelicModel | OldPocketWatch | 遗物计数角标（参考遗物 HappyFlower） |
| `IsUsedUp` | RelicModel | MysteriousPotion | 遗物失效置灰（参考遗物 MawBank，配 [SavedProperty] 标记） |
| `ModifyCardPlayResultLocation(card, isAutoPlay, resources, location)` | AbstractModel | Stick | 改写卡牌打出后的去向 |
| `AfterObtained()` | RelicModel | 全部遗物 | 遗物拾起时触发（选牌附魔流程） |
| `HasUponPickupEffect` | RelicModel | 全部遗物 | 标记拾起即生效（驱动拾起提示 UI） |
| `MerchantCost` | RelicModel | ShopEnchantRelicBase/SmallWhetstone/HalfBowlWarPaint/LionSculpture | 商店售价定价覆写 |
| `IsAllowed(IRunState)` | EventModel | AncientTechnologyEvent | 事件出现条件（牌组 ≥1 张已附魔牌且 ≥1 张无附魔牌） |
| `GenerateInitialOptions()` / `SetEventFinished(LocString)` | EventModel | AncientTechnologyEvent | 初始页选项（条件性加入）/ 结束页 |

---

## 2. 附魔专属钩子（EnchantmentModel）

### `CanEnchantCardType(CardType cardType)`
按卡牌类型粗筛。默认 `true`。`CardType` 枚举：`None, Attack, Skill, Power, Status, Curse, Quest`（基类 `CanEnchant` 已排除 Status/Curse/Quest）。
- 本项目用法：攻击牌限定 `cardType == CardType.Attack`（Heavy/Weakening/Serrated）；非能力牌 `cardType != CardType.Power`（Stick/BurntOut——能力牌打出后离场，回手/重放无意义）。

### `CanEnchant(CardModel card)`
按卡牌属性细筛，**务必带上 `base.CanEnchant(card)`**（基类已处理：不可叠加附魔冲突、卡组中不可打出卡等）。
- 本项目用法：`card.GainsBlock && card.DynamicVars.ContainsKey("Block")`（Resilience，防无 Block 变量的卡崩溃）；`!card.Keywords.Contains(CardKeyword.Exhaust)`（BurntOut，已有消耗的卡排除）；SetUp 排除 X 能量、X 星辰与特殊负能量费用卡。`CanonicalStarCost = -1` 仅表示没有星辰费用，不得据此排除普通卡。

### `OnEnchant()`
附魔应用时调用一次，用于给卡牌做持久修改（本场克隆生命周期内）。
- 加关键词：`Card.AddKeyword(CardKeyword.Retain)`（原版 Steady 同款）、`Card.AddKeyword(CardKeyword.Exhaust)`；Bottled 添加 `CardKeyword.Innate`（参考 RoyallyApproved）。
- 改费用：`Card.EnergyCost.SetCustomBaseCost(Card.EnergyCost.GetWithModifiers(CostModifiers.None) + 1)`（Heavy）。X 耗能/特殊费用卡需先判 `!CostsX && Canonical >= 0`。
- 首次免费：SetUp 使用 `Card.EnergyCost.SetUntilPlayed(0)` 与 `Card.SetStarCostUntilPlayed(0)`；修饰随战斗克隆复制，在首次打出后由原生清理，无需自管计数。
- 时机细节见 §0.4；附魔被移除时**不会**自动回滚这些修改（原版惯例如此，规划中的"驱散"功能需注意）。

### `OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay)`
附魔卡牌被打出时调用（重放序列中每次打出都会触发）。`cardPlay` 可空。
- `cardPlay.Target`：单体目标（`Creature?`）；群体攻击卡为 `null`，全体敌人用 `Card.CombatState.HittableEnemies`（参考卡牌 SweepingBeam）。
- 施加能力：`await PowerCmd.Apply<WeakPower>(choiceContext, target, Amount, Card.Owner.Creature, Card)`（参考卡牌 Comet/BeamCell；另有 `IEnumerable<Creature>` 重载用于群体）。
- Catalyze 在卡牌效果后从目标现有减益中随机选取一种并严格翻倍；群体攻击逐敌人分别随机。候选排除 `ITemporaryPower`，使用 `SetAmount(Amount * 2)` 而非 `ModifyAmount`，避免被神器等施加修正拦截。

### `ShouldStartAtBottomOfDrawPile`
- SetUp 返回 `true`。原版 `CombatManager.SetupPlayerTurn` 只读取主槽；`EnchantLimitBottomOfDrawPilePatch`（M12，async transpiler）把读取扩展为主槽或任一附加槽请求沉底即生效。

### `EnchantDamageMultiplicative(decimal originalDamage, ValueProp props)`
伤害乘算因子，默认 `1m`。
- Heavy：`props.IsPoweredAttack() ? 2m : 1m`（与原版 Instinct 一致；`IsPoweredAttack` 排除非攻击/无力量加成的伤害）。
- 同族钩子：`EnchantDamageAdditive` / `EnchantBlockAdditive` / `EnchantBlockMultiplicative`（加性钩子返回**增量**，默认 0；点金 Greedy 用 `props.IsPoweredAttack() ? 3m : 0m` 做固定 +3）。

### `EnchantPlayCount(int originalPlayCount)`
修改打出次数，实现"重放"。卡牌最终打出次数 = `Enchantment.EnchantPlayCount(BaseReplayCount)`。
- BurntOut：`originalPlayCount + Amount`。参考原版 Glam（每场战斗限次，配 `_usedThisCombat` 字段 + `Status = Disabled`）与 Spiral（不限次）。
- 相关悬停提示：`HoverTipFactory.Static(StaticHoverTip.ReplayStatic)`（无数字）/ `ReplayDynamic`（带 DynamicVar 数字，Glam 用法）。

### 显示类属性
- `ShowAmount`：卡牌上是否显示 Amount 角标（Heavy 这类无数值的关掉）。
- `DisplayAmount`：角标显示值覆写。Stick 用 `Amount - _playsThisCombat` 让角标实时倒数剩余次数。
- `HasExtraCardText`：是否向卡牌描述追加 `.extraCardText` 本地化文本；`Status = Disabled` 时自动隐藏。
- `ExtraHoverTips`：额外悬停提示。关键词用 `HoverTipFactory.FromKeyword(CardKeyword.X)`，能力用 `HoverTipFactory.FromPower<XxxPower>()`。
- 本地化 `{Amount}` 占位符由 `EnchantmentModel` 自动注入，**不需要**为它声明 `CanonicalVars`。

### 卡面文本动态数值模式（运行时更新 `{占位符}`）
`DynamicExtraCardText`/`DynamicDescription` 注入 `{Amount}` 后还会执行 `DynamicVars.AddTo(...)`，因此**运行时修改附魔自己的 DynamicVar 即可让卡面文本实时变化**：
1. `CanonicalVars` 声明变量（如 `new IntVar("Returns", 1m)`），本地化写 `{Returns}`；
2. `OnEnchant()` 里把变量同步为初始值（`DynamicVars["Returns"].BaseValue = Amount`——此时 Amount 已被赋值；降级/读档重放 `OnEnchant` 也会自动复位）；
3. 战斗钩子中更新 `DynamicVars["Returns"].BaseValue`，卡牌下次重绘（回手/换堆等）即显示新值。
- Stick 用此模式实现"下{Returns}次打出时回到手牌"逐次递减。变量值随 `DeepCloneFields` 克隆传递，只影响战斗克隆体。
- 派生数值同理：Sacrifice 用 `IntVar("StrengthGain")` 在 `OnEnchant` 同步为 `2 * Amount`，卡面直接展示最终力量值（`{StrengthGain}`），效果结算时也读该变量，避免文本写 `{Amount}×2` 这类无法求值的表达式。

### 同一附魔按卡牌种类差异化（效果与卡面文本）

**效果侧（简单）**：附魔实例每张卡一份可变副本，钩子内直接分支 `Card.Type` / `Card.Keywords` / `Card.EnergyCost` 即可（`OnPlay`、`AfterCardPlayed`、`AfterDamageGiven` 等都拿得到 `Card`）。

**卡面文本侧（需要补丁，即"方案 B"，当前未启用——首个需求出现时按下述实现）**：
- 限制：`EnchantmentModel.ExtraCardText` 是 **private 非 virtual**（固定查 `{ID}.extraCardText` 单键），`DynamicExtraCardText` / `DynamicDescription` 也是**非 virtual**（卡面渲染入口在 `CardModel.cs:1143` 读 `Enchantment?.DynamicExtraCardText`）——无法用 override 换模板。
- 做法：Harmony patch `EnchantmentModel.DynamicExtraCardText` 的 getter（`ModPatchTarget` + `MethodType.Getter`），对本 Mod 附魔按 `Card?.Type` 返回不同本地化键（如 `{ID}.extraCardText.attack` / `.skill`），并照抄原版收尾三行保证占位符照常生效：
  ```csharp
  LocString text = new("enchantments", id.Entry + ".extraCardText." + suffix);
  text.Add("Amount", Amount);
  // 原版还会按 Card.TargetType 注入 "TargetType" 变量，需要时一并补上
  DynamicVars.AddTo(text);
  __result = text;   // getter 前缀替换返回值；Status == Disabled 时保持原版隐藏语义（返回 null）
  ```
- 悬停提示里的附魔说明（`DynamicDescription`）单一文本，同理可 patch 其 getter；选牌界面（遗物拾起）显示的也是它。
- 可条件化的 virtual 属性（无需补丁）：`HasExtraCardText` / `ShowAmount` / `DisplayAmount` / `ExtraHoverTips` 都可按 `Card?.Type` 返回不同值。
- 多附魔兼容：`EnchantLimitExtraCardTextPatch` 在附加槽上也是逐附魔读 `DynamicExtraCardText`，本补丁对附加槽同样生效。
- 轻量替代（备查，"方案 A"）：模板只写 `{EffectText}` 占位 + `StringVar`（原版类型）在 `OnEnchant` 里按类型填文本——无补丁但整条结构固定、子文本不能再嵌 `{Amount}`。需要整条结构/颜色差异时用方案 B。

---

## 3. 通用战斗钩子（AbstractModel，附魔可直接 override）

### `AfterFlush(PlayerChoiceContext, Player, IReadOnlyCollection<CardModel> flushedCards, IReadOnlyCollection<CardModel> retainedCards)`
回合结束弃牌/保留结算完成后调用。`retainedCards` 为被保留的卡牌集合——"被保留时"效果的正确挂点（参考原版遗物 Bookmark）。
- Resilience：`retainedCards.Contains(Card)` 则 `Card.DynamicVars` 的 Block 变量 `BaseValue += Amount`（成长仅作用于战斗克隆体，见 §0.3）。
- 多人需判 `player != Card.Owner`。

### `AfterCardPlayed(PlayerChoiceContext, CardPlay cardPlay)`
任意卡牌打出后触发（全模型广播），需自行过滤 `cardPlay.Card == Card`。
- Stick：每场战斗计数（`_playsThisCombat` 普通字段，克隆机制保证每场归零，见 §0.3），用尽后 `Status = EnchantmentStatus.Disabled`（图标置灰）。
- 同族钩子：`BeforeCardPlayed` / `AfterCardPlayedLate`。

### `AfterDamageGiven(PlayerChoiceContext, Creature? dealer, DamageResult result, ValueProp props, Creature target, CardModel? cardSource)`
任意模型造成伤害后触发（全模型广播）。附魔实现"这张牌造成伤害时……"效果的挂点，参考原版状态 EnvenomPower / ReaperFormPower。
- **必须过滤 `cardSource == Card`**：原版状态用 `dealer == Owner` 即可，但附魔挂在卡上时只要卡处于战斗牌堆就接收 Hook，不过滤会变成"持卡即生效"的全局光环。
- Poisoned：再叠 `props.IsPoweredAttack() && result.UnblockedDamage > 0`，对 `target` 施加 `PoisonPower × Amount`（多段伤害逐段触发）。
- Cursed：用 `result.TotalDamage`（含格挡前的总伤害）作为灾厄施加量，参考 ReaperFormPower。
- `DamageResult` 在 `MegaCrit.Sts2.Core.Entities.Creatures` 命名空间。

### `AfterCardDrawn(PlayerChoiceContext, CardModel card, bool fromHandDraw)`
任意卡牌被抽到时触发（全模型广播），需自行过滤 `card == Card`（参考卡牌 KinglyPunch）。
- Pandora：抽到本卡时 `CardCmd.TransformToRandom(Card, Card.Owner.RunState.Rng.CombatCardSelection)`（参考 EntropyPower），再对 `result.cardAdded` 用 `CardCmd.Enchant<T>` 继承附魔。注意 `CardCmd.Enchant` 在 `CanEnchant` 失败时**抛异常**，需先防御性检查；变化只作用于战斗克隆体（§0.3），牌组原卡不受影响。
- Cupid：抽到本卡时把 `Owner.PlayerCombatState.AllCards` 中所有带同型附魔的牌 `CardPileCmd.Add(cards, PileType.Hand)` 移入手牌（参考 SummonForth，过滤 `Pile == null || Pile.Type != Hand`）。**移入手牌不是抽牌，不会连锁触发** AfterCardDrawn。
- 多附魔兼容：检查"某卡是否带本附魔"须同时看主槽（`card.Enchantment is T`）与附加槽（`EnchantLimitService.GetExtraEnchantments(card)`，见 §7）。

### ~~`AfterPlayerTurnStart`~~ → 改用原版"下回合"状态（经验记录）
Tactics/Reaction 曾用 `OnPlay` 计数 + `AfterPlayerTurnStart` 自管结算，已重写为打出时施加原版状态：
`EnergyNextTurnPower`（参考卡牌 ChargeBattery）/ `DrawCardsNextTurnPower`（参考卡牌 Predator）。
**教训：游戏已有现成状态/机制时优先复用**——层数叠加、结算顺序、存档、UI 图标全部由原版处理，无需自管 per-combat 计数字段。

### `ModifyCardPlayResultLocation(CardModel card, bool isAutoPlay, ResourceInfo resources, CardLocation cardLocation)`
Modify 类钩子：改写卡牌打出后的去向，返回新位置。
- Stick：参照卡牌 ParticleWall 的做法，仅当 `cardLocation.pileType == PileType.Discard` 时改为 `PileType.Hand`（保留消耗等其他去向的语义）。
- `CardLocation` 是可变 struct，改 `pileType` 字段后返回。
- 同族 Modify 钩子还有 `ModifyDamageAdditive/Multiplicative`、`ModifyBlockXxx`、`ModifyHandDraw`、`ModifyEnergyGain` 等（完整见 AbstractModel.cs）。

---

## 4. 遗物相关（RelicModel / RitsuLib ModRelicTemplate）

### 注册与配置
- `[RegisterRelic(typeof(PoolType))]`：遗物必须进入遗物池。通用遗物用 `SharedRelicPool`；**角色限定遗物进角色专属池**（原版即如此，如 SneckoSkull 在 `SilentRelicPool`）：`IroncladRelicPool` / `SilentRelicPool` / `DefectRelicPool` / `NecrobinderRelicPool` / `RegentRelicPool`（命名空间 `MegaCrit.Sts2.Core.Models.RelicPools`）。
- `RelicRarity`：`Starter / Common / Uncommon / Rare / Shop / Event / Ancient`。
- `RelicAssetProfile(IconPath, IconOutlinePath, BigIconPath)`（RitsuLib 类型，`STS2RitsuLib.Scaffolding.Content`）：小图/轮廓 85x85、大图 256x256。本项目约定 `{类名}.png` + `{类名}Big.png`。
- 本地化 `relics.json`：`.title` / `.description` / `.flavor`（趣文）；动态变量照常 `{Var}` 占位。
- ⚠️ **RitsuLib 的 `ModRelicTemplate` 将 `ExtraHoverTips` 密封**：改用 `protected override IEnumerable<IHoverTip> AdditionalHoverTips` 追加悬停提示（另有 `RegisteredKeywordIds`、`IncludeEnergyHoverTip` 两个扩展点）。注意 `HoverTipFactory.FromEnchantment<T>(amount)` 与 `FromForge()` 返回的是 `IEnumerable<IHoverTip>` 集合，直接作为属性值返回即可。

### `AfterObtained()` + `HasUponPickupEffect`
拾起遗物时触发。`HasUponPickupEffect => true` 驱动原版拾起提示 UI。
- 本项目全部遗物共用基类 `EnchantOnPickupRelicBase<TEnchantment>`（`Scripts/Relics/`）：拾起时从牌组选牌附魔，具体遗物只需声明 `Rarity` / `MaxCards` / `EnchantAmount`。

### 「从牌组选牌并附魔」流程（参考原版遗物 GnarledHammer）
```csharp
CardSelectorPrefs prefs = new(CardSelectorPrefs.EnchantSelectionPrompt, 0, maxCards)
{
    Cancelable = false,
    RequireManualConfirmation = true
};
TEnchantment canonical = ModelDb.Enchantment<TEnchantment>();
foreach (CardModel card in await CardSelectCmd.FromDeckForEnchantment(Owner, canonical, amount, prefs))
{
    CardCmd.Enchant(canonical.ToMutable(), card, amount);  // 实例重载：CardCmd.Enchant(EnchantmentModel, CardModel, decimal)
    CardCmd.Preview(card);                                  // 展示被附魔后的卡牌预览
}
```
- `CardSelectCmd.FromDeckForEnchantment(player, enchantment, amount, prefs)`：选牌界面**自动按该附魔的 `CanEnchant` 过滤牌组**——所以遗物的卡牌类型限定（攻击牌/非能力牌/非消耗牌等）不需要额外代码，由附魔类自身保证。
- `CardSelectorPrefs(prompt, min, max)`：min=0 即"至多 N 张"。
- `HoverTipFactory.FromEnchantment<TEnchantment>(amount)`：在遗物悬停提示中展示附魔说明。

### 原版先古之民遗物池修改指导

> 给原版先古（捏奥/达弗/欧洛巴斯）的选项池加遗物的标准做法。实现集中在
> `Scripts/Data/AncientOptionRules.cs`（注入逻辑/兜底/共享助手）与
> `Scripts/Patches/AncientRelicPoolPatches.cs`（Harmony 补丁）。

**原版池结构（全部硬编码私有，无官方添加接口）**

| 先古 | 池 | 生成方式 |
| --- | --- | --- |
| 捏奥 Neow | 私有属性 `CurseOptions`（10）/ `PositiveOptions`（14）固定数组 | 诅咒池摇 1 + 正面池洗牌取 2；过 `IsAllowedAtNeow` |
| 达弗 Darv | 私有静态 `_validRelicSets`：11 组 `{Func<Player,bool> filter, RelicModel[] relics}`（私有嵌套 struct `ValidRelicSet`） | 每组 filter 通过则摇 1，洗牌取 3（或 2+尘封魔典） |
| 欧洛巴斯 Orobas | 私有属性 `OptionPool1/2/3` | 各池摇 1（池1 另有 1/3 概率换成海玻璃/棱彩宝石特殊项） |
| 诺奴佩普 Nonupeipe | 私有属性 `OptionPool`（9） | 洗牌取 3；香草条件项 BeautifulBracelet（牌组 Swift 可附魔 ≥4 才加入） |
| 坦克斯 Tanx | 私有属性 `BaseOptionPool`（9） | 洗牌取 3；香草条件项 TriBoomerang（牌组 Instinct 可附魔 ≥3 才加入） |

原版唯一相关扩展点是遗物侧 `RelicModel.IsAllowedAtNeow(Player)`（虚方法），只能过滤不能添加。

**注入方式（三个池对应各自的点）**

- **达弗 → 静态列表反射注入**（`AncientOptionRules.InjectDarvRelicSet`，由 `DarvRelicSetInjectionPatch` 在首次 `GenerateInitialOptions` 前懒触发）：反射取 `_validRelicSets`（`PrivateAccess.DeclaredField`），`Activator.CreateInstance` 构造私有 struct（其构造器是 public），`IList.Add` 追加。遗物存 **canonical 实例**（`ModelDb.Relic<T>()`，原生生成时自行 `ToMutable()`）；出场条件写进组的 filter。
  - ⚠️ 只能懒注入：读该静态字段会触发 Darv 静态构造（内部访问 ModelDb），mod 初始化时 ModelDb 未必就绪，且静态构造抛异常会让该类型**整进程不可用**。
- **捏奥/欧洛巴斯 → 私有池 getter postfix**（`ModPatchTarget` + `MethodType.Getter`，本项目补丁体系支持私有成员）：向 `__result` 数组追加选项（`AncientOptionRules.CreateRelicOption<TRelic>`）。getter 每次调用都重建数组，直接追加不会累积；出场条件在 postfix 内检查（`__instance.Owner` 拿牌组；**Owner 为 null 是图鉴/控制台展示路径，应无条件追加**保证图鉴归属可见）。
- 两条路径的好处：原生权重（`Rng.NextItem` 均权）、原生槽位数不变、`AllPossibleOptions` 自动覆盖（图鉴"先古"分类页与控制台 `ancient` 命令都读它）。

**构建选项**（`AncientOptionRules.CreateRelicOption<TRelic>`）：反射调用原生 `AncientEventModel.RelicOption(relic, "INITIAL")`，沿用新版的 Owner 赋值、textKey、本地化回退、获得遗物与 DONE 页流程，**无需给 ancients 表加键**。欧洛巴斯的 `OptionPool1` 在 0.113.0 返回 `List<EventOption>`，postfix 签名同步使用 `ref List<EventOption>`；达弗单独兜底注册也具备幂等保护。

**兜底**：Entry 中先古 patcher `PatchAll()` 失败 → `AncientOptionRules.RegisterFallback()` 改用 RitsuLib `RegisterAncientOption<TAncient>` 追加式注册（选项出现在列表末尾，权重靠工厂内 `ancient.Rng` 掷骰近似：命中率 ≈ 1/(池大小+1)）。兜底规则幂等且开 `SkipDuplicateTextKeys`；达弗注入运行期失败也会单独降级（`RegisterDarvFallback`）。

**添加新先古遗物的步骤**

1. 遗物类：`Rarity => RelicRarity.Ancient` + `[RegisterRelic(typeof(EventRelicPool))]`（原版先古/事件遗物同款池，不进抓袋）。
2. 选定目标先古与池；在 `AncientRelicPoolPatches.cs` 加 getter postfix（捏奥/欧洛巴斯式），或在 `InjectDarvRelicSet` 里加组（达弗式）。
3. 出场条件：牌组门槛用 `AncientOptionRules.CountEnchantable<TEnchantment>(owner, filter)`（忽略占用地评估可附魔）。
4. 在 `RegisterFallback` 里加同遗物的兜底规则（概率 ≈ 1/(池大小+1)）。
5. 本地化 relics.json 照常；图标 85/256 占位。


### 死亡拦截与复活机制（替死 Substitute）

- 死亡判定在 `CreatureCmd`：`Hook.ShouldDie(runState, combatState, creature, out preventer)` **两段式**——先全监听器轮 `ShouldDie`（药水「瓶中精灵」在此段）、再全轮 `ShouldDieLate`（遗物「蜥蜴尾巴」）；首个返回 false 者成为 `preventer` 阻止死亡，随后 `Hook.AfterPreventingDeath` 对 preventer 回调（**前提：preventer ∈ 当次 `IterateHookListeners(combatState)` 结果**——战斗克隆体上的附魔满足，附加槽由本 Mod 广播补丁纳入）。
- ⚠️ **监听器顺序**（`CombatState.IterateHookListeners`）：力量 → 遗物 → 药水 → 充能球 → 各牌堆卡牌（卡→苦难→附魔）。**药水先于卡牌附魔**——直接把 `ShouldDie` 写在附魔上会被瓶中精灵抢先消耗。要让附魔级替死先于药水，用 `SubstituteDeathPreventionPatch`（`Hook.ShouldDie` 前缀：自行扫描、以附魔实例为 preventer、`__result=false` 跳原版）。
- 移除卡牌：`CardPileCmd.RemoveFromCombat(clone)`（战斗内）+ `CardPileCmd.RemoveFromDeck(deckCard)`（牌组永久移除，含预览与历史）；战斗克隆体与牌组原件通过 `clone.DeckVersion == deckCard` 关联。

### 「打出前附着附魔」模式（钢剑与银剑）

- 挂点 `BeforeCardPlayed(CardPlay)`（无 choiceContext，参考遗物 PaelsEye）：附魔在卡牌结算前附着，**本次打出即生效**（锋利加伤进当次伤害计算、弱化经 OnPlay 分发进当次目标——多槽 OnPlay 分发补丁覆盖附加槽）。
- 作用于战斗克隆体（§0.3），不会污染牌组；重放序列每次打出都会触发计数与附着。
- 预判用 `ModelDb.Enchantment<T>().CanEnchant(card)`：多槽补丁（M1）已把 CanEnchant 扩展为全路由"能否附着"判定（含同型堆叠/免费槽/占用中立评估），**满槽或条件不满足时返回 false，跳过即可避免 CardCmd.Enchant 抛异常**。
- 遗物实例整局存在："每回合"状态用普通字段 + `AfterPlayerTurnStart` 复位（`player == Owner` 过滤）即可，无需 SavedProperty；跨战斗继承才需要（参考老旧的怀表）。

### 「遗物改写附魔行为」模式（银白金属 SilverMetal）

- 附魔侧实时判定：`OnEnchant` 里读 `Card.Owner?.Relics.OfType<TRelic>().Any()` 决定行为分支（如沉重的 +1/-1 耗能）。
- 存量修正：遗物 `AfterObtained` 遍历 `PileType.Deck.GetPile(Owner).Cards` 翻转已附魔卡（`EnchantLimitService.HasEnchantment<T>` 判持有，费用用 `SetCustomBaseCost(GetWithModifiers(CostModifiers.None) ± delta)`）。
- ⚠️ **读档顺序陷阱**：`Player.LoadInventory` 先 `PopulateDeck`（`CardModel.FromSerializable` 重置状态并重放附魔 `ModifyCard/OnEnchant`）后 `PopulateRelics`——**重放 OnEnchant 时遗物不在持有者身上**，且 `Card.Owner` 可能为 null。涉及"遗物在场与否"的附魔重放逻辑必须配一个 `Player.FromSerializable` postfix 做读档后统一修正（见 `SilverMetalLoadFixPatch`）。

### 遗物计数 / 失效 / 额外回合模式

- **计数器**（HappyFlower 模式）：`ShowCounter => true` + `DisplayAmount` 覆写 + `[SavedProperty] int Count`（setter 内 `AssertMutable()` + `InvokeDisplayAmountChanged()`）——遗物实例整局存在，SavedProperty 同时解决跨战斗与读档持久化。
- **失效**（MawBank 模式）：`IsUsedUp` 覆写 + SavedProperty 布尔，置位时 `Status = RelicStatus.Disabled`。
- **额外回合**（PaelsEye 模式）：`ShouldTakeExtraTurn(Player)` 返回 true → 回合结束插入额外回合 → `AfterTakingExtraTurn` 消费标记并 Flash。
- **扣最大生命**（LeafyPoultice 模式）：`CreatureCmd.LoseMaxHp(new ThrowingPlayerChoiceContext(), Owner.Creature, amount, cardSource: null)`。
- **选牌附加过滤**：`CardSelectCmd.FromDeckForEnchantment(player, enchantment, amount, additionalFilter, prefs)` 重载可在附魔 CanEnchant 之外叠加遗物侧条件（机器残片的费用≤2）。

### 神秘药剂的「下一次战斗外附魔层数翻倍」

`MysteriousPotionPatch`：`CardCmd.Enchant(EnchantmentModel, CardModel, decimal)` 前缀 `ref amount ×2`（与 EnchantLimitEnchantCommandPatch 同为前缀；OnEnchant/堆叠均按翻倍后执行）。生效后调遗物 `ConsumeDoubling()` 失效。
- **仅战斗外附魔参与**：前缀先判 `card.Pile?.Type == PileType.Deck`——战斗内的临时附魔（潘多拉继承、钢剑与银剑等）目标是战斗克隆体，直接跳过不消耗翻倍。
- ⚠️ **前缀执行顺序是关键**：EnchantLimitEnchantCommandPatch 在附加槽路径上**前缀阶段就按当前 amount 完成 Attach**——若它先执行，附加槽拿到的是未翻倍层数。故本补丁 Prefix 标 `[HarmonyPriority(Priority.First)]`（Harmony 2 优先级数值越小越先执行，默认 Normal=400），必须先于一切消费 amount 的前缀。
- 已知取舍：附魔抛异常时翻倍仍被消耗（正常途径不会触发）。

### 商店附魔遗物池（21 个遗物，见 Plan/Relics/ShopEnchantRelics.md）

- **中间基类 `ShopEnchantRelicBase<TEnchantment>`**（`Scripts/Relics/`）：在 `EnchantOnPickupRelicBase` 上统一覆写 `MerchantCost`——普通/罕见/稀有 → 75/125/175（低于原版 175/225/275）。个别遗物再覆写（如 LionSculpture 定价 225）。
- **随机升级模式**（SmallWhetstone/HalfBowlWarPaint，参考原版 Whetstone/WarPaint，不走附魔基类）：
  ```csharp
  foreach (CardModel item in PileType.Deck.GetPile(Owner).Cards
      .Where(c => c != null && c.Type == CardType.Attack && c.IsUpgradable)
      .ToList().StableShuffle(Owner.RunState.Rng.Niche)
      .Take(DynamicVars.Cards.IntValue))
      CardCmd.Upgrade(item);
  ```
  - `StableShuffle(Owner.RunState.Rng.Niche)`：扩展方法（`MegaCrit.Sts2.Core.Extensions`），用 Niche 随机流洗牌，不污染主随机数。
  - `c.IsUpgradable` 过滤不可升级卡；HalfBowlWarPaint 把 `CardType.Attack` 换成 `CardType.Skill`。

---

## 4.5 事件（EventModel / RitsuLib ModEventTemplate）

首个实现：`Scripts/Events/AncientTechnologyEvent.cs`（设计文档 `Plan/Events/AncientTechnologyEvent.md`）。

- **注册**：`[RegisterActEvent(typeof(Glory))]` 章节限定（`MegaCrit.Sts2.Core.Models.Acts`）；通用事件用 `[RegisterSharedEvent]` + 重写 `IsAllowed`。立绘走 `EventAssetProfile(InitialPortraitPath: ...)`。
- **页面/选项**：`GenerateInitialOptions()` 返回初始页选项；选项回调里 `SetEventFinished(PageDescription("XXX_END"))` 结束。`InitialOptionKey("KEY")` / `PageDescription("PAGE")` 由模板生成 `{Entry}.pages.{页}.options.{KEY}` / `{Entry}.pages.{页}.description` 本地化键。条件性选项（如持有某遗物才出现）直接在 `GenerateInitialOptions` 里按 `Owner.Relics` 决定是否加入列表。
- **自定义过滤选牌**：`CardSelectCmd.FromDeckGeneric(player, new CardSelectorPrefs(prompt, min, max), filter)`——filter 用 `EnchantLimitService.GetEnchantmentCount(card) > 0` 筛已附魔牌（`== 0` 筛无附魔牌）。`min == max` 且候选数 ≤ min 时自动全选不弹窗（只剩一个合法目标时复制直接结算）。自定义 prompt：`new LocString("events", $"{Id.Entry}.selectPrompt.{KEY}")`。
- **遗物替换**：`RelicCmd.Replace(original, replace)` = 原位 Remove + Obtain（栏位顺序保持，`AfterObtained` 正常触发——银白金属的费用翻转自动执行）。新遗物实例用 `ModelDb.Relic<T>().ToMutable()`。
- **附魔复制/翻倍**（`EnchantLimitService` 公开 API，`ExtraEnchantmentStore` 配套 `DetachAll`/`SyncAndRefresh`）：
  - `GetEnchantmentSnapshot(card)` → `EnchantmentSnapshot(ModelId, int Amount)` 列表（槽序，主槽在前），只读不移除；`RemoveAllEnchantments(card)` 是其移除版（先 `DetachAll` 附加槽再 `CardCmd.ClearEnchantment` 主槽，避免触发晋升），**不回滚 OnEnchant 修改**（§8 既有结论，移除后旧卡残留关键词/费用修改）。
  - `ApplyEnchantmentSnapshot(card, snapshot)`：逐条 `SaveUtil.EnchantmentOrDeprecated(id).ToMutable()` 重建实例，槽位满（且非同型堆叠）或 `EvaluateIgnoringOccupancy` 不兼容则丢弃，否则 `CardCmd.Enchant` 施加（"兼容则施加，反之不施加"）。
  - `DoubleEnchantmentAmounts(card)`：主槽+附加槽 `Amount ×2`（与原版同型堆叠语义一致——只改层数不重放 ModifyCard/OnEnchant；Stick 的 `{Returns}` 这类 OnEnchant 同步变量不会刷新，与原版堆叠同款取舍）。
  - ⚠️ 复制走 `CardCmd.Enchant`，会被 `MysteriousPotionPatch` 的"下一次附魔翻倍"前缀拦截（边缘交互，暂不处理）。
  - 已知边界：目标卡由玩家自由选（任意无附魔牌），若它对来源的全部附魔都不兼容（如无附魔牌只有技能牌而来源是"沉重"），复制结果为空——`ApplyEnchantmentSnapshot` 返回 0，事件照常结束。
  - 实机验证点：复制后来源牌附魔不变、目标牌只获得兼容附魔、读档后状态保持、翻倍后卡面角标更新。

---

## 5. 配套命令与工具 API

| API | 用途 | 使用位置 |
| --- | --- | --- |
| `PowerCmd.Apply<TPower>(choiceContext, target/IEnumerable<Creature>, amount, applier, cardSource)` | 施加能力层数 | Weakening/Serrated/Tactics/Reaction/Poisoned/Sacrifice/Cursed |
| `PowerModel.TypeForCurrentAmount` / `SetAmount(int)` | 识别当前减益并直接设置层数，自动刷新显示 | Catalyze |
| `CreatureCmd.Damage(choiceContext, target, amount, ValueProp.Unblockable \| Unpowered \| Move, cardSource, cardPlay)` | "失去生命"的标准实现（绕过格挡与力量，参考卡牌 Bloodletting） | Sacrifice |
| `OrbCmd.Channel<TOrb>(choiceContext, player)` | 生成充能球（参考卡牌 Zap） | Electric |
| `ForgeCmd.Forge(amount, player, source)` | 铸造（参考卡牌 TheSmith） | Forge |
| `Card.EnergyCost.SetCustomBaseCost(int)` / `GetWithModifiers(CostModifiers.None)` | 读/改卡牌基础费用 | Heavy |
| `Card.EnergyCost.SetUntilPlayed(0)` / `Card.SetStarCostUntilPlayed(0)` | 设置打出后自动清除的首次免费修饰 | SetUp |
| `Card.DynamicVars.TryGetValue("Block", out var)` / `ContainsKey` | 安全访问动态变量（`DynamicVarSet` 实现 `IReadOnlyDictionary`） | Resilience |
| `DynamicVar.BaseValue`（setter） | 修改数值变量基础值（自动刷新预览值） | Resilience/Stick |
| `EnchantmentStatus.Normal / Disabled` | 附魔状态：置灰图标、隐藏追加文本 | Stick（Glam 同用法） |
| `Card.CombatState.HittableEnemies` | 当前全体可攻击敌人 | Weakening/Serrated/Catalyze |
| `HoverTipFactory.FromKeyword / FromPower<T> / FromOrb<T> / FromForge() / Static(StaticHoverTip.X)` | 悬停提示工厂 | 各附魔 |
| `ModelDb.DebugEnchantments` | 全量附魔枚举（含 Mod 附魔；含 Deprecated/Mocks 占位类需排除） | RandomEnchantService（随机附魔权重表构建与候选筛选，方案见 Plan/RandomEnchantment.md） |
| `CardCmd.TransformToRandom(card, rng)` → `CardPileAddResult{success, cardAdded}` | 原牌堆原位随机变化（选项经稀有度/战斗可生成过滤，参考 EntropyPower） | Pandora |
| `CardPileCmd.Add(IEnumerable<CardModel>, PileType.Hand)` | 把任意牌堆的卡牌移入手牌（不算抽牌） | Cupid |
| `PlayerCombatState.AllCards` | 本场战斗玩家全部卡牌（跨牌堆，参考 SummonForth） | Cupid/HyperLink |
| `CardCmd.AutoPlay(choiceContext, card, null)` | 自动打出任意牌堆中的卡牌（单体目标自动随机选敌；参考 HellraiserPower/StampedePower） | HyperLink |
| `PlayerCmd.GainGold(decimal, Player)` | 获得金币 | Greedy（点金，按未被格挡伤害等量获得） |
| `CreatureCmd.LoseMaxHp(choiceContext, creature, amount, cardSource: null)` | 失去最大生命值（参考遗物 LeafyPoultice/SereTalon） | TouchOfMidas |
| `DamageResult.UnblockedDamage` | 该段未被格挡的伤害 | Greedy |
| `CardPileCmd.RemoveFromCombat(card)` / `RemoveFromDeck(card)` | 战斗内移除 / 牌组永久移除卡牌 | Substitute |
| `CombatManager.Instance.History.CardPlaysFinished` + `HappenedLastPlayerTurn(owner)` | "上回合打出过本卡"判定（参考卡牌 Bolas） | FlyBack |
| `RandomEnchantService.RollAndEnchant(card, amount, rng)` | 按权重表随机附魔（默认全附魔均匀，空候选返回 null） | FruitCake |
| `EnchantLimitService.GetAllEnchantments(card)` | 主槽+附加槽全部附魔枚举 | SubstituteDeathPreventionPatch |

---

## 6. 商店扩展（功能块 C：商店附魔遗物专属栏位）

实现文件：`Scripts/Patches/ShopInventoryPatch.cs`（数据侧）、`Scripts/Patches/ShopUiPatch.cs`（UI 侧）；遗物池 `Scripts/Relics/ShopEnchantRelicPool.cs`（`TypeListRelicPoolModel` + `[RegisterSharedRelicPool]`，遗物用 `[RegisterRelic(typeof(ShopEnchantRelicPool))]` 入池）。

### 遗物池机制结论（重要）

- **常规掉落抓袋 `RelicGrabBag.Populate` 只读 `SharedRelicPool` + 角色池**（`RelicGrabBag.cs`），自定义共享池遗物天然不进战斗掉落/宝箱/原生商店栏位——"商店专属"无需额外屏蔽。
- 原版单局去重靠抓袋"抽取即移除"（`RelicFactory.PullNext*` + `RelicCmd.Obtain` 二次移除）；绕开抓袋、每次 `ToMutable()` 新实例即可**单局重复获得**同一遗物。
- `RelicModel.Pool` 是反向查找 `ModelDb.AllRelicPools`（硬编码列表，RitsuLib `AllRelicPoolsPatch` 追加 Mod 池）——自定义池必须走 `[RegisterSharedRelicPool]`，否则访问 `Pool` 抛异常。
- 稀有度权重硬编码在 `RelicFactory.RollRarity(Rng)`：50% Common / 33% Uncommon / 17% Rare；商店遗物定价 `RelicModel.MerchantCost`（virtual）：Common 175 / Uncommon 225 / Rare 275 / Shop 200。

### 商店库存（MerchantInventory）

- 创建点：`MerchantRoom.EnterInternal` → `MerchantInventory.CreateForNormalMerchant(Player)`（每玩家一份）。0.113.0 会在原生 `Setup()` 中为条目分配 `Id` 并订阅 `PurchaseCompleted → UpdateEntries`，随后才进入本 Mod postfix；旧 `AddRelicEntry` public API 已移除。本 Mod 改为向私有 `_relicEntries` 追加，并逐条分配唯一 `Id`、订阅同一个私有 `UpdateEntries`，保证购买与全店刷新完整。
- `MerchantRelicEntry(RelicModel, Player)` 构造器直接售卖指定遗物：不查重、不碰抓袋；`CalcCost` 用 `PlayerRng.Shops` 浮动 ±15%；购买后默认 `ClearAfterPurchase`（栏位隐藏、不补货）。
- **存档兼容**：商店库存不序列化，读档后重进房间重新生成；存档发生在进房间前且 `PlayerRng.Shops` 已序列化——postfix 中全部随机走 `PlayerRng.Shops` 即确定性重放，栏位读档前后一致，多人各端一致。
- **补货（RestockAfterPurchase）**：「送货员」(TheCourier，`ShouldRefillMerchantEntry => true`) 使任意商店条目售出后补货；原生 `MerchantRelicEntry.RestockAfterPurchase` 固定从原版抓袋抽取（`FillSlot(RollRarity, 在架黑名单)`）。`MerchantRelicEntry` 是 sealed 无法继承覆写——本 Mod 用 prefix 补丁（`ShopRelicRestockPatch`）拦截"售出遗物属于本池"的情况改从本池补货：复刻原生 `SetModel` 流程时，`Model` 私有 setter 与基类 `_player` 字段用 RitsuLib `PrivateAccess.DeclaredField/Field`（背字段名 `<Model>k__BackingField`）访问，`CalcCost()` 为 public 可直接调；本池无货可补时置 `Model = null` 按售罄隐藏。UI 刷新无需额外事件：`PurchaseCompleted → NMerchantRelic.OnSuccessfulPurchase → UpdateVisual` 会检测 Model 变更重建图标。

### 商店 UI（NMerchantInventory）

- `NMerchantInventory.Initialize(inventory, dialogue)` 按索引把 `RelicEntries[k]` 绑定到 `%Relics` 容器第 k 个 `NMerchantRelic` 子节点，**栏位数由场景预置子节点数决定**（原版 3 个；条目多于节点会 `GetChild(k)` 越界）。本 Mod 在 Initialize 的 prefix 按"条目数 - 节点数"补齐节点，绑定/购买/售出隐藏（`UpdateVisual`：`Model == null` → 隐藏栏位）全走原生路径。
- 栏位坐标烘焙在 `merchant_room.tscn`（C# 不可见）：新行位置从现有栏位 GlobalPosition 推算（新行 Y = 药水行 Y + 行距，X 与遗物行对齐）；货架开/关动画只是 `%SlotsContainer` 的 y 在 80/-1000 间 Tween。
- 复制栏位节点三级兜底：`SceneFilePath` 实例化 → `Duplicate()`（Initialize 前 `_relicNode` 为 null，无悬空图标引用；Duplicate 重映射子树 Owner，唯一名可解析）→ 手工构建（子节点 `%Hitbox` NClickableControl / `%CostLabel` MegaLabel / `%RelicHolder` Control，`UniqueNameInOwner = true` + `Owner = 栏位根`，并 `Set("_iconSize", NRelic.IconSize.Large)`）。
- `GetAllSlots()` 自动纳入 `%Relics` 下所有 `NMerchantRelic`（焦点转移、默认焦点等）；0.113.0 原生 `UpdateNavigation` 支持行内循环与就近导航，本 Mod postfix 只修正新增独立行：行内左右循环、上方连接最近药水、下方自指。
- 栏位 `_Ready` 在 AddChild 时触发：`ConnectSignals()` 需要 `%Hitbox`；`NMerchantSlot.Initialize(NMerchantInventory)` 订阅 `Player.GoldChanged` 刷新价格颜色。

---

## 7. 附魔栏位上限（功能块 E：一卡多附魔）

实现文件：`Scripts/Data/EnchantLimitService.cs`（公开 API + RunSavedData）、`Scripts/Data/ExtraEnchantmentStore.cs`（附加槽存储/持久化）、`Scripts/Patches/EnchantmentLimitPatch.cs`（模型层补丁组）、`EnchantNumericFoldPatch.cs`（数值 fold transpiler）、`EnchantOnPlayDispatchPatch.cs`（OnPlay transpiler）、`EnchantmentBottomOfDrawPilePatch.cs`（M12 首回合沉底）、`EnchantLimitGainsBlockPatch.cs`（M14 格挡来源）、`EnchantmentLimitUiPatch.cs`（卡面多图标）。方案设计见 `Plan/EnchantmentLimit.md`。

### 核心架构

- **原版一卡一附魔是硬结构而非计数器**：`CardModel.Enchantment` 单属性；`EnchantmentModel.CanEnchant:261` 占槽拒绝；`CardCmd.Enchant:434` 异型抛异常。本 Mod 不改写单槽语义，把它当 0 号主槽，第 2~N 个附魔存 `ExtraEnchantmentStore`（ConditionalWeakTable）。不变式：附加槽非空 ⇒ 主槽非空（主槽被 `ClearEnchantment` 清除时首个附加槽晋升，只迁移引用不重放 ModifyCard）。
- **槽序 = 附着顺序**，所有分发（数值 fold/重放/OnPlay/钩子广播）按槽序折叠，存档/克隆/晋升保持顺序。
- **上限**：`EnchantLimitService.BaseLimit`（代码可改，默认 2）+ RunSavedData 按玩家存 `{Bonus, Peak}`（key `enchant_limit`，发布后勿改），`GetLimit = max(BaseLimit, Peak)`——局内只升不降，读档保持。

### 关键机制结论

- **手动附着路径**（绕开 CardCmd.Enchant）：`enchantment.ApplyInternal(card, amount)` + `enchantment.ModifyCard()` 均为 public；附魔的 `Card` 反引 setter 二次赋值抛异常（不可迁移），晋升/克隆时须先 `ClearInternal()`。
- **「忽略占用」评估**：暂时置空主槽背字段 `<Enchantment>k__BackingField`（PrivateAccess）后调真实 `CanEnchant`——派生类自定义条件走原始代码路径，结果精确；同型规则单独判（任一槽同型 → 仅 IsStackable 允许堆叠）。
- **数值链 fold（transpiler 替换调用点）**：`Hook.ModifyDamage/ModifyBlock`、`CardModel.GetEnchantedReplayCount`、6 个 DynamicVar 预览类中对 `EnchantmentModel.Enchant{Damage,Block}{Additive,Multiplicative}/EnchantPlayCount` 的 callvirt 被替换为静态 fold 助手（堆栈效果一致：实例作为 arg0）。加性 fold 返回总增量、乘性返回总因子、PlayCount 逐槽折叠——单点补丁即覆盖结算与卡面预览两条链。
- **OnPlay 分发（transpiler，MethodType.Async）**：async 方法的 MoveNext 中 `Enchantment.OnPlay` 调用处替换为 fold（先主槽后附加槽，含 `InvokeExecutionFinished`），时机与原生一致（卡效果后、Affliction/AfterCardPlayed 前，每 replay 一次）。
- **首回合沉底（M12，postfix）**：直接 patch `EnchantmentModel.ShouldStartAtBottomOfDrawPile` getter，主槽读取时合并附加槽判定，任一槽返回 true 即沉底。旧 transpiler 无法命中 `CombatManager` 编译器生成的抽牌谓词方法，已弃用。枚举附加槽时必须使用 `_isEvaluatingExtras` 重入保护，否则附加槽 getter 会再次进入 postfix 并形成无限递归。
- **格挡来源（M14，0.115，postfix）**：`StretchPower.GainsBlock` 原生只读取卡牌与主槽附魔的 `GainsBlock`，本 Mod 改为枚举主槽与全部附加槽，避免漏算附加槽中的 Adroit 等附魔。补丁目标是 `StretchPower` 而非附魔 getter，因此不会形成递归。
- **钩子广播**：`CombatState.IterateHookListeners` / `RunState.IterateHookListeners` postfix，在主槽附魔之后按槽序插入附加槽；资格过滤自管（`HasCard && !Card.HasBeenRemovedFromState && Owner.IsActiveForHooks`，与原生 `Contains` 同规则）。
- **持久化**：附加槽编码 `"CAT.ENTRY:Amount;..."` 存 `SavedAttachedState<CardModel, string>`（桥接 `SavedProperties`，JSON/联机二进制兼容；`ModelId.ToString()`="CAT.ENTRY"，`ModelId.Deserialize` 还原）。读档在 `CardModel.FromSerializable` postfix 恢复（`SaveUtil.EnchantmentOrDeprecated` + ApplyInternal + ModifyCard，在原版主槽与升级重放之后）；克隆在 `AbstractModel.MutableClone` postfix 迁移（ClonePreservingMutability + ApplyInternal，不重放 ModifyCard）。
- **UI 即时刷新**：`EnchantmentChanged` 事件无法外部触发（event），用 PrivateAccess 读背字段委托直接 Invoke（等效原生 EnchantInternal 末尾）。
- **卡面多图标**：`NCard.UpdateEnchantmentVisuals`（private）postfix，Duplicate `%Enchantment` tab 后**挂为主槽 tab 的子节点、竖排在其下方**（跟随主槽显隐与星标上移；vfx 隐藏主槽时附加槽自动隐藏）。复制的 tab 共享 ShaderMaterial 须 `Material.Duplicate()` 独立化（置灰参数 h/s/v 为 NCard 私有静态 StringName，PrivateAccess 读取）；**复制模板优先选首个附加槽 tab，不能直接 Duplicate 挂了附加槽的主槽 tab**（会把既有附加槽一起复制进去造成嵌套重复图标）；附加槽 `StatusChanged` 自管订阅（原生 `_subscribedEnchantment` 单订阅会抛异常）；`OnReturnedFromPool`/`OnFreedToPool` 时销毁复制 tab 防对象池串卡。
- **已知裁剪**：`NDeckHistoryEntry`/`NCardEnchantVfx` 仍只显示主槽（显示层降级，逻辑不受影响）；`NEnchantPreview` 已由 `EnchantLimitPreviewPatch` 适配多槽（新附魔以附加槽附着到预览克隆）。
- **可堆叠放开**：`StackableEnchantmentPatch` 对 `EnchantmentModel.IsStackable` getter 做 postfix——`ShowAmount` 为 true 的附魔（含原版，sealed 不可覆写）统一视为可堆叠；本 Mod 附魔走基类覆写 `IsStackable => ShowAmount`（getter 不经过基类，不吃该补丁）。同型堆叠路由见 `EnchantLimitEnchantCommandPatch`（主槽同型走原生堆叠、附加槽同型走 `StackAmount`），同型永不占新槽。
- **菲涅耳透镜去重（堆叠放开的副作用修复）**：原版"掉落展示施加（`TryModifyCardRewardOptionsLate`/`ModifyMerchantCardCreationResults`）+ 入组施加（`TryModifyCardBeingAddedToDeck`）"两段式遗物，靠"同型非堆叠时 `CanEnchant` 拒绝"隐含去重；堆叠放开后会重复施加并叠层。`FresnelLensCompatPatch`（prefix）显式恢复：卡已有该附魔（任一槽位，`EnchantLimitService.HasSameTypeEnchantment`）时跳过入组钩子，未持有时走原生——展示与入组两个特性保留，最终只施加一次。同类原版遗物只此一个（蛋类遗物是升级非附魔，无此问题）。

### 上限提升的消费方

- 查询 API：`EnchantLimitService.HasEnchantment<T>(card)`（主槽+附加槽同型检查，Cupid/HyperLink/SilverMetal 使用）、`GetEnchantmentCount` / `HasFreeSlot` / `GetExtraEnchantments`。
- **遗物「神秘药剂」(MysteriousPotion)**：`AfterObtained` 调 `EnchantLimitService.AddBonus(Owner, 1)`（含 `Flash()` 反馈）。稀有度 `RelicRarity.Shop` + `SharedRelicPool`（原版 Brimstone 同款）——Shop 稀有度不在 `RelicFactory.RollRarity` 权重内，天然不进战斗抓袋，仅由商店售卖逻辑从共享池抽取；`MerchantCost` 默认 200 未覆写。上限提升随 `enchant_limit` RunSavedData 持久化，读档不丢失。

---

## 8. 遗留注意事项

- **商店栏位实机验证**：商店附魔遗物池已加入 21 个遗物（功能激活）；需实机检查：3 个栏位在药水下方、同店不重复、跨商店可重复、购买/售出隐藏正常、读档后栏位内容不变、75/125/175 定价生效。栏位坐标烘焙在 tscn 中，若新行超出屏幕需调整 `ShopUiSlotsPatch` 的行距推算。
- **附魔移除不回滚**：`ClearEnchantmentInternal` 只解除引用，`OnEnchant` 加的关键词/费用修改会残留。功能块 D（驱散之泉事件）实现移除时，需自行 `RemoveKeyword` / 重置费用（参考 `CardModel.DowngradeInternal` 的重置+重放模式）。
- **Stick 与重放的交互**：重放序列中每次打出都会计数，次数用尽后当次序列的后续打出不再回手（符合"前 Amount 次"语义）。
- **Weakening/Serrated 与自指目标**：攻击牌目标默认为敌人；若未来出现 `TargetType.Self` 的攻击牌，`cardPlay.Target` 可能是友方，届时需加目标阵营判断。
- **先古池注入的私有成员依赖**：`Darv._validRelicSets` / `Darv.ValidRelicSet` / `Neow.CurseOptions` / `Orobas.OptionPool1` / `Darv.GenerateInitialOptions` 均为私有成员，游戏版本更新后需回归验证（失败会自动降级为 RitsuLib 追加式注册，看日志中 `ancient` 相关 Error）。先古选项的实机验证点：三先古均出现本 Mod 遗物选项、权重正常、达弗条件门槛生效、选择后获得遗物并进入 DONE 页、图鉴"先古"分类页归属正确。
