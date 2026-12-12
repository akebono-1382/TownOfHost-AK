using System;
using System.Collections.Generic;
using System.Linq;
using AmongUs.GameOptions;
using Hazel;
using InnerNet;
using TownOfHost.Attributes;
using TownOfHost.Modules;
using TownOfHost.Roles.Core;
using TownOfHost.Roles.Core.Interfaces;
using TownOfHost.Roles.Crewmate;
using UnityEngine;
using static TownOfHost.Roles.Impostor.Jumper;

namespace TownOfHost.Roles.Impostor
{
    //こいつだけニンニク設置手段ないのどうにかしたい。
    public sealed class Eclipse : RoleBase, IImpostor, IUsePhantomButton, IPetTrigger
    {
        public static readonly SimpleRoleInfo RoleInfo =
            SimpleRoleInfo.Create(
                typeof(Eclipse),
                player => new Eclipse(player),
                CustomRoles.Eclipse,
                () => RoleTypes.Phantom,
                CustomRoleTypes.Impostor,
                29900,
                SetupOptionItem,
                "ec",
                OptionSort: (3, 16),
                Desc: () => string.Format(GetString("EclipseDesc"), OptionMarkTime.GetFloat(), OptionwarningTime.GetFloat()),
                from: From.UchuAddon
            );
        public Eclipse(PlayerControl player)
        : base(
            RoleInfo,
            player
        )
        {
            KillCooldown = OptionKillCooldown.GetFloat();
            MarkCooldown = OptionMarkCooldown.GetFloat();
            MarkTime = OptionMarkTime.GetFloat();
            MeetingReset = OptionMeetingReset.GetBool();
            MarkResetShot = OptionMarkResetshotCooldown.GetBool();
            ShotCooldown = OptionShotCooldown.GetFloat();
            WarningTime = OptionwarningTime.GetFloat();
            Max = OptionMaxShot.GetInt();
            IsInfinity = Max is 0;
            Size = OptionSize.GetInt();
            MarkCooldowntimer = MarkCooldown;

            NowWarning = false;
            NowMarking = false;
            MarkPos = null;
            Wait = -50;
            Dummy = null;
            WarnTimer = null;
            Eclipses.Add(this);

            CustomRoleManager.LowerOthers.Add(GetLowerTextOthers);
        }
        public override void OnDestroy()
        {
            Dummy = null;
            Eclipses.Remove(this);
        }
        static HashSet<Eclipse> Eclipses = new();
        private static OptionItem OptionKillCooldown; static float KillCooldown; //キルクールダウン
        private static OptionItem OptionMarkCooldown; static float MarkCooldown; float MarkCooldowntimer; //マーククールダウン
        private static OptionItem OptionMarkTime; static float MarkTime; //マークにかかる時間
        private static OptionItem OptionMeetingReset; public static bool MeetingReset; //会議でマークを消すか
        private static OptionItem OptionMarkResetshotCooldown; static bool MarkResetShot; //マーク時、メテオクールをリセットするか
        private static OptionItem OptionShotCooldown; static float ShotCooldown;//メテオクールダウン
        private static OptionItem OptionMaxShot; int Max; static bool IsInfinity; //メテオ回数
        private static OptionItem OptionwarningTime; static float WarningTime; //警告時間
        private static OptionItem OptionSize; public static int Size; //爆破範囲
        enum OptionName
        {
            EclipseMarkCooldown,
            EclipseMarkTime,
            EclipseMeetingreset,
            EclipseMarkReset,
            EclipseShotCooldown,
            EclipseWarningTime,
            JumperDistance,
        }
        public Vector2? MarkPos;
        public MarkDummy Dummy;
        bool NowWarning;
        bool NowMarking;
        bool IsMarked => MarkPos != null;
        float? WarnTimer;
        int Wait;
        HashSet<PlayerControl> WarningPlayer => PlayerCatch.AllAlivePlayerControls
            .Where(p => Vector2.Distance(MarkPos ?? new Vector2(999f, 999f), p.GetTruePosition()) <= (junpdis.TryGetValue(Size, out var dis) ? dis : 0)).ToHashSet();
        private static void SetupOptionItem()
        {
            OptionKillCooldown = FloatOptionItem.Create(RoleInfo, 10, GeneralOption.KillCooldown, OptionBaseCoolTime, 30f, false)
                .SetValueFormat(OptionFormat.Seconds);
            OptionMarkCooldown = FloatOptionItem.Create(RoleInfo, 11, OptionName.EclipseMarkCooldown, OptionBaseCoolTime, 20f, false)
                .SetValueFormat(OptionFormat.Seconds);
            OptionMarkTime = FloatOptionItem.Create(RoleInfo, 12, OptionName.EclipseMarkTime, OptionBaseCoolTime, 1.5f, false)
                .SetValueFormat(OptionFormat.Seconds);
            OptionMeetingReset = BooleanOptionItem.Create(RoleInfo, 13, OptionName.EclipseMeetingreset, true, false);
            OptionMarkResetshotCooldown = BooleanOptionItem.Create(RoleInfo, 14, OptionName.EclipseMarkReset, true, false);
            OptionShotCooldown = FloatOptionItem.Create(RoleInfo, 15, OptionName.EclipseShotCooldown, OptionBaseCoolTime, 20f, false)
                .SetValueFormat(OptionFormat.Seconds);
            OptionwarningTime = FloatOptionItem.Create(RoleInfo, 18, OptionName.EclipseWarningTime, OptionBaseCoolTime, 2f, false)
                .SetValueFormat(OptionFormat.Seconds);
            OptionMaxShot = IntegerOptionItem.Create(RoleInfo, 16, GeneralOption.OptionCount, new(0, 99, 1), 2, false)
                .SetValueFormat(OptionFormat.Times).SetZeroNotation(OptionZeroNotation.Infinity);
            OptionSize = IntegerOptionItem.Create(RoleInfo, 17, OptionName.JumperDistance, new(1, 5, 1), 1, false)
                .SetValueFormat(OptionFormat.Multiplier);
        }
        public override void ApplyGameOptions(IGameOptions opt)
        {
            AURoleOptions.PhantomCooldown = ShotCooldown;
        }
        public bool IsPhantomRole => Max > 0 || IsInfinity;
        public float CalculateKillCooldown() => KillCooldown;
        public void OnClick(ref bool AdjustKillCooldown, ref bool? ResetCooldown)
        {
            AdjustKillCooldown = true;
            ResetCooldown = false;
            if (MarkPos is null || (Max <= 0 && !IsInfinity) || NowWarning)
            {
                ResetCooldown = false;
                return;
            }
            StartGameTasks();
            AdjustKillCooldown = false;
            NowWarning = true;
            WarnTimer = WarningTime;
            HashSet<PlayerControl> NotifyList = new();
            foreach (var target in PlayerCatch.AllAlivePlayerControls)
            {
                float Distance = Vector2.Distance(MarkPos.Value, target.GetTruePosition());
                if (Distance <= (junpdis.TryGetValue(Size, out var dis) ? dis : 0))
                {
                    NotifyList.Add(target);
                }
            }
            UtilsNotifyRoles.NotifyRoles(ForceLoop: true, SpecifySeer: NotifyList.ToArray());
            Wait = 0;
            //var systemtypes = Utils.GetCriticalSabotageSystemType();
            //ShipStatus.Instance.RpcUpdateSystem(systemtypes, 128);
        }
        void Shot()
        {
            NowWarning = false;
            Dummy.Shot(this);
            foreach (var target in PlayerCatch.AllAlivePlayerControls)
            {
                if (target.Is(CustomRoles.King)) continue;

                float Distance = Vector2.Distance(MarkPos.Value, target.GetTruePosition());
                if (Distance <= (junpdis.TryGetValue(Size, out var dis) ? dis : 0))
                {
                    CustomRoleManager.OnCheckMurder(Player, target, target, target, true, Killpower: 3, deathReason: CustomDeathReason.Bombed);
                }
            }
            RPC.PlaySoundRPC(Player, Sounds.KillSound);
            Player.SetKillCooldown();
            if (!IsInfinity)
            {
                Max--;
                MarkPos = null;
                SendRPC_SyncPos();
                SendRPC_SyncMax();
            }
            else
            {
                MarkPos = null;
                SendRPC_SyncPos();
            }
            UtilsNotifyRoles.NotifyRoles(ForceLoop: true);

            MarkCooldowntimer = MarkCooldown;
            Player.RpcResetAbilityCooldown(Sync: true);
            Wait = -50;
            /*var systemtypes = Utils.GetCriticalSabotageSystemType();
            if (!Utils.IsActive(systemtypes))
            {
                foreach (var wait in WarningPlayer)
                {
                    var pc = wait.GetPlayerControl();
                    if (pc is null) continue;
                    Update(pc, systemtypes);
                }
            }*/
        }
        public override void StartGameTasks()
        {
            MarkCooldowntimer = MarkCooldown;
        }
        public override void AfterMeetingTasks()
        {
            Wait = -50;
            MarkCooldowntimer = MarkCooldown;
        }
        public override void OnFixedUpdate(PlayerControl p)
        {
            if (GameStates.IsMeeting)
            {
                Wait = -50;
                return;
            }
            if (MarkCooldowntimer > 0f)
            {
                int old = (int)MarkCooldowntimer;
                MarkCooldowntimer -= Time.fixedDeltaTime;
                if (old != (int)MarkCooldowntimer)
                {
                    SendRPC_SyncCool();
                    UtilsNotifyRoles.NotifyRoles(OnlyMeName: true, SpecifySeer: Player);
                }
            }
            if (WarnTimer != null)
            {
                if (WarnTimer <= 0f)
                {
                    WarnTimer = null;
                    Shot();
                    return;
                }
                WarnTimer -= Time.fixedDeltaTime;
                if (Wait == 0)
                {
                    if (Utils.IsActive(SystemTypes.Reactor) || Utils.IsActive(SystemTypes.HeliSabotage))
                    {
                        foreach (var warn in WarningPlayer)
                        {
                            if (warn.PlayerId == 0) //ホストは特別扱い
                            {
                                Utils.FlashColor(new(1f, 0f, 0f, 0.5f), 0.4f);
                                RPC.PlaySoundRPC(0, Sounds.ReactorSound);
                                return;
                            }
                            warn.KillFlash(true, false, false, 0.4f);
                        }
                    }
                    else
                    {
                        foreach (var warn in WarningPlayer)
                        {
                            if (warn.PlayerId == 0) //ホストは特別扱い
                            {
                                Utils.FlashColor(new(1f, 0f, 0f, 0.5f), 0.4f);
                                RPC.PlaySoundRPC(0, Sounds.ReactorSound);
                                return;
                            }
                            ReactorFlash(warn);
                        }
                    }
                }
                Wait++;
                if (Wait > 30) Wait = 0;
            }
        }
        public static void ReactorFlash(PlayerControl pc, float delay = 0f)
        {
            if (pc == null || GameStates.IsLobby) return;
            int clientId = pc.GetClientId();
            var systemtypes = Utils.GetCriticalSabotageSystemType();
            float FlashDuration = 0.4f;

            pc.RpcDesyncUpdateSystem(systemtypes, 128);

            _ = new LateTask(() =>
            {
                Update(pc, systemtypes);
            }, FlashDuration + delay, "Fix Desync Reactor", true);
        }
        public static void Update(PlayerControl pc, SystemTypes systemtypes)
        {
            pc.RpcDesyncUpdateSystem(systemtypes, 16);

            if (Main.NormalOptions.MapId == 4) //Airship用
                pc.RpcDesyncUpdateSystem(systemtypes, 17, PlayerCatch.AllAlivePlayerControls.FirstOrDefault(pc => pc.PlayerId != PlayerControl.LocalPlayer.PlayerId));

        }
        public override void OnReportDeadBody(PlayerControl reporter, NetworkedPlayerInfo target)
        {
            if (MeetingReset)
            {
                MarkPos = null;
                SendRPC_SyncPos();
            }
        }
        public bool OnPetUsed()
        {
            if (NowMarking || NowWarning ||MarkCooldowntimer > 0f) return true;
            NowMarking = true;
            var tmpSpeed = Main.AllPlayerSpeed[Player.PlayerId];
            Main.AllPlayerSpeed[Player.PlayerId] = Main.MinSpeed;
            Player.MarkDirtySettings();
            _ = new LateTask(() =>
            {
                Main.AllPlayerSpeed[Player.PlayerId] = tmpSpeed;
                Player.MarkDirtySettings();
                NowMarking = false;
                var dummy = Dummy;
                if (dummy != null)
                {
                    dummy.Despawn();
                    //_ = new LateTask(() => dummy.Despawn(), Main.LagTime + 1f, "");
                }
                Dummy = null;
                MarkPos = Player.GetTruePosition();
                SendRPC_SyncPos();
                RPC.PlaySoundRPC(Player, Sounds.TaskUpdate);
                Dummy = new MarkDummy(Player.transform.position, 7, this);
                MarkCooldowntimer = MarkCooldown;
                SendRPC_SyncCool();
                UtilsNotifyRoles.NotifyRoles(OnlyMeName: true, SpecifySeer: Player);
                if (MarkResetShot) Player.RpcResetAbilityCooldown(Sync: true);
            }, MarkTime, "Eclipse_BlockMove");
            return true;
        }
        public static string GetLowerTextOthers(PlayerControl seer, PlayerControl seen = null, bool isForMeeting = false, bool isForHud = false)
        {
            seen ??= seer;
            if (seen.PlayerId != seer.PlayerId) return "";
            if (isForMeeting) return "";

            foreach (var eclipse in Eclipses)
            {
                if (eclipse.WarningPlayer.Contains(seer) && eclipse.NowWarning)
                    return Utils.ColorString(ModColors.ImpostorRed, GetString("Eclipse_OtherLower"));
            }
            return "";
        }
        public override string GetProgressText(bool comms = false, bool GameLog = false)
        {
            var use = IsInfinity ? "" : Utils.ColorString(Max <= 0 ? Color.gray : Color.yellow, $"({Max})");
            var cool = Utils.ColorString(MarkCooldowntimer > 0f ? Color.gray : Color.green, $"[{(int)MarkCooldowntimer}]");
            return use + cool;
        }
        enum RPC_Types
        {
            SyncPos,
            SyncMax,
            SyncCool,
        }
        void SendRPC_SyncPos()
        {
            using var sender = CreateSender();
            sender.Writer.Write((int)RPC_Types.SyncPos);
            sender.Writer.Write(IsMarked);
            if (IsMarked is false) return;
            NetHelpers.WriteVector2(MarkPos.Value, sender.Writer);
        }
        void SendRPC_SyncMax()
        {
            if (IsInfinity) return;
            using var sender = CreateSender();
            sender.Writer.Write((int)RPC_Types.SyncMax);
            sender.Writer.Write(Max);
        }
        void SendRPC_SyncCool()
        {
            using var sender = CreateSender();
            sender.Writer.Write((int)RPC_Types.SyncCool);
            sender.Writer.Write(MarkCooldowntimer);
        }
        public override void ReceiveRPC(MessageReader reader)
        {
            switch ((RPC_Types)reader.ReadInt32())
            {
                case RPC_Types.SyncPos:
                    if (reader.ReadBoolean()) MarkPos = NetHelpers.ReadVector2(reader);
                    else MarkPos = null;
                    break;
                case RPC_Types.SyncMax:
                    Max = reader.ReadInt32();
                    break;
                case RPC_Types.SyncCool:
                    MarkCooldowntimer = reader.ReadSingle();
                    break;
            }
        }
    }
    public sealed class MarkDummy : CustomNetObject
    {
        static string MarkName()
        {
            return
                "<line-height=500%>　\n</line-height>" +
                "<line-height=100%>" +
                "<size=100%><#ffd31c>■</color></size>\n</line-height>" +
                "<line-height=70%><#a8ddce><size=180%><rotate=-65> ｜\n ｜</rotate></size></color></line-height><line-height=40%>\n</line-height>" +
                "<line-height=75%><size=100%><#383667>■■■</color>\n" +
                "<#0000>WW</color><#c1a519>■</color>\n" +
                "<#383667>■■■</color></size></line-height>";
        }
        static string Name()
        {
            return Eclipse.Size switch
            {
                1 => "<line-height=1400%>\n <size=1200%><color=#ff1919>●</color></size></line-height>",
                2 => "<line-height=2400%>\n <size=1900%><color=#ff1919>●</color></size></line-height>",
                3 => "<line-height=2700%>\n <size=2200%><color=#ff1919>●</color></size></line-height>",
                4 => "<line-height=3000%>\n <size=2800%><color=#ff1919>●</color></size></line-height>",
                5 => "<line-height=3500%>\n <size=3200%><color=#ff1919>●</color></size></line-height>",
                _ => "",
            };
        }
        [GameModuleInitializer]
        public static void init()
        {
            Instances.Clear();
        }
        public static HashSet<MarkDummy> Instances = new();
        private readonly int ColorId;
        private readonly Vector2 Pos;
        private readonly Eclipse Owner;
        public MarkDummy(
            Vector2 position,
            int colorId,
            Eclipse owner)
        {
            Pos = position;
            ColorId = colorId;
            Owner = owner;

            CreateNetObject(position);
            foreach (var pc in PlayerCatch.AllAlivePlayerControls.Where(p => p.PlayerId != Owner.Player.PlayerId))
            {
                Hide(pc);
            }
            Instances.Add(this);
        }

        protected override void OnCreated()
        {
            if (PlayerControl == null) return;

            var host = PlayerControl.LocalPlayer;
            byte hostColor = (byte)(host?.Data?.DefaultOutfit.ColorId ?? 0);

            PlayerControl.RpcSetColor((byte)ColorId);
            if (host != null) host.RpcSetColor(hostColor);
            PlayerControl.RawSetColor((byte)ColorId);

            SetName(MarkName());
            // === スキン消去 ===
            PlayerControl.RpcSetHat("");
            PlayerControl.RpcSetVisor("");
            PlayerControl.RpcSetSkin("");
            PlayerControl.RpcSetPet("");

            SnapToPosition(Pos);

            var captured = PlayerControl;
            _ = new LateTask(() =>
            {
                if (captured != null) captured.RawSetColor((byte)ColorId);
            }, 0.15f, "SimpleDummy.ApplyColor", true);
        }
        public void Shot(Eclipse eclipse)
        {
            SetName(Name());
            Utils.AllPlayerKillFlash();
            _ = new LateTask(() =>
            {
                Despawn();
                if (eclipse.Dummy == this) eclipse.Dummy = null;
            }, 1.5f, "Mark Destroy");
        }
        protected override void OnFixedUpdate()
        {
            if (Owner.MarkPos == null || Owner.MarkPos.Value != Pos)
            {
                Despawn();
            }
        }
        public override void OnMeeting()
        {
            if (Eclipse.MeetingReset) Despawn();
        }
    }
}
