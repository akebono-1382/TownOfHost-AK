using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using TownOfHost.Attributes;
using TownOfHost.Roles.Core;

namespace TownOfHost;

public static class KickCan
{
    public static bool NowKickCanMode;
    [GameModuleInitializer]
    public static void Init()
    {
        NowKickCanMode = Options.CurrentGameMode is CustomGameMode.KickCan;
    }
    public static void OnFixedUpdate()
    {
        foreach (var pc in PlayerCatch.AllAlivePlayerControls.Where(p => p.Is(CustomRoles.Impostor)))
        {
            if (pc.GetPlainShipRoom().RoomId is not SystemTypes.Cafeteria)
            {

            }
        }
    }
}
