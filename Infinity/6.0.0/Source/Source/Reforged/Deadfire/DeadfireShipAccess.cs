using Game;
using Game.GameData;
using Game.UI;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireShipAccess
    {
        internal static bool IsDockedInCurrentPort()
        {
            GameState game = GameState.Instance;
            ShipCrewManager crew = ShipCrewManager.Instance;
            if (game == null || game.IsAtSea || crew == null || crew.DockedState != ShipDockedState.AtCity ||
                !(crew.DockedLocation is MapGameData dockMap) || Onyx.DataObject.IsNullOrEmpty(game.CurrentMap))
                return false;

            CityGameData dock = UICityMapManager.GetCityForMap(dockMap);
            CityGameData here = UICityMapManager.GetCityForMap(game.CurrentMap);
            return !Onyx.DataObject.IsNullOrEmpty(dock) && !Onyx.DataObject.IsNullOrEmpty(here) && dock.ID == here.ID;
        }
    }
}
