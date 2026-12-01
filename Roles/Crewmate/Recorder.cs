using System.Collections.Generic;
using System.Linq;
using AmongUs.GameOptions;
using UnityEngine;

using TownOfHost.Roles.Core;

namespace TownOfHost.Roles.Crewmate;

public sealed class Recorder : RoleBase
{
    public static readonly SimpleRoleInfo RoleInfo =
        SimpleRoleInfo.Create(
            typeof(Recorder),
            player => new Recorder(player),
            CustomRoles.Recorder,
            () => RoleTypes.Crewmate,
            CustomRoleTypes.Crewmate,
            29200,
            SetupOptionItem,
            "rcd",
            OptionSort: (6, 4),
            introSound: () => GetIntroSound(RoleTypes.Crewmate)
        );
    public Recorder(PlayerControl player)
        : base(RoleInfo, player)
    {
        TaskTrigger = OptionTaskTrigger.GetInt();
    }
    private List<(byte, SystemTypes)> Rooms = new();
    private const float Distance = 1.8f;
    #region Option
    private static OptionItem OptionTaskTrigger;
    private static int TaskTrigger;
    private static void SetupOptionItem()
    {
        OptionTaskTrigger = IntegerOptionItem.Create(RoleInfo, 10, GeneralOption.TaskTrigger, new(0, 99, 1), 7, false)
            .SetValueFormat(OptionFormat.Pieces);
        OverrideTasksData.Create(RoleInfo, 20);
    }
    #endregion
    private bool IsContainsRooms(PlayerControl pc)
    {
        if (pc is null || pc.GetPlainShipRoom() is null) return false;
        var room = pc.GetPlainShipRoom().RoomId;
        foreach (var tuple in Rooms)
        {
            if (tuple.Item1 == pc.PlayerId && tuple.Item2 == room) return true;
        }
        return false;
    }
    private void SendRooms()
    {
        string sends = "";
        
        foreach (var tuple in Rooms)
        {
            var id = tuple.Item1;
            var pc = PlayerCatch.GetPlayerById(id);
            if (pc is null)
            {
                Logger.Error("pcがnull", nameof(Recorder));
                continue;
            }
            else if (Is(pc))
            {
                Logger.Error("pcが自分", nameof(Recorder));
                continue;
            }
            sends += $"{pc.GetPlayerColorAndText()}に{GetString($"{tuple.Item2}")}ですれ違ったようだ...\n";
        }
        Utils.SendMessage(sends, Player?.PlayerId ?? 255);

        Rooms.Clear();
    }
    public override void OnFixedUpdate(PlayerControl player)
    {
        if (!MyTaskState.HasCompletedEnoughCountOfTasks(TaskTrigger) || player is null) return;
        foreach (var pc in PlayerCatch.AllAlivePlayerControls.Where(p => p != null && !IsContainsRooms(p) && Vector2.Distance(player.GetTruePosition(), p.GetTruePosition()) <= Distance && !Is(p)))
        {
            if (pc.GetPlainShipRoom() is null) continue;
            Rooms.Add((pc.PlayerId, pc.GetPlainShipRoom().RoomId));
        }
    }
    public override void OnStartMeeting()
    {
        _ = new LateTask(
            () => SendRooms()
            , 4f, "");
    }
}
