using System;
using UnityEngine;
using Hub = InfinityToolkit.Hub;

namespace UnityConsole.Reforged.UI
{
    public sealed partial class OverlayWindow
    {
        // Page IDs remain independent of the active language and pinned native sections.
        // The heading opens Overview. Only its separate +/- folds the list.
        private string[] featurePages = { "Overview" };
        private float[] featureHeights = new float[0];
        private bool featureExpanded = true;
        private int featureFocus = -1;
        private string featurePending;
        private bool deskSidebar;
        private int repeatingDirection;
        private float repeatDeadline;
        private bool steppedInList;

        // Arm only on a fresh vertical edge and only continue if the previous
        // event actually moved through the list. Never repeat a dialog action.
        internal int DeckRepeat(int held, int pressed, float now)
        {
            if (!Application.isFocused || !IsOpen || (held != 1 && held != 2) ||
                Hub.FeatureActive || CaptainCapturing || CaptainTextEntry || IsMoving || resizing || adjustingOpacity)
            {
                repeatingDirection = 0;
                return 0;
            }
            if (held == pressed)
            {
                repeatingDirection = held;
                repeatDeadline = now + .36f;
            }
            else if (repeatingDirection == held && steppedInList && now >= repeatDeadline)
            {
                repeatDeadline = now + .105f;
                return held;
            }
            return 0;
        }
        private GUIStyle featureBase, featureHeading, featureLink;
        private string featureLanguage;
        private HelpTopic[] featureTopics = new HelpTopic[0];

        private static readonly string[] featureNames = {
            "Infinity features", "Narration", "History", "Catalog", "Achievements", "Legacy History", "Digital Rewards",
            "Open narration, history, digital rewards and platform achievements."
        };
        private static readonly string[][] featureTranslations = {
            new[] { "fr", "Fonctions Infinity", "Narration", "Historique", "Catalogue", "Succès", "Héritage", "Récompenses numériques",
                "Accédez à la narration, à l’historique, aux récompenses numériques et aux succès de la plateforme." },
            new[] { "de", "Infinity-Funktionen", "Sprachausgabe", "Verlauf", "Katalog", "Erfolge", "Vorgeschichte", "Digitale Belohnungen",
                "Sprachausgabe, Verlauf, digitale Belohnungen und Plattformerfolge öffnen." },
            new[] { "es-ES", "Funciones de Infinity", "Narración", "Historial", "Catálogo", "Logros", "Legado", "Recompensas digitales",
                "Abre la narración, el historial, las recompensas digitales y los logros de la plataforma." },
            new[] { "pl", "Funkcje Infinity", "Narracja", "Historia", "Katalog", "Osiągnięcia", "Dziedzictwo", "Nagrody cyfrowe",
                "Otwórz narrację, historię, nagrody cyfrowe i osiągnięcia platformy." },
            new[] { "ru", "Функции Infinity", "Озвучивание", "История", "Каталог", "Достижения", "Предыстория", "Цифровые награды",
                "Открыть озвучивание, историю, цифровые награды и достижения платформы." },
            new[] { "it", "Funzioni Infinity", "Narrazione", "Cronologia", "Catalogo", "Obiettivi", "Eredità", "Ricompense digitali",
                "Apri narrazione, cronologia, ricompense digitali e obiettivi della piattaforma." },
            new[] { "pt-BR", "Recursos do Infinity", "Narração", "Histórico", "Catálogo", "Conquistas", "Legado", "Recompensas digitais",
                "Abra a narração, o histórico, as recompensas digitais e as conquistas da plataforma." },
            new[] { "zh-CN", "Infinity 功能", "语音朗读", "对话记录", "目录", "成就", "前作历史", "数字奖励",
                "打开语音朗读、对话记录、数字奖励和平台成就。" }
        };

        private static string FeatureLabel(string name)
        {
            int index = Array.IndexOf(featureNames, name);
            if (index >= 0)
                foreach (var row in featureTranslations)
                    if (row[0] == OverlayLocalization.Effective) return row[index + 1];
            return Hub.CaptainPageName(name);
        }
        private static string InfinityLabel => FeatureLabel(featureNames[0]);
        private static string InfinityHelp => FeatureLabel(featureNames[7]);

        private void PrepareFeatures()
        {
            if (!ReferenceEquals(featureBase, DeckSidebar))
            {
                featureBase = DeckSidebar;
                featureHeading = new GUIStyle(featureBase) { fontStyle = FontStyle.Bold, padding = new RectOffset(9, 3, 2, 2) };
                featureLink = new GUIStyle(featureBase) { fontStyle = FontStyle.Normal, padding = new RectOffset(10, 25, 1, 1) };
            }
            if (featureLanguage == OverlayLocalization.Effective && featureTopics.Length > 0) return;
            featurePages = Hub.FeaturePages();
            featureLanguage = OverlayLocalization.Effective;
            featureHeights = new float[featurePages.Length];
            featureTopics = new HelpTopic[featurePages.Length];
            for (int i = 0; i < featurePages.Length; ++i)
                featureTopics[i] = new HelpTopic("infinity.rail." + i, i == 0 ? InfinityLabel : FeatureLabel(featurePages[i]), InfinityHelp);
        }

        private int FeatureCount => featureExpanded ? featurePages.Length : 1;
        private static float ChartHeight(float width) => Mathf.Ceil(width * (100f / 282f));
        private const float FoldWidth = 28;

        private float MeasureFeatureRows(float width, float top, float viewportHeight)
        {
            PrepareFeatures();
            // A shared page shortcut may enter the body directly after TryOpen.
            if (Hub.FeatureActive)
            {
                if (captainOrigin == null) RememberCaptain(true);
                int current = Array.IndexOf(featurePages, Hub.FeatureName);
                if (!featureExpanded || current != featureFocus)
                {
                    featureExpanded = requestDeckReveal = true;
                    featureFocus = current < 0 ? 0 : current;
                    favoriteFocus = -1;
                }
            }
            float y = top + ChartHeight(width) + 12;
            for (int i = 0; i < FeatureCount; ++i)
            {
                GUIStyle style = i == 0 ? featureHeading : featureLink;
                float available = i == 0 ? width - FoldWidth : width;
                float height = Mathf.Max(i == 0 ? 34f : 28f, Mathf.Ceil(style.CalcHeight(new GUIContent(featureTopics[i].Name), available)) + 5);
                featureHeights[i] = height;
                if (requestDeckReveal && featureFocus == i)
                    navigationScroll.y = Mathf.Clamp(navigationScroll.y, Mathf.Max(0f, y + height - viewportHeight), y);
                y += height + 2;
            }
            return y + 29;
        }

        private int spokenDestination = -1;
        private void DrawFeatureRows(float width, float top)
        {
            if (Event.current.type == EventType.Repaint)
            {
                int destination = pointerHelp || Hub.FeatureActive || captainSettings ? -1 :
                    featureFocus >= 0 ? featureFocus :
                    favoriteFocus < 0 && focused == Control.Overview ? featurePages.Length : -1;
                if (destination >= 0 && destination != spokenDestination)
                    Hub.AnnounceCaptainPage(destination < featurePages.Length ?
                        Hub.CaptainPageName(featurePages[destination]) : "Captain’s Overview");
                spokenDestination = destination;
            }
            float chart = ChartHeight(width);
            DrawCaptainArt(new Rect(0,top + 4,width,chart), 128,605,282,100);
            Fill(new Rect(0, top + chart + 9, width, 1), Border);
            float y = top + chart + 12;
            int clicked = -1;
            for (int i = 0; i < FeatureCount; ++i)
            {
                float h = featureHeights[i];
                bool selected = i == 0 ? featureExpanded : Hub.FeatureName == featurePages[i];
                var area = new Rect(0, y, i == 0 ? width - FoldWidth : width, h);
                if (DeckButton(area, featureTopics[i].Name, selected, featureFocus == i,
                    i == 0 ? featureHeading : featureLink, featureTopics[i]))
                {
                    if (i == 0) OpenInfinity();
                    else clicked = i;
                }
                if (i == 0)
                {
                    if (DeckButton(new Rect(width - FoldWidth, y, FoldWidth, h), featureExpanded ? "−" : "+",
                        false, false, deckCenter, featureTopics[i])) clicked = 0;
                }
                else GUI.Label(new Rect(width - 25, y, 24, h), "›", deckCenter);
                y += h + 2;
            }
            DeckCaption(new Rect(0, y + 3, width, 24), "6.0.0  /  " + Hub.Store, deckSmall);
            if (clicked >= 0) SelectFeatureRow(clicked);
        }

        private void SelectFeatureRow(int index)
        {
            if (index == 0)
            {
                featureExpanded = !featureExpanded;
                if (!featureExpanded) LeaveInfinity();
                featureFocus = 0;
                requestDeckReveal = true;
                return;
            }
            if (index > 0 && index < FeatureCount)
                featurePending = featurePages[index];
        }

        private void DrawCaptainBody(Rect body)
        {
            if (Event.current.type == EventType.Layout && featurePending != null)
            {
                string name = featurePending;
                featurePending = null;
                OpenFeature(name);
            }
            if (Hub.FeatureActive && Hub.DrawFeaturePage(body))
            {
                if (captainHelp == null && featureFocus >= 0 && featureFocus < featureTopics.Length)
                    captainHelp = featureTopics[featureFocus];
                return;
            }
            DrawNativeBody(body);
        }

        // Keep the existing control enum, pins and serialized order unchanged.
        // Insert the rail between the last visible native page and the opacity slider.
        private bool StepIntoFeatures(int step, int prior)
        {
            if (favoriteFocus >= 0) return false;
            steppedInList = true;
            if (prior < 0)
            {
                // A live filter can remove the previously highlighted section.
                focused = deckOrder[0];
                requestDeckReveal = true;
                return true;
            }
            // Window commands follow MoveWindow in the serialized enum, but
            // appear above Search. Reach them with Up from the top instead.
            if ((step > 0 && deckOrder[prior] == Control.MoveWindow) ||
                (step < 0 && deckOrder[prior] == Control.Close))
            {
                steppedInList = false;
                return true;
            }
            if (MoveCaptainTitle(step)) return true;
            int slider = Array.IndexOf(deckOrder, Control.Opacity, 0, deckCount);
            if (slider <= 0 || !((step > 0 && prior == slider - 1) || (step < 0 && prior == slider))) return false;
            RememberCaptain(false);
            featureFocus = step > 0 ? 0 : FeatureCount - 1;
            requestDeckReveal = true;
            return true;
        }

        private bool NavigateFeatures(OverlayNavigation direction)
        {
            if (Hub.FeatureActive) return true;
            if (featureFocus < 0) return false;
            if (direction == OverlayNavigation.Accept || direction == OverlayNavigation.Right)
            {
                if (featureFocus == 0 && direction == OverlayNavigation.Right) OpenInfinity();
                else SelectFeatureRow(featureFocus);
                return true;
            }
            if (direction == OverlayNavigation.Up || direction == OverlayNavigation.Down)
            {
                steppedInList = true;
                featureFocus += direction == OverlayNavigation.Up ? -1 : 1;
                if (featureFocus < 0 || featureFocus >= FeatureCount)
                {
                    SortDeck();
                    int slider = Array.IndexOf(deckOrder, Control.Opacity, 0, deckCount);
                    focused = featureFocus < 0 && slider > 0 ? deckOrder[slider - 1] : Control.Opacity;
                    featureFocus = -1;
                    captainOrigin = null;
                    deskSidebar = true;
                }
                requestDeckReveal = true;
                return true;
            }
            RestoreCaptain();
            return direction == OverlayNavigation.Back || direction == OverlayNavigation.Left;
        }
    }
}
