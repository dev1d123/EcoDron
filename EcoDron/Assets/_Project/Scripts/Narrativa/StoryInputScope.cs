using System.Collections.Generic;
using EcoDron.Core;
using EcoDron.Drone;
using EcoDron.Gameplay;
using EcoDron.UI.Common;
using EcoDron.UI.Level;
using EcoDron.UI.LevelRoute;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EcoDron.Narrativa
{
    // Time.timeScale no detiene Update, los atajos ni los módulos de entrada de uGUI.
    internal sealed class StoryInputScope
    {
        readonly List<Behaviour> suspended = new List<Behaviour>();
        readonly EventSystem events;
        readonly GameObject selection;
        readonly bool navigation;
        readonly float timeScale;

        public StoryInputScope(EventSystem system)
        {
            events = system;
            selection = system.currentSelectedGameObject;
            navigation = system.sendNavigationEvents;
            timeScale = Time.timeScale;
        }

        public void Suspend(GameObject overlay)
        {
            events.sendNavigationEvents = false;
            events.SetSelectedGameObject(null);
            Time.timeScale = 0f;

            foreach (var behaviour in Object.FindObjectsByType<MonoBehaviour>())
            {
                if (!behaviour || !behaviour.isActiveAndEnabled || behaviour.gameObject == overlay) continue;
                if (behaviour is GraphicRaycaster or LevelRouteController or LevelSessionController
                    or LevelRunManager or LevelHUD or DroneController or DroneHook or DroneMinimapHUD
                    or DynamicCameraDirector or DroneIntegrityHUD or ClassroomTutorialController)
                {
                    suspended.Add(behaviour);
                    behaviour.enabled = false;
                }
            }
        }

        public void Restore()
        {
            Time.timeScale = timeScale;
            foreach (var behaviour in suspended)
                if (behaviour) behaviour.enabled = true;

            if (!events) return;
            events.sendNavigationEvents = navigation;
            events.SetSelectedGameObject(selection && selection.activeInHierarchy ? selection : null);
        }
    }
}
