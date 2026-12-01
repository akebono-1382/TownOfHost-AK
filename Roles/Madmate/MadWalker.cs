/*
using AmongUs.GameOptions;

using TownOfHost.Roles.Core;
using Hazel;
using TownOfHost.Roles.Core.Interfaces;

namespace TownOfHost.Roles.Madmate;

public sealed class MadWalker : RoleBase, IRoomTasker
{
    public static readonly SimpleRoleInfo RoleInfo =
        SimpleRoleInfo.Create(
            typeof(MadWalker),
            player => new MadWalker(player),
            CustomRoles.MadWalker,
            () => RoleTypes.Crewmate,
            CustomRoleTypes.Madmate,
            29300,
            SetupOptionItem,
            "mwa",
            OptionSort: (2, 6),
            //from: From.TownOfHost_K,
            Desc: () => GetString("WalkerDescNotNeed")
        );
    public MadWalker(PlayerControl player)
    : base(
        RoleInfo,
        player,
        () => HasTask.ForRecompute
    )
    {
        completeroom = 0;
    }
    enum OptionName
    {
        WalkerWalkTaskCount,
    }
    int completeroom;
    public static OptionItem WalkTaskCount;
    static void SetupOptionItem()
    {
        WalkTaskCount = IntegerOptionItem.Create(RoleInfo, 10, OptionName.WalkerWalkTaskCount, (1, 99, 1), 5, false);
    }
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
                break;
        }
    }

    enum RPC_Types
    {
        ChengeRoom,
        CompleteRoom
    }
}
*/