using System;
using System.Collections.Generic;
using System.Linq;
using Game;
using Game.GameData;
using UnityEngine;
using UnityConsole.Reforged.Deadfire;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        private void OpenSkill(Guid id)
        {
            if (!CharacterReady || CharacterBusy || DeadfireCharacterCreation.Available || id == Guid.Empty)
            { StaleSearch(); return; }
            Activate(Control.Party);
            ActivateCharacter(CharacterControl.Edit);
            int field = characterFields.ToList().FindIndex(f => f.Skill?.ID == id);
            if (field < 0) { ExitCharacterControls(); return; }
            characterFieldIndex = field;
            SelectCharacter(0);
        }

        private void StaleSearch()
        {
            notice = L("desk.changed", "State changed. Refresh the preview.");
            deskScroll = Vector2.zero;
        }

        private IEnumerable<bool> FindMerchants()
        {
            string vendor = L("find.vendor", "Merchant");
            var linked = new HashSet<Guid>();
            foreach (var shop in CaptainRules.LoadedStores())
            {
                var data = CaptainRules.Merchant(shop);
                Guid id = data?.ID ?? Guid.Empty;
                string address = CaptainRules.Address(shop);
                if (id != Guid.Empty) linked.Add(id);
                if (HasText(address))
                {
                    string title = data?.GetVendorName();
                    if (string.IsNullOrWhiteSpace(title)) title = shop.name;
                    string tag = title + " #" + shop.GetInstanceID();
                    results.Add(new Found { Label = vendor + " · " + L("find.live", "Loaded") + " · " + tag,
                        Detail = address, Open = () =>
                    {
                        if (shop == null || !CaptainRules.Here || !shop.gameObject.activeInHierarchy ||
                            (CaptainRules.Merchant(shop)?.ID ?? Guid.Empty) != id) { StaleSearch(); return; }
                        ShowDesk(Desk.Trade);
                        RefreshMarket(false, shop);
                        notice += "\n" + address;
                    }});
                }
                yield return true;
            }
            foreach (var data in Records<VendorGameData>())
            {
                yield return true;
                if (data == null || linked.Contains(data.ID)) continue;
                string name = data.GetVendorName();
                if (!HasText(data.DebugName) && !HasText(name) && !HasText(data.ID.ToString())) continue;
                FoundRow(vendor + " · " + L("find.ref", "Catalogue"), string.IsNullOrWhiteSpace(name) ? data.DebugName : name,
                    data.ID, () =>
                    {
                        notice = name + " · " + data.DebugName + "\n" + data.ID + "\n" +
                            L("find.stock", "Catalogue reference. Current stock requires a loaded merchant.");
                        deskScroll = Vector2.zero;
                    });
            }
        }

        private IEnumerable<bool> FindPartyEffects(DeadfireCharacter.Field inspector)
        {
            if (!CharacterReady || inspector == null) yield break;
            foreach (var person in snapshot.Members)
            {
                if (!person.CharacterId.HasValue) continue;
                Guid actor = person.CharacterId.Value;
                // Do not suspend enumeration of a mutable native collection between frames.
                var effects = DeadfireCharacter.ActiveForSearch(actor, inspector).ToArray();
                foreach (var effect in effects)
                {
                    yield return true;
                    if (effect.GameData == null) continue;
                    var data = effect.GameData;
                    Guid instance = effect.GetUniqueID();
                    string title = null;
                    try { title = effect.GetName(Gender.Neuter); }
                    catch (Exception) { /* Some effects need a live caster. */ }
                    if (string.IsNullOrWhiteSpace(title)) title = data.DebugName;
                    if (!HasText(title) && !HasText(data.DebugName) && !HasText(data.ID.ToString()) &&
                        !HasText(instance.ToString()) && !HasText(instance.ToString("N"))) continue;
                    string label = L("find.effect", "Effect") + " · " + person.Name + " · " + title;
                    results.Add(new Found { Label = label + " [" + instance.ToString("N").Substring(0, 8) + "]",
                        Detail = label + "\n" + actor + "\n" + data.DebugName + " · " + data.ID + "\n" + instance,
                        Open = () => InspectLiveEffect(actor, inspector, effect, instance, data.ID) });
                }
            }
        }

        private void InspectLiveEffect(Guid actor, DeadfireCharacter.Field inspector, StatusEffectInstance effect, Guid instance, Guid data)
        {
            int member = !CharacterReady ? -1 : snapshot.Members.ToList().FindIndex(m => m.CharacterId == actor);
            if (member < 0 || CharacterBusy || DeadfireCharacterCreation.Available ||
                !DeadfireCharacter.ActiveForSearch(actor, inspector).Any(e => ReferenceEquals(effect, e) &&
                    e.GetUniqueID() == instance && e.GameData.ID == data)) { StaleSearch(); return; }
            OpenCharacterTool(inspector.Name);
            if (!editingCharacter || SelectedCharacterField?.Name != inspector.Name) { StaleSearch(); return; }
            SelectCharacter(member);
            string key = instance.ToString("N") + "/";
            var choice = characterChoices.FirstOrDefault(c => c.Identity.StartsWith(key, StringComparison.Ordinal));
            if (choice == null || characterChoices.Count(c => c.Name == choice.Name) != 1)
            {
                characterValue = "";
                characterStatus = L("catalogue.stale", "Eligibility changed. Refresh the catalogue.");
                return;
            }
            characterValue = choice.Name;
            characterStatus = choice.Detail + " · " + instance;
        }
    }
}
