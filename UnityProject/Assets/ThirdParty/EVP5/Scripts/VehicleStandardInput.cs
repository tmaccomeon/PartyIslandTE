//------------------------------------------------------------------------------------------------
// Edy's Vehicle Physics
// (c) Angel Garcia "Edy" - Oviedo, Spain
// http://www.edy.es
//------------------------------------------------------------------------------------------------

using UnityEngine;

namespace EVP
{
    public class VehicleStandardInput : MonoBehaviour
    {
        public VehicleController target;

        public bool continuousForwardAndReverse = true;

        public enum ThrottleAndBrakeInput
        {
            SingleAxis,
            SeparateAxes
        };

        public ThrottleAndBrakeInput throttleAndBrakeInput = ThrottleAndBrakeInput.SingleAxis;
        public bool handbrakeOverridesThrottle = false;

        [Space(5)] public string steerAxis = "Horizontal";
        public string throttleAndBrakeAxis = "Vertical";
        public string throttleAxis = "Fire2";
        public string brakeAxis = "Fire3";
        public string handbrakeAxis = "Jump";
        public KeyCode resetVehicleKey = KeyCode.Return;

        public bool m_doReset = false;

        void OnEnable()
        {
            if (target == null)
                target = GetComponent<VehicleController>();
        }

        void OnDisable()
        {
            if (target != null)
            {
                target.steerInput = 0.0f;
                target.throttleInput = 0.0f;
                target.brakeInput = 0.0f;
                target.handbrakeInput = 0.0f;
            }
        }

        void Update()
        {
            if (target == null) return;
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(resetVehicleKey)) m_doReset = true;
#endif
        }

        void FixedUpdate()
        {
            if (target == null) return;

            float steerInput = 0.0f;
            float handbrakeInput = 0.0f;
            float forwardInput = 0.0f;
            float reverseInput = 0.0f;

#if ENABLE_LEGACY_INPUT_MANAGER
            steerInput = Mathf.Clamp(Input.GetAxis(steerAxis), -1.0f, 1.0f);
            handbrakeInput = Mathf.Clamp01(Input.GetAxis(handbrakeAxis));

            if (throttleAndBrakeInput == ThrottleAndBrakeInput.SeparateAxes)
            {
                forwardInput = Mathf.Clamp01(Input.GetAxis(throttleAxis));
                reverseInput = Mathf.Clamp01(Input.GetAxis(brakeAxis));
            }
            else
            {
                float vertical = Input.GetAxis(throttleAndBrakeAxis);
                forwardInput = Mathf.Clamp01(vertical);
                reverseInput = Mathf.Clamp01(-vertical);
            }
#endif

            float throttleInput = 0.0f;
            float brakeInput = 0.0f;

            if (continuousForwardAndReverse)
            {
                const float minSpeed = 0.1f;
                const float minInput = 0.1f;

                if (target.speed > minSpeed)
                {
                    throttleInput = forwardInput;
                    brakeInput = reverseInput;
                }
                else if (reverseInput > minInput)
                {
                    throttleInput = -reverseInput;
                    brakeInput = 0.0f;
                }
                else if (forwardInput > minInput)
                {
                    if (target.speed < -minSpeed)
                    {
                        throttleInput = 0.0f;
                        brakeInput = forwardInput;
                    }
                    else
                    {
                        throttleInput = forwardInput;
                        brakeInput = 0.0f;
                    }
                }
            }
            else
            {
                bool reverse = false;
#if ENABLE_LEGACY_INPUT_MANAGER
                reverse = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
#endif
                if (!reverse)
                {
                    throttleInput = forwardInput;
                    brakeInput = reverseInput;
                }
                else
                {
                    throttleInput = -reverseInput;
                    brakeInput = 0.0f;
                }
            }

            if (handbrakeOverridesThrottle)
                throttleInput *= 1.0f - handbrakeInput;

            target.steerInput = steerInput;
            target.throttleInput = throttleInput;
            target.brakeInput = brakeInput;
            target.handbrakeInput = handbrakeInput;

            if (m_doReset)
            {
                target.ResetVehicle();
                m_doReset = false;
            }
        }
    }
}
