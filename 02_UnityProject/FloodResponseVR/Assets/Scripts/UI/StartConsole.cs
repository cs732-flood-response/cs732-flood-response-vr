using FloodResponse.Core;
using UnityEngine;

namespace FloodResponse.UI
{
    /// <summary>
    /// The start table's screen before START (Stage 13, Reem: one table only, no separate alert board): the Civil Defense
    /// alert, the mission briefing (the seven tasks) and the controls; START RESPONSE under the hazard buttons. After
    /// START the same screen belongs to the hazard choice (HazardConsole); on RESTART it shows the alert again.
    /// </summary>
    public class StartConsole : MonoBehaviour
    {
        public WorldTextPanel display;
        public Interaction.ConsoleButton startButton;

        public const string AlertText =
            "<b><color=#FF6A5A>CIVIL DEFENSE - FLASH FLOOD ALERT (RED)</color></b>   Old market street (training scenario)\n" +
            "The water is rising fast. A shop power board is sparking in the water. A driver is on the roof of a stalled car " +
            "in deep, fast water. The main flood wave arrives in about 20 minutes.\n\n" +
            "<b>YOUR TASKS</b>\n" +
            "1. Choose the first hazard with the buttons below.\n" +
            "2. Go along the pavement and cut the power at Abu Fahad's shop.\n" +
            "3. Convince Abu Fahad to leave.   4. Walk him by the hand to the ambulance.\n" +
            "5. Take the lifebuoy from the truck and rescue the driver.\n" +
            "6. Block both pharmacy doorways: 2 filled sandbags at each door.\n" +
            "7. Go back to the driver and go up to the terrace together.\n" +
            "Never walk into fast-moving water. Ask SANAD if you are unsure.\n\n" +
            "<b>Quest:</b> left stick move, right stick turn, trigger select, grip grab, Y SANAD radio, X task details.\n" +
            "<b>PC:</b> WASD, mouse, E / click interact, R SANAD radio, H task details.\n\n" +
            "<b><color=#7CFF8A>Press START RESPONSE when ready.</color></b>";

        void Start()
        {
            display?.SetText(AlertText);
            if (startButton != null) startButton.onInteracted.AddListener(OnStart);
            var mm = MissionManager.Instance;
            if (mm != null) mm.MissionRestarted += () => display?.SetText(AlertText);
        }

        void OnStart()
        {
            var mm = MissionManager.Instance;
            if (mm != null && mm.State.Phase == MissionPhase.NotStarted) mm.StartMission();
        }
    }
}
