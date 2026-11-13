| 名称              | 效果                                                         | 限定卡牌       | 备注                                                         | 添加卡面描述 | 在卡面显示数值 |
| ----------------- | ------------------------------------------------------------ | -------------- | ------------------------------------------------------------ | ------------ | -------------- |
| 坚韧(Resilience)  | 获得保留，每被保留一次，格挡+Amount                          | 可获得格挡     | “被保留时”可参考遗物Bookmark                                 | 是           | 是             |
| 沉重(Heavy)       | 耗能+1，伤害翻倍                                             | 攻击卡         | 可参考附魔Instinct                                           | 否           | 否             |
| 粘手(Stick)       | 战斗中前Amount次被打出时回到手牌                             | 非能力卡       | “回到手牌”可参考卡牌particle_wall                            | 是           | 是             |
| 燃尽(Burnt out)   | 获得消耗，获得重放Amount                                     | 非能力，非消耗 |                                                              | 否           | 是             |
| 战术(Tactics)     | 下回合开始时获得Amount点费用                                 | 无限定         | 应使用状态energy_next_turn实现，参考卡牌charge_battery       | 是           | 是             |
| 反应(Reaction)    | 下回合开始时额外抽Amount张牌                                 | 无限定         | 应使用状态draw_cards_next_turn实现，参考卡牌 Predator        | 是           | 是             |
| 弱化(Weakening)   | 施加Amount层虚弱                                             | 攻击卡         |                                                              | 是           | 是             |
| 锯齿( Serrated)   | 施加Amount层易伤                                             | 攻击卡         |                                                              | 是           | 是             |
| 淬毒(Poisoned)    | 每造成1次伤害，施加Amount层中毒                              | 攻击卡         | 参考状态ENVENOM                                              | 是           | 是             |
| 血祭(Sacrifice)   | 失去Amount点生命，获得2*Amount点力量                         | 无限定         |                                                              | 是           | 是             |
| 诅咒(Cursed)      | 施加所造成伤害同等的灾厄                                     | 攻击卡         | 参考状态reaper_form                                          | 是           | 否             |
| 电动(Electric)    | 生成Amount个闪电充能球                                       | 无限定         | 参考卡牌Zap                                                  | 是           | 是             |
| 铸剑(Forge)       | 铸造Amount                                                   | 无限定         | 参考卡牌TheSmith                                             | 是           | 是             |
| 潘多拉(Pandora)   | 每当你抽到这张牌时，其变化并继承该附魔                       | 无限定         | ”抽到这张牌时“参考卡牌kingly_punch，“变化”参考卡牌entropy    | 是           | 否             |
| 丘比特(Cupid)     | 每当你抽到这张牌时，将所有具有“丘比特”附魔的牌放入你的手牌   | 无限定         | “放入手牌”参考卡牌 summon_forth                              | 是           | 否             |
| 超链接(HyperLink) | 当你打出有“超链接”附魔的卡牌时，打出所有位置的“超链接”附魔的卡牌 | 非能力卡       |                                                              | 是           | 否             |
| 滴答( TickTock)   | 当你打出有“滴答”附魔的卡牌时，为遗物“老旧的怀表”增加计数     | 无限定         |                                                              | 是           | 是             |
| 点金(Greedy)      | 伤害+3，获得消耗，造成未被格挡的攻击伤害时获得等量金币       | 攻击卡         | 保留类名 GreedyEnchantment 与既有 Entry ID；金币参考 PlayerCmd.GainGold | 是           | 否             |
| 回旋(FlyBack)     | 拥有此附魔的牌被打出后会在下回合返回你的手牌                 | 攻击卡         | 参考卡牌BOLAS                                                | 是           | 否             |
| 替死(substitute)  | 在你死亡时恢复25%血量，每次触发时随机移除一张拥有拥有该附魔的卡牌 | 非初始牌       | “复活”参考药水FAIRY_IN_A_BOTTLE                              | 否           | 否             |
| 瓶装(Bottled)     | 获得“固有”                                                   | 无限定         | 参考附魔 RoyallyApproved                                     | 否           | 否             |
| 催化(Catalyze)    | 卡牌效果后随机翻倍目标的一种减益；群体攻击对每个敌人分别随机 | 攻击牌         | 排除 ITemporaryPower；SetAmount 严格翻倍，不触发神器         | 是           | 否             |
| 部署(SetUp)       | 每场战斗开始时处于抽牌堆底部，每场战斗首次打出时费用为0      | 非X/特殊费用卡 | 沉底参考 Imbued；使用 UntilPlayed 费用修饰；附加槽由 M12 支持 | 否           | 否             |

注：

优先使用RitsuLib中功能实现，若其中功能无法实现再考虑查询源代码

sts2.dll反编译结果在D:\Program Files\Godot\WorkPlace\STS2-0.113.0\ 中

遗物、卡牌、附魔、事件等：D:\Program Files\Godot\WorkPlace\STS2-0.113.0\MegaCrit.Sts2.Core.Models.类型\，请按需查询，我的备注仅说明对应物品有类似词条，不保证可以套用在这里，若你有更好实现思路，按照你的来

效果描述请你润色后增加到本地化中，应当简约一些

附魔的图标请复制并重命名res://DefaultPics/icon64.png进行占位

可堆叠约定（IsStackable，功能块 E）：卡面显示层数角标（`ShowAmount => true`）的附魔必须可堆叠——基类 `MoreEnchantmentsEnchantmentBase` 已统一覆写 `IsStackable => ShowAmount`，新增附魔**无需**逐个覆写；特例（无层数但可堆叠 / 有层数但不可堆叠）在具体附魔类显式覆写 `IsStackable` 并在备注列说明。同卡重复附着同型时叠加层数（不占新槽位）；原版附魔由 `StackableEnchantmentPatch` 按同一规则统一放开（ShowAmount → 视为可堆叠）