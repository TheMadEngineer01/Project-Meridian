using System;
using System.Collections.Generic;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class ToolkitProvenance
    {
        private static readonly Dictionary<Guid, string> Descriptions = new Dictionary<Guid, string>();

        static ToolkitProvenance()
        {
            Add("Merchant stock in Tikawara’s Huana village.",
                "9e05616f-b9be-4875-a9a3-034953ca3d8d", // Acina's Tricorn
                "11cb1992-2d16-4b64-ac39-52bf19c2b02f", // Fine Robe
                "f58ce760-87af-4f3d-976a-df4bc4206d7a", // Fine Breastplate
                "d67b339f-3d90-4e80-af21-5d8f53decf43", // Brigandine
                "982e3d9d-ce45-4796-8c12-b094879dc770", // Pistol
                "d48a67f1-1abf-4831-adcf-df95ad69dfad", // Swordsman's Bracers
                "ecd2d8f6-7f75-4098-b857-263ff8fd6e41", // Stormturner Cloak
                "5e5c320f-49b2-41cd-94c3-f4b3235596d4", // Scroll of Binding Web
                "716f830a-889c-4fea-b9d2-6a624a84c870"); // Scroll of Withdraw
            Add("Market merchant stock in Port Maje Harbor.",
                "0a900dd5-4593-46c6-b9ca-67032217504e", // Shattered Vengeance
                "1752a200-b88c-48fe-b9eb-7ff63b024a10"); // Physicker's Belt
            Add("Trading post stock in Port Maje Harbor.",
                "ac2efb00-de29-4dbe-825f-f061b13555ab", // Battle-Worn Grimoire
                "1c498430-a1ee-4402-bbca-5c7e0a1e76cd", // Ring of Minor Deflection
                "43149fee-92c8-4c46-9e5a-f52357e0873f"); // Antidote
            Add("Eofania’s stock in Port Maje’s Huana settlement.",
                "cd94b3d3-58be-43fc-9519-ea1703a9314c"); // Shorewalker Sandals
            Add("Eofania’s rotating stock in Port Maje’s Huana settlement. Availability varies.",
                "c9b3ab6f-4eec-4cab-aab7-2fd8d9770c4d", // Fire Kelp
                "e253a1c6-5e1c-409a-8666-e27243f3b703", // Hagfish
                "46b41b27-adbc-4586-b5bb-e71588bbb66c", // Koiki Fruit
                "5def79b0-1dc0-407d-b4ee-9c782ecfa9c5", // Blood Moss
                "688d451c-c2a9-49c5-81b5-d64f1d315ea3", // Rahi Pods
                "da73b3da-f763-4a1a-a22a-ee4f0a0d9705"); // Aquamarine
            Add("Tavern stock at the Kraken’s Eye in Port Maje Harbor.",
                "a8ac2de7-25f9-4f05-9c6d-f0eb46b60620", // Midnight Mead
                "69a0a38a-bc92-41ae-b2e7-6c97d318b023", // Ale
                "96343a72-6c2e-4a2e-a90a-49e567ff3a4e"); // Mariner's Porridge
            Add("Port Maje Harbor’s bonus vendor. Requires the Berath’s Blessing that adds the unique-items vendor.",
                "48f52df5-dbe5-49c9-87f4-702c3a04195d", // The Magnificent Escape Cape
                "82d0276f-1c4d-444b-b820-dd911d426656", // The Amazing and Truly Incredible Instant Potion Belt
                "3d17c4cd-9b5d-46b7-b60a-8ffcd145382b", // Firethrower's Gloves
                "b30033c7-2e5e-4fcc-bf71-479b8905c9ce", // Grimoire of Spark and Flame
                "c157b2c6-1798-4e0c-a97b-90a7ccf1ee62"); // Trollhide Belt
            Add("Marihi’s armory in Periki’s Overlook, Neketaka. The legacy history must record that the Devil of Caroc spared Harmke.",
                "1a2a2118-230c-4538-936a-0f8f43daeb83"); // Devil of Caroc Breastplate
            Add("Fish vendor stock in Sayuka. That route requires Galawain to be angered and the spear to be unclaimed.",
                "46b42514-5946-47cd-abe5-b66d8e694df5"); // Mohora Tanga
            Add("Loot on a workshop table in Hasongo.",
                "51c0b84a-a8de-4a83-871e-0a3baba3634b"); // Hasongo Workshop Records
            Add("Atello Valera can award this on eligible dialogue routes in Queen’s Berth, Neketaka.",
                "843c6598-a740-4dea-a226-6683b006af56"); // Duskfall
            Add("Ezzali Bardatto can award this on an eligible quest route in Queen’s Berth, Neketaka.",
                "54069d6d-0106-4771-9ef6-6462b5c8f295"); // Bardatto's Luxury
            Add("Erol or Bishop can grant this through different dialogue routes in Port Maje.",
                "8e0aa96f-1726-43aa-8d67-a3a1c3816cdd"); // Drunkard's Regret
            Add("Mokeha can hand this over through eligible dialogue in Port Maje’s Huana settlement.",
                "63534c5c-1f2a-4b29-b036-262fc35c3310"); // Rinco's Coinpurse
            Add("Obtained on an eligible Oderisi dialogue route at the Engwithan Digsite, Port Maje.",
                "d6ea01f6-65bd-471c-a183-889a57974362"); // Animancers' Notes
            Add("The Kraken’s Eye tavernkeeper in Port Maje Harbor can give this through eligible dialogue.",
                "d306c085-997a-476e-aa40-bfeb722c023b"); // Tavern upstairs key
        }

        internal static string Describe(Guid itemId) => Descriptions.TryGetValue(itemId, out string description) ? description : null;

        internal static bool Matches(Guid itemId, string query)
        {
            string description = Describe(itemId);
            if (description == null || string.IsNullOrWhiteSpace(query))
                return false;
            string searchable = description.Replace('’', '\'');
            foreach (string term in query.Replace('’', '\'').Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
            {
                if (searchable.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0)
                    return false;
            }
            return true;
        }

        private static void Add(string description, params string[] itemIds)
        {
            foreach (string id in itemIds)
                Descriptions.Add(new Guid(id), description);
        }
    }
}
