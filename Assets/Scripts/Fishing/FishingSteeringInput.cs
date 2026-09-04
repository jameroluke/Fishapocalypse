using UnityEngine;
using UnityEngine.InputSystem;

namespace Fishapocalypse.Fishing
{
    public sealed class FishingSteeringInput : MonoBehaviour
    {
        [SerializeField] private FishingRunController runController;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private Camera worldCamera;
        [SerializeField] private string steerActionPath = "Fishing/Steer";
        [SerializeField] private string pointerPositionActionPath = "Fishing/PointerPosition";
        [SerializeField] private string pointerPressActionPath = "Fishing/PointerPress";
        [SerializeField, Min(0.1f)] private float pointerDistanceForFullInput = 1.25f;

        private InputAction steerAction;
        private InputAction pointerPositionAction;
        private InputAction pointerPressAction;
        private bool enabledSteerAction;
        private bool enabledPointerPositionAction;
        private bool enabledPointerPressAction;

        public InputActionAsset InputActions => inputActions;
        public Camera WorldCamera => worldCamera;

        private void OnEnable()
        {
            BindActions();
        }

        private void Start()
        {
            if (steerAction == null)
            {
                BindActions();
            }
        }

        private void Update()
        {
            if (runController == null || steerAction == null)
            {
                return;
            }

            float steering = steerAction.ReadValue<float>();
            if (runController.Phase == FishingPhase.Descending &&
                pointerPressAction != null &&
                pointerPositionAction != null &&
                pointerPressAction.IsPressed())
            {
                Camera activeCamera = worldCamera != null ? worldCamera : Camera.main;
                if (activeCamera != null)
                {
                    Vector2 screenPosition = pointerPositionAction.ReadValue<Vector2>();
                    float cameraDistance = Mathf.Abs(activeCamera.transform.position.z);
                    Vector3 pointerWorld = activeCamera.ScreenToWorldPoint(
                        new Vector3(screenPosition.x, screenPosition.y, cameraDistance));
                    float horizontalDistance = pointerWorld.x - runController.HookPosition.x;
                    steering = Mathf.Clamp(horizontalDistance / pointerDistanceForFullInput, -1f, 1f);
                }
            }

            runController.SetSteering(steering);
        }

        private void OnDisable()
        {
            runController?.SetSteering(0f);
            DisableOwnedActions();
            steerAction = null;
            pointerPositionAction = null;
            pointerPressAction = null;
        }

        public void Configure(FishingRunController controller, InputActionAsset actions, Camera camera = null)
        {
            DisableOwnedActions();
            runController = controller;
            inputActions = actions;
            worldCamera = camera;
            steerAction = null;
            pointerPositionAction = null;
            pointerPressAction = null;

            if (isActiveAndEnabled)
            {
                BindActions();
            }
        }

        private void BindActions()
        {
            if (runController == null || inputActions == null || steerAction != null)
            {
                return;
            }

            steerAction = inputActions.FindAction(steerActionPath, false);
            pointerPositionAction = inputActions.FindAction(pointerPositionActionPath, false);
            pointerPressAction = inputActions.FindAction(pointerPressActionPath, false);

            if (steerAction == null)
            {
                Debug.LogError($"Steer action '{steerActionPath}' was not found in '{inputActions.name}'.", this);
                return;
            }

            enabledSteerAction = EnableIfNeeded(steerAction);
            enabledPointerPositionAction = EnableIfNeeded(pointerPositionAction);
            enabledPointerPressAction = EnableIfNeeded(pointerPressAction);
        }

        private static bool EnableIfNeeded(InputAction action)
        {
            if (action == null || action.enabled)
            {
                return false;
            }

            action.Enable();
            return true;
        }

        private void DisableOwnedActions()
        {
            if (enabledSteerAction) steerAction?.Disable();
            if (enabledPointerPositionAction) pointerPositionAction?.Disable();
            if (enabledPointerPressAction) pointerPressAction?.Disable();
            enabledSteerAction = false;
            enabledPointerPositionAction = false;
            enabledPointerPressAction = false;
        }
    }
}
