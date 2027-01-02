namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private static string LocalSource(string description)
        {
            switch (description)
            {
                case "Merchant stock in Tikawara’s Huana village.":
                    return L("source.tikawara", "Merchant stock in Tikawara’s Huana village.");
                case "Market merchant stock in Port Maje Harbor.":
                    return L("source.port-maje-market", "Market merchant stock in Port Maje Harbor.");
                case "Trading post stock in Port Maje Harbor.":
                    return L("source.port-maje-trader", "Trading post stock in Port Maje Harbor.");
                case "Eofania’s stock in Port Maje’s Huana settlement.":
                    return L("source.eofania", "Eofania’s stock in Port Maje’s Huana settlement.");
                case "Eofania’s rotating stock in Port Maje’s Huana settlement. Availability varies.":
                    return L("source.eofania-rotating", "Eofania’s rotating stock in Port Maje’s Huana settlement. Availability varies.");
                case "Tavern stock at the Kraken’s Eye in Port Maje Harbor.":
                    return L("source.krakens-eye-stock", "Tavern stock at the Kraken’s Eye in Port Maje Harbor.");
                case "Port Maje Harbor’s bonus vendor. Requires the Berath’s Blessing that adds the unique-items vendor.":
                    return L("source.port-maje-bonus", "Port Maje Harbor’s bonus vendor. Requires the Berath’s Blessing that adds the unique-items vendor.");
                case "Marihi’s armory in Periki’s Overlook, Neketaka. The legacy history must record that the Devil of Caroc spared Harmke.":
                    return L("source.marihi", "Marihi’s armory in Periki’s Overlook, Neketaka. The legacy history must record that the Devil of Caroc spared Harmke.");
                case "Fish vendor stock in Sayuka. That route requires Galawain to be angered and the spear to be unclaimed.":
                    return L("source.sayuka", "Fish vendor stock in Sayuka. That route requires Galawain to be angered and the spear to be unclaimed.");
                case "Loot on a workshop table in Hasongo.":
                    return L("source.hasongo", "Loot on a workshop table in Hasongo.");
                case "Atello Valera can award this on eligible dialogue routes in Queen’s Berth, Neketaka.":
                    return L("source.atello", "Atello Valera can award this on eligible dialogue routes in Queen’s Berth, Neketaka.");
                case "Ezzali Bardatto can award this on an eligible quest route in Queen’s Berth, Neketaka.":
                    return L("source.ezzali", "Ezzali Bardatto can award this on an eligible quest route in Queen’s Berth, Neketaka.");
                case "Erol or Bishop can grant this through different dialogue routes in Port Maje.":
                    return L("source.erol-or-bishop", "Erol or Bishop can grant this through different dialogue routes in Port Maje.");
                case "Mokeha can hand this over through eligible dialogue in Port Maje’s Huana settlement.":
                    return L("source.mokeha", "Mokeha can hand this over through eligible dialogue in Port Maje’s Huana settlement.");
                case "Obtained on an eligible Oderisi dialogue route at the Engwithan Digsite, Port Maje.":
                    return L("source.oderisi", "Obtained on an eligible Oderisi dialogue route at the Engwithan Digsite, Port Maje.");
                case "The Kraken’s Eye tavernkeeper in Port Maje Harbor can give this through eligible dialogue.":
                    return L("source.krakens-eye-dialogue", "The Kraken’s Eye tavernkeeper in Port Maje Harbor can give this through eligible dialogue.");
                default:
                    return description;
            }
        }
    }
}
