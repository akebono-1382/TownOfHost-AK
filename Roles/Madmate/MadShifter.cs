using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AmongUs.GameOptions;
using TownOfHost.Roles.Core;
using TownOfHost.Roles.Core.Interfaces;

namespace TownOfHost.Roles.Madmate
{
    public sealed class MadShifter : RoleBase, IKiller, IKillFlashSeeable, IDeathReasonSeeable
    {
        public static readonly SimpleRoleInfo RoleInfo =
            SimpleRoleInfo.Create(
                typeof(MadShifter),
                player => new MadShifter(player),
                CustomRoles.MadShifter,
                () => RoleTypes.Shapeshifter,
                CustomRoleTypes.Madmate,
                29700,
                SetupOptionItem,
                "Ms",
                OptionSort: (2, 7),
                introSound: () => GetIntroSound(RoleTypes.Shapeshifter),
                from: From.SuperNewRoles
        );
        public MadShifter(PlayerControl player) : base(RoleInfo, player)
        {
            canSeeKillFlash = Options.MadmateCanSeeKillFlash.GetBool();
            canSeeDeathReason = Options.MadmateCanSeeDeathReason.GetBool();

            Cooldown = OptionCooldown.GetFloat();
            Duration = OptionDuration.GetFloat();
            CanUseVent = OptionCanUseVent.GetBool();
        }
        private static OptionItem OptionCooldown; static float Cooldown; //クールダウン
        private static OptionItem OptionDuration; static float Duration; //持続時間
        private static OptionItem OptionCanUseVent; static bool CanUseVent; // ベントを使える
        static bool canSeeKillFlash;
        static bool canSeeDeathReason;
        private static void SetupOptionItem()
        {
            OptionCooldown = FloatOptionItem.Create(RoleInfo, 10, GeneralOption.Cooldown, OptionBaseCoolTime, 20f, false)
                .SetValueFormat(OptionFormat.Seconds);
            OptionDuration = FloatOptionItem.Create(RoleInfo, 11, GeneralOption.ShapeDuration, OptionBaseCoolTime, 0f, false)
                .SetValueFormat(OptionFormat.Seconds).SetZeroNotation(OptionZeroNotation.Infinity);
            OptionCanUseVent = BooleanOptionItem.Create(RoleInfo, 12, GeneralOption.CanVent, true, false);
        }
        public override void ApplyGameOptions(IGameOptions opt)
        {
            AURoleOptions.ShapeshifterCooldown = Cooldown;
            AURoleOptions.ShapeshifterDuration = Duration;
        }
        bool IKiller.CanKill { get; } = false;
        bool IKiller.CanUseSabotageButton() => false;
        bool IKiller.CanUseImpostorVentButton() => CanUseVent;
        public bool? CheckKillFlash(MurderInfo info) => canSeeKillFlash;
        public bool? CheckSeeDeathReason(PlayerControl seen) => canSeeDeathReason;
    }
}
