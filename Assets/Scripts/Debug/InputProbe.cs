using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace VisualPathologies.DebugTools
{
    // Changes color while a controller trigger is pressed (headset only).
    [RequireComponent(typeof(Renderer))]
    public class InputProbe : MonoBehaviour
    {
        [SerializeField] private Color idleColor = Color.white;
        [SerializeField] private Color pressedColor = Color.cyan;

        private readonly List<InputDevice> controllers = new List<InputDevice>();
        private Renderer rend;
        private int lastCount = -1;

        private void Awake()
        {
            rend = GetComponent<Renderer>();
        }

        private void Update()
        {
            InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller, controllers);

            if (controllers.Count != lastCount)
            {
                lastCount = controllers.Count;
                foreach (InputDevice c in controllers)
                    Debug.Log($"[InputProbe] {c.name}");
            }

            bool pressed = false;
            foreach (InputDevice c in controllers)
            {
                if (c.TryGetFeatureValue(CommonUsages.triggerButton, out bool p) && p)
                {
                    pressed = true;
                    break;
                }
            }

            rend.material.color = pressed ? pressedColor : idleColor;
        }
    }
}
