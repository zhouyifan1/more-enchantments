using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MoreEnchantments.Scripts.Data;
using STS2RitsuLib.Patching.Models;

namespace MoreEnchantments.Scripts.Patches;

/// <summary>
/// StretchPower 的格挡来源判断覆盖主槽与附加槽，避免漏算附加槽中具有 GainsBlock 的附魔。
/// </summary>
public class EnchantLimitGainsBlockPatch : IPatchMethod
{
    public static string PatchId => "enchant_limit_gains_block";

    public static string Description => "StretchPower 的 GainsBlock 判断覆盖全部附魔槽";

    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() =>
        [new(typeof(StretchPower), "GainsBlock")];

    public static void Postfix(CardModel card, ref bool __result)
    {
        try
        {
            if (!__result)
            {
                __result = EnchantLimitService.GetAllEnchantments(card).Any(e => e.GainsBlock);
            }
        }
        catch (Exception ex)
        {
            Entry.Logger.Error($"[EnchantLimitGainsBlockPatch] {ex}");
        }
    }
}
