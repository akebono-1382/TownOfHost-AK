using System;
using System.Collections.Generic;
using System.Linq;

using TownOfHost.Roles.Core;
using TownOfHost.Roles.Core.Interfaces;
using TownOfHost.Attributes;

using AmongUs.GameOptions;
using UnityEngine;
using Hazel;

namespace TownOfHost.Roles.Impostor;
// メモ
// 発射されるのダミーにする
public sealed class Rocket : RoleBase, IImpostor, IUsePhantomButton
{
    public static readonly SimpleRoleInfo RoleInfo =
        SimpleRoleInfo.Create(
            typeof(Rocket),
            player => new Rocket(player),
            CustomRoles.Rocket,
            () => RoleTypes.Phantom,
            CustomRoleTypes.Impostor,
            29000,
            SetupOptionItem,
            "rkt",
            OptionSort: (4, 7),
            from: From.SuperNewRoles
        );
    public Rocket(PlayerControl player)
        : base(RoleInfo, player)
    {
        FirstCooldown = OptionFirstGrabCooldown.GetFloat();
        SecondCooldown = OptionSecondGrabCooldown.GetFloat();
        LaunchCooldown = OptionLaunchCooldown.GetFloat();

        GrabedCanKill = OptionGrabedCanKill.GetBool();
        LaunchAfterMeeting = OptionLaunchAfterMeeting.GetBool();

        GrabbedPlayers.Clear();
        SavedSpeeds.Clear();
        GrabWaits.Clear();
        Rockets.Add(this);
    }

    #region RPC
    enum RPC_Type
    {
        SyncGrabbedPlayers,
        SyncIgnore,
        AddstaticGrab,
        AddLaunched,
        AddWaits,
    }

    public override void ReceiveRPC(MessageReader reader)
    {
        var type = (RPC_Type)reader.ReadByte();
        switch (type)
        {
            case RPC_Type.SyncGrabbedPlayers:
                {
                    GrabbedPlayers.Clear();
                    var count = reader.ReadInt32();
                    for (int i = 0; i < count; i++)
                    {
                        GrabbedPlayers.Add(reader.ReadByte());
                    }
                }
                break;
            case RPC_Type.SyncIgnore:
                {
                    Ignore.Clear();
                    var count = reader.ReadInt32();
                    for (int i = 0; i < count; i++)
                    {
                        Ignore.Add(reader.ReadByte());
                    }
                }
                break;
            case RPC_Type.AddstaticGrab:
                {
                    var add = reader.ReadBoolean();
                    var id = reader.ReadByte();
                    if (add)
                    {
                        if (!StaticGrabbedPlayers.Contains(id)) StaticGrabbedPlayers.Add(id);
                    }
                    else
                    {
                        StaticGrabbedPlayers.Remove(id);
                    }
                }
                break;
            case RPC_Type.AddLaunched:
                {
                    var add = reader.ReadBoolean();
                    var id = reader.ReadByte();
                    if (add)
                    {
                        LaunchedPlayers[id] = LaunchTime;
                    }
                    else
                    {
                        LaunchedPlayers.Remove(id);
                    }
                }
                break;
            case RPC_Type.AddWaits:
                {
                    var add = reader.ReadBoolean();
                    var id = reader.ReadByte();
                    if (add)
                    {
                        Waits[id] = WaitTime;
                    }
                    else
                    {
                        Waits.Remove(id);
                    }
                }
                break;
        }
    }

    void SendRPC_GrabbedPlayers()
    {
        if (!AmongUsClient.Instance.AmHost) return;
        using var sender = CreateSender();
        sender.Writer.Write((byte)RPC_Type.SyncGrabbedPlayers);
        sender.Writer.Write(GrabbedPlayers.Count);
        for (int i = 0; i < GrabbedPlayers.Count; i++)
        {
            sender.Writer.Write(GrabbedPlayers[i]);
        }
    }
    void SendRPC_Ignore()
    {
        if (!AmongUsClient.Instance.AmHost) return;
        using var sender = CreateSender();
        sender.Writer.Write((byte)RPC_Type.SyncIgnore);
        sender.Writer.Write(Ignore.Count);
        for (int i = 0; i < Ignore.Count; i++)
        {
            sender.Writer.Write(Ignore[i]);
        }
    }
    void SendRPC_AddstaticGrab(byte playerId, bool add)
    {
        if (!AmongUsClient.Instance.AmHost) return;
        using var sender = CreateSender();
        sender.Writer.Write((byte)RPC_Type.AddstaticGrab);
        sender.Writer.Write(add);
        sender.Writer.Write(playerId);
    }
    void SendRPC_AddLaunched(byte playerId, bool add)
    {
        if (!AmongUsClient.Instance.AmHost) return;
        using var sender = CreateSender();
        sender.Writer.Write((byte)RPC_Type.AddLaunched);
        sender.Writer.Write(add);
        sender.Writer.Write(playerId);
    }
    void SendRPC_Waits(byte playerId, bool add)
    {
        if (!AmongUsClient.Instance.AmHost) return;
        using var sender = CreateSender();
        sender.Writer.Write((byte)RPC_Type.AddWaits);
        sender.Writer.Write(add);
        sender.Writer.Write(playerId);
    }
    #endregion

    void AddGrabbed(byte id)
    {
        if (!GrabbedPlayers.Contains(id)) GrabbedPlayers.Add(id);
        SendRPC_GrabbedPlayers();
    }
    void RemoveGrabbed(byte id)
    {
        if (GrabbedPlayers.Remove(id)) SendRPC_GrabbedPlayers();
    }
    void ClearGrabbed()
    {
        if (GrabbedPlayers.Count == 0) return;
        GrabbedPlayers.Clear();
        SendRPC_GrabbedPlayers();
    }
    void AddIgnore(byte id)
    {
        if (!Ignore.Contains(id)) Ignore.Add(id);
        SendRPC_Ignore();
    }
    void RemoveIgnore(byte id)
    {
        if (Ignore.Remove(id)) SendRPC_Ignore();
    }
    void AddStaticGrab(byte id)
    {
        if (!StaticGrabbedPlayers.Contains(id)) StaticGrabbedPlayers.Add(id);
        SendRPC_AddstaticGrab(id, true);
    }
    void RemoveStaticGrab(byte id)
    {
        if (StaticGrabbedPlayers.Remove(id)) SendRPC_AddstaticGrab(id, false);
    }
    void AddLaunched(byte id)
    {
        LaunchedPlayers[id] = LaunchTime;
        SendRPC_AddLaunched(id, true);
    }
    void RemoveLaunched(byte id)
    {
        if (LaunchedPlayers.Remove(id)) SendRPC_AddLaunched(id, false);
    }
    void AddWait(byte id)
    {
        Waits[id] = WaitTime;
        SendRPC_Waits(id, true);
    }
    void RemoveWait(byte id)
    {
        if (Waits.Remove(id)) SendRPC_Waits(id, false);
    }
    public static HashSet<Rocket> Rockets = new();
    public List<byte> GrabbedPlayers = new();
    public List<byte> Ignore = new();
    static List<byte> StaticGrabbedPlayers = new();
    public static Dictionary<byte, float> LaunchedPlayers = new();
    public static Dictionary<byte, float> Waits = new();
    Dictionary<byte, int> GrabWaits = new();
    Dictionary<byte, float> SavedSpeeds = new();
    static Dictionary<byte, Vector2> SavedPoss = new();
    const float LaunchTime = 15f;
    const float WaitTime = 0.2f;
    const float LaunchSpeed = 0.3f;
    const int TPWaits = 15;
    [GameModuleInitializer]
    public static void Init()
    {
        LaunchedPlayers.Clear();
        Rockets.Clear();
        Waits.Clear();
        StaticGrabbedPlayers.Clear();
        SavedPoss.Clear();
    }
    public override void OnDestroy()
    {
        Rockets.Remove(this);
    }
    #region Option
    private static OptionItem OptionFirstGrabCooldown; static float FirstCooldown;
    private static OptionItem OptionSecondGrabCooldown; static float SecondCooldown;
    private static OptionItem OptionLaunchCooldown; static float LaunchCooldown;
    public static OptionItem OptionGrabedCanKill; static bool GrabedCanKill;
    private static OptionItem OptionLaunchAfterMeeting; static bool LaunchAfterMeeting;
    private static void SetupOptionItem()
    {
        OptionFirstGrabCooldown = FloatOptionItem.Create(RoleInfo, 10, "RocketFirstGrabCooldown", OptionBaseCoolTime, 25f, false)
            .SetValueFormat(OptionFormat.Seconds);
        OptionSecondGrabCooldown = FloatOptionItem.Create(RoleInfo, 11, "RocketSecondGrabCooldown", OptionBaseCoolTime, 5f, false)
            .SetValueFormat(OptionFormat.Seconds);
        OptionLaunchCooldown = FloatOptionItem.Create(RoleInfo, 12, "RocketLaunchCooldown", OptionBaseCoolTime, 5f, false)
            .SetValueFormat(OptionFormat.Seconds);
        OptionGrabedCanKill = BooleanOptionItem.Create(RoleInfo, 13, "RocketGrabedCanKill", true, false);
        OptionLaunchAfterMeeting = BooleanOptionItem.Create(RoleInfo, 14, "RocketLaunchAfterMeeting", true, false);
    }
    #endregion
    public override void ApplyGameOptions(IGameOptions opt)
    {
        AURoleOptions.PhantomCooldown = LaunchCooldown;
    }
    public float CalculateKillCooldown() => GrabbedPlayers.Any() is false ? FirstCooldown : SecondCooldown;
    bool IUsePhantomButton.IsPhantomRole => GrabbedPlayers.Any();
    bool IImpostor.CanBeLastImpostor => false;
    void IUsePhantomButton.OnClick(ref bool AdjustKillCooldown, ref bool? ResetCooldown)
    {
        AdjustKillCooldown = false;
        ResetCooldown = true;
        if (GrabbedPlayers.Any() is false)
        {
            ResetCooldown = false;
            AdjustKillCooldown = true;
            return;
        }

        foreach (var grab in GrabbedPlayers)
        {
            var pc = PlayerCatch.GetPlayerById(grab);
            if (pc is null) return;
            pc.RpcSetRole(RoleTypes.Impostor); //キルターゲット扱いしなくする
            //キル能力剥奪
            pc.RpcSetRoleDesync(pc.GetCustomRole().GetRoleInfo().BaseRoleType().IsCrewmate() is false ? RoleTypes.Crewmate : pc.GetCustomRole().GetRoleInfo().BaseRoleType(), pc.GetClientId());
        }

        LaunchAll();
    }
    public bool KnowTargetRoleColor(PlayerControl seer)
        => GrabbedPlayers.Contains(seer.PlayerId);
    public override void OnReportDeadBody(PlayerControl reporter, NetworkedPlayerInfo target)
    {
        foreach (var launched in LaunchedPlayers.Keys.ToArray())
        {
            var pc = PlayerCatch.GetPlayerById(launched);
            var state = PlayerState.GetByPlayerId(launched);

            if (pc is null) continue;

            pc.SetRealKiller(Player);
            pc.RpcExileV3();
            if (state is null) continue;
            state.SetDead();
            state.DeathReason = CustomDeathReason.Launched;
        }
        // 全員分の状態をクライアントにも反映
        foreach (var id in LaunchedPlayers.Keys.ToArray())
        {
            RemoveLaunched(id);
            RemoveStaticGrab(id);
            RemoveIgnore(id);
        }
        foreach (var id in Waits.Keys.ToArray())
        {
            RemoveWait(id);
        }
    }
    public override void OnFixedUpdate(PlayerControl player)
    {
        if (!AmongUsClient.Instance.AmHost) return;

        if (!Player.IsAlive())
        {
            ReleaseAll();
            return;
        }
        List<byte> remove = new();
        foreach (var grab in GrabbedPlayers.ToArray())
        {
            if (SavedPoss.ContainsKey(grab))
            {
                RemoveGrabbed(grab);
                continue;
            }
            var pc = PlayerCatch.GetPlayerById(grab);
            if (pc is null) continue;
            //if (Vector2.Distance(pc.GetTruePosition(), Player.GetTruePosition()) < 1f) continue;
            if (GrabWaits.TryGetValue(grab, out var wait))
            {
                GrabWaits[grab] = --wait;
                if (wait > 0) continue;
            }
            pc.RpcSnapToForced(player.transform.position);
        }
        foreach (var launch in LaunchedPlayers.Keys.ToArray())
        {
            var pc = PlayerCatch.GetPlayerById(launch);

            LaunchedPlayers[launch] -= Time.fixedDeltaTime;
            if (LaunchedPlayers[launch] <= 0f)
            {
                remove.Add(launch);

                if (pc is null) continue;

                var state = PlayerState.GetByPlayerId(launch);
                pc.SetRealKiller(Player);
                pc.RpcExileV3();
                if (SavedPoss.TryGetValue(launch, out var original))
                {
                    //元位置に戻す。
                    pc.RpcSnapToForced(original);
                }
                if (state is null) continue;
                state.SetDead();
                state.DeathReason = CustomDeathReason.Launched;
                continue;
            }
            if (pc is null) continue;

            if (Waits.ContainsKey(launch))
            {
                Waits[launch] -= Time.fixedDeltaTime;
                if (Waits[launch] <= 0f)
                {
                    float speed = WaitTime / Time.fixedDeltaTime;
                    var pos = pc.transform.position;
                    pos.y += LaunchSpeed * speed;
                    pc.RpcSnapToForced(pos);
                    Waits[launch] = WaitTime; 
                }
            }
        }
        foreach (var rm in remove)
        {
            RemoveLaunched(rm);
            RemoveStaticGrab(rm);
            RemoveWait(rm);
            RemoveIgnore(rm);
        }
    }
    public void OnCheckMurderAsKiller(MurderInfo info)
    {
        info.DoKill = false;
        var target = info.AttemptTarget;
        if (target is null) return;
        if (StaticGrabbedPlayers.Contains(target.PlayerId)) return;
        Logger.Info($"{Player.GetNameWithRole().RemoveHtmlTags()}が{target.GetNameWithRole().RemoveHtmlTags()}を掴んだ", nameof(Rocket));

        AddIgnore(target.PlayerId);
        AddGrabbed(target.PlayerId);
        GrabWaits[target.PlayerId] = Math.Clamp(target.PlayerId, (byte)0, (byte)TPWaits);
        AddStaticGrab(target.PlayerId);

        target.GetPlayerState().CanMove = false;
        SavedSpeeds[target.PlayerId] = Main.AllPlayerSpeed.TryGetValue(target.PlayerId, out var speed) ? speed : Main.NormalOptions.PlayerSpeedMod;
        Main.AllPlayerSpeed[target.PlayerId] = Main.MinSpeed;
        target.MarkDirtySettings();

        //キルボ光らなくする。
        target.RpcSetRoleDesync(RoleTypes.Impostor, Player.GetClientId());
        Player.SetKillCooldown();

        target.RpcSnapToForced(Player.transform.position);
    }
    public override bool OnCheckMurderAsTarget(MurderInfo info)
    {
        if (GrabedCanKill) return true;
        var target = info.AttemptTarget;
        if (!GrabbedPlayers.Contains(target?.PlayerId ?? byte.MaxValue)) return true;
        return false;
    }
    public override void AfterMeetingTasks()
    {
        if (!LaunchAfterMeeting)
        {
            ReleaseAll();
            return;
        }

        LaunchAll();
    }
    void LaunchAll()
    {
        if (GrabbedPlayers.Any() is false) return;
        Player.SetKillCooldown();
        Player.RpcResetAbilityCooldown();

        Utils.AllPlayerKillFlash();
        foreach (var grab in GrabbedPlayers)
        {
            Logger.Info($"{Player.GetNameWithRole().RemoveHtmlTags()}が{PlayerCatch.GetPlayerById(grab)?.GetNameWithRole().RemoveHtmlTags() ?? "???"}を打ち上げた", nameof(Rocket));
            AddLaunched(grab);
            AddWait(grab);
        }
        ClearGrabbed();
    }

    void ReleaseAll()
    {
        if (GrabbedPlayers.Count == 0) return;

        foreach (var grab in GrabbedPlayers)
        {
            Logger.Info($"{Player.GetNameWithRole().RemoveHtmlTags()}が{PlayerCatch.GetPlayerById(grab)?.GetNameWithRole().RemoveHtmlTags() ?? "???"}を解放した", nameof(Rocket));

            if (SavedSpeeds.TryGetValue(grab, out var saved))
            {
                Main.AllPlayerSpeed[grab] = saved;
                SavedSpeeds.Remove(grab);
            }
            GrabWaits.Remove(grab);
            RemoveStaticGrab(grab);
            RemoveIgnore(grab);

            var state = PlayerState.GetByPlayerId(grab);
            if (state != null) state.CanMove = true;

            PlayerCatch.GetPlayerById(grab)?.MarkDirtySettings();
        }
        ClearGrabbed();
    }
}