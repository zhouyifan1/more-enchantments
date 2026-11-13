using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MoreEnchantments.Scripts.Data;
using STS2RitsuLib.Patching.Models;

namespace MoreEnchantments.Scripts.Patches;

/// <summary>
/// 功能块 E 首回合沉底（M12）：主槽读取 ShouldStartAtBottomOfDrawPile 时合并附加槽判定，
/// 避免依赖 CombatManager 编译器生成的抽牌谓词方法。
/// </summary>
public class EnchantLimitBottomOfDrawPilePatch : IPatchMethod
{
    [ThreadStatic]
    private static bool _isEvaluatingExtras;

    public static string PatchId => "enchant_limit_bottom_of_draw_pile";

    public static string Description => "首回合沉底覆盖主槽与附加槽附魔";

    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() =>
        [new(typeof(EnchantmentModel), nameof(EnchantmentModel.ShouldStartAtBottomOfDrawPile), MethodType.Getter)];

    public static void Postfix(EnchantmentModel __instance, ref bool __result)
    {
        try
        {
            if (!__result && __instance.HasCard && !_isEvaluatingExtras)
            {
                _isEvaluatingExtras = true;
                try
                {
                    __result = EnchantLimitService.GetExtraEnchantments(__instance.Card)
                        .Any(e => e.ShouldStartAtBottomOfDrawPile);
                }
                finally
                {
                    _isEvaluatingExtras = false;
                }
            }
        }
        catch (Exception ex)
        {
            Entry.Logger.Error($"[EnchantLimitBottomOfDrawPilePatch] {ex}");
        }
    }
}
