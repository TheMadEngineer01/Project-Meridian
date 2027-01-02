using Game;
using Game.GameData;
using Game.UI;

namespace UnityConsole.Reforged.Deadfire
{
    internal static class DeadfireLegacyOptions
    {
        internal static bool DialogueDebugEnabled => Conversation.LocalizationDebuggingEnabled;
        internal static bool FreeRecipesEnabled => RecipeData.FreeRecipes;
        internal static bool IsShopOpen => UIStoreManager.SingletonWindowActive();

        internal static bool TrySetDialogueDebug(bool expected, bool value, out string error)
        {
            if (!CanChange(DialogueDebugEnabled, expected, out error))
                return false;
            UIConversationManager manager = UIConversationManager.Instance;
            Conversation.LocalizationDebuggingEnabled = value;
            if (manager && UIConversationManager.IsAnyConversationWindowActive)
            {
                try { manager.RefreshPlayerResponses(); }
                catch (System.Exception)
                {
                    Conversation.LocalizationDebuggingEnabled = expected;
                    error = "Deadfire could not refresh the open conversation. The previous setting was restored.";
                    return false;
                }
            }
            return true;
        }

        internal static bool TrySetFreeRecipes(bool expected, bool value, out string error)
        {
            if (!CanChange(FreeRecipesEnabled, expected, out error))
                return false;
            RecipeData.FreeRecipes = value;
            return true;
        }

        private static bool CanChange(bool current, bool expected, out string error)
        {
            error = null;
            if (!GameState.IsMainThread || DeadfireParty.ReadState() != DeadfirePartyState.Ready)
                error = "Load a game before changing this setting.";
            else if (current != expected)
                error = "This setting changed. Refresh it before trying again.";
            return error == null;
        }
    }
}
