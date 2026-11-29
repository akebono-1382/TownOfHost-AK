using System.Collections.Generic;
using System.Linq;
using AmongUs.GameOptions;
using Hazel;
using UnityEngine;

using TownOfHostY.Roles.Core;
using TownOfHostY.Roles.Core.Interfaces;

namespace TownOfHostY.Roles.Neutral;

/// <summary>
/// アンコンシャス / Unconscious (TOH_Zero)
/// ・毎ターン、行かないといけない部屋がランダムに決まる。その部屋に設定秒数いないまま会議になると失敗。設定回数失敗すると自殺
/// ・誰かの近くにいると、その人との信頼が貯まる(名前の横にゲージで出る・何人でも)。信頼が満タンの人が勝つと共存勝利
/// ・自分に投票した人との信頼は減る
/// ・ファントムボタンで透明になり、足が少し速くなる
/// </summary>
public sealed class Unconscious : RoleBase, IKiller, IAdditionalWinner
{
    public static readonly SimpleRoleInfo RoleInfo =
        SimpleRoleInfo.Create(
            typeof(Unconscious),
            player => new Unconscious(player),
            CustomRoles.Unconscious,
            () => RoleTypes.Phantom,
            CustomRoleTypes.Neutral,
            (int)Options.offsetId.NeuY + 2300,
            SetupOptionItem,
            "アンコンシャス",
            "#8e7cc3",
            isDesyncImpostor: true
        );
    public Unconscious(PlayerControl player)
    : base(
        RoleInfo,
        player,
        () => HasTask.False
    )
    {
        trust = new();
        shownLevel = new();
        fails = 0;
        vanished = false;
        targetRoom = null;
    }

    private static OptionItem OptionVanishCooldown;
    private static OptionItem OptionVanishDuration;
    private static OptionItem OptionStaySeconds;
    private static OptionItem OptionFailsToDie;
    private static OptionItem OptionTrustSeconds;
    private static OptionItem OptionVotePenalty;
    enum OptionName
    {
        UnconsciousVanishCooldown,
        UnconsciousVanishDuration,
        UnconsciousStaySeconds,
        UnconsciousFailsToDie,
        UnconsciousTrustSeconds,
        UnconsciousVotePenalty,
    }

    private static void SetupOptionItem()
    {
        OptionVanishCooldown = FloatOptionItem.Create(RoleInfo, 10, OptionName.UnconsciousVanishCooldown, new(0f, 255f, 1f), 20f, false)
            .SetValueFormat(OptionFormat.Seconds);
        OptionVanishDuration = FloatOptionItem.Create(RoleInfo, 11, OptionName.UnconsciousVanishDuration, new(0f, 30f, 1f), 5f, false)
            .SetValueFormat(OptionFormat.Seconds);
        OptionStaySeconds = FloatOptionItem.Create(RoleInfo, 12, OptionName.UnconsciousStaySeconds, new(0f, 50f, 1f), 5f, false)
            .SetValueFormat(OptionFormat.Seconds);
        OptionFailsToDie = IntegerOptionItem.Create(RoleInfo, 13, OptionName.UnconsciousFailsToDie, new(0, 10, 1), 3, false)
            .SetValueFormat(OptionFormat.Times);
        OptionTrustSeconds = FloatOptionItem.Create(RoleInfo, 14, OptionName.UnconsciousTrustSeconds, new(5f, 120f, 5f), 30f, false)
            .SetValueFormat(OptionFormat.Seconds);
        OptionVotePenalty = IntegerOptionItem.Create(RoleInfo, 15, OptionName.UnconsciousVotePenalty, new(0, 100, 5), 50, false)
            .SetValueFormat(OptionFormat.Percent);
    }

    private static readonly string Title = Utils.ColorString(RoleInfo.RoleColor, "【アンコンシャス】");
    /// <summary>信頼が貯まる距離</summary>
    private const float TrustRange = 1.5f;
    /// <summary>透明の間の足の速さ(倍)</summary>
    private const float VanishSpeedRate = 1.25f;

    /// <summary>プレイヤー → 信頼(0〜100)</summary>
    private Dictionary<byte, float> trust;
    /// <summary>名前の横に出しているゲージの段階(変わった時だけ名前を送り直す)</summary>
    private Dictionary<byte, int> shownLevel;
    private int fails;
    private bool vanished;
    private float vanishLeft;
    private float speedBeforeVanish;
    private SystemTypes? targetRoom;
    private float stayTime;
    private bool roomDone;
    private int lastShownStay = -1;

    private int MaxFails => OptionFailsToDie.GetInt();

    // ───── キルはしない(本人の画面はインポスター扱いなのでキルボタンは使えないようにする) ─────
    public bool IsKiller => false;
    public bool CanUseKillButton() => false;
    public bool CanUseSabotageButton() => false;
    public bool CanUseImpostorVentButton() => false;
    public float CalculateKillCooldown() => 255f;
    public void OnCheckMurderAsKiller(MurderInfo info)
    {
        if (!info.IsSuicide) info.DoKill = false;
    }

    public override void ApplyGameOptions(IGameOptions opt)
    {
        AURoleOptions.PhantomCooldown = OptionVanishCooldown.GetFloat();
        AURoleOptions.PhantomDuration = OptionVanishDuration.GetFloat();
        opt.SetVision(false);
    }

    public override void Add()
    {
        if (AmongUsClient.Instance.AmHost) ChooseRoom();
    }

    // ───── 透明(ファントムボタン) ─────
    /// <summary>透明はこの役職で行う(本編のファントムと同じボタンの動きにする)</summary>
    public override bool HandlesVanishItself => true;

    public override bool OnCheckVanish(ref float killCooldown, ref bool canResetAbilityCooldown)
    {
        killCooldown = -1f;
        canResetAbilityCooldown = false;
        if (!AmongUsClient.Instance.AmHost || !Player.IsAlive() || !GameStates.IsInTask || vanished || MeetingHud.Instance != null)
        {
            // 使えない時は、本人のボタンだけ元に戻す
            SendAppearToSelf();
            return false;
        }
        SetVanish(true);
        return false;
    }

    private void SendAppearToSelf()
    {
        var clientId = Player.GetClientId();
        if (clientId == -1 || Player.AmOwner) return;
        var writer = AmongUsClient.Instance.StartRpcImmediately(Player.NetId, (byte)RpcCalls.StartAppear, SendOption.Reliable, clientId);
        writer.Write(false);
        AmongUsClient.Instance.FinishRpcImmediately(writer);
    }

    /// <summary>透明の間だけファントムに見せている人(この人たちの画面で透明になる)</summary>
    private readonly List<int> phantomViewers = new();

    /// <summary>
    /// ほかの人の画面でアンコンシャスをファントムに見せてよいか。
    /// インポスター側の人・自分の画面でだけインポスターの人(ジャッカルなど)にファントムを見せると、
    /// 仲間(インポスター)に見えてしまうので、その人たちには見せない(その人たちからは透明にならない)
    /// </summary>
    private bool CanShowPhantomTo(PlayerControl viewer)
        => viewer != null && viewer.PlayerId != Player.PlayerId && !viewer.AmOwner && viewer.IsAlive()
            && !Crewmate.GuardDog.IsRealImpostorSide(viewer) && !Crewmate.GuardDog.SeesImpostorsAsCrew(viewer);

    private void SetVanish(bool on)
    {
        if (vanished == on) return;
        vanished = on;
        if (on)
        {
            // 本編はファントムの人しか透明にしないので、透明の間だけその人たちの画面でファントムに見せる(送った順に届く)
            phantomViewers.Clear();
            foreach (var viewer in Main.AllPlayerControls)
            {
                if (!CanShowPhantomTo(viewer)) continue;
                var clientId = viewer.GetClientId();
                if (clientId == -1) continue;
                Player.RpcSetRoleDesync(RoleTypes.Phantom, clientId);
                phantomViewers.Add(clientId);
            }
        }
        // 透明にする / 戻す(全員に送る。ファントムに見えていない人の画面では何も起きない)
        var writer = AmongUsClient.Instance.StartRpcImmediately(Player.NetId, (byte)(on ? RpcCalls.StartVanish : RpcCalls.StartAppear), SendOption.Reliable, -1);
        if (!on) writer.Write(true);
        AmongUsClient.Instance.FinishRpcImmediately(writer);
        try { Player.SetRoleInvisibility(on, true, true); } catch { }
        if (!on && phantomViewers.Count > 0)
        {
            // 姿を現す演出が終わってから、クルーに戻す
            var viewers = phantomViewers.ToArray();
            phantomViewers.Clear();
            _ = new LateTask(() =>
            {
                if (Player == null) return;
                foreach (var clientId in viewers) Player.RpcSetRoleDesync(RoleTypes.Crewmate, clientId);
            }, 0.6f, "Unconscious.RestoreRole");
        }
        // 透明の間は足が少し速い
        if (on)
        {
            speedBeforeVanish = Main.AllPlayerSpeed.TryGetValue(Player.PlayerId, out var s) ? s : Main.NormalOptions.PlayerSpeedMod;
            Main.AllPlayerSpeed[Player.PlayerId] = speedBeforeVanish * VanishSpeedRate;
            vanishLeft = OptionVanishDuration.GetFloat();
        }
        else
        {
            Main.AllPlayerSpeed[Player.PlayerId] = speedBeforeVanish;
        }
        Player.MarkDirtySettings();
        Logger.Info($"{Player.GetNameWithRole()} : {(on ? "透明になった" : "姿を現した")}", nameof(Unconscious));
    }

    /// <summary>
    /// 透明の時にボタンをもう一度押した(早めに姿を現す)。ホストの画面ではクルーなので本編は何もしないため、こちらで戻す
    /// </summary>
    [HarmonyLib.HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.CheckAppear))]
    private static class CheckAppearPatch
    {
        public static bool Prefix(PlayerControl __instance)
        {
            if (!AmongUsClient.Instance.AmHost || __instance?.GetRoleClass() is not Unconscious u) return true;
            if (u.vanished) u.SetVanish(false);
            return false;
        }
    }

    /// <summary>
    /// 透明のまま死んだ時は、何も送らずに状態だけ戻す(クルーに戻すと幽霊の役職を上書きして、生きているように見えてしまう)
    /// </summary>
    public override void OnMurderPlayerAsTarget(MurderInfo info)
    {
        if (!vanished) return;
        vanished = false;
        phantomViewers.Clear();
        Main.AllPlayerSpeed[Player.PlayerId] = speedBeforeVanish;
    }

    // ───── 部屋 ─────
    private void ChooseRoom()
    {
        roomDone = false;
        stayTime = 0f;
        lastShownStay = -1;
        var rooms = ShipStatus.Instance?.AllRooms?.ToArray()
            // 通路と外(マップの外側の広い場所)は除く。部屋の一覧は今のマップのもの
            .Where(r => r != null && r.roomArea != null && r.RoomId is not (SystemTypes.Hallway or SystemTypes.Outside))
            .Select(r => r.RoomId).Distinct().ToArray();
        if (rooms == null || rooms.Length == 0) { targetRoom = null; return; }
        targetRoom = rooms[IRandom.Instance.Next(rooms.Length)];
        Logger.Info($"{Player.GetNameWithRole()} : 行き先 = {targetRoom}", nameof(Unconscious));
    }

    /// <summary>部屋の名前(本編の翻訳を使う。全部のマップの部屋に名前がある)</summary>
    private static string RoomName(SystemTypes room)
    {
        try
        {
            var name = DestroyableSingleton<TranslationController>.Instance.GetString(room);
            if (!string.IsNullOrEmpty(name)) return name;
        }
        catch { }
        return Translator.GetString(room.ToString());
    }

    // ───── 毎フレーム: 部屋・信頼・透明の時間 ─────
    public override void OnFixedUpdate(PlayerControl player)
    {
        if (!AmongUsClient.Instance.AmHost || !Player.IsAlive()) return;
        if (!GameStates.IsInTask || MeetingHud.Instance != null || ExileController.Instance != null || !Main.introDestroyed) return;
        var dt = Time.fixedDeltaTime;
        var notify = false;

        if (vanished)
        {
            vanishLeft -= dt;
            if (vanishLeft <= 0f) SetVanish(false);
        }

        // 部屋にいた時間
        if (targetRoom != null && !roomDone && Player.GetPlainShipRoom()?.RoomId == targetRoom)
        {
            stayTime += dt;
            var need = OptionStaySeconds.GetFloat();
            if (stayTime >= need)
            {
                roomDone = true;
                notify = true;
                Logger.Info($"{Player.GetNameWithRole()} : {targetRoom} に居られた", nameof(Unconscious));
            }
            else
            {
                var shown = Mathf.CeilToInt(need - stayTime);
                if (shown != lastShownStay) { lastShownStay = shown; notify = true; }
            }
        }

        // 近くの人との信頼
        var gain = dt / Mathf.Max(OptionTrustSeconds.GetFloat(), 0.1f) * 100f;
        var pos = Player.GetTruePosition();
        foreach (var pc in Main.AllAlivePlayerControls)
        {
            if (pc.PlayerId == Player.PlayerId) continue;
            if (Vector2.Distance(pos, pc.GetTruePosition()) > TrustRange) continue;
            trust.TryGetValue(pc.PlayerId, out var t);
            if (t >= 100f) continue;
            t = Mathf.Min(100f, t + gain);
            trust[pc.PlayerId] = t;
            if (Level(t) != (shownLevel.TryGetValue(pc.PlayerId, out var l) ? l : 0)) notify = true;
        }

        if (notify) Utils.NotifyRoles(SpecifySeer: Player);
    }

    // ───── 会議 ─────
    public override void OnStartMeeting()
    {
        if (vanished) SetVanish(false);
        if (!AmongUsClient.Instance.AmHost || !Player.IsAlive() || targetRoom == null) return;
        if (roomDone) return;
        fails++;
        Logger.Info($"{Player.GetNameWithRole()} : {targetRoom} に行けなかった ({fails}/{MaxFails})", nameof(Unconscious));
        var room = RoomName(targetRoom.Value);
        if (MaxFails > 0 && fails >= MaxFails)
        {
            Logger.Info($"{Player.GetNameWithRole()} : 失敗が{MaxFails}回になったので自殺", nameof(Unconscious));
            MeetingHudPatch.TryAddAfterMeetingDeathPlayers(CustomDeathReason.Suicide, Player.PlayerId);
            _ = new LateTask(() => Utils.SendMessageAutoSplit($"{room}に行けなかった…\n失敗が{MaxFails}回になったので、会議の後に自殺します。", true, Title, Player.PlayerId), 4f, "Unconscious.Fail");
        }
        else
        {
            var left = MaxFails > 0 ? $"(あと{MaxFails - fails}回失敗すると自殺)" : "";
            _ = new LateTask(() => Utils.SendMessageAutoSplit($"{room}に行けなかった…{left}", true, Title, Player.PlayerId), 4f, "Unconscious.Fail");
        }
    }

    public override void AfterMeetingTasks()
    {
        if (!AmongUsClient.Instance.AmHost || !Player.IsAlive()) return;
        ChooseRoom();
        Utils.NotifyRoles(SpecifySeer: Player);
    }

    /// <summary>投票された時に呼ぶ(CastVotePatch)。自分に投票した人との信頼が減る</summary>
    public static void OnVote(byte voterId, byte targetId)
    {
        foreach (var u in CustomRoleManager.AllActiveRoles.Values.OfType<Unconscious>())
        {
            if (u.Player == null || u.Player.PlayerId != targetId || voterId == targetId) continue;
            u.trust.TryGetValue(voterId, out var t);
            var newT = Mathf.Max(0f, t - OptionVotePenalty.GetInt());
            u.trust[voterId] = newT;
            Logger.Info($"{u.Player.GetNameWithRole()} : {voterId} に投票されたので信頼 {t:0} → {newT:0}", nameof(Unconscious));
        }
    }

    // ───── 表示 ─────
    private static readonly string[] Gauge = { "▁", "▂", "▃", "▄", "▅", "▆", "▇", "█" };
    /// <summary>信頼の段階(0〜7、満タンは 8)</summary>
    private static int Level(float t) => t >= 100f ? 8 : Mathf.Clamp((int)(t / 12.5f), 0, 7);

    /// <summary>名前の横に信頼のゲージを出す(アンコンシャス本人の画面だけ)</summary>
    public override string GetMark(PlayerControl seer, PlayerControl seen = null, bool isForMeeting = false)
    {
        seen ??= seer;
        if (seer != Player || seen == Player || !seen.IsAlive()) return "";
        trust.TryGetValue(seen.PlayerId, out var t);
        var level = Level(t);
        shownLevel[seen.PlayerId] = level;
        return level >= 8
            ? Utils.ColorString(new Color32(255, 215, 0, 255), "█")
            : Utils.ColorString(RoleInfo.RoleColor, Gauge[level]);
    }

    public override string GetLowerText(PlayerControl seer, PlayerControl seen = null, bool isForMeeting = false, bool isForHud = false)
    {
        seen ??= seer;
        if (seer != Player || seen != Player || isForMeeting || !Player.IsAlive() || targetRoom == null) return "";
        var room = RoomName(targetRoom.Value);
        if (roomDone) return Utils.ColorString(RoleInfo.RoleColor, $"{room}に行けた");
        var need = OptionStaySeconds.GetFloat();
        var left = Mathf.Max(0, Mathf.CeilToInt(need - stayTime));
        return Utils.ColorString(RoleInfo.RoleColor, $"行き先: {room} (あと{left}秒いる)");
    }

    public override string GetProgressText(bool comms = false)
    {
        var full = trust.Count(kv => kv.Value >= 100f);
        var failText = MaxFails > 0 ? $" 失敗{fails}/{MaxFails}" : "";
        return Utils.ColorString(RoleInfo.RoleColor, $"(信頼{full}人{failText})");
    }

    // ───── 勝利: 信頼が満タンの人が勝ったら共存勝利 ─────
    public bool CheckWin(ref CustomRoles winnerRole)
    {
        if (!Player.IsAlive()) return false;
        foreach (var (id, t) in trust)
        {
            if (t < 100f) continue;
            var pc = Utils.GetPlayerById(id);
            if (pc != null && WillWin(pc)) return true;
        }
        return false;
    }

    /// <summary>
    /// その人が勝者になるか。トナカイ側(覚醒したトナカイとプレゼントしたサンタ)は、勝者に入るのがこの判定より後なので、
    /// トナカイの勝利かどうかで決める(ほかの勝利ではサンタは勝てない)
    /// </summary>
    private static bool WillWin(PlayerControl pc)
    {
        if (CustomWinnerHolder.CantWinPlayerIds.Contains(pc.PlayerId)) return false;
        if (pc.Is(CountTypes.Reindeer)) return CustomWinnerHolder.WinnerTeam == CustomWinner.Reindeer;
        return CustomWinnerHolder.WinnerIds.Contains(pc.PlayerId) || CustomWinnerHolder.WinnerRoles.Contains(pc.GetCustomRole());
    }
}
