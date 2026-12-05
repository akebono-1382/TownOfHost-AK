using System.Collections.Generic;
using System.Linq;
using TownOfHost.Roles.Core;
using UnityEngine;
using static TownOfHost.Options;

namespace TownOfHost.Roles.AddOns.Common
{
    public static class Loyal
    {
        private static readonly int Id = 29600;
        private static Color RoleColor = UtilsRoleText.GetRoleColor(CustomRoles.Loyal);
        public static string SubRoleMark = Utils.ColorString(RoleColor, "→");
        public static readonly CustomRoles[] remove =
        {
            CustomRoles.King,
            CustomRoles.Madonna,

            CustomRoles.Emptiness,
            CustomRoles.Amnesiac,
            CustomRoles.SKMadmate,
            CustomRoles.HASFox,
            CustomRoles.HASTroll,
            CustomRoles.GM,
            CustomRoles.TaskPlayerB,
        };
        public static readonly IEnumerable<CustomRoles> ValidRoles = CustomRolesHelper.AllRoles.Where(role => !remove.Contains(role));
        public static void SetupCustomOption()
        {
            SetupRoleOptions(Id, TabGroup.Addons, CustomRoles.Loyal);
            AddOnsAssignData.Create(Id + 10, CustomRoles.Loyal, true, true, true, true);
        }
    }
}
