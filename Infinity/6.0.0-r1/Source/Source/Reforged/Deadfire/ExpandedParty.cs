using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Game;
using Game.GameData;
using Game.UI;
using HarmonyLib;
using UnityEngine;

namespace UnityConsole.Reforged.Deadfire
{
    internal static partial class DeadfireExpandedParty
    {
        internal const int NativeLimit = PartyManager.MaxPrimaryPartyMembers;
        internal const int DefaultExpandedLimit = 14;
        internal const int ExpandedLimit = 14;

        internal enum Result
        {
            Ready, Unavailable, Unsafe, Restricted, RosterOpen, BenchFirst, Changed, CheckpointFailed, InvalidLimit
        }

        internal sealed class Preview
        {
            internal readonly Player Player;
            internal readonly Guid Session;
            internal readonly int SceneLoads;
            internal readonly Guid[] Party;
            internal readonly int Limit;
            internal readonly int BeforeLimit;

            internal Preview(Player player, Guid[] party, int limit, int beforeLimit)
            {
                Player = player;
                Session = player.SessionID;
                SceneLoads = GameState.NumSceneLoads;
                Party = party;
                Limit = limit;
                BeforeLimit = beforeLimit;
            }
        }

        private static readonly List<MethodInfo> PatchedMethods = new List<MethodInfo>();
        private static Harmony harmony;
        private static bool installed;
        private static Player enabledPlayer;
        private static Guid enabledSession;
        private static int selectedLimit = NativeLimit;
        [ThreadStatic] private static PartyMemberData restoringPrimary;

        internal static void Initialize(Harmony owner)
        {
            if (harmony != null)
                throw new InvalidOperationException("Reforged expanded party hooks already exist.");

            harmony = owner ?? throw new ArgumentNullException(nameof(owner));
            try
            {
                Patch(NativePrimaryAdmission(), transpiler: Hook(nameof(ExpandRecruitmentLimit)));
                Patch(AccessTools.DeclaredMethod(typeof(PartyManager), nameof(PartyManager.PostLoad), Type.EmptyTypes),
                    transpiler: Hook(nameof(AllowNativeRosterRestore)));
                Patch(AccessTools.DeclaredMethod(typeof(UIPartyManagementIcon), "OnClick", Type.EmptyTypes),
                    transpiler: Hook(nameof(ExpandRosterLimit)));
                Patch(AccessTools.DeclaredMethod(typeof(UIPartyManagementParty), nameof(UIPartyManagementParty.Reload)),
                    transpiler: Hook(nameof(ExpandDisplayedLimit)), postfix: Hook(nameof(FitRoster)));
                Patch(AccessTools.DeclaredMethod(typeof(PartyManager), nameof(PartyManager.CalculateFormationPosition),
                    new[] { typeof(PartyMember), typeof(Vector3), typeof(bool) }),
                    transpiler: Hook(nameof(ExpandMovementFormation)));
                Patch(AccessTools.DeclaredMethod(typeof(PartyManager), nameof(PartyManager.CalculateFormationPositionFromRotation),
                    new[] { typeof(PartyMember), typeof(Vector3), typeof(Quaternion), typeof(bool) }),
                    transpiler: Hook(nameof(ExpandMovementFormation)));
                Patch(AccessTools.DeclaredMethod(typeof(SaveGameMetadata), "SavePartyPortraits", Type.EmptyTypes),
                    transpiler: Hook(nameof(KeepStockSaveThumbnails)));
                InstallPresentation();
                DeadfireCharacter.InstallPartyRules(owner);
                installed = true;
            }
            catch
            {
                Shutdown();
                throw;
            }
        }

        internal static void Shutdown()
        {
            installed = false;
            enabledPlayer = null;
            enabledSession = Guid.Empty;
            selectedLimit = NativeLimit;
            restoringPrimary = null;
            DeadfireCharacter.StopPartyRules();
            ClosePresentation();
            foreach (MethodInfo method in PatchedMethods)
            {
                try { harmony.Unpatch(method, HarmonyPatchType.All, harmony.Id); }
                catch (Exception error)
                {
                    Debug.LogWarning("Reforged could not release an expanded party hook: " + error.GetType().Name);
                }
            }
            PatchedMethods.Clear();
            harmony = null;
        }

        internal static bool Enabled => installed && enabledPlayer != null &&
            ReferenceEquals(enabledPlayer, GameState.PlayerCharacter) && enabledPlayer.SessionID == enabledSession;

        internal static int ConfiguredLimit => Enabled ? selectedLimit : NativeLimit;

        internal static int ActiveCount => DeadfireParty.ReadState() == DeadfirePartyState.Ready &&
            PartyManager.Instance != null ? PartyManager.Instance.GetNumActivePrimaryPartyMembers() : -1;

        internal static int AdmissionLimit => DisplayedLimit();

        internal static Result CheckChange(int limit)
        {
            if (limit < NativeLimit || limit > ExpandedLimit)
                return Result.InvalidLimit;
            if (!installed)
                return Result.Unavailable;
            if (!GameState.IsMainThread || DeadfireParty.ReadState() != DeadfirePartyState.Ready ||
                GameState.PlayerCharacter == null || GameState.PlayerCharacter.SessionID == Guid.Empty ||
                PartyManager.Instance == null || GameState.Option == null || GameState.InCombat ||
                GameState.Option.TrialOfIron || GameState.IsCutsceneOrConversationRunning() || GameState.HasPendingMap ||
                ShipDuelManager.IsInCombatEncounter() || DeadfireTravel.IsBusy)
                return Result.Unsafe;
            if (PartyManager.Instance.HasPushedParty || PartyRestricted())
                return Result.Restricted;
            if (UIPartyManager.Instance != null && UIPartyManager.Instance.IsVisible)
                return Result.RosterOpen;
            if (limit > NativeLimit && UIPartyPortraitBar.Instance == null)
                return Result.Unavailable;

            int count = PartyManager.Instance.GetNumActivePrimaryPartyMembers();
            if (count < 1)
                return Result.Unsafe;
            if (count > limit)
                return Result.BenchFirst;
            return Result.Ready;
        }

        internal static Result CreatePreview(int limit, out Preview preview)
        {
            preview = null;
            Result result = CheckChange(limit);
            if (result != Result.Ready)
                return result;
            if (limit == ConfiguredLimit)
                return Result.Changed;
            Guid[] party = PartyIds();
            if (party == null)
                return Result.Unsafe;
            preview = new Preview(GameState.PlayerCharacter, party, limit, ConfiguredLimit);
            return Result.Ready;
        }

        internal static IEnumerator Apply(Preview preview, string checkpointLabel,
            Action<Result, DeadfireTravelCheckpoint, string> completed)
        {
            Result result = Validate(preview);
            if (result != Result.Ready)
            {
                completed(result, null, null);
                yield break;
            }

            DeadfireTravelCheckpoint checkpoint = null;
            string error = null;
            if (preview.Limit > preview.BeforeLimit)
            {
                yield return DeadfireTravel.CreateCheckpoint(checkpointLabel, (saved, failure) =>
                {
                    checkpoint = saved;
                    error = failure;
                });
                if (checkpoint == null)
                {
                    completed(Result.CheckpointFailed, null, error);
                    yield break;
                }
                result = Validate(preview);
                if (result == Result.Ready && !TryPreparePortraits(UIPartyPortraitBar.Instance))
                    result = Result.Unavailable;
            }

            if (result == Result.Ready)
            {
                enabledPlayer = preview.Limit > NativeLimit ? preview.Player : null;
                enabledSession = preview.Limit > NativeLimit ? preview.Session : Guid.Empty;
                selectedLimit = preview.Limit;
            }
            completed(result, checkpoint, null);
        }

        private static Result Validate(Preview preview)
        {
            if (preview == null || !ReferenceEquals(GameState.PlayerCharacter, preview.Player) ||
                preview.Player == null || preview.Player.SessionID != preview.Session ||
                GameState.NumSceneLoads != preview.SceneLoads || preview.BeforeLimit != ConfiguredLimit)
                return Result.Changed;
            Result ready = CheckChange(preview.Limit);
            if (ready != Result.Ready)
                return ready;
            Guid[] party = PartyIds();
            if (party == null || party.Length != preview.Party.Length)
                return Result.Changed;
            for (int index = 0; index < party.Length; index++)
            {
                if (party[index] != preview.Party[index])
                    return Result.Changed;
            }
            return Result.Ready;
        }

        private static Guid[] PartyIds()
        {
            List<PartyMember> party = PartyManager.Instance.GetActivePrimaryPartyMembers();
            if (party == null || party.Count == 0)
                return null;
            var ids = new Guid[party.Count];
            for (int index = 0; index < party.Count; index++)
            {
                PartyMember member = party[index];
                if (member == null || member.PartyMemberData == null)
                    return null;
                ids[index] = member.PartyMemberData.PartyMemberReferenceGuid;
                if (ids[index] == Guid.Empty)
                    return null;
            }
            return ids;
        }

        private static bool PartyRestricted() => GameState.Option != null &&
            GodChallengeGameData.AnyEnabledChallenge(GodChallengeGameData.ProhibitPartyMembersPredicate);

        private static bool AdmissionEnabled() => Enabled && GameState.IsInGameSession && !GameState.IsLoading &&
            !GameState.IsInSceneTransition && !GameState.InCombat && GameState.Option != null &&
            !GameState.Option.TrialOfIron && PartyManager.Instance != null && !PartyManager.Instance.HasPushedParty &&
            !PartyRestricted() && !ShipDuelManager.IsInCombatEncounter() && HasExpandedPortraits;

        private static int RecruitmentLimit(PartyMemberData existing)
        {
            if (installed && existing != null && ReferenceEquals(existing, restoringPrimary))
                return ExpandedLimit;
            return AdmissionEnabled() && !GameState.IsCutsceneOrConversationRunning() ? ConfiguredLimit : NativeLimit;
        }

        private static bool RestoreSavedMember(PartyManager party, Guid id, PartyMemberType type, PartyMemberStatus status,
            PartyMemberData existing, PartyManager.AddToPartyFlags flags)
        {
            PartyMemberData prior = restoringPrimary;
            restoringPrimary = type == PartyMemberType.Primary && PartyManager.IsActiveStatus(status) ? existing : null;
            try { return party.AddToParty(id, type, status, existing, flags); }
            finally { restoringPrimary = prior; }
        }

        private static int RosterLimit() => AdmissionEnabled() ? ConfiguredLimit : NativeLimit;

        private static int DisplayedLimit()
        {
            int native = PartyManager.MaxEffectivePrimaryPartyMembers;
            return native == NativeLimit && AdmissionEnabled() ? ConfiguredLimit : native;
        }

        private static Vector3 MovementFormationPosition(FormationManager.Formation formation, int index)
        {
            int count = formation.PositionCount;
            if (!installed || index < 0 || index < count ||
                PartyManager.Instance == null || PartyManager.Instance.GetNumActivePrimaryPartyMembers() <= NativeLimit)
                return formation.GetPositionByIndex(index);

            // Keep native formation data intact; extra members fill rows behind the authored formation.
            Vector3 lead = count == 0 ? Vector3.zero : formation.GetPositionByIndex(0);
            float rear = lead.z;
            for (int slot = 1; slot < count; slot++)
                rear = Mathf.Min(rear, formation.GetPositionByIndex(slot).z);
            int extra = index - count;
            return new Vector3(lead.x + (extra % 4 - 1.5f) * 1.5f, lead.y, rear - (extra / 4 + 1) * 1.5f);
        }

        private static IEnumerable<CodeInstruction> ExpandRecruitmentLimit(IEnumerable<CodeInstruction> body) =>
            ReplaceCap(body, "get_Count", nameof(RecruitmentLimit), loadSavedMember: true);

        private static IEnumerable<CodeInstruction> ExpandRosterLimit(IEnumerable<CodeInstruction> body) =>
            ReplaceCap(body, "get_ActiveChildCount", nameof(RosterLimit));

        private static IEnumerable<CodeInstruction> AllowNativeRosterRestore(IEnumerable<CodeInstruction> body) =>
            ReplaceCall(body, NativePrimaryAdmission(), nameof(RestoreSavedMember));

        private static MethodInfo NativePrimaryAdmission() => AccessTools.DeclaredMethod(typeof(PartyManager),
            nameof(PartyManager.AddToParty), new[]
            {
                typeof(Guid), typeof(PartyMemberType), typeof(PartyMemberStatus), typeof(PartyMemberData),
                typeof(PartyManager.AddToPartyFlags)
            });

        private static IEnumerable<CodeInstruction> ExpandDisplayedLimit(IEnumerable<CodeInstruction> body)
        {
            MethodInfo getter = AccessTools.PropertyGetter(typeof(PartyManager), nameof(PartyManager.MaxEffectivePrimaryPartyMembers));
            return ReplaceCall(body, getter, nameof(DisplayedLimit));
        }

        private static IEnumerable<CodeInstruction> ExpandMovementFormation(IEnumerable<CodeInstruction> body)
        {
            MethodInfo slot = AccessTools.DeclaredMethod(typeof(FormationManager.Formation),
                nameof(FormationManager.Formation.GetPositionByIndex), new[] { typeof(int) });
            return ReplaceCall(body, slot, nameof(MovementFormationPosition));
        }

        private static IEnumerable<CodeInstruction> KeepStockSaveThumbnails(IEnumerable<CodeInstruction> body)
        {
            MethodInfo roster = AccessTools.DeclaredMethod(typeof(PartyManager), nameof(PartyManager.GetActivePrimaryPartyMembers),
                Type.EmptyTypes);
            return ReplaceCall(body, roster, nameof(ReadSaveThumbnailRoster));
        }

        private static List<PartyMember> ReadSaveThumbnailRoster(PartyManager party)
        {
            List<PartyMember> active = party.GetActivePrimaryPartyMembers();
            // Save metadata has five thumbnail slots in both its writer and its reader. The roster is saved elsewhere.
            return active.Count > NativeLimit ? active.GetRange(0, NativeLimit) : active;
        }

        private static IEnumerable<CodeInstruction> ReplaceCall(IEnumerable<CodeInstruction> body, MethodInfo original,
            string replacement)
        {
            var instructions = new List<CodeInstruction>(body);
            List<CodeInstruction> calls = instructions.FindAll(item =>
                (item.opcode == OpCodes.Call || item.opcode == OpCodes.Callvirt) && Equals(item.operand, original));
            if (calls.Count != 1)
                throw new InvalidOperationException("Reforged could not match the single native party call to " + original.Name + ".");
            calls[0].opcode = OpCodes.Call;
            calls[0].operand = AccessTools.DeclaredMethod(typeof(DeadfireExpandedParty), replacement);
            return instructions;
        }

        private static IEnumerable<CodeInstruction> ReplaceCap(IEnumerable<CodeInstruction> body, string countGetter,
            string replacement, bool loadSavedMember = false)
        {
            var instructions = new List<CodeInstruction>(body);
            CodeInstruction limit = null;
            for (int index = 1; index < instructions.Count - 1; index++)
            {
                CodeInstruction prior = instructions[index - 1];
                CodeInstruction next = instructions[index + 1];
                if (instructions[index].opcode != OpCodes.Ldc_I4_5 || prior.opcode != OpCodes.Callvirt &&
                    prior.opcode != OpCodes.Call || !(prior.operand is MethodInfo method) || method.Name != countGetter ||
                    method.ReturnType != typeof(int) || next.opcode != OpCodes.Blt && next.opcode != OpCodes.Blt_S &&
                    next.opcode != OpCodes.Bge && next.opcode != OpCodes.Bge_S)
                    continue;
                if (limit != null)
                    throw new InvalidOperationException("Reforged found multiple native party capacity checks.");
                limit = instructions[index];
            }
            if (limit == null)
                throw new InvalidOperationException("Reforged could not match the native party capacity check.");
            if (loadSavedMember)
            {
                var argument = new CodeInstruction(OpCodes.Ldarg_S, (byte)4);
                argument.labels.AddRange(limit.labels);
                limit.labels.Clear();
                instructions.Insert(instructions.IndexOf(limit), argument);
            }
            limit.opcode = OpCodes.Call;
            limit.operand = AccessTools.DeclaredMethod(typeof(DeadfireExpandedParty), replacement);
            return instructions;
        }

        private static HarmonyMethod Hook(string method) =>
            new HarmonyMethod(AccessTools.DeclaredMethod(typeof(DeadfireExpandedParty), method));

        private static void Patch(MethodInfo method, HarmonyMethod prefix = null, HarmonyMethod postfix = null,
            HarmonyMethod transpiler = null)
        {
            string hook = (prefix ?? postfix ?? transpiler)?.method?.Name ?? "unknown";
            if (method == null)
                throw new MissingMethodException("Reforged did not find the native target for " + hook + ".");
            string target = method.DeclaringType.FullName + "." + method.Name;
            var owners = Harmony.GetPatchInfo(method)?.Owners;
            if (owners != null && owners.Count > 0)
                throw new InvalidOperationException("Reforged declined the native party hook " + target +
                    " because it is already patched by " + string.Join(", ", owners) + ".");
            PatchedMethods.Add(method);
            try { harmony.Patch(method, prefix: prefix, postfix: postfix, transpiler: transpiler); }
            catch (Exception error)
            {
                throw new InvalidOperationException("Reforged could not install the native party hook " + target + ".", error);
            }
        }
    }
}
