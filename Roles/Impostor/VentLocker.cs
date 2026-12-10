using System.Collections.Generic;
using System.Linq;
using AmongUs.GameOptions;
using Hazel;

using TownOfHost.Roles.Core;
using TownOfHost.Roles.Core.Interfaces;
using UnityEngine;

namespace TownOfHost.Roles.Impostor;

public sealed class VentLocker : RoleBase, IImpostor, IDoubleTrigger, IUsePhantomButton
{
    public static readonly SimpleRoleInfo RoleInfo =
        SimpleRoleInfo.Create(
            typeof(VentLocker),
            player => new VentLocker(player),
            CustomRoles.VentLocker,
            () => RoleTypes.Phantom,
            CustomRoleTypes.Impostor,
            29500,
            SetupOptionItem,
            "Vl",
            OptionSort: (6, 18)
        );
    public VentLocker(PlayerControl player)
        : base(RoleInfo, player)
    {
        KillCooldown = OptionKillCooldown.GetFloat();
        Cooldown = OptionCooldown.GetFloat();
        Duration = OptionDuration.GetFloat();

        InVent = false;
        Target = null;
        VentLockers.Add(this);
    }
    public override void OnDestroy()
    {
        Target = null;
        VentLockers.Remove(this);
    }
    private static OptionItem OptionKillCooldown;  static float KillCooldown;
    private static OptionItem OptionCooldown; static float Cooldown;
    private static OptionItem OptionDuration; static float Duration;
    PlayerControl Target;
    bool InVent; //ベントに入れてるか
    static HashSet<VentLocker> VentLockers = new();
    public static bool IsTarget(PlayerControl player)
    {
        foreach (var locker in VentLockers)
        {
            if ((locker.Target?.PlayerId ?? 255) == player.PlayerId)
                return true;
        }
        return false;
    }
    bool IUsePhantomButton.IsPhantomRole => (InVent is false || Duration != 0f) && Target != null;
    private static void SetupOptionItem()
    {
        OptionKillCooldown = FloatOptionItem.Create(RoleInfo, 10, GeneralOption.KillCooldown, new(0f, 180f, 0.5f), 30f, false)
            .SetValueFormat(OptionFormat.Seconds);
        OptionCooldown = FloatOptionItem.Create(RoleInfo, 11, GeneralOption.Cooldown, new(0f, 180f, 0.5f), 30f, false)
            .SetValueFormat(OptionFormat.Seconds);
        OptionDuration = FloatOptionItem.Create(RoleInfo, 12, GeneralOption.Duration, new(0f, 180f, 0.5f), 30f, false)
            .SetValueFormat(OptionFormat.Seconds).SetZeroNotation(OptionZeroNotation.Infinity);
    }
    public override void ApplyGameOptions(IGameOptions opt)
    {
        AURoleOptions.PhantomCooldown = InVent ? Duration : Cooldown;
    }
    public float CalculateKillCooldown() => KillCooldown;
    public bool SingleAction(PlayerControl killer, PlayerControl target)
    {
        if (InVent) return false;
        SetTarget(target, false);
        return false;
    }
    public bool DoubleAction(PlayerControl killer, PlayerControl target) => true;
    // GetEnterblePos動かなくなったらコメント解除↓
    /*public override bool OnEnterVent(PlayerPhysics physics, int ventId)
    {
        _ = new LateTask(() =>
        {
            var enterble = Player.transform.position;
            var vent = ShipStatus.Instance.AllVents.FirstOrDefault(v => v.Id == ventId);

            Logger.Info($"enterble: {enterble}, transfrom: {vent?.transform.position}", "VentLocker_Debug");
            Logger.Info($"x:{vent?.transform.position.x - enterble.x}, y:{vent?.transform.position.y - enterble.y}", "VentLocker_Debug");
        }, 1f);
        return true;
    }*/
    public override void OnFixedUpdate(PlayerControl player)
    {
        if (Target == null) return;

        if (Target.IsAlive() is false)
        {
            SetTarget(null);
        }
        if (Target.inVent is false && InVent)
        {
            var vent = GetNearstVent(Target);
            if (vent is null) return;

            //わざわざSnapTo送らなくてもベントに近いから行けそうな気はする
            Target.RpcSnapToForced(vent.GetEnterblePos());
            Target.MyPhysics.RpcEnterVent(vent.Id);
        }
    }
    void SetTarget(PlayerControl target, bool? invent = null)
    {
        Target = target;
        invent ??= target != null;
        InVent = invent.Value;
        UtilsNotifyRoles.NotifyRoles(ForceLoop: true, SpecifySeer: Player);
        SendRPC();
    }
    void IUsePhantomButton.OnClick(ref bool AdjustKillCooldown, ref bool? ResetCooldown)
    {
        AdjustKillCooldown = true;
        ResetCooldown = false;

        if (InVent || Target is null) return;
        var vent = GetNearstVent(Player);
        if (vent is null) return;

        Target.RpcSnapToForced(vent.GetEnterblePos());
        Target.MyPhysics.RpcEnterVent(vent.Id);
        InVent = true;
        if (Duration != 0f)
        {
            Player.SyncSettings();
            Player.RpcResetAbilityCooldown();
            _ = new LateTask(() =>
            {
                if (Target is null) return;
                Target.MyPhysics.RpcBootFromVent(vent.Id);
                Target = null;
                InVent = false;
                SendRPC();
                Player.SyncSettings();
                Player.RpcResetAbilityCooldown();
            }, Duration);
        }
    }
    public override void OnReportDeadBody(PlayerControl reporter, NetworkedPlayerInfo target)
    {
        SetTarget(null);
    }
    Vent GetNearstVent(PlayerControl from = null)
    {
        from ??= Player;
        var ventList = ShipStatus.Instance.AllVents.OrderBy(vent => Vector2.Distance(from.GetTruePosition(), vent.transform.position));
        return ventList.FirstOrDefault();
    }
    void SendRPC()
    {
        using var sender = CreateSender();
        sender.Writer.Write(Target?.PlayerId ?? 255);
        sender.Writer.Write(InVent);
    }
    public override void ReceiveRPC(MessageReader reader)
    {
        var targetId = reader.ReadByte();
        if (targetId is 255)
        {
            Target = null;
        }
        else
        {
            Target = PlayerCatch.GetPlayerById(targetId);
        }
        InVent = reader.ReadBoolean();
    }
    public override string GetMark(PlayerControl seer, PlayerControl seen = null, bool isForMeeting = false)
    {
        seen ??= seer;
        if (Target is null || InVent || seen.PlayerId != Target.PlayerId) return "";
        return "<#ff1919>★</color>";
    }
}