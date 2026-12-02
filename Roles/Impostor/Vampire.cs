using System.Collections.Generic;
using System.Linq;
using AmongUs.GameOptions;
using Hazel;
using UnityEngine;

using TownOfHost.Attributes;
using TownOfHost.Modules;
using TownOfHost.Roles.Core;
using TownOfHost.Roles.Core.Interfaces;
using TownOfHost.Roles.Crewmate;
using TownOfHost.Roles.Neutral;

namespace TownOfHost.Roles.Impostor
{
    public sealed class Vampire : RoleBase, IImpostor
    {
        public static readonly SimpleRoleInfo RoleInfo =
            SimpleRoleInfo.Create(
                typeof(Vampire),
                player => new Vampire(player),
                CustomRoles.Vampire,
                () => RoleTypes.Impostor,
                CustomRoleTypes.Impostor,
                4800,
                SetupOptionItem,
                "va",
                OptionSort: (4, 2),
                introSound: () => GetIntroSound(RoleTypes.Shapeshifter),
                from: From.TheOtherRoles
            );
        public Vampire(PlayerControl player)
        : base(
            RoleInfo,
            player
        )
        {
            KillDelay = OptionKillDelay.GetFloat();
            NinnikuDis = OptionNinnikuDis.GetFloat();

            BittenPlayers.Clear();
            Spped = SpeedDownCount.GetFloat();
            tmpSpeed = Main.NormalOptions.PlayerSpeedMod;
            CanBite = true;
        }
        [GameModuleInitializer]
        public static void Init()
        {
            Ninniku.Clear();
            Placedids.Clear();
        }
        static OptionItem OptionKillCool;
        static OptionItem OptionKillDelay;
        static OptionItem OptionNinnikuDis;
        static OptionItem SpeedDown;
        static OptionItem SpeedDownCount;
        enum OptionName
        {
            VampireKillDelay, VampireSpeedDown, VampireSpeedDownCount,
            VampireNinnikuDis,
        }

        static float KillDelay;
        static float Spped;
        static float tmpSpeed;
        static float NinnikuDis;
        public bool CanBeLastImpostor { get; } = false;
        Dictionary<byte, float> BittenPlayers = new(14);
        public static List<Vector2> Ninniku = new();
        public static HashSet<byte> Placedids = new();
        bool CanBite;
        private static void SetupOptionItem()
        {
            OptionKillCool = FloatOptionItem.Create(RoleInfo, 9, GeneralOption.KillCooldown, new(0f, 180f, 0.5f), 30f, false)
                .SetValueFormat(OptionFormat.Seconds);
            OptionKillDelay = FloatOptionItem.Create(RoleInfo, 10, OptionName.VampireKillDelay, new(1f, 200f, 0.1f), 10f, false)
                .SetValueFormat(OptionFormat.Seconds);
            OptionNinnikuDis = FloatOptionItem.Create(RoleInfo, 13, OptionName.VampireNinnikuDis, new(0.5f, 10f, 0.25f), 4f, false)
                .SetValueFormat(OptionFormat.Multiplier).SetTooltip(() => GetString("VampireNinnikuInfo"));
            SpeedDown = BooleanOptionItem.Create(RoleInfo, 11, OptionName.VampireSpeedDown, true, false);
            SpeedDownCount = FloatOptionItem.Create(RoleInfo, 12, OptionName.VampireSpeedDownCount, new(0f, 1000f, 1f), 10f, false, SpeedDown)
            .SetValueFormat(OptionFormat.Seconds);
        }
        public float CalculateKillCooldown() => OptionKillCool.GetFloat();
        public static string GetNinNikuName()
        {
            float dis = OptionNinnikuDis.GetFloat();
            int size = (int)(50f * dis + 100f) * 2;

            return $"<voffset=7em><alpha=#00>//</alpha></voffset><size={size}%><line-height=97%><cspace=0.16em>" +
                   "<#0000>WW</color><mark=#3cb371>WWW</mark><#0000>WWW</color>\n" +
                   "<#0000>W</color><mark=#3cb371>W</mark><#0000>WWW</color><mark=#3cb371>W</mark><#0000>W</color>\n" +
                   "<mark=#3cb371>W</mark><#0000>WWWWW</color><mark=#3cb371>W</mark>\n" +
                   "<mark=#3cb371>W</mark><#0000>WWWWW</color><mark=#3cb371>W</mark>\n" +
                   "<mark=#3cb371>W</mark><#0000>WWWWW</color><mark=#3cb371>W</mark>\n" +
                   "<#0000>W</color><mark=#3cb371>W</mark><#0000>WWW</color><mark=#3cb371>W</mark><#0000>W</color>\n" +
                   "<#0000>WWW</color><mark=#3cb371>WWW</mark><#0000>WWW</color>";
        }

        public static void AddNinniku(PlayerControl player)
        {
            if (!CustomRoles.Vampire.IsEnable() && !CustomRoles.Vampire.IsPresent())
            {
                Logger.Warn("ヴァンパイアが有効化されていません", "Vampire");
                return;
            }
            if (Placedids.Contains(player.PlayerId))
            {
                Logger.Warn($"{player.GetNameWithRole().RemoveHtmlTags()}はすでにニンニクを設置しています", "Vampire");
                return;
            }
            Ninniku.Add(player.GetTruePosition() + new Vector2(0f, 1.5f));
            Placedids.Add(player.PlayerId);
            foreach (var pc in PlayerCatch.AllAlivePlayerControls.Where(p => p.Is(CustomRoles.Vampire)))
            {
                if (pc.GetRoleClass() is Vampire vampire)
                {
                    vampire.SendRPC(player.GetTruePosition(), player.PlayerId);
                }
            }

            _ = new NinnikuDummy(player.transform.position, GetNinNikuName(), 7);

            bool ik = player.GetRoleClass() is IKiller;

            //キルク調整がいらない場合
            if (!ik)
            {
                player.RpcProtectedMurderPlayer();
            }
            //キルク調整が必要でIUsePhantomButton持ってる場合
            else if (IUsePhantomButton.IPPlayerKillCooldown.TryGetValue(player.PlayerId, out float TurnTimer))
            {
                Main.AllPlayerKillCooldown.TryGetValue(player.PlayerId, out var killcool);
                if (MeetingStates.FirstMeeting && !Options.FixFirstKillCooldown.GetBool() && killcool > 10 &&
                (PlayerState.GetByPlayerId(player.PlayerId)?.Is10secKillButton == true))
                    killcool = 10;
                float cooldown = killcool - TurnTimer;
                if (cooldown <= 1) cooldown = 0.005f;

                player.SetKillCooldown(cooldown);
            }
            //IKiller持ってるけどキルできない場合
            else if ((player.Is(CustomRoles.Jester) && Jester.CanOutburst.GetBool() is false) ||
                    (player.Is(CustomRoles.EvilWalker) && EvilWalker.OptionCanKill.GetBool() is false) ||
                    (player.GetRoleClass() is Banker banker && banker.TaskMode) ||
                    (player.GetRoleClass() is DoppelGanger doppel && !doppel.CheckKill) ||
                    player.Is(CustomRoles.Koala) ||
                    (player.GetRoleClass() is PhantomThief phantom && phantom.CanUseKillButton() is false) ||
                    (player.GetRoleClass() is PlagueDoctor pd && pd.CanUseKillButton() is false) ||
                    (player.Is(CustomRoles.RaccoonChild) && Raccoon.CanKill.GetBool() is false) ||
                    (player.GetRoleClass() is WolfBoy wolf && wolf.ShotLimit <= 0) ||
                    (player.GetRoleClass() is Sheriff sh && sh.ShotLimit <= 0))
            {
                player.RpcProtectedMurderPlayer();
            }
        }
        public void OnCheckMurderAsKiller(MurderInfo info)
        {
            if (!info.CanKill) return; //キル出来ない相手には無効
            var (killer, target) = info.AttemptTuple;

            if (target.Is(CustomRoles.Bait)) return;
            if (target.Is(CustomRoles.InSender)) return;
            if (info.IsFakeSuicide) return;
            if (info.CheckHasGuard())
            {
                info.IsGuard = true;
                return;
            }
            foreach (var ninniku in Ninniku)
            {
                if (Vector2.Distance(Player.GetTruePosition(), ninniku) <= NinnikuDis) return;
            }

            //誰かに噛まれていなければ登録
            if (!BittenPlayers.ContainsKey(target.PlayerId))
            {
                killer.SetKillCooldown();
                BittenPlayers.Add(target.PlayerId, 0f);
            }
            info.DoKill = false;
        }
        public override string GetProgressText(bool comms = false, bool GameLog = false)
        {
            foreach (var ninniku in Ninniku)
            {
                if (Vector2.Distance(Player.GetTruePosition(), ninniku) <= NinnikuDis) return Utils.ColorString(Palette.ImpostorRed, "!!"); 
            }
            return base.GetProgressText(comms, GameLog);
        }
        public override void OnFixedUpdate(PlayerControl _)
        {
            var oldcanbite = CanBite;
            bool bite = true;
            foreach (var ninniku in Ninniku)
            {
                if (Vector2.Distance(Player.GetTruePosition(), ninniku) <= NinnikuDis) bite = false;
            }
            CanBite = bite;
            if (oldcanbite != CanBite)
            {
                CustomButtonHud.BottonHud();
            }
            if (!AmongUsClient.Instance.AmHost || !GameStates.IsInTask) return;

            foreach (var (targetId, timer) in BittenPlayers.ToArray())
            {
                if (timer >= KillDelay)
                {
                    var target = PlayerCatch.GetPlayerById(targetId);
                    KillBitten(target);
                    BittenPlayers.Remove(targetId);
                }
                else
                {
                    BittenPlayers[targetId] += Time.fixedDeltaTime;

                    if (SpeedDown.GetBool() && timer >= Spped)
                    {
                        var target = PlayerCatch.GetPlayerById(targetId);
                        if (target.IsAlive())
                        {
                            var x = KillDelay - Spped;
                            float Swariai = (KillDelay - Spped - (timer - Spped)) / x;
                            float Sp = tmpSpeed * Swariai;

                            if (KillDelay - timer <= 0.5f) Sp = Main.MinSpeed;//これは残り0,5sになったら静止させてｳｸﾞｯ...ｺｺﾏﾃﾞｶｯ...ってするやつ。

                            if (Sp >= Main.MinSpeed && Sp < tmpSpeed)
                            {
                                Main.AllPlayerSpeed[target.PlayerId] = Sp;
                                target.MarkDirtySettings();
                            }
                        }
                    }
                }
            }
        }
        public override void OnReportDeadBody(PlayerControl repo, NetworkedPlayerInfo __)
        {
            if (AddOns.Common.Amnesia.CheckAbilityreturn(Player)) return;
            foreach (var targetId in BittenPlayers.Keys)
            {
                var target = PlayerCatch.GetPlayerById(targetId);
                KillBitten(target, true);
            }
            BittenPlayers.Clear();
        }
        public bool OverrideKillButtonText(out string text)
        {
            text = GetString("VampireBiteButtonText");
            return CanBite;
        }
        public bool OverrideKillButton(out string text)
        {
            text = "Vampire_Kill";
            return CanBite;
        }

        private void KillBitten(PlayerControl target, bool isButton = false)
        {
            if (target == null) return;
            var vampire = Player;

            _ = new LateTask(() =>
            {
                Main.AllPlayerSpeed[target.PlayerId] = tmpSpeed;
                _ = new LateTask(() => target.MarkDirtySettings(), 0.9f, "Do-ki");
            }, 0.4f, "");

            if (target.IsAlive())
            {
                if (CustomRoleManager.OnCheckMurder(vampire, target, target, target, true, Killpower: 1, deathReason: CustomDeathReason.Bite))
                {
                    Logger.Info($"Vampireに噛まれている{target.name}を自爆させました。", "Vampire");
                    if (!isButton && vampire.IsAlive())
                        RPC.PlaySoundRPC(vampire.PlayerId, Sounds.KillSound);
                    Achievements.RpcCompleteAchievement(Player.PlayerId, 1, achievements[0]);
                    Achievements.RpcCompleteAchievement(Player.PlayerId, 1, achievements[1]);
                }
                else Logger.Info($"Vampireに噛まれた{target.name}にキルが通りませんでした。", "Vampire");
            }
            else
            {
                Logger.Info($"Vampireに噛まれている{target.name}はすでに死んでいました。", "Vampire.KillBitten");
            }
        }
        public override void OnMurderPlayerAsTarget(MurderInfo info)
        {
            var roleclass = info.AttemptKiller.GetRoleClass();
            if (((roleclass as Alien)?.mode ?? Alien.AlienMode.Normal) is Alien.AlienMode.Vampire ||
                ((roleclass as JackalAlien)?.mode ?? Alien.AlienMode.Normal) is Alien.AlienMode.Vampire ||
                roleclass is Vampire)
                Achievements.RpcCompleteAchievement(Player.PlayerId, 0, achievements[2]);
        }
        void SendRPC(Vector2 ninniku, byte player)
        {
            using var sender = CreateSender();
            NetHelpers.WriteVector2(ninniku, sender.Writer);
            sender.Writer.Write(player);
        }
        public override void ReceiveRPC(MessageReader reader)
        {
            Ninniku.Add(NetHelpers.ReadVector2(reader));
            Placedids.Add(reader.ReadByte());
        }
        public static Dictionary<int, Achievement> achievements = new();
        [Attributes.PluginModuleInitializer]
        public static void Load()
        {
            var n1 = new Achievement(RoleInfo, 0, 3, 0, 0);
            var l1 = new Achievement(RoleInfo, 1, 30, 0, 1);
            var sp1 = new Achievement(RoleInfo, 2, 1, 0, 3, true);
            achievements.Add(0, n1);
            achievements.Add(1, l1);
            achievements.Add(2, sp1);
        }
    }
    public sealed class NinnikuDummy : CustomNetObject
    {
        private readonly string _name;
        private readonly int _colorId;
        private readonly Vector2 _pos;

        public NinnikuDummy(
            Vector2 position,
            string name = "Dummy",
            int colorId = 0)
        {
            _pos = position;
            _name = name;
            _colorId = colorId;
            CreateNetObject(position);
        }

        protected override void OnCreated()
        {
            if (PlayerControl == null) return;

            var host = PlayerControl.LocalPlayer;
            byte hostColor = (byte)(host?.Data?.DefaultOutfit.ColorId ?? 0);

            PlayerControl.RpcSetColor((byte)_colorId);
            if (host != null) host.RpcSetColor(hostColor);
            PlayerControl.RawSetColor((byte)_colorId);

            SetName(_name);
            SnapToPosition(_pos);

            PlayerControl.RpcSetHat("");
            PlayerControl.RpcSetSkin("");
            PlayerControl.RpcSetVisor("");
            PlayerControl.RpcSetPet("");

            var captured = PlayerControl;
            _ = new LateTask(() =>
            {
                if (captured != null) captured.RawSetColor((byte)_colorId);
            }, 0.15f, "SimpleDummy.ApplyColor", true);
        }
    }
}