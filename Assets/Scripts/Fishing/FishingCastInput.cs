using UnityEngine;
using UnityEngine.InputSystem;

namespace Fishapocalypse.Fishing
{
    public sealed class FishingCastInput : MonoBehaviour
    {
        [SerializeField] private FishingRunController runController;
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField] private string castActionPath = "Fishing/Cast";

        private InputAction castAction;
        private bool enabledAction;

        private void OnEnable()
        {
            BindAction();
        }

        private void Start()
        {
            if (castAction == null)
            {
                BindAction();
            }
        }

        private void OnDisable()
        {
            UnbindAction();
        }

        public void Configure(FishingRunController controller, InputActionAsset actions, string actionPath = "Fishing/Cast")
        {
            UnbindAction();
            runController = controller;
            inputActions = actions;
            castActionPath = actionPath;

            if (isActiveAndEnabled)
            {
                BindAction();
            }
        }

        private void BindAction()
        {
            if (castAction != null || runController == null || inputActions == null)
            {
                return;
            }

            castAction = inputActions.FindAction(castActionPath, false);
            if (castAction == null)
            {
                Debug.LogError($"Cast action '{castActionPath}' was not found in '{inputActions.name}'.", this);
                return;
            }

            castAction.performed += OnCastPerformed;
            if (!castAction.enabled)
            {
                castAction.Enable();
                enabledAction = true;
            }
        }

        private void UnbindAction()
        {
            if (castAction == null)
            {
                return;
            }

            castAction.performed -= OnCastPerformed;
            if (enabledAction)
            {
                castAction.Disable();
            }

            castAction = null;
            enabledAction = false;
        }

        private void OnCastPerformed(InputAction.CallbackContext context)
        {
            runController.RequestCast();
        }
    }
}
