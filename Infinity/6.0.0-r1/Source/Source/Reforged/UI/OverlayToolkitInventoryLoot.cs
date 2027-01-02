using System;
using System.Linq;
using Game;
using Game.UI;
using UnityEngine;
using Inv = UnityConsole.Reforged.Deadfire.DeadfireInventory;
using D = UnityConsole.Reforged.Deadfire.DeadfireInventoryCategory;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private bool lootAtSea;
        private Guid[] reviewedLoot;
        private static readonly D[] LootGroups = { D.All, D.Weapons, D.Armor, D.Shields, D.Accessories, D.Capes, D.Consumables, D.Ingredients, D.Other };
        private static int NextLootStep(int value, params int[] values) => values[(Array.IndexOf(values, value) + 1) % values.Length];

        // Closed overlay only. Keep the toast passive so it cannot intercept gameplay input.
        private void DrawLootNotice()
        {
            if (!Inv.Notification.Pending || Event.current.type != EventType.Repaint || !Application.isFocused ||
                !GameState.IsInGameSession || GameState.IsLoading || GameState.IsInSceneTransition ||
                GameState.HasPendingMap || GameState.InCombat || GameState.IsCutsceneOrConversationRunning()) return;
            var player = GameState.PlayerCharacter;
            var timer = TimeController.Instance;
            var fade = FadeManager.Instance;
            var ui = UIWindowManager.Instance;
            if (player == null || !Inv.Notification.Show(player.SessionID,
                timer != null && !timer.IsPaused && !timer.IsUiPaused && !player.BlockPlayerInput &&
                fade != null && !fade.IsFadeActive() && fade.FadeValue <= 0.01f &&
                ui != null && !ui.WindowHasHudHidden && UIWindowManager.KeyInputAvailable && UIWindowManager.MouseInputAvailable,
                Time.unscaledDeltaTime)) return;
            string summary = L("loot.summary", "Collected {0} · left or expired {1} · drops waiting for approval {2}",
                Inv.LootCollected, Inv.LootSkipped, Inv.LootPending) + "\n" +
                L("safe.loot.units", "Units awaiting approval {0} · tracked but unreviewed {1}", Inv.LootAwaitingUnits, Inv.LootTrackedUnits);
            float width = Mathf.Min(680, Screen.width - 30);
            float y = CaptainLootTop;
            float height = helpStyle.CalcHeight(new GUIContent(summary), width - 20);
            float x = (Screen.width - width) * 0.5f;
            Fill(new Rect(x, y, width, height + 12), Surface);
            GUI.Label(new Rect(x + 10, y + 6, width - 20, height), summary, helpStyle);
        }

        partial void AddLootRows()
        {
            foreach (bool sea in new[] { false, true })
            {
                var p = Inv.LootSettings(sea);
                ItemRow((sea ? "Boarding" : "Land") + "  ·  " + (p.Confirm ? "Ask" : "Auto") +
                    "  ·  " + InventoryCategoryName(p.Category) + "  ·  minimum " + p.MinValue +
                    "  ·  notice " + p.NoticeSeconds + " s" + (p.CombatEnd ? "  ·  combat end" : "") +
                    (p.Cinematic ? "  ·  cinematic" : "") + (p.Exit ? "  ·  area exit" : ""));
            }
            var profile = Inv.LootSettings(lootAtSea);
            string Toggle(bool yes) => LocalAction(yes ? "On" : "Off");
            void Setting(string label, Action set) => ItemRow(label, () =>
            {
                reviewedLoot = null;
                set();
                profile.Settings(true);
            });
            if (reviewedLoot != null)
            {
                var pending = Inv.AwaitingLoot.Where(d => reviewedLoot.Contains(d.Id)).ToArray();
                ItemRow(L("loot.review", "Live drops to review · {0}. Approval covers only these IDs. Expired drops stay excluded.", pending.Length));
                foreach (var d in pending)
                    if (d.Options.Preview) ItemRow(d.Name + " × " + d.Units + " · " + d.Id.ToString("N").Substring(0, 8));
                ItemRow(L("loot.decline", "Decline and leave at source"), () => { Inv.DecideLoot(reviewedLoot, false); reviewedLoot = null; });
                ItemRow(L("loot.approve", "Collect eligible reviewed drops"), () => { Inv.DecideLoot(reviewedLoot, true); reviewedLoot = null; });
                return;
            }
            ItemRow(L("loot.enable", "Track new encounter drops · {0}", Toggle(Inv.LootEnabled)), () => Inv.EnableLoot(!Inv.LootEnabled));
            ItemRow(L("loot.scope", "Only actual enemy drops from battles tracked while enabled. Never claims ship cargo, boarding rewards, stolen property, quest items or scripted loot."));
            ItemRow(L("loot.summary", "Collected {0} · left or expired {1} · drops waiting for approval {2}",
                Inv.LootCollected, Inv.LootSkipped, Inv.LootPending));
            if (Inv.LootEnabled)
                ItemRow(L("safe.loot.units", "Units awaiting approval {0} · tracked but unreviewed {1}", Inv.LootAwaitingUnits, Inv.LootTrackedUnits));
            if (Inv.LootEnabled && Inv.LootPending > 0)
                ItemRow(L("loot.waiting", "Review pending collection"), () =>
                {
                    reviewedLoot = Inv.AwaitingLoot.Select(d => d.Id).ToArray();
                    BuildItemTools(true);
                });
            if (Inv.LootEnabled) ItemRow(L("loot.manual", "Check tracked drops now"), Inv.ManualLoot);
            ItemRow(lootAtSea ? L("loot.sea", "Profile · boarding battles") : L("loot.land", "Profile · land battles"), () => lootAtSea = !lootAtSea);
            Setting(L("loot.notice", "Summary after control returns · {0}",
                profile.NoticeSeconds == 0 ? Toggle(false) : L("loot.seconds.short", "{0} s", profile.NoticeSeconds)), () =>
            {
                profile.NoticeSeconds = NextLootStep(profile.NoticeSeconds, 0, 3, 5, 8);
                Inv.Notification.UpdateDuration(profile);
            });
            Setting(L("loot.names", "Show item preview · {0}", Toggle(profile.Preview)), () => profile.Preview = !profile.Preview);
            Setting(L("loot.confirm", "Ask before collecting · {0}", Toggle(profile.Confirm)), () => profile.Confirm = !profile.Confirm);
            ItemRow(profile.Confirm ? L("loot.consent", "Use Review pending collection to approve. Leaving the map forfeits pending claims.") :
                L("loot.automatic", "Automatic collection is authorized for new eligible drops on enabled triggers. Preview only records item details."));
            Setting(L("loot.trigger.combat", "At combat end · {0}", Toggle(profile.CombatEnd)), () => profile.CombatEnd = !profile.CombatEnd);
            Setting(L("loot.trigger.cut", "Before cinematics · {0}", Toggle(profile.Cinematic)), () => profile.Cinematic = !profile.Cinematic);
            Setting(L("loot.trigger.exit", "Before area exit · {0}", Toggle(profile.Exit)), () => profile.Exit = !profile.Exit);
            Setting(L("loot.value", "Minimum unit value · {0}", profile.MinValue),
                () => profile.MinValue = NextLootStep(profile.MinValue, 0, 5, 10, 20, 50, 100, 500, 1000));
            Setting(L("loot.unique", "Include unique gear · {0}", Toggle(profile.AllowUnique)), () => profile.AllowUnique = !profile.AllowUnique);
            Setting(L("loot.copper", "Include currency · {0}", Toggle(profile.IncludeMoney)), () => profile.IncludeMoney = !profile.IncludeMoney);
            Setting(L("loot.only", "Currency only · {0}", Toggle(profile.CurrencyOnly)), () => profile.CurrencyOnly = !profile.CurrencyOnly);
            Setting(L("loot.type", "Item type · {0}", InventoryCategoryName(profile.Category)),
                () => profile.Category = LootGroups[(Array.IndexOf(LootGroups, profile.Category) + 1) % LootGroups.Length]);
            Setting(profile.ToWatcher ? L("loot.watcher", "To Watcher · excess remains at source. Currency and ingredients go to the party.") :
                L("loot.stash", "To party stash · currency goes to the party purse"), () => profile.ToWatcher = !profile.ToWatcher);
            Setting(profile.Range == 0 ? L("loot.range.map", "Range · current encounter") : L("loot.range", "Range · {0} m", profile.Range),
                () => profile.Range = NextLootStep(profile.Range, 4, 8, 12, 20, 30, 60, 0));
            Setting(L("loot.wait", "Combat-end delay · {0} seconds", profile.Delay),
                () => profile.Delay = NextLootStep(profile.Delay, 0, 1, 2, 5, 10));
            foreach (string receipt in Inv.LootHistory) ItemRow(receipt);
        }
    }
}
