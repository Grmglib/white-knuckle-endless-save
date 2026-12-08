using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EndlessSave.Patches
{
    [HarmonyPatch]
    public static class GamemodeMenuPatches
    {
        private static readonly FieldInfo BaseGamemodeField =
            AccessTools.Field(typeof(UI_GamemodeScreen), "baseGamemode");

        private static readonly FieldInfo CurrentPanelField =
            AccessTools.Field(typeof(UI_GamemodeScreen), "currentPanel");

        private const string ContinueButtonName = "EndlessSave_ContinueButton";
        private const string NewRunButtonName = "EndlessSave_NewRunButton";

        [HarmonyPatch(typeof(UI_GamemodeScreen), nameof(UI_GamemodeScreen.RefreshCurrentGamemode))]
        [HarmonyPrefix]
        private static void RefreshCurrentGamemode_Prefix(UI_GamemodeScreen __instance)
        {
            M_Gamemode baseMode = BaseGamemodeField?.GetValue(__instance) as M_Gamemode;
            UI_GamemodeScreen_Panel panel = CurrentPanelField?.GetValue(__instance) as UI_GamemodeScreen_Panel;

            if (panel == null || !EndlessHelpers.IsEndlessMode(baseMode))
            {
                return;
            }

            EnsureSaveUIOnPanel(panel);
        }

        [HarmonyPatch(typeof(UI_GamemodeScreen), nameof(UI_GamemodeScreen.RefreshCurrentGamemode))]
        [HarmonyPostfix]
        private static void RefreshCurrentGamemode_Postfix(UI_GamemodeScreen __instance)
        {
            M_Gamemode baseMode = BaseGamemodeField?.GetValue(__instance) as M_Gamemode;
            UI_GamemodeScreen_Panel panel = CurrentPanelField?.GetValue(__instance) as UI_GamemodeScreen_Panel;

            if (panel == null || !EndlessHelpers.IsEndlessMode(baseMode))
            {
                return;
            }

            bool blockedByIronKnuckle = !EndlessSaveConfig.AllowInIronKnuckle.Value && baseMode.IsIronKnuckle();
            bool blockedByCompetitive = baseMode.IsCompetitive();
            if (blockedByIronKnuckle || blockedByCompetitive)
            {
                SetActiveList(panel.hasSaveObjects, false);
                SetActiveList(panel.noSaveObjects, true);
                UpdateFirstSelect(panel, useContinue: false);
                return;
            }

            bool isHardMode = baseMode.IsHardMode();
            bool hasSave = CL_SaveManager.SessionFileExists(baseMode.gamemodeName, isHardMode);

            UpdateFirstSelect(panel, useContinue: hasSave);

            if (hasSave && panel.continueButtonText != null)
            {
                string area = CL_SaveManager.GetSessionArea(baseMode.gamemodeName, isHardMode);
                if (string.IsNullOrWhiteSpace(area) || area == "Null")
                {
                    area = "Saved Run";
                }
                panel.continueButtonText.text = "Continue: " + area;
            }
        }

        private static void EnsureSaveUIOnPanel(UI_GamemodeScreen_Panel panel)
        {
            if (panel.hasSaveObjects == null)
            {
                panel.hasSaveObjects = new List<GameObject>();
            }
            if (panel.noSaveObjects == null)
            {
                panel.noSaveObjects = new List<GameObject>();
            }

            if (panel.continueButtonText != null && panel.hasSaveObjects.Count > 0)
            {
                return;
            }

            if (FindChildRecursive(panel.transform, ContinueButtonName) != null)
            {
                return;
            }

            Button playButton = null;
            if (panel.playText != null)
            {
                playButton = panel.playText.GetComponentInParent<Button>();
            }
            if (playButton == null)
            {
                playButton = panel.firstSelect as Button;
            }

            if (playButton == null)
            {
                Plugin.Log.LogWarning($"Could not find Play button on panel '{panel.id}' to inject Continue UI.");
                return;
            }

            Transform buttonParent = playButton.transform.parent;
            bool hasLayoutGroup = buttonParent != null && buttonParent.GetComponent<LayoutGroup>() != null;

            GameObject continueObj = Object.Instantiate(playButton.gameObject, buttonParent);
            continueObj.name = ContinueButtonName;
            continueObj.transform.SetSiblingIndex(playButton.transform.GetSiblingIndex());

            Button continueBtn = continueObj.GetComponent<Button>();
            continueBtn.onClick = new Button.ButtonClickedEvent();
            continueBtn.onClick.AddListener(panel.LoadGamemodeSave);

            TMP_Text continueText = continueObj.GetComponentInChildren<TMP_Text>(true);
            if (continueText != null)
            {
                continueText.text = "Continue";
                panel.continueButtonText = continueText;
            }

            GameObject newRunObj = Object.Instantiate(playButton.gameObject, buttonParent);
            newRunObj.name = NewRunButtonName;
            newRunObj.transform.SetSiblingIndex(continueObj.transform.GetSiblingIndex() + 1);

            Button newRunBtn = newRunObj.GetComponent<Button>();
            newRunBtn.onClick = new Button.ButtonClickedEvent();
            newRunBtn.onClick.AddListener(panel.StartNewGameCheck);

            TMP_Text newRunText = newRunObj.GetComponentInChildren<TMP_Text>(true);
            if (newRunText != null)
            {
                newRunText.text = "New Run";
            }

            if (!hasLayoutGroup)
            {
                RectTransform playRect = playButton.GetComponent<RectTransform>();
                RectTransform continueRect = continueObj.GetComponent<RectTransform>();
                RectTransform newRunRect = newRunObj.GetComponent<RectTransform>();

                if (playRect != null && continueRect != null && newRunRect != null)
                {
                    float offset = Mathf.Max(36f, playRect.rect.height + 8f);
                    continueRect.anchoredPosition = playRect.anchoredPosition;
                    newRunRect.anchoredPosition = playRect.anchoredPosition + new Vector2(0f, -offset);
                }
            }

            if (!panel.noSaveObjects.Contains(playButton.gameObject))
            {
                panel.noSaveObjects.Add(playButton.gameObject);
            }
            if (!panel.hasSaveObjects.Contains(continueObj))
            {
                panel.hasSaveObjects.Add(continueObj);
            }
            if (!panel.hasSaveObjects.Contains(newRunObj))
            {
                panel.hasSaveObjects.Add(newRunObj);
            }

            continueObj.SetActive(false);
            newRunObj.SetActive(false);

            Plugin.Log.LogInfo($"Injected Continue / New Run buttons on panel '{panel.id}'.");
        }

        private static void UpdateFirstSelect(UI_GamemodeScreen_Panel panel, bool useContinue)
        {
            if (panel == null)
            {
                return;
            }

            if (useContinue)
            {
                Transform continueTr = FindChildRecursive(panel.transform, ContinueButtonName);
                Button continueBtn = continueTr != null ? continueTr.GetComponent<Button>() : null;
                if (continueBtn != null)
                {
                    panel.firstSelect = continueBtn;
                }
            }
            else if (panel.playText != null)
            {
                Button playBtn = panel.playText.GetComponentInParent<Button>();
                if (playBtn != null)
                {
                    panel.firstSelect = playBtn;
                }
            }
        }

        private static void SetActiveList(List<GameObject> objects, bool active)
        {
            if (objects == null)
            {
                return;
            }
            foreach (GameObject go in objects)
            {
                if (go != null)
                {
                    go.SetActive(active);
                }
            }
        }

        private static Transform FindChildRecursive(Transform root, string name)
        {
            if (root == null)
            {
                return null;
            }
            foreach (Transform child in root)
            {
                if (child.name == name)
                {
                    return child;
                }
                Transform found = FindChildRecursive(child, name);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }
    }
}
