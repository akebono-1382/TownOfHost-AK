using AmongUs.GameOptions;
using Hazel;

using TownOfHost.Roles.Core;
using TownOfHost.Roles.Core.Interfaces;

namespace TownOfHost.Roles.Impostor;

public sealed class EvilWalker : RoleBase, IRoomTasker, IImpostor
{
    public static readonly SimpleRoleInfo RoleInfo =
        SimpleRoleInfo.Create(
            typeof(EvilWalker),
            player => new EvilWalker(player),
            CustomRoles.EvilWalker,
            () => RoleTypes.Impostor,
            CustomRoleTypes.Impostor,
            29400,
            SetupOptionItem,
            "ewa",
            OptionSort: (2, 11)
        );
    public EvilWalker(PlayerControl player)
    : base(
        RoleInfo,
        player,
        () => HasTask.ForRecompute
    )
    {
        completeroom = 0;
        CanVent = OptionCanVent.GetBool();
        CanKill = OptionCanKill.GetBool();
        KillCooldown = OptionKillCooldown.GetFloat();
    }
    enum OptionName
    {
        WalkerWalkTaskCount, UltraStarCankill,
    }
    int completeroom;
    private static OptionItem OptionCanVent; static bool CanVent;
    public static OptionItem OptionCanKill; static bool CanKill;
    private static OptionItem OptionKillCooldown; static float KillCooldown;
    public static OptionItem WalkTaskCount;
    static void SetupOptionItem()
    {
        SoloWinOption.Create(RoleInfo, 9);
        WalkTaskCount = IntegerOptionItem.Create(RoleInfo, 10, OptionName.WalkerWalkTaskCount, (1, 99, 1), 22, false);
        OptionCanVent = BooleanOptionItem.Create(RoleInfo, 13, GeneralOption.CanVent, false, false);
        OptionCanKill = BooleanOptionItem.Create(RoleInfo, 11, OptionName.UltraStarCankill, false, false);
        OptionKillCooldown = FloatOptionItem.Create(RoleInfo, 12, GeneralOption.KillCooldown, OptionBaseCoolTime, 40f, false, OptionCanKill)
            .SetValueFormat(OptionFormat.Seconds);
    }
    bool IKiller.CanKill => CanKill;
    bool IKiller.CanUseImpostorVentButton() => CanVent;
    public float CalculateKillCooldown() => KillCooldown;
    int? IRoomTasker.GetMaxTaskCount() => WalkTaskCount.GetInt();
    bool IRoomTasker.IsAssignRoomTask() => completeroom != WalkTaskCount.GetInt();
    void CheckFin()
    {
        if (MyTaskState.CompletedTasksCount < MyTaskState.AllTasksCount) return;
        UtilsGameLog.AddGameLog("Task", string.Format(Translator.GetString("Taskfin"), UtilsName.GetPlayerColorAndText(Player, true)));
    }
    void IRoomTasker.OnComplete(int completeroom)
    {
        this.completeroom = completeroom;
        SendRPC_CompleteRoom(completeroom);
        CheckFin();
        MyTaskState.Update(Player);
        if (completeroom >= WalkTaskCount.GetInt() && Player.IsAlive())
        {
            CustomWinnerHolder.ResetAndSetAndChWinner(CustomWinner.Impostor, Player.PlayerId, hantrole: CustomRoles.EvilWalker);
        }
    }
    void IRoomTasker.ChangeRoom(PlainShipRoom TaskRoom)
    {
        SendRPC_ChengeRoom(TaskRoom);
    }
    public override string GetLowerText(PlayerControl seer, PlayerControl seen = null, bool isForMeeting = false, bool isForHud = false)
    {
        seen ??= seer;
        if (isForMeeting || seer != seen) return "";
        return (seer.GetRoleClass() as IRoomTasker)?.GetLowerText(seer, RoleInfo.RoleColorCode) ?? "";
    }
    public void SendRPC_CompleteRoom(int completeroom)
    {
        using var sender = CreateSender();
        sender.Writer.WritePacked((int)RPC_Types.CompleteRoom);
        sender.Writer.Write(completeroom);
    }
    public void SendRPC_ChengeRoom(PlainShipRoom TaskPSR)
    {
        using var sender = CreateSender();
        sender.Writer.WritePacked((int)RPC_Types.ChengeRoom);
        sender.Writer.Write((byte)TaskPSR.RoomId);
    }
    public override void ReceiveRPC(MessageReader reader)
    {
        var iroomtasker = Player.GetRoleClass() is IRoomTasker roomTasker ? roomTasker : null;
        switch ((RPC_Types)reader.ReadPackedInt32())
        {
            case RPC_Types.ChengeRoom:
                iroomtasker?.ReceiveRoom(Player.PlayerId, reader);
                break;
            case RPC_Types.CompleteRoom:
                var a = MessageReader.Get(reader);
                iroomtasker?.ReceiveCompleteRoom(Player.PlayerId, reader);
                completeroom = a.ReadInt32();
                MyTaskState.Update(Player);
                if (completeroom >= WalkTaskCount.GetInt() && Player.IsAlive())
                {
                    CustomWinnerHolder.ResetAndSetAndChWinner(CustomWinner.Impostor, Player.PlayerId, hantrole: CustomRoles.EvilWalker);
                }
                break;
        }
    }

    enum RPC_Types
    {
        ChengeRoom,
        CompleteRoom
    }
}